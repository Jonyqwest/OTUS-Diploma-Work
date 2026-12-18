"""Local Blender bridge. Run once from Blender's Text Editor."""

import bpy
import contextlib
import io
import json
import socket
import traceback

HOST = "127.0.0.1"
PORT = 9876
_NAMESPACE_KEY = "_kimi_blender_bridge"


class BlenderBridge:
    def __init__(self):
        self.server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self.server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        self.server.bind((HOST, PORT))
        self.server.listen(5)
        self.server.setblocking(False)
        self.clients = {}

    def _scene_info(self):
        scene = bpy.context.scene
        return {
            "blender_version": bpy.app.version_string,
            "scene": scene.name,
            "frame_current": scene.frame_current,
            "objects": [
                {
                    "name": obj.name,
                    "type": obj.type,
                    "location": list(obj.location),
                }
                for obj in scene.objects
            ],
        }

    def _execute(self, code):
        stdout = io.StringIO()
        namespace = {"bpy": bpy, "result": None}
        with contextlib.redirect_stdout(stdout):
            exec(code, namespace)
        return {
            "output": stdout.getvalue(),
            "result": namespace.get("result"),
        }

    def _handle(self, request):
        command = request.get("type")
        if command == "ping":
            return {
                "message": "pong",
                "blender_version": bpy.app.version_string,
            }
        if command == "get_scene_info":
            return self._scene_info()
        if command == "execute_code":
            code = request.get("code")
            if not isinstance(code, str):
                raise ValueError("execute_code requires a string 'code' field")
            return self._execute(code)
        raise ValueError("Unknown command: {!r}".format(command))

    def _send(self, client, payload):
        data = (json.dumps(payload, default=repr) + "\n").encode("utf-8")
        client.sendall(data)

    def _poll(self):
        try:
            while True:
                try:
                    client, _ = self.server.accept()
                except BlockingIOError:
                    break
                client.setblocking(False)
                self.clients[client] = b""

            for client in list(self.clients):
                try:
                    chunk = client.recv(65536)
                    if not chunk:
                        client.close()
                        del self.clients[client]
                        continue
                    self.clients[client] += chunk
                    if len(self.clients[client]) > 10 * 1024 * 1024:
                        raise ValueError("Request is too large")
                except BlockingIOError:
                    continue
                except Exception as exc:
                    try:
                        self._send(client, {"status": "error", "message": str(exc)})
                    finally:
                        client.close()
                        del self.clients[client]
                    continue

                while b"\n" in self.clients.get(client, b""):
                    line, remainder = self.clients[client].split(b"\n", 1)
                    self.clients[client] = remainder
                    if not line.strip():
                        continue
                    try:
                        request = json.loads(line.decode("utf-8"))
                        result = self._handle(request)
                        response = {"status": "success", "result": result}
                    except Exception as exc:
                        traceback.print_exc()
                        response = {"status": "error", "message": str(exc)}
                    self._send(client, response)
        except Exception:
            traceback.print_exc()
        return 0.1

    def start(self):
        bpy.app.timers.register(self._poll, first_interval=0.1)
        print("Kimi Blender bridge listening on {}:{}".format(HOST, PORT))

    def stop(self):
        for client in self.clients:
            client.close()
        self.clients.clear()
        self.server.close()


previous = bpy.app.driver_namespace.get(_NAMESPACE_KEY)
if previous is not None:
    previous.stop()

bridge = BlenderBridge()
bpy.app.driver_namespace[_NAMESPACE_KEY] = bridge
bridge.start()
