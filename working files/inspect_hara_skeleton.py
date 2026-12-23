import bpy

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='/Users/jaygaura/Documents/UNITY/OTUS-Diploma-Work/Assets/Game/PLUGINS(Diplom)/AssetStores/Hara/Hara/FBX/Hara.fbx')
armatures = [obj for obj in bpy.data.objects if obj.type == 'ARMATURE']
print('HARA_ARMATURES', [(obj.name, len(obj.data.bones)) for obj in armatures])
for obj in armatures:
    print('HARA_ARMATURE', obj.name)
    for bone in obj.data.bones:
        print('HARA_BONE', bone.name, 'parent=', bone.parent.name if bone.parent else None,
              'head=', tuple(round(v, 6) for v in bone.head_local),
              'tail=', tuple(round(v, 6) for v in bone.tail_local))
