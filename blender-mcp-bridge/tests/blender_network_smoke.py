import importlib.util
import json
import socket
import sys
import threading
import time
from pathlib import Path

import bpy

project = Path(__file__).resolve().parents[1]
runtime = project / "runtime"
runtime.mkdir(exist_ok=True)
config_path = runtime / "network-test.json"
listener = socket.socket()
listener.bind(("127.0.0.1", 0))
port = listener.getsockname()[1]
listener.listen(1)
config_path.write_text(json.dumps({"host": "127.0.0.1", "port": port, "token": "test-token"}))
results = {}
errors = []


def fake_mcp_server():
    try:
        listener.settimeout(5)
        connection, _ = listener.accept()
        stream = connection.makefile("rwb")
        hello = json.loads(stream.readline().decode())
        assert hello["token"] == "test-token"
        stream.write(b'{"type":"hello_ok","protocol":1}\n')
        stream.flush()
        stream.write(b'{"type":"request","id":"network-1","command":"scene_info","params":{}}\n')
        stream.flush()
        response = json.loads(stream.readline().decode())
        assert response["ok"], response
        results["scene"] = response["result"]["scene"]
        results["blender"] = response["result"]["blender_version"]
        stream.close()
        connection.close()
    except Exception as exc:
        errors.append(exc)
    finally:
        listener.close()


thread = threading.Thread(target=fake_mcp_server)
thread.start()
spec = importlib.util.spec_from_file_location("kimi_bridge", project / "blender_addon" / "kimi_bridge.py")
module = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = module
spec.loader.exec_module(module)
module.register()

try:
    bpy.context.scene.kimi_bridge.connection_file = str(config_path)
    module.start_connection()
    deadline = time.time() + 6
    while thread.is_alive() and time.time() < deadline:
        module._tick()
        time.sleep(0.01)
    thread.join(timeout=1)
    assert not errors, errors
    assert results.get("blender") == "3.0.0", results
    print("BLENDER_NETWORK_SMOKE " + json.dumps(results))
finally:
    module.unregister()
    config_path.unlink(missing_ok=True)
