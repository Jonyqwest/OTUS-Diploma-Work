"""Authenticated localhost JSON-lines transport between MCP and Blender."""

import json
import os
import secrets
import socket
import threading
import time
import uuid
from pathlib import Path

MAX_MESSAGE_BYTES = 8 * 1024 * 1024


class BridgeError(RuntimeError):
    pass


class PendingRequest:
    def __init__(self):
        self.event = threading.Event()
        self.response = None


class BlenderLink:
    def __init__(self, runtime_dir, port=8765):
        self.host = "127.0.0.1"
        self.port = int(port)
        self.runtime_dir = Path(runtime_dir).resolve()
        self.connection_file = self.runtime_dir / "connection.json"
        self.token = secrets.token_hex(24)
        self.listener = None
        self.connection = None
        self.writer = None
        self.hello = None
        self.stop_event = threading.Event()
        self.connected_event = threading.Event()
        self.state_lock = threading.Lock()
        self.write_lock = threading.Lock()
        self.pending_lock = threading.Lock()
        self.pending = {}
        self.accept_thread = None

    def start(self):
        self.runtime_dir.mkdir(parents=True, exist_ok=True)
        self.listener = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self.listener.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        self.listener.bind((self.host, self.port))
        self.listener.listen(4)
        self.listener.settimeout(0.5)
        self._write_connection_file()
        self.accept_thread = threading.Thread(target=self._accept_loop, daemon=True)
        self.accept_thread.start()

    def _write_connection_file(self):
        payload = {
            "protocol": 1,
            "host": self.host,
            "port": self.port,
            "token": self.token,
            "pid": os.getpid(),
        }
        flags = os.O_WRONLY | os.O_CREAT | os.O_TRUNC
        descriptor = os.open(str(self.connection_file), flags, 0o600)
        with os.fdopen(descriptor, "w", encoding="utf-8") as handle:
            json.dump(payload, handle)

    def status(self):
        with self.state_lock:
            hello = dict(self.hello) if self.hello else None
        return {
            "connected": self.connected_event.is_set(),
            "blender": hello,
            "host": self.host,
            "port": self.port,
            "connection_file": str(self.connection_file),
        }

    def request(self, command, params=None, timeout=20):
        if not self.connected_event.is_set():
            raise BridgeError(
                "Blender is not connected. Start the Kimi Bridge addon in Blender; "
                f"connection file: {self.connection_file}"
            )
        request_id = uuid.uuid4().hex
        pending = PendingRequest()
        with self.pending_lock:
            self.pending[request_id] = pending
        message = {
            "type": "request",
            "id": request_id,
            "command": command,
            "params": params or {},
        }
        try:
            with self.write_lock:
                if self.writer is None:
                    raise BridgeError("Blender disconnected before the request was sent")
                data = (json.dumps(message, ensure_ascii=False) + "\n").encode("utf-8")
                self.writer.write(data)
                self.writer.flush()
            if not pending.event.wait(timeout):
                raise BridgeError(f"Blender command timed out after {timeout}s: {command}")
        finally:
            with self.pending_lock:
                self.pending.pop(request_id, None)
        response = pending.response
        if not response:
            raise BridgeError("Blender returned no response")
        if not response.get("ok"):
            detail = response.get("error", "Unknown Blender error")
            trace = response.get("traceback")
            raise BridgeError(detail + (("\n" + trace) if trace else ""))
        return response.get("result")

    def _accept_loop(self):
        while not self.stop_event.is_set():
            try:
                connection, address = self.listener.accept()
            except socket.timeout:
                continue
            except OSError:
                break
            if address[0] != "127.0.0.1":
                connection.close()
                continue
            threading.Thread(target=self._handshake, args=(connection,), daemon=True).start()

    def _handshake(self, connection):
        writer = None
        try:
            connection.settimeout(8)
            writer = connection.makefile("rwb")
            line = writer.readline(MAX_MESSAGE_BYTES + 1)
            if not line or len(line) > MAX_MESSAGE_BYTES:
                raise BridgeError("Invalid or oversized handshake")
            hello = json.loads(line.decode("utf-8"))
            token = hello.get("token", "")
            if hello.get("type") != "hello" or not secrets.compare_digest(token, self.token):
                self._send(writer, {"type": "error", "error": "Authentication failed"})
                raise BridgeError("Authentication failed")
            self._send(writer, {
                "type": "hello_ok",
                "protocol": 1,
                "server": "kimi-blender-bridge",
            })
            connection.settimeout(None)
            with self.state_lock:
                old_connection = self.connection
                old_writer = self.writer
                self.connection = connection
                self.writer = writer
                self.hello = hello
            self.connected_event.set()
            if old_writer:
                try:
                    old_writer.close()
                except OSError:
                    pass
            if old_connection:
                try:
                    old_connection.close()
                except OSError:
                    pass
            self._read_loop(connection, writer)
        except (OSError, ValueError, BridgeError):
            try:
                connection.close()
            except OSError:
                pass
        finally:
            self._drop_connection(connection, writer)

    def _read_loop(self, connection, writer):
        while not self.stop_event.is_set():
            line = writer.readline(MAX_MESSAGE_BYTES + 1)
            if not line:
                break
            if len(line) > MAX_MESSAGE_BYTES:
                break
            message = json.loads(line.decode("utf-8"))
            if message.get("type") != "response":
                continue
            request_id = message.get("id")
            with self.pending_lock:
                pending = self.pending.get(request_id)
            if pending:
                pending.response = message
                pending.event.set()

    def _drop_connection(self, connection, writer):
        with self.state_lock:
            if self.connection is not connection:
                return
            self.connection = None
            self.writer = None
            self.hello = None
        self.connected_event.clear()
        if writer:
            try:
                writer.close()
            except OSError:
                pass
        with self.pending_lock:
            pending_requests = list(self.pending.values())
        for pending in pending_requests:
            pending.response = {"ok": False, "error": "Blender disconnected"}
            pending.event.set()

    @staticmethod
    def _send(writer, message):
        writer.write((json.dumps(message) + "\n").encode("utf-8"))
        writer.flush()

    def close(self):
        self.stop_event.set()
        if self.listener:
            try:
                self.listener.close()
            except OSError:
                pass
        with self.state_lock:
            connection = self.connection
            writer = self.writer
            self.connection = None
            self.writer = None
            self.hello = None
        if writer:
            try:
                writer.close()
            except OSError:
                pass
        if connection:
            try:
                connection.close()
            except OSError:
                pass
        self.connected_event.clear()
        try:
            current = json.loads(self.connection_file.read_text(encoding="utf-8"))
            if current.get("token") == self.token:
                self.connection_file.unlink()
        except (OSError, ValueError):
            pass
