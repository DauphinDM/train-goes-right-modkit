#!/usr/bin/env python3
"""Checks that the game is actually in a playable scene with a player and train."""

import argparse
import json
import socket
import sys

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


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=27016)
    args = parser.parse_args()

    client = Client(args.host, args.port)
    try:
        status = client.run("status")
        player_line = next((line for line in status.splitlines() if line.startswith("Player:")), "")
        if "not found" in player_line:
            raise AssertionError("no local player; run world unlock / wait for auto-recovery")
        print("PASS " + player_line)

        info = client.run("player info")
        if "Position:" not in info or "Active: True" not in info:
            raise AssertionError("player is not active: " + info)
        print("PASS player info - " + info.replace("\n", " | "))

        trains = client.run("train list")
        if "No trains" in trains:
            raise AssertionError("no trains found")
        print("PASS train list - " + trains.splitlines()[0])

        train = client.run("train info 0")
        if "boiler:" not in train:
            raise AssertionError("train info missing boiler: " + train)
        print("PASS train info")

        print("GAMEPLAY TEST PASSED")
        return 0
    finally:
        client.close()


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as exc:
        print("GAMEPLAY TEST FAILED: " + str(exc), file=sys.stderr)
        sys.exit(1)
