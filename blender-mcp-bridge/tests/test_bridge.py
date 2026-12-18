import json
import socket
import shutil
import tempfile
import threading
import time
import unittest
from pathlib import Path

from kimi_blender_mcp.bridge import BlenderLink

PROJECT = Path(__file__).resolve().parents[1]


def free_port():
    sock = socket.socket()
    sock.bind(("127.0.0.1", 0))
    port = sock.getsockname()[1]
    sock.close()
    return port


class BridgeTest(unittest.TestCase):
    def test_authenticated_request_response(self):
        runtime_root = PROJECT / "runtime"
        runtime_root.mkdir(exist_ok=True)
        runtime = tempfile.mkdtemp(prefix="kimi-bridge-test-", dir=runtime_root)
        self.addCleanup(shutil.rmtree, runtime, True)
        link = BlenderLink(runtime, free_port())
        link.start()
        client_errors = []

        def fake_blender():
            try:
                deadline = time.time() + 3
                config_path = Path(runtime) / "connection.json"
                while not config_path.exists() and time.time() < deadline:
                    time.sleep(0.01)
                config = json.loads(config_path.read_text())
                sock = socket.create_connection((config["host"], config["port"]), timeout=3)
                stream = sock.makefile("rwb")
                stream.write((json.dumps({
                    "type": "hello", "token": config["token"],
                    "blender_version": "test-blender",
                }) + "\n").encode())
                stream.flush()
                hello = json.loads(stream.readline().decode())
                assert hello["type"] == "hello_ok"
                request = json.loads(stream.readline().decode())
                assert request["command"] == "scene_info"
                stream.write((json.dumps({
                    "type": "response", "id": request["id"], "ok": True,
                    "result": {"scene": "TestScene", "mesh_count": 3},
                }) + "\n").encode())
                stream.flush()
                time.sleep(0.1)
                sock.close()
            except Exception as exc:
                client_errors.append(exc)

        thread = threading.Thread(target=fake_blender, daemon=True)
        thread.start()
        try:
            deadline = time.time() + 3
            while not link.status()["connected"] and time.time() < deadline:
                time.sleep(0.01)
            self.assertTrue(link.status()["connected"])
            result = link.request("scene_info", timeout=3)
            self.assertEqual(result["scene"], "TestScene")
            self.assertEqual(result["mesh_count"], 3)
        finally:
            link.close()
            thread.join(timeout=2)
        self.assertEqual(client_errors, [])


if __name__ == "__main__":
    unittest.main()
