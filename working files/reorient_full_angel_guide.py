import bpy
from mathutils import Vector

GUIDE_NAME = 'Angel_Skeleton_Guide'
OUTPUT = '/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work/angel_with_connected_skeleton_guide_20261221.blend'

# У развилок выбираем основную ветвь, вдоль которой рисуется родительская кость.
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

def logical_name(guide_name):
    return guide_name[6:] if guide_name.startswith('Guide_') else guide_name

guide = bpy.data.objects[GUIDE_NAME]
if guide.type != 'ARMATURE':
    raise RuntimeError(GUIDE_NAME + ' is not an armature')

if bpy.context.object and bpy.context.object.mode != 'OBJECT':
    bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.select_all(action='DESELECT')
guide.select_set(True)
bpy.context.view_layer.objects.active = guide
bpy.ops.object.mode_set(mode='EDIT')
edit_bones = guide.data.edit_bones

children = {bone.name: [] for bone in edit_bones}
for bone in edit_bones:
    if bone.parent:
        children[bone.parent.name].append(bone.name)

original_z = {
    bone.name: bone.matrix.to_3x3() @ Vector((0.0, 0.0, 1.0))
    for bone in guide.data.bones
}
original_length = {bone.name: bone.length for bone in guide.data.bones}

for bone in edit_bones:
    name = logical_name(bone.name)
    child_names = children[bone.name]
    target = None
    if child_names:
        preferred = PRIMARY_CHILD.get(name)
        child_name = 'Guide_' + preferred if preferred and 'Guide_' + preferred in child_names else sorted(child_names)[0]
        target = edit_bones[child_name].head.copy()
        direction = target - bone.head
        length = direction.length
    else:
        # Конечные суставы продолжают направление последнего сегмента.
        if bone.parent:
            direction = bone.head - bone.parent.head
        else:
            direction = bone.tail - bone.head
        length = max(original_length[bone.name], direction.length * 0.35, 0.05)
        target = None

    if direction.length < 0.000001:
        direction = bone.tail - bone.head
    if direction.length < 0.000001:
        direction = Vector((0.0, 0.05, 0.0))
        length = 0.05
    direction.normalize()
    bone.tail = bone.head + direction * max(length, 0.01)
    z_axis = original_z[bone.name]
    if abs(z_axis.normalized().dot(direction)) > 0.98:
        z_axis = Vector((0.0, 1.0, 0.0))
        if abs(z_axis.dot(direction)) > 0.98:
            z_axis = Vector((1.0, 0.0, 0.0))
    bone.align_roll(z_axis)
    bone.use_connect = False

bpy.ops.object.mode_set(mode='OBJECT')
guide['purpose'] = 'Full connected-looking visual joint-position guide. No skinning, animation or export.'
guide['orientation'] = 'Each parent points to its primary child; terminal bones continue the last segment.'

# Проверка: позиции не изменились, все родители направлены к выбранному ребёнку.
for bone in guide.data.bones:
    child_names = children[bone.name]
    if not child_names:
        continue
    name = logical_name(bone.name)
    preferred = PRIMARY_CHILD.get(name)
    child_name = 'Guide_' + preferred if preferred and 'Guide_' + preferred in child_names else sorted(child_names)[0]
    error = (bone.tail_local - guide.data.bones[child_name].head_local).length
    assert error < 0.00001, (bone.name, child_name, error)

bpy.ops.wm.save_as_mainfile(filepath=OUTPUT)
print('CONNECTED_GUIDE_OK', OUTPUT)
print('CONNECTED_GUIDE_BONES', len(guide.data.bones))
print('CONNECTED_GUIDE_PARENT_SEGMENTS', sum(bool(v) for v in children.values()))
