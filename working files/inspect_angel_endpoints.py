import bpy
m=bpy.data.objects['Armature']; g=bpy.data.objects['Angel_Skeleton_Guide']
for name in ['Head_M','Wrist_L','Wrist_R','Toes_L','Toes_R']:
 b=m.data.bones[name]; print(name,'head',list(b.head_local),'tail',list(b.tail_local))
for name in ['Guide_Neck_M','Guide_Elbow_L','Guide_Elbow_R','Guide_Ankle_L','Guide_Ankle_R']:
 b=g.data.bones[name]; print(name,'tail',list(b.tail_local))
