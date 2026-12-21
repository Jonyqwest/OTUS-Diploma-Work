import bpy, json
main=bpy.data.objects.get('Armature')
guide=bpy.data.objects.get('Angel_Skeleton_Guide')
print('GUIDE_COMPARE_BEGIN')
for gb in guide.data.bones:
    name=gb.name[6:]
    mb=main.data.bones.get(name)
    if not mb: continue
    print(json.dumps({'bone':name,'main_head':[round(v,4) for v in mb.head_local], 'guide_head':[round(v,4) for v in gb.head_local], 'main_tail':[round(v,4) for v in mb.tail_local], 'guide_tail':[round(v,4) for v in gb.tail_local], 'main_length':round(mb.length,4),'guide_length':round(gb.length,4)},ensure_ascii=False))
print('GUIDE_COMPARE_END')
