# Remote API

Default endpoint: `tcp://127.0.0.1:27016`. Loopback only.

Transport: one JSON object per line, in both directions. No framing header, no
HTTP, no authentication. Treat the port as trusted local code execution.

## Request

```json
{"id": 7, "command": "train info 0"}
```

`id` is echoed back. `command` is the same text accepted by the in-game command
registry.

## Response

```json
{"id": 7, "ok": true, "output": "Train[0]: Demo-Rocket (1)/LocoSIm\n..."}
```

`ok` is `false` when the command output starts with `Error:`.

## Python client

```python
import json
import socket

class ModKitClient:
    def __init__(self, host="127.0.0.1", port=27016, timeout=30):
        self.sock = socket.create_connection((host, port), timeout=timeout)
        self.file = self.sock.makefile("rwb", buffering=0)
        self.next_id = 1

    def run(self, command):
        request_id = self.next_id
        self.next_id += 1
        self.file.write((json.dumps({"id": request_id, "command": command}) + "\n").encode())
        response = json.loads(self.file.readline())
        if not response.get("ok"):
            raise RuntimeError(response.get("output", "command failed"))
        return response.get("output", "")

    def close(self):
        self.sock.close()


kit = ModKitClient()
print(kit.run("status"))
print(kit.run("find Il2CppLitho.TrainGame.LocoSim.LocomotiveSimBehaviour"))
print(kit.run("train info 0"))
print(kit.run("get player transform.position"))
print(kit.run("call player Drop"))
kit.close()
```

## Node client

```js
import net from "node:net";

const socket = net.createConnection({ host: "127.0.0.1", port: 27016 });
let buffer = "";
socket.on("data", chunk => {
  buffer += chunk.toString();
  const newline = buffer.indexOf("\n");
  if (newline >= 0) {
    const response = JSON.parse(buffer.slice(0, newline));
    console.log(response.output);
    socket.end();
  }
});
socket.on("connect", () => {
  socket.write(JSON.stringify({ id: 1, command: "train info 0" }) + "\n");
});
```

## Shell probe

```bash
python3 - <<'PY'
import json, socket
s = socket.create_connection(("127.0.0.1", 27016))
s.sendall((json.dumps({"id": 1, "command": "status"}) + "\n").encode())
print(s.makefile().readline())
PY
```

## Command families

- Reflection: `find`, `type`, `members`, `get`, `set`, `call`, `new`, `spawn`,
  `clone`, `destroy`, `setactive`.
- Game: `player`, `train`, `inv`, `world`.
- Console: `qc`, `ui`.
- Patches: `patch`.
- Housekeeping: `status`, `help`, `timescale`, `screenshot`, `gc`.

See [COMMANDS.md](COMMANDS.md).

## Failure modes

| Symptom | Cause |
|---|---|
| connection refused | mod not loaded, game not running, or port overridden |
| `Timed out waiting for Unity main thread` | main thread blocked by a modal loader or long patch |
| `Error: Type not found` | use `types <pattern>` and the `Il2Cpp` namespace |
| `Error: Member ... not found` | use `members <target>` to see the interop-exposed name |
| empty output | command succeeded with no return value |

The server accepts multiple simultaneous clients. Each client has its own line
stream; commands are still serialized on the Unity main thread.
