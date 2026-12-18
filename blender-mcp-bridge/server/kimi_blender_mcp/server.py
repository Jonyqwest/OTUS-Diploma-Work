"""MCP tools exposed by the local Blender bridge."""

import asyncio
import atexit
import os
from pathlib import Path
from typing import Any

from mcp.server import MCPServer

from .bridge import BlenderLink

PROJECT_ROOT = Path(__file__).resolve().parents[2]
RUNTIME_DIR = Path(os.environ.get("KIMI_BLENDER_RUNTIME", PROJECT_ROOT / "runtime"))
PORT = int(os.environ.get("KIMI_BLENDER_PORT", "8765"))

link = BlenderLink(RUNTIME_DIR, PORT)
link.start()
atexit.register(link.close)
mcp = MCPServer("kimi-blender-bridge")


async def call(command: str, params: dict[str, Any] | None = None, timeout: int = 20):
    return await asyncio.to_thread(link.request, command, params, timeout)


@mcp.tool()
def blender_status() -> dict[str, Any]:
    """Return Blender connection state and the addon handshake information."""
    return link.status()


@mcp.tool()
async def blender_scene_info() -> dict[str, Any]:
    """Read the active Blender scene, mode, selection, mesh and armature counts."""
    return await call("scene_info")


@mcp.tool()
async def blender_list_objects(limit: int = 100) -> dict[str, Any]:
    """List scene objects with transforms and compact mesh or armature metadata."""
    return await call("list_objects", {"limit": limit})


@mcp.tool()
async def blender_get_object(name: str) -> dict[str, Any]:
    """Inspect one Blender object, including modifiers, vertex groups or bones."""
    return await call("get_object", {"name": name})


@mcp.tool()
async def blender_set_selection(names: list[str], active: str | None = None) -> dict[str, Any]:
    """Select scene objects by exact names and optionally set the active object."""
    return await call("set_selection", {"names": names, "active": active})


@mcp.tool()
async def blender_create_humanoid(
    name: str = "HumanoidRig",
    height: float = 2.0,
) -> dict[str, Any]:
    """Create an editable A-pose humanoid armature with named left/right bones."""
    return await call("create_humanoid", {"name": name, "height": height})


@mcp.tool()
async def blender_parent_automatic_weights(
    mesh_name: str,
    armature_name: str,
    apply_transforms: bool = True,
) -> dict[str, Any]:
    """Parent a mesh to an armature using Blender's Automatic Weights operation."""
    return await call("parent_automatic_weights", {
        "mesh_name": mesh_name,
        "armature_name": armature_name,
        "apply_transforms": apply_transforms,
    }, timeout=60)


@mcp.tool()
async def blender_rotate_pose_bone(
    armature_name: str,
    bone_name: str,
    x: float = 0.0,
    y: float = 0.0,
    z: float = 0.0,
) -> dict[str, Any]:
    """Set a pose bone's local XYZ rotation in degrees for testing deformation."""
    return await call("rotate_pose_bone", {
        "armature_name": armature_name,
        "bone_name": bone_name,
        "rotation_degrees": [x, y, z],
    })


@mcp.tool()
async def blender_reset_pose(armature_name: str) -> dict[str, Any]:
    """Reset all pose bone transforms on an armature to the rest pose."""
    return await call("reset_pose", {"armature_name": armature_name})


@mcp.tool()
async def blender_execute_python(code: str) -> dict[str, Any]:
    """Execute Python in Blender only when explicitly enabled in the addon panel."""
    return await call("execute_python", {"code": code}, timeout=60)


def main():
    mcp.run(transport="stdio")


if __name__ == "__main__":
    main()
