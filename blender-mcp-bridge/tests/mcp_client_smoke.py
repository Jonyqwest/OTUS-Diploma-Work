import asyncio
import json
import os
import socket
import sys
import shutil
import tempfile
import threading
import time
from pathlib import Path

from mcp import Client, StdioServerParameters

PROJECT = Path(__file__).resolve().parents[1]


def free_port():
    sock = socket.socket()
    sock.bind(("127.0.0.1", 0))
    port = sock.getsockname()[1]
    sock.close()
    return port


async def main():
    runtime_root = PROJECT / "runtime"
    runtime_root.mkdir(exist_ok=True)
    runtime = tempfile.mkdtemp(prefix="kimi-mcp-smoke-", dir=runtime_root)
    port = free_port()
    errors = []

    def fake_blender():
        try:
            config_path = Path(runtime) / "connection.json"
            deadline = time.time() + 8
            while not config_path.exists() and time.time() < deadline:
                time.sleep(0.02)
            config = json.loads(config_path.read_text())
            sock = socket.create_connection((config["host"], config["port"]), timeout=5)
            stream = sock.makefile("rwb")
            stream.write((json.dumps({
                "type": "hello", "token": config["token"],
                "blender_version": "3.0.0-test",
            }) + "\n").encode())
            stream.flush()
            assert json.loads(stream.readline().decode())["type"] == "hello_ok"
            request = json.loads(stream.readline().decode())
            assert request["command"] == "scene_info"
            stream.write((json.dumps({
                "type": "response", "id": request["id"], "ok": True,
                "result": {"scene": "MCP_SMOKE", "mesh_count": 1},
            }) + "\n").encode())
            stream.flush()
            time.sleep(0.1)
            sock.close()
        except Exception as exc:
            errors.append(exc)

    thread = threading.Thread(target=fake_blender, daemon=True)
    thread.start()
    env = dict(os.environ)
    env.update({"KIMI_BLENDER_RUNTIME": runtime, "KIMI_BLENDER_PORT": str(port)})
    parameters = StdioServerParameters(
        command=str(PROJECT / ".venv" / "bin" / "python"),
        args=["-m", "kimi_blender_mcp.server"],
        env=env,
    )
    async with Client(parameters) as client:
        tools = await client.list_tools()
        assert len(tools.tools) == 10, len(tools.tools)
        deadline = time.time() + 5
        while time.time() < deadline:
            status = await client.call_tool("blender_status", {})
            if status.structured_content.get("connected"):
                break
            await asyncio.sleep(0.05)
        assert status.structured_content["connected"], status
        response = await client.call_tool("blender_scene_info", {})
        assert not response.is_error, response.content
        assert response.structured_content["scene"] == "MCP_SMOKE"
        print("MCP_CLIENT_SMOKE " + json.dumps({
            "tools": len(tools.tools),
            "protocol": client.protocol_version,
            "scene": response.structured_content["scene"],
        }))
    thread.join(timeout=2)
    assert not errors, errors
    shutil.rmtree(runtime, ignore_errors=True)


if __name__ == "__main__":
    asyncio.run(main())
