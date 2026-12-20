import bpy
import json
import os
import hashlib

ROOT = '/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work/Assets/Game/Animation'
FILES = [
    'SoccerTackleStaet.fbx',
    'SoccerTackleStaet(nomodel).fbx',
    'SoccerTackleEnd.fbx',
    'SoccerTackleEnd(noModel).fbx',
]

results = {}
for filename in FILES:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, filename))
    objects = list(bpy.data.objects)
    meshes = [obj for obj in objects if obj.type == 'MESH']
    armatures = [obj for obj in objects if obj.type == 'ARMATURE']
    actions = []
    for action in bpy.data.actions:
        curves = []
        for curve in action.fcurves:
            points = [[round(p.co.x, 6), round(p.co.y, 6)] for p in curve.keyframe_points]
            curves.append((curve.data_path, curve.array_index, points))
        curves.sort(key=lambda item: (item[0], item[1]))
        payload = json.dumps(curves, ensure_ascii=False, separators=(',', ':'))
        actions.append({
            'name': action.name,
            'frame_range': list(action.frame_range),
            'fcurves': len(action.fcurves),
            'keyframes': sum(len(c.keyframe_points) for c in action.fcurves),
            'signature': hashlib.sha256(payload.encode()).hexdigest(),
        })
    bones = []
    for arm in armatures:
        for bone in arm.data.bones:
            bones.append((bone.name, bone.parent.name if bone.parent else None,
                          [round(v, 5) for v in bone.head_local],
                          [round(v, 5) for v in bone.tail_local]))
    bones.sort()
    bone_payload = json.dumps(bones, ensure_ascii=False, separators=(',', ':'))
    results[filename] = {
        'object_types': {kind: sum(obj.type == kind for obj in objects) for kind in sorted(set(obj.type for obj in objects))},
        'mesh_vertices': sum(len(obj.data.vertices) for obj in meshes),
        'mesh_polygons': sum(len(obj.data.polygons) for obj in meshes),
        'bones': len(bones),
        'bone_signature': hashlib.sha256(bone_payload.encode()).hexdigest(),
        'bone_names': [bone[0] for bone in bones],
        'actions': actions,
    }

print('SOCCER_ANALYSIS_BEGIN')
print(json.dumps(results, ensure_ascii=False, indent=2))
print('SOCCER_ANALYSIS_END')
