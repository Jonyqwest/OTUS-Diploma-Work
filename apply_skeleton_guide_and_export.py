"""
Переносит положения суставов Angel_Skeleton_Guide в основной Armature.

Запуск:
1. Откройте рабочий .blend с моделью и Angel_Skeleton_Guide.
2. Перейдите в Scripting, откройте этот файл в Text Editor.
3. Нажмите Run Script (Alt+P).
4. Проверьте модель и сохраните .blend вручную, если результат устраивает.

По умолчанию FBX сохраняется в Unity-проект:
Assets/Game/PLUGINS(Diplom)/MY_MODELS/AnghellHara/Models/angel1_rig_updated.fbx
При необходимости замените EXPORT_PATH на другой путь.
"""

import bpy
import os
from mathutils import Vector

# ─── НАСТРОЙКИ ───────────────────────────────────────────────────────────────
MAIN_ARMATURE_NAME = "Armature"
GUIDE_ARMATURE_NAME = "Angel_Skeleton_Guide"

EXPORT_FBX = os.environ.get("ANGEL_EXPORT_FBX", "1") == "1"
EXPORT_PATH = os.environ.get(
    "ANGEL_EXPORT_PATH",
    "//Assets/Game/PLUGINS(Diplom)/MY_MODELS/AnghellHara/Models/angel1_rig_updated.fbx"
)

# Концы направляющих костей задают положения суставов, которых нет в Guide.
ENDPOINT_TARGETS = {
    "Head_M": "Guide_Neck_M",
    "Wrist_L": "Guide_Elbow_L",
    "Wrist_R": "Guide_Elbow_R",
    "Toes_L": "Guide_Ankle_L",
    "Toes_R": "Guide_Ankle_R",
}
# ─────────────────────────────────────────────────────────────────────────────


def fail(message):
    raise RuntimeError(message)


def get_armature(name):
    obj = bpy.data.objects.get(name)
    if obj is None:
        fail(f"Не найден объект '{name}'. Откройте правильный рабочий .blend.")
    if obj.type != "ARMATURE":
        fail(f"Объект '{name}' не является Armature.")
    return obj


def guide_head_to_main_space(guide_bone, guide, main):
    world_position = guide.matrix_world @ guide_bone.head_local
    return main.matrix_world.inverted() @ world_position


def guide_tail_to_main_space(guide_bone, guide, main):
    world_position = guide.matrix_world @ guide_bone.tail_local
    return main.matrix_world.inverted() @ world_position


def collect_targets(main, guide):
    targets = {}

    for guide_bone in guide.data.bones:
        if not guide_bone.name.startswith("Guide_"):
            continue
        main_name = guide_bone.name[len("Guide_"):]
        if main_name in main.data.bones:
            targets[main_name] = guide_head_to_main_space(guide_bone, guide, main)

    for main_name, guide_name in ENDPOINT_TARGETS.items():
        guide_bone = guide.data.bones.get(guide_name)
        if main_name in main.data.bones and guide_bone is not None:
            targets[main_name] = guide_tail_to_main_space(guide_bone, guide, main)

    if not targets:
        fail("Не найдено ни одной соответствующей пары костей.")
    return targets


def apply_joint_positions(main, targets):
    # Сохраняем исходные векторы head→tail до любых изменений. Так каждая
    # оригинальная кость только переносится, но не поворачивается и не растягивается.
    original_offsets = {
        name: main.data.bones[name].tail_local - main.data.bones[name].head_local
        for name in targets
    }

    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    bpy.ops.object.select_all(action="DESELECT")
    main.select_set(True)
    bpy.context.view_layer.objects.active = main
    bpy.ops.object.mode_set(mode="EDIT")

    edit_bones = main.data.edit_bones
    for name, target in targets.items():
        bone = edit_bones.get(name)
        if bone is None:
            continue
        bone.head = target
        bone.tail = target + original_offsets[name]

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

    largest_error = 0.0
    for name, target in targets.items():
        error = (main.data.bones[name].head_local - target).length
        largest_error = max(largest_error, error)

    print(f"[Angel Rig] Перенесено суставов: {len(targets)}")
    print(f"[Angel Rig] Максимальная ошибка позиции: {largest_error:.8f}")
    if largest_error > 0.0001:
        print("[Angel Rig] ВНИМАНИЕ: проверьте Connected у костей с отклонением.")


def belongs_to_main_mesh(obj, main):
    if obj.type != "MESH":
        return False

    for modifier in obj.modifiers:
        if modifier.type == "ARMATURE" and modifier.object == main:
            return True

    parent = obj.parent
    while parent is not None:
        if parent == main:
            return True
        parent = parent.parent
    return False


def export_main_model(main):
    bpy.ops.object.select_all(action="DESELECT")
    main.select_set(True)

    exported_meshes = []
    for obj in bpy.data.objects:
        if belongs_to_main_mesh(obj, main):
            obj.hide_set(False)
            obj.select_set(True)
            exported_meshes.append(obj.name)

    bpy.context.view_layer.objects.active = main
    export_path = bpy.path.abspath(EXPORT_PATH)
    export_directory = os.path.dirname(export_path)
    if export_directory:
        os.makedirs(export_directory, exist_ok=True)

    bpy.ops.export_scene.fbx(
        filepath=export_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True,
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
    )

    print(f"[Angel Rig] Экспортировано мешей: {len(exported_meshes)}")
    print(f"[Angel Rig] FBX: {export_path}")


def main():
    main_armature = get_armature(MAIN_ARMATURE_NAME)
    guide_armature = get_armature(GUIDE_ARMATURE_NAME)

    targets = collect_targets(main_armature, guide_armature)
    apply_joint_positions(main_armature, targets)

    if EXPORT_FBX:
        export_main_model(main_armature)
    else:
        print("[Angel Rig] Экспорт отключён настройкой EXPORT_FBX.")

    print("[Angel Rig] Готово. .blend не сохранялся автоматически.")


main()
