import bpy
from mathutils import Vector

MAIN_NAME = 'Armature'
GUIDE_NAME = 'Angel_Skeleton_Guide'
OUTPUT = '/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work/angel_with_full_skeleton_guide_20261221.blend'

main = bpy.data.objects[MAIN_NAME]
old_guide = bpy.data.objects.get(GUIDE_NAME)
if old_guide is None:
    raise RuntimeError('Angel_Skeleton_Guide not found')

old_positions = {
    bone.name: (
        bone.head_local.copy(),
        bone.tail_local.copy(),
        bone.matrix_local.to_3x3() @ Vector((0.0, 0.0, 1.0))
    )
    for bone in old_guide.data.bones
}

armature = bpy.data.armatures.new(GUIDE_NAME + '_FullData')
guide = bpy.data.objects.new(GUIDE_NAME + '_Full', armature)
bpy.context.scene.collection.objects.link(guide)
guide.matrix_world = old_guide.matrix_world.copy()
guide.show_in_front = True
guide.display_type = old_guide.display_type
armature.display_type = old_guide.data.display_type
bpy.context.view_layer.update()

if bpy.context.object and bpy.context.object.mode != 'OBJECT':
    bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.select_all(action='DESELECT')
guide.select_set(True)
bpy.context.view_layer.objects.active = guide
bpy.ops.object.mode_set(mode='EDIT')

for main_bone in main.data.bones:
    guide_name = 'Guide_' + main_bone.name
    new_bone = armature.edit_bones.new(guide_name)
    old_bone = old_positions.get(guide_name)
    if old_bone is not None:
        head, tail, z_axis = old_bone
        new_bone.head = head
        new_bone.tail = tail
    else:
        new_bone.head = main_bone.head_local
        new_bone.tail = main_bone.tail_local
        z_axis = main_bone.matrix_local.to_3x3() @ Vector((0.0, 0.0, 1.0))
    new_bone.align_roll(z_axis)
    if new_bone.length < 0.000001:
        new_bone.tail = new_bone.head + Vector((0.0, 0.01, 0.0))
    new_bone.use_deform = False
    new_bone.layers = main_bone.layers

# Родительская иерархия повторяет основной скелет один в один.
for main_bone in main.data.bones:
    new_bone = armature.edit_bones['Guide_' + main_bone.name]
    if main_bone.parent is not None:
        new_bone.parent = armature.edit_bones['Guide_' + main_bone.parent.name]
    # Guide нужен для свободной расстановки суставов. Parent-связи сохранены,
    # но Connected отключён, чтобы дети не мешали двигать отдельные суставы.
    new_bone.use_connect = False

bpy.ops.object.mode_set(mode='OBJECT')
guide['purpose'] = 'Full visual joint-position guide. No skinning, animation or export.'
guide['source_armature'] = MAIN_NAME
guide['bone_count_matches_source'] = True

bpy.data.objects.remove(old_guide, do_unlink=True)
guide.name = GUIDE_NAME
armature.name = GUIDE_NAME + '_Data'

main_names = {'Guide_' + bone.name for bone in main.data.bones}
guide_names = {bone.name for bone in guide.data.bones}
assert main_names == guide_names, (main_names - guide_names, guide_names - main_names)
for main_bone in main.data.bones:
    guide_bone = guide.data.bones['Guide_' + main_bone.name]
    expected_parent = 'Guide_' + main_bone.parent.name if main_bone.parent else None
    actual_parent = guide_bone.parent.name if guide_bone.parent else None
    assert expected_parent == actual_parent, (main_bone.name, expected_parent, actual_parent)

bpy.ops.wm.save_as_mainfile(filepath=OUTPUT)
print('FULL_GUIDE_OK', OUTPUT)
print('FULL_GUIDE_BONES', len(guide.data.bones))
print('FULL_GUIDE_HIERARCHY_MATCH', True)
