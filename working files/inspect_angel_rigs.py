import bpy, json
print('ANGEL_RIGS_BEGIN')
for obj in bpy.data.objects:
    if obj.type == 'ARMATURE':
        print(json.dumps({
            'name': obj.name,
            'bones': len(obj.data.bones),
            'location': list(obj.location),
            'rotation': list(obj.rotation_euler),
            'scale': list(obj.scale),
            'custom_properties': {k: str(obj[k]) for k in obj.keys()},
            'bone_names': [b.name for b in obj.data.bones],
        }, ensure_ascii=False))
    elif obj.type == 'MESH':
        print(json.dumps({'mesh': obj.name, 'vertices': len(obj.data.vertices), 'parent': obj.parent.name if obj.parent else None}, ensure_ascii=False))
print('ANGEL_RIGS_END')
