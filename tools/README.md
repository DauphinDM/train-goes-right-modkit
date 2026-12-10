# MelonMCP bridge

`mcp-bridge.py` is the stdio-to-TCP bridge from
[elliotttate/MelonMCP](https://github.com/elliotttate/MelonMCP) (MIT). It
connects MCP clients to the in-game MelonMCP server on port `27015`.

```json
{
  "mcpServers": {
    "melonmcp": {
      "command": "python3",
      "args": [
        "/absolute/path/to/tools/mcp-bridge.py",
        "--host", "127.0.0.1",
        "--port", "27015"
      ]
    }
  }
}
```

Launch the game first. The bridge reconnects while the game starts.
