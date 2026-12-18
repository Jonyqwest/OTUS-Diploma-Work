bl_info = {
    "name": "Kimi Local MCP Bridge",
    "author": "Local project",
    "version": (0, 1, 0),
    "blender": (3, 0, 0),
    "location": "View3D > Sidebar > Kimi Bridge",
    "description": "Authenticated localhost bridge for MCP scene and rigging tools",
    "category": "Development",
}

import json
import math
import os
import socket
import sys
import time
import traceback
from contextlib import redirect_stderr, redirect_stdout
from io import StringIO

import bpy
import mathutils

MAX_MESSAGE_BYTES = 8 * 1024 * 1024
DEFAULT_CONNECTION_FILE = os.path.abspath(os.path.join(
    os.path.dirname(__file__), "..", "runtime", "connection.json"
))

state = {
    "enabled": False,
    "connected": False,
    "sock": None,
    "buffer": b"",
    "next_attempt": 0.0,
    "status": "Disconnected",
    "last_error": "",
}


def settings():
    return bpy.context.scene.kimi_bridge


def _set_status(text, error=""):
    state["status"] = text
    state["last_error"] = error


def _close_socket(error=""):
    sock = state.get("sock")
    state["sock"] = None
    state["connected"] = False
    state["buffer"] = b""
    if sock:
        try:
            sock.close()
        except OSError:
            pass
    if error:
        _set_status("Reconnecting", error)
    elif state.get("enabled"):
        _set_status("Disconnected")


def _send(message):
    sock = state.get("sock")
    if not sock:
        return
    data = (json.dumps(message, ensure_ascii=False) + "\n").encode("utf-8")
    try:
        sock.settimeout(2.0)
        sock.sendall(data)
        sock.setblocking(False)
    except OSError as exc:
        _close_socket(str(exc))


def _connect():
    try:
        connection_path = os.path.expanduser(settings().connection_file)
        with open(connection_path, "r", encoding="utf-8") as handle:
            config = json.load(handle)
        if config.get("host") != "127.0.0.1":
            raise ValueError("Only 127.0.0.1 connections are allowed")
        sock = socket.create_connection((config["host"], int(config["port"])), timeout=2.0)
        hello = {
            "type": "hello",
            "protocol": 1,
            "token": config["token"],
            "blender_version": bpy.app.version_string,
            "python_version": sys.version.split()[0],
            "scene": bpy.context.scene.name,
        }
        sock.sendall((json.dumps(hello) + "\n").encode("utf-8"))
        sock.setblocking(False)
        state["sock"] = sock
        state["buffer"] = b""
        _set_status("Waiting for authorization")
    except (OSError, ValueError, KeyError) as exc:
        _close_socket(str(exc))
    state["next_attempt"] = time.monotonic() + 2.0


def _handle_request(message):
    response = {"type": "response", "id": message.get("id")}
    try:
        command = message.get("command")
        if command not in COMMANDS:
            raise ValueError("Unknown command: %s" % command)
        result = COMMANDS[command](message.get("params") or {})
        response.update({"ok": True, "result": result})
    except Exception as exc:
        response.update({
            "ok": False,
            "error": str(exc),
            "traceback": traceback.format_exc()[-6000:],
        })
    _send(response)


def _handle_message(message):
    message_type = message.get("type")
    if message_type == "hello_ok":
        state["connected"] = True
        _set_status("Connected")
    elif message_type == "request":
        _handle_request(message)
    elif message_type == "error":
        _set_status("Connection error", message.get("error", "Unknown error"))


def _receive():
    sock = state.get("sock")
    if not sock:
        return
    try:
        for _ in range(16):
            try:
                chunk = sock.recv(65536)
            except BlockingIOError:
                break
            if not chunk:
                _close_socket("Server closed the connection")
                return
            state["buffer"] += chunk
            if len(state["buffer"]) > MAX_MESSAGE_BYTES:
                raise ValueError("Incoming message is too large")
    except (OSError, ValueError) as exc:
        _close_socket(str(exc))
        return

    while b"\n" in state["buffer"]:
        line, state["buffer"] = state["buffer"].split(b"\n", 1)
        if not line:
            continue
        try:
            _handle_message(json.loads(line.decode("utf-8")))
        except Exception as exc:
            _set_status("Protocol error", str(exc))


