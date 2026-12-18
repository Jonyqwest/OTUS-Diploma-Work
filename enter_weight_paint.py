import bpy

mesh = bpy.data.objects["material.001"]
rig = bpy.data.objects["metarig"]
if bpy.context.object and bpy.context.object.mode != "OBJECT":
    bpy.ops.object.mode_set(mode="OBJECT")
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
mesh.select_set(True)
bpy.context.view_layer.objects.active = mesh
bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
for area in bpy.context.screen.areas:
    if area.type == "VIEW_3D":
        area.spaces.active.overlay.show_overlays = True
print("WEIGHT_PAINT_READY")
