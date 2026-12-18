import importlib.util
import json
import sys
from pathlib import Path

import bpy

project = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("kimi_bridge", project / "blender_addon" / "kimi_bridge.py")
module = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = module
spec.loader.exec_module(module)
module.register()

try:
    rig = module.COMMANDS["create_humanoid"]({"name": "BridgeTestRig", "height": 2.0})
    assert rig["bone_count"] == 20, rig
    mesh = bpy.data.objects.get("Cube")
    assert mesh is not None
    parented = module.COMMANDS["parent_automatic_weights"]({
        "mesh_name": mesh.name,
        "armature_name": rig["name"],
        "apply_transforms": True,
    })
    assert parented["modifiers"], parented
    module.COMMANDS["rotate_pose_bone"]({
        "armature_name": rig["name"],
        "bone_name": "upper_arm.L",
        "rotation_degrees": [15, 0, 0],
    })
    reset = module.COMMANDS["reset_pose"]({"armature_name": rig["name"]})
    assert reset["reset_bones"] == 20
    try:
        module.COMMANDS["execute_python"]({"code": "result = 42"})
        raise AssertionError("Python execution should be disabled by default")
    except PermissionError:
        pass
    bpy.context.scene.kimi_bridge.allow_python = True
    executed = module.COMMANDS["execute_python"]({"code": "result = 42"})
    assert executed["result"] == 42
    info = module.COMMANDS["scene_info"]({})
    print("BLENDER_ADDON_SMOKE " + json.dumps({
        "blender": info["blender_version"],
        "bones": rig["bone_count"],
        "automatic_weights": True,
        "python_gate": True,
    }))
finally:
    module.unregister()