def _tick():
    if not state.get("enabled"):
        return None
    if state.get("sock") is None:
        if time.monotonic() >= state["next_attempt"]:
            _connect()
    else:
        _receive()
    return 0.1


def start_connection():
    state["enabled"] = True
    state["next_attempt"] = 0.0
    _set_status("Starting")
    if not bpy.app.timers.is_registered(_tick):
        bpy.app.timers.register(_tick, first_interval=0.1)


def stop_connection():
    state["enabled"] = False
    _close_socket()
    _set_status("Disconnected")
    if bpy.app.timers.is_registered(_tick):
        bpy.app.timers.unregister(_tick)


def require_object_mode():
    if bpy.context.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")


def get_scene_object(name, expected_type=None):
    obj = bpy.context.scene.objects.get(name)
    if obj is None:
        raise ValueError("Object not found in active scene: %s" % name)
    if expected_type and obj.type != expected_type:
        raise ValueError("%s must be %s, got %s" % (name, expected_type, obj.type))
    return obj


def compact_object(obj):
    data = {
        "name": obj.name,
        "type": obj.type,
        "location": list(obj.location),
        "rotation_euler": list(obj.rotation_euler),
        "scale": list(obj.scale),
        "dimensions": list(obj.dimensions),
        "parent": obj.parent.name if obj.parent else None,
        "selected": obj.select_get(),
    }
    if obj.type == "MESH":
        data["vertices"] = len(obj.data.vertices)
        data["polygons"] = len(obj.data.polygons)
    elif obj.type == "ARMATURE":
        data["bones"] = len(obj.data.bones)
    return data


def command_ping(params):
    return {
        "blender_version": bpy.app.version_string,
        "scene": bpy.context.scene.name,
        "python_execution_enabled": settings().allow_python,
    }


def command_scene_info(params):
    objects = list(bpy.context.scene.objects)
    return {
        "blender_version": bpy.app.version_string,
        "file": bpy.data.filepath,
        "scene": bpy.context.scene.name,
        "mode": bpy.context.mode,
        "object_count": len(objects),
        "mesh_count": sum(obj.type == "MESH" for obj in objects),
        "armature_count": sum(obj.type == "ARMATURE" for obj in objects),
        "active_object": bpy.context.active_object.name if bpy.context.active_object else None,
        "selected_objects": [obj.name for obj in bpy.context.selected_objects],
        "python_execution_enabled": settings().allow_python,
    }


def command_list_objects(params):
    limit = max(1, min(500, int(params.get("limit", 100))))
    objects = sorted(bpy.context.scene.objects, key=lambda obj: obj.name)
    return {
        "total": len(objects),
        "objects": [compact_object(obj) for obj in objects[:limit]],
    }


def command_get_object(params):
    obj = get_scene_object(params["name"])
    result = compact_object(obj)
    result["modifiers"] = [
        {"name": modifier.name, "type": modifier.type}
        for modifier in obj.modifiers
    ]
    result["vertex_groups"] = [group.name for group in obj.vertex_groups]
    if obj.type == "MESH":
        obj.data.calc_loop_triangles()
        result["triangles"] = len(obj.data.loop_triangles)
    elif obj.type == "ARMATURE":
        result["bones"] = [
            {
                "name": bone.name,
                "head": list(bone.head_local),
                "tail": list(bone.tail_local),
                "parent": bone.parent.name if bone.parent else None,
            }
            for bone in obj.data.bones
        ]
    return result


def command_set_selection(params):
    require_object_mode()
    names = params.get("names") or []
    if not names:
        raise ValueError("At least one object name is required")
    objects = [get_scene_object(name) for name in names]
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    for obj in objects:
        obj.select_set(True)
    active_name = params.get("active") or names[-1]
    bpy.context.view_layer.objects.active = get_scene_object(active_name)
    return {
        "selected": [obj.name for obj in bpy.context.selected_objects],
        "active": bpy.context.view_layer.objects.active.name,
    }


