import bpy
from mathutils import Vector

ROOT = '/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work'
SOURCE = ROOT + '/Assets/Game/PLUGINS(Diplom)/AssetStores/Hara/Hara/FBX/Hara.fbx'
OUTPUT = ROOT + '/angel_reset_clean_hara_20261221.blend'
MAIN_NAME = 'Armature'
GUIDE_NAME = 'Angel_Skeleton_Guide'

PRIMARY_CHILD = {
    'Root_M': 'RootPart1_M',
    'Chest_M': 'Neck_M',
    'Wrist_L': 'MiddleFinger1_L',
    'Wrist_R': 'MiddleFinger1_R',
    'Cup_L': 'RingFinger1_L',
    'Cup_R': 'RingFinger1_R',
    'Head_M': 'HeadEnd_M',
    'HeadEnd_M': 'Hair_Root',
}

main = bpy.data.objects[MAIN_NAME]
guide = bpy.data.objects[GUIDE_NAME]
if bpy.context.object and bpy.context.object.mode != 'OBJECT':
    bpy.ops.object.mode_set(mode='OBJECT')

# Импортируем чистый деформационный скелет Хары только как источник rest-pose.
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=SOURCE)
imported = set(bpy.data.objects) - before
source_candidates = [obj for obj in imported if obj.type == 'ARMATURE' and len(obj.data.bones) == 132]
if len(source_candidates) != 1:
    raise RuntimeError('Не удалось однозначно найти основной Armature Хары: ' + str(source_candidates))
source = source_candidates[0]
bpy.context.view_layer.update()

source_names = {bone.name for bone in source.data.bones}
main_names = {bone.name for bone in main.data.bones}
if source_names != main_names:
    raise RuntimeError('Имена костей отличаются. Отсутствуют: %s; лишние: %s' % (source_names-main_names, main_names-source_names))

world_to_main = main.matrix_world.inverted() @ source.matrix_world
rotation_to_main = world_to_main.to_3x3()
source_data = {}
for bone in source.data.bones:
    source_data[bone.name] = {
        'head': world_to_main @ bone.head_local,
        'tail': world_to_main @ bone.tail_local,
        'z': (rotation_to_main @ (bone.matrix_local.to_3x3() @ Vector((0.0, 0.0, 1.0)))).normalized(),
        'connected': bone.use_connect,
        'parent': bone.parent.name if bone.parent else None,
    }

for obj in imported:
    bpy.data.objects.remove(obj, do_unlink=True)

# Восстанавливаем head, tail, длину, ориентацию и roll основного скелета.
bpy.ops.object.select_all(action='DESELECT')
main.select_set(True)
bpy.context.view_layer.objects.active = main
bpy.ops.object.mode_set(mode='EDIT')
for name, data in source_data.items():
    bone = main.data.edit_bones[name]
    bone.head = data['head']
    bone.tail = data['tail']
    bone.align_roll(data['z'])
    bone.use_connect = data['connected']
bpy.ops.object.mode_set(mode='OBJECT')
bpy.context.view_layer.update()

# Guide ставим на те же исходные суставы, но рисуем его понятными цепочками.
bpy.ops.object.select_all(action='DESELECT')
guide.select_set(True)
bpy.context.view_layer.objects.active = guide
bpy.ops.object.mode_set(mode='EDIT')
edit_bones = guide.data.edit_bones
world_to_guide = guide.matrix_world.inverted() @ main.matrix_world
rotation_to_guide = world_to_guide.to_3x3()
for main_bone in main.data.bones:
    bone = edit_bones['Guide_' + main_bone.name]
    bone.head = world_to_guide @ main_bone.head_local
    bone.tail = world_to_guide @ main_bone.tail_local
    bone.align_roll((rotation_to_guide @ (main_bone.matrix_local.to_3x3() @ Vector((0.0, 0.0, 1.0)))).normalized())
    bone.use_connect = False

children = {bone.name: [] for bone in edit_bones}
for bone in edit_bones:
    if bone.parent:
        children[bone.parent.name].append(bone.name)

for bone in edit_bones:
    name = bone.name[6:]
    child_names = children[bone.name]
    if child_names:
        preferred = PRIMARY_CHILD.get(name)
        child_name = 'Guide_' + preferred if preferred and 'Guide_' + preferred in child_names else sorted(child_names)[0]
        target = edit_bones[child_name].head.copy()
        direction = target - bone.head
        length = direction.length
    else:
        direction = bone.head - bone.parent.head if bone.parent else bone.tail - bone.head
        length = max(direction.length * 0.35, 0.05)
    if direction.length < 0.000001:
        direction = bone.tail - bone.head
    if direction.length < 0.000001:
        direction = Vector((0.0, 0.05, 0.0))
        length = 0.05
    direction.normalize()
    bone.tail = bone.head + direction * max(length, 0.01)
    z_axis = rotation_to_guide @ source_data[name]['z']
    if abs(z_axis.normalized().dot(direction)) > 0.98:
        z_axis = Vector((0.0, 1.0, 0.0))
        if abs(z_axis.dot(direction)) > 0.98:
            z_axis = Vector((1.0, 0.0, 0.0))
    bone.align_roll(z_axis)
    bone.use_connect = False
bpy.ops.object.mode_set(mode='OBJECT')
bpy.context.view_layer.update()

# Контроль точного совпадения основного скелета с чистым источником.
max_head_error = 0.0
max_tail_error = 0.0
max_roll_error = 0.0
for main_bone in main.data.bones:
    expected = source_data[main_bone.name]
    max_head_error = max(max_head_error, (main_bone.head_local - expected['head']).length)
    max_tail_error = max(max_tail_error, (main_bone.tail_local - expected['tail']).length)
    actual_z = (main_bone.matrix_local.to_3x3() @ Vector((0.0, 0.0, 1.0))).normalized()
    max_roll_error = max(max_roll_error, (actual_z - expected['z']).length)
assert max_head_error < 0.00001, max_head_error
assert max_tail_error < 0.00001, max_tail_error
assert max_roll_error < 0.0001, max_roll_error

for bone in guide.data.bones:
    child_names = children[bone.name]
    if not child_names:
        continue
    name = bone.name[6:]
    preferred = PRIMARY_CHILD.get(name)
    child_name = 'Guide_' + preferred if preferred and 'Guide_' + preferred in child_names else sorted(child_names)[0]
    assert (bone.tail_local - guide.data.bones[child_name].head_local).length < 0.00001

guide['purpose'] = 'Clean Hara rest positions with readable full guide. No skinning, animation or export.'
guide['orientation'] = 'Reset to clean Hara; each parent points to its primary child.'
main['rest_pose_reset_source'] = 'Original Hara.fbx, 132-bone Armature'
bpy.ops.wm.save_as_mainfile(filepath=OUTPUT)
print('CLEAN_HARA_RESET_OK', OUTPUT)
print('CLEAN_HARA_BONES', len(main.data.bones), len(guide.data.bones))
print('MAX_HEAD_ERROR', max_head_error)
print('MAX_TAIL_ERROR', max_tail_error)
print('MAX_ROLL_ERROR', max_roll_error)
