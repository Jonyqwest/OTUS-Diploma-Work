"""
Переносит эталонную T-позу из angel_before_cleanup_20261216.blend на ангела.

Подготовка:
1. Расставьте Angel_Skeleton_Guide по модели.
2. Запустите apply_skeleton_guide_and_export.py (FBX можно не экспортировать).
3. Сохраните рабочую копию .blend вручную.

Первый запуск этого скрипта — только предпросмотр позы, ничего не запекается.
Проверьте тело, пальцы, стопы и остальные цепочки в разных ракурсах.

Для окончательного запекания:
1. Вернитесь к сохранённой копии ДО предпросмотра.
2. Измените BAKE_REST_POSE = False на BAKE_REST_POSE = True.
3. Запустите скрипт ещё раз и проверьте результат.
4. Сохраните результат в НОВЫЙ .blend вручную.

Запекание применяет Armature-модификаторы к мешам, закрепляет текущую
позу как новую Rest Pose, возвращает модификаторы и обновляет Guide.
Старые Action удаляются только из этой рабочей копии, чтобы Blender не
перезаписал их относительно новой Rest Pose. Внешние FBX не затрагиваются.
Основной файл на диске автоматически не изменяется.
"""

import bpy
import os
from mathutils import Matrix, Vector

MAIN_NAME = "Armature"
GUIDE_NAME = "Angel_Skeleton_Guide"
SOURCE_BLEND = os.path.join(
    os.path.dirname(bpy.data.filepath),
    "angel_before_cleanup_20261216.blend"
)

BAKE_REST_POSE = os.environ.get("ANGEL_BAKE_REST", "0") == "1"
SAVE_BLEND_PATH = os.environ.get("ANGEL_SAVE_BLEND", "")

PRIMARY_CHILD = {
    "Root_M": "RootPart1_M",
    "Chest_M": "Neck_M",
    "Wrist_L": "MiddleFinger1_L",
    "Wrist_R": "MiddleFinger1_R",
    "Cup_L": "RingFinger1_L",
    "Cup_R": "RingFinger1_R",
    "Head_M": "HeadEnd_M",
    "HeadEnd_M": "Hair_Root",
}


def fail(message):
    raise RuntimeError(message)


def children_by_parent(armature):
    result = {bone.name: [] for bone in armature.data.bones}
    for bone in armature.data.bones:
        if bone.parent:
            result[bone.parent.name].append(bone.name)
    return result


def primary_child(name, children):
    names = children[name]
    if not names:
        return None
    preferred = PRIMARY_CHILD.get(name)
    if preferred and preferred in names:
        return preferred
    return sorted(names)[0]


def readable_rotation(armature, bone, children):
    """Направление к следующему суставу с сохранением исходного roll."""
    child_name = primary_child(bone.name, children)
    if child_name:
        direction = armature.data.bones[child_name].head_local - bone.head_local
    elif bone.parent:
        direction = bone.head_local - bone.parent.head_local
    else:
        direction = bone.tail_local - bone.head_local
    if direction.length < 0.000001:
        direction = bone.tail_local - bone.head_local
    if direction.length < 0.000001:
        direction = Vector((0.0, 1.0, 0.0))
    y_axis = direction.normalized()
    z_axis = bone.matrix_local.to_3x3() @ Vector((0.0, 0.0, 1.0))
    z_axis -= y_axis * z_axis.dot(y_axis)
    if z_axis.length < 0.000001:
        z_axis = Vector((0.0, 1.0, 0.0))
        z_axis -= y_axis * z_axis.dot(y_axis)
    if z_axis.length < 0.000001:
        z_axis = Vector((1.0, 0.0, 0.0))
        z_axis -= y_axis * z_axis.dot(y_axis)
    z_axis.normalize()
    x_axis = y_axis.cross(z_axis).normalized()
    z_axis = x_axis.cross(y_axis).normalized()
    return Matrix((x_axis, y_axis, z_axis)).transposed()


def import_reference(main):
    if not os.path.isfile(SOURCE_BLEND):
        fail("Не найден эталон T-позы: " + SOURCE_BLEND)
    with bpy.data.libraries.load(SOURCE_BLEND, link=False) as (data_from, data_to):
        if "Armature" not in data_from.objects:
            fail("В эталонном Blend не найден Armature.")
        data_to.objects = ["Armature"]
    source = data_to.objects[0]
    if source is None or source.type != "ARMATURE" or len(source.data.bones) != 132:
        fail("Не удалось загрузить эталонный 132-костный Armature.")
    bpy.context.scene.collection.objects.link(source)
    bpy.context.view_layer.update()
    if {b.name for b in source.data.bones} != {b.name for b in main.data.bones}:
        fail("Скелет ангела не совпадает по именам с эталонной T-позой.")
    return source, [source]