def command_create_humanoid(params):
    require_object_mode()
    height = float(params.get("height", 2.0))
    if not 0.2 <= height <= 100:
        raise ValueError("Height must be between 0.2 and 100 metres")
    name = params.get("name") or "HumanoidRig"
    data = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(rig)
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(bone_name, head, tail, parent=None):
        item = data.edit_bones.new(bone_name)
        item.head = tuple(value * height for value in head)
        item.tail = tuple(value * height for value in tail)
        if parent:
            item.parent = data.edit_bones[parent]

    bone("root", (0, 0, 0), (0, 0, 0.10))
    bone("pelvis", (0, 0, 0.50), (0, 0, 0.60), "root")
    bone("spine", (0, 0, 0.60), (0, 0, 0.73), "pelvis")
    bone("chest", (0, 0, 0.73), (0, 0, 0.84), "spine")
    bone("neck", (0, 0, 0.84), (0, 0, 0.89), "chest")
    bone("head", (0, 0, 0.89), (0, 0, 1.00), "neck")

    for suffix, sign in (("L", 1), ("R", -1)):
        bone("clavicle." + suffix, (0, 0, 0.82), (sign * 0.10, 0, 0.83), "chest")
        bone("upper_arm." + suffix, (sign * 0.10, 0, 0.83), (sign * 0.27, 0, 0.68), "clavicle." + suffix)
        bone("forearm." + suffix, (sign * 0.27, 0, 0.68), (sign * 0.41, 0, 0.57), "upper_arm." + suffix)
        bone("hand." + suffix, (sign * 0.41, 0, 0.57), (sign * 0.47, 0, 0.53), "forearm." + suffix)
        bone("thigh." + suffix, (sign * 0.055, 0, 0.52), (sign * 0.065, 0, 0.30), "pelvis")
        bone("shin." + suffix, (sign * 0.065, 0, 0.30), (sign * 0.070, 0, 0.09), "thigh." + suffix)
        bone("foot." + suffix, (sign * 0.070, 0, 0.09), (sign * 0.070, -0.10, 0.04), "shin." + suffix)

    bpy.ops.object.mode_set(mode="OBJECT")
    data.display_type = "OCTAHEDRAL"
    rig.show_in_front = True
    return {
        "name": rig.name,
        "bone_count": len(data.bones),
        "height_metres": height,
        "note": "Adjust the rest-pose joints in Edit Mode before parenting the mesh",
    }


def command_parent_automatic_weights(params):
    require_object_mode()
    mesh = get_scene_object(params["mesh_name"], "MESH")
    rig = get_scene_object(params["armature_name"], "ARMATURE")
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    if params.get("apply_transforms", True):
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    result = bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    if "FINISHED" not in result:
        raise RuntimeError("Automatic Weights did not finish: %s" % result)
    return {
        "mesh": mesh.name,
        "armature": rig.name,
        "parent": mesh.parent.name if mesh.parent else None,
        "modifiers": [modifier.name for modifier in mesh.modifiers if modifier.type == "ARMATURE"],
        "vertex_groups": len(mesh.vertex_groups),
    }


def command_rotate_pose_bone(params):
    rig = get_scene_object(params["armature_name"], "ARMATURE")
    bone_name = params["bone_name"]
    pose_bone = rig.pose.bones.get(bone_name)
    if pose_bone is None:
        raise ValueError("Pose bone not found: %s" % bone_name)
    pose_bone.rotation_mode = "XYZ"
    pose_bone.rotation_euler = [math.radians(value) for value in params["rotation_degrees"]]
    bpy.context.view_layer.update()
    return {
        "armature": rig.name,
        "bone": bone_name,
        "rotation_euler_radians": list(pose_bone.rotation_euler),
    }


