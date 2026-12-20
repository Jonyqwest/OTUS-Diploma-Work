import bpy
import math
import os
import json

ROOT = '/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work/Assets/Game/Animation'
PAIRS = [
    ('Start', 'SoccerTackleStaet.fbx', 'SoccerTackleStaet(nomodel).fbx'),
    ('End', 'SoccerTackleEnd.fbx', 'SoccerTackleEnd(noModel).fbx'),
]

results = {}
for label, first, second in PAIRS:
    arms = []
    for index, filename in enumerate((first, second)):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, filename))
        imported = set(bpy.data.objects) - before
        arm = next(obj for obj in imported if obj.type == 'ARMATURE')
        arm.name = label + str(index)
        arms.append(arm)
    a, b = arms
    start = int(math.ceil(max(a.animation_data.action.frame_range[0], b.animation_data.action.frame_range[0])))
    end = int(math.floor(min(a.animation_data.action.frame_range[1], b.animation_data.action.frame_range[1])))
    max_pos = 0.0
    max_rot = 0.0
    per_frame = []
    for frame in range(start, end + 1):
        bpy.context.scene.frame_set(frame)
        bpy.context.view_layer.update()
        frame_pos = 0.0
        frame_rot = 0.0
        for bone_a in a.pose.bones:
            bone_b = b.pose.bones.get(bone_a.name)
            if bone_b is None:
                continue
            ma = a.matrix_world @ bone_a.matrix
            mb = b.matrix_world @ bone_b.matrix
            pos = (ma.translation - mb.translation).length
            rot = math.degrees(ma.to_quaternion().rotation_difference(mb.to_quaternion()).angle)
            frame_pos = max(frame_pos, pos)
            frame_rot = max(frame_rot, rot)
        max_pos = max(max_pos, frame_pos)
        max_rot = max(max_rot, frame_rot)
        per_frame.append({'frame': frame, 'max_position_delta': round(frame_pos, 7), 'max_rotation_delta_deg': round(frame_rot, 5)})
    results[label] = {
        'frames': [start, end],
        'max_position_delta': max_pos,
        'max_rotation_delta_deg': max_rot,
        'armature_scales': [list(a.scale), list(b.scale)],
        'armature_world_positions': [list(a.matrix_world.translation), list(b.matrix_world.translation)],
        'per_frame': per_frame,
    }
    bpy.ops.wm.read_factory_settings(use_empty=True)

print('PAIR_COMPARISON_BEGIN')
print(json.dumps(results, indent=2))
print('PAIR_COMPARISON_END')