def apply_reference_pose(main, source):
    # Эталон — фактическая rest-pose уже исправленного T-скелета. Используем
    # её матрицы напрямую, а не направления head→child оригинального FBX.
    source_rotation = {
        bone.name: bone.matrix_local.to_3x3().copy()
        for bone in source.data.bones
    }
    world_to_main = main.matrix_world.inverted() @ source.matrix_world

    for pose_bone in main.pose.bones:
        pose_bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()

    ordered = []
    def visit(bone):
        ordered.append(bone)
        for child in bone.children:
            visit(child)
    for bone in main.data.bones:
        if bone.parent is None:
            visit(bone)

    for bone in ordered:
        pose_bone = main.pose.bones[bone.name]
        current = pose_bone.matrix.copy()
        desired_rotation = (world_to_main.to_3x3() @ source_rotation[bone.name]).normalized().to_4x4()
        desired_rotation.translation = current.translation
        pose_bone.matrix = desired_rotation
        bpy.context.view_layer.update()

    max_error = 0.0
    for bone in main.data.bones:
        expected = (world_to_main.to_3x3() @ source_rotation[bone.name]).normalized()
        actual = main.pose.bones[bone.name].matrix.to_3x3().normalized()
        max_error = max(max_error, max(abs(expected[i][j] - actual[i][j]) for i in range(3) for j in range(3)))
    print("[Angel Bind Pose] Эталонные направления применены. Максимальная ошибка:", max_error)


def skinned_meshes(main):
    result = []
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        if obj.data.shape_keys:
            if any(m.type == "ARMATURE" and m.object == main for m in obj.modifiers):
                fail("У меша %s есть Shape Keys. Автоматическое запекание остановлено." % obj.name)
        for modifier in obj.modifiers:
            if modifier.type == "ARMATURE" and modifier.object == main:
                if list(obj.modifiers).index(modifier) != 0:
                    fail("Armature не является первым модификатором у %s. Нужна ручная проверка." % obj.name)
                result.append((obj, modifier.name))
                break
    if not result:
        fail("Не найдены меши с Armature-модификатором основного скелета.")
    return result


def bake_pose(main, guide, meshes):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    for obj, modifier_name in meshes:
        bpy.ops.object.select_all(action="DESELECT")
        obj.hide_set(False)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=modifier_name)
        restored = obj.modifiers.new("Armature", "ARMATURE")
        restored.object = main
        print("[Angel Bind Pose] Меш запечён:", obj.name)

    # Apply Pose as Rest Pose иначе перезаписывает старые Action относительно
    # новой позы. В этой специализированной bind-pose копии анимации не нужны:
    # внешние FBX и анимации в Unity при этом не затрагиваются.
    for obj in bpy.data.objects:
        if obj.animation_data:
            obj.animation_data_clear()
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)

    bpy.ops.object.select_all(action="DESELECT")
    main.select_set(True)
    bpy.context.view_layer.objects.active = main
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.armature_apply(selected=True)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Guide получает новые положения суставов после выпрямления цепочек.
    bpy.ops.object.select_all(action="DESELECT")
    guide.select_set(True)
    bpy.context.view_layer.objects.active = guide
    bpy.ops.object.mode_set(mode="EDIT")
    world_to_guide = guide.matrix_world.inverted() @ main.matrix_world
    rotation_to_guide = world_to_guide.to_3x3()
    for bone in main.data.bones:
        guide_bone = guide.data.edit_bones["Guide_" + bone.name]
        guide_bone.head = world_to_guide @ bone.head_local
        guide_bone.tail = world_to_guide @ bone.tail_local
        guide_bone.use_connect = False
        z_axis = rotation_to_guide @ (bone.matrix_local.to_3x3() @ Vector((0.0, 0.0, 1.0)))
        guide_bone.align_roll(z_axis)

    main_children = children_by_parent(main)
    for bone in main.data.bones:
        guide_bone = guide.data.edit_bones["Guide_" + bone.name]
        child_name = primary_child(bone.name, main_children)
        if child_name:
            direction = guide.data.edit_bones["Guide_" + child_name].head - guide_bone.head
        elif bone.parent:
            direction = guide_bone.head - guide_bone.parent.head
        else:
            direction = guide_bone.tail - guide_bone.head
        if direction.length < 0.000001:
            direction = Vector((0.0, 0.05, 0.0))
        length = direction.length if child_name else max(direction.length * 0.35, 0.05)
        guide_bone.tail = guide_bone.head + direction.normalized() * max(length, 0.01)
        guide_bone.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    main["bind_pose_baked_from_hara"] = True
    print("[Angel Bind Pose] Новая Rest Pose закреплена, Guide обновлён.")


def main():
    main_obj = bpy.data.objects.get(MAIN_NAME)
    guide_obj = bpy.data.objects.get(GUIDE_NAME)
    if not main_obj or main_obj.type != "ARMATURE":
        fail("Не найден основной Armature.")
    if not guide_obj or guide_obj.type != "ARMATURE":
        fail("Не найден Angel_Skeleton_Guide.")
    if BAKE_REST_POSE and main_obj.get("bind_pose_baked_from_hara", False):
        fail("Bind pose уже запекалась этим скриптом. Откройте копию до запекания.")

    meshes = skinned_meshes(main_obj)
    source, imported = import_reference(main_obj)
    try:
        apply_reference_pose(main_obj, source)
    finally:
        for obj in imported:
            bpy.data.objects.remove(obj, do_unlink=True)

    if BAKE_REST_POSE:
        bake_pose(main_obj, guide_obj, meshes)
        print("[Angel Bind Pose] Готово. Проверьте и сохраните результат в НОВЫЙ .blend.")
    else:
        print("[Angel Bind Pose] РЕЖИМ ПРЕДПРОСМОТРА: меш и Rest Pose НЕ запечены.")
        print("[Angel Bind Pose] Для запекания установите BAKE_REST_POSE = True и запустите на копии до предпросмотра.")

    if SAVE_BLEND_PATH:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(SAVE_BLEND_PATH))
        print("[Angel Bind Pose] Тестовая копия сохранена:", SAVE_BLEND_PATH)


main()
