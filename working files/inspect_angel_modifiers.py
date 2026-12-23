import bpy
main = bpy.data.objects['Armature']
for obj in bpy.data.objects:
    if obj.type != 'MESH':
        continue
    mods = [(m.name, m.type, m.object.name if m.type == 'ARMATURE' and m.object else None) for m in obj.modifiers]
    if any(m.type == 'ARMATURE' and m.object == main for m in obj.modifiers):
        print('ANGEL_MESH', obj.name, 'vertices', len(obj.data.vertices), 'shape_keys', bool(obj.data.shape_keys), 'modifiers', mods)
