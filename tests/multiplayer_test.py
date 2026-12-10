#!/usr/bin/env python3
"""Host/leave smoke test for the dormant Steam co-op stack."""

import argparse
import json
import socket
import sys
import time

class Client:
    def __init__(self, host, port):
        self.sock = socket.create_connection((host, port), timeout=20)
        self.file = self.sock.makefile("rwb", buffering=0)
        self.next_id = 1

    def run(self, command):
        self.file.write((json.dumps({"id": self.next_id, "command": command}) + "\n").encode())
        self.next_id += 1
        response = json.loads(self.file.readline())
        if not response.get("ok"):
            raise AssertionError(response.get("output", "failed"))
        return response.get("output", "")

    def close(self):
        self.sock.close()


def check(name, condition, detail):
    if not condition:
        raise AssertionError(name + ": " + detail)
    print("PASS " + name + " - " + detail[:160])


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=27016)
    args = parser.parse_args()

    client = Client(args.host, args.port)
    try:
        status = client.run("mp.status")
        check("co-op status", "Co-op:" in status, status)

        host = client.run("mp.host 4")
        check("co-op host", "Host starting" in host or "already initialized" in host, host)

        time.sleep(6)
        status = client.run("mp.status")
        check("co-op host active", "host=True" in status, status)
        check("co-op lobby id", "lobby=" in status and "No lobby" not in status, status)

        lobby = client.run("mp.lobby")
        check("co-op lobby command", lobby.isdigit(), lobby)

        leave = client.run("mp.leave")
        check("co-op leave", "stopped" in leave or "disconnected" in leave, leave)

        time.sleep(1)
        after = client.run("mp.status")
        check("co-op stopped", "host=False" in after or "not initialized" in after, after)

        print("MULTIPLAYER HOST TEST PASSED")
        return 0
    finally:
        client.close()


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exc:
        print("MULTIPLAYER HOST TEST FAILED: " + str(exc), file=sys.stderr)
        sys.exit(1)
