#!/usr/bin/env python3
"""Live smoke test for the Train Goes Right ModKit remote API."""

import argparse
import json
import re
import socket
import sys
import time

class Client:
    def __init__(self, host, port, timeout=15):
        self.sock = socket.create_connection((host, port), timeout=timeout)
        self.file = self.sock.makefile("rwb", buffering=0)
        self.next_id = 1

    def call(self, command):
        request_id = self.next_id
        self.next_id += 1
        self.file.write((json.dumps({"id": request_id, "command": command}) + "\n").encode())
        line = self.file.readline()
        if not line:
            raise RuntimeError("connection closed")
        return json.loads(line)

    def run(self, command, expect=True):
        response = self.call(command)
        if response.get("ok") is not expect:
            raise AssertionError(f"{command!r} ok={response.get('ok')} output={response.get('output')!r}")
        return response.get("output", "")

    def close(self):
        self.sock.close()


def check(name, condition, detail=""):
    if not condition:
        raise AssertionError(f"{name} failed {detail}")
    print(f"PASS {name}{(' - ' + detail) if detail else ''}")


def test_modkit(args):
    client = Client(args.host, args.modkit_port)
    try:
        status = client.run("status")
        check("modkit status", "ModKit" in status and "Remote: listening" in status, status.replace("\n", " | ")[:120])

        echo = client.run("echo smoke-test")
        check("echo", echo == "smoke-test", echo)

        product = client.run("get type:UnityEngine.Application productName")
        check("static get", product == "TrainGoesRight", product)

        types = client.run("types LocoSim.LocomotiveSimBehaviour 5")
        check("types", "LocomotiveSimBehaviour" in types, types.replace("\n", ", ")[:120])

        found = client.run("findall Il2CppQFSW.QC.QuantumConsole")
        check("find", "Quantum Console" in found or "No objects" in found, found.splitlines()[0][:100])
        has_console = "Quantum Console" in found

        train_list = client.run("train list")
        check("train list", "Loco" in train_list or "No trains" in train_list, train_list.replace("\n", " | ")[:120])

        patched = client.run("patch log Il2CppQFSW.QC.QuantumConsole LogToConsole")
        check("patch install", "Patch #" in patched, patched)
        listed = client.run("patch list")
        check("patch list", "active" in listed, listed.replace("\n", " | ")[:120])
        patch_id = re.search(r"#(\d+)", patched).group(1)
        removed = client.run("patch off " + patch_id)
        check("patch remove", "Removed" in removed, removed)

        if has_console:
            opened = client.run("ui on")
            check("quantum console open", "opened" in opened, opened)
            closed = client.run("ui off")
            check("quantum console close", "closed" in closed, closed)
        else:
            print("SKIP quantum console - not present in this scene")

        time.sleep(0.2)
    finally:
        client.close()


def test_melonmcp(args):
    client = Client(args.host, args.melonmcp_port)
    try:
        request = {
            "jsonrpc": "2.0",
            "id": 1,
            "method": "initialize",
            "params": {
                "protocolVersion": "2024-11-05",
                "capabilities": {},
                "clientInfo": {"name": "modkit-smoke-test", "version": "1"},
            },
        }
        client.file.write((json.dumps(request) + "\n").encode())
        init = json.loads(client.file.readline())
        server = init.get("result", {}).get("serverInfo", {}).get("name")
        check("melonmcp initialize", server == "MelonMCP", str(server))

        request = {
            "jsonrpc": "2.0",
            "id": 2,
            "method": "tools/call",
            "params": {"name": "get_game_info", "arguments": {}},
        }
        client.file.write((json.dumps(request) + "\n").encode())
        response = json.loads(client.file.readline())
        text = response.get("result", {}).get("content", [{}])[0].get("text", "")
        check("melonmcp get_game_info", "TrainGoesRight" in text, text[:100])
    finally:
        client.close()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--modkit-port", type=int, default=27016)
    parser.add_argument("--melonmcp-port", type=int, default=27015)
    parser.add_argument("--skip-melonmcp", action="store_true")
    args = parser.parse_args()

    try:
        test_modkit(args)
        if not args.skip_melonmcp:
            try:
                test_melonmcp(args)
            except (ConnectionRefusedError, OSError) as exc:
                print(f"SKIP melonmcp - {exc}")
        print("SMOKE TEST PASSED")
        return 0
    except Exception as exc:
        print(f"SMOKE TEST FAILED: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