def command_reset_pose(params):
    rig = get_scene_object(params["armature_name"], "ARMATURE")
    for pose_bone in rig.pose.bones:
        pose_bone.location = (0, 0, 0)
        pose_bone.scale = (1, 1, 1)
        if pose_bone.rotation_mode == "QUATERNION":
            pose_bone.rotation_quaternion = mathutils.Quaternion()
        elif pose_bone.rotation_mode == "AXIS_ANGLE":
            pose_bone.rotation_axis_angle = (0, 0, 1, 0)
        else:
            pose_bone.rotation_euler = (0, 0, 0)
    bpy.context.view_layer.update()
    return {"armature": rig.name, "reset_bones": len(rig.pose.bones)}


def command_execute_python(params):
    if not settings().allow_python:
        raise PermissionError("Enable Python execution in View3D > Kimi Bridge first")
    namespace = {"bpy": bpy, "mathutils": mathutils, "result": None}
    stdout = StringIO()
    stderr = StringIO()
    with redirect_stdout(stdout), redirect_stderr(stderr):
        exec(compile(params["code"], "<kimi-bridge>", "exec"), namespace)
    result = namespace.get("result")
    if not isinstance(result, (dict, list, str, int, float, bool, type(None))):
        result = repr(result)
    return {"result": result, "stdout": stdout.getvalue(), "stderr": stderr.getvalue()}


COMMANDS = {
    "ping": command_ping,
    "scene_info": command_scene_info,
    "list_objects": command_list_objects,
    "get_object": command_get_object,
    "set_selection": command_set_selection,
    "create_humanoid": command_create_humanoid,
    "parent_automatic_weights": command_parent_automatic_weights,
    "rotate_pose_bone": command_rotate_pose_bone,
    "reset_pose": command_reset_pose,
    "execute_python": command_execute_python,
}


class KIMIBRIDGE_Settings(bpy.types.PropertyGroup):
    connection_file: bpy.props.StringProperty(
        name="Connection file",
        subtype="FILE_PATH",
        default=DEFAULT_CONNECTION_FILE,
    )
    allow_python: bpy.props.BoolProperty(
        name="Allow Python execution",
        description="Allows MCP to run arbitrary Python in this Blender process",
        default=False,
    )


class KIMIBRIDGE_OT_connect(bpy.types.Operator):
    bl_idname = "kimi_bridge.connect"
    bl_label = "Connect"

    def execute(self, context):
        start_connection()
        return {"FINISHED"}


class KIMIBRIDGE_OT_disconnect(bpy.types.Operator):
    bl_idname = "kimi_bridge.disconnect"
    bl_label = "Disconnect"

    def execute(self, context):
        stop_connection()
        return {"FINISHED"}


class KIMIBRIDGE_PT_panel(bpy.types.Panel):
    bl_label = "Kimi MCP Bridge"
    bl_idname = "KIMIBRIDGE_PT_panel"
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = "Kimi Bridge"

    def draw(self, context):
        layout = self.layout
        scene_settings = context.scene.kimi_bridge
        layout.prop(scene_settings, "connection_file")
        layout.label(text="Status: " + state["status"])
        if state["last_error"]:
            layout.label(text=state["last_error"][:70])
        row = layout.row()
        row.operator("kimi_bridge.connect")
        row.operator("kimi_bridge.disconnect")
        layout.separator()
        layout.prop(scene_settings, "allow_python")
        layout.label(text="Python allows full local access", icon="ERROR")


CLASSES = (
    KIMIBRIDGE_Settings,
    KIMIBRIDGE_OT_connect,
    KIMIBRIDGE_OT_disconnect,
    KIMIBRIDGE_PT_panel,
)


def register():
    for cls in CLASSES:
        bpy.utils.register_class(cls)
    bpy.types.Scene.kimi_bridge = bpy.props.PointerProperty(type=KIMIBRIDGE_Settings)


def unregister():
    stop_connection()
    if hasattr(bpy.types.Scene, "kimi_bridge"):
        del bpy.types.Scene.kimi_bridge
    for cls in reversed(CLASSES):
        bpy.utils.unregister_class(cls)


if __name__ == "__main__":
    register()
    start_connection()
