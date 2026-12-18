import bpy
from collections import defaultdict
from mathutils.kdtree import KDTree

arm = bpy.data.objects.get('Armature')
mesh = bpy.data.objects.get('Hara_body')
print('ARMATURE', arm, 'MESH', mesh)
if arm:
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='OBJECT')
    for name in ['Chest_M','Scapula_L','Scapula_R','Shoulder_L','Shoulder_R','Elbow_L','Elbow_R']:
        b = arm.data.bones.get(name)
        if b:
            print('BONE', name, 'parent=', b.parent.name if b.parent else None, 'head=', tuple(round(v,6) for v in b.head_local), 'tail=', tuple(round(v,6) for v in b.tail_local))
if not mesh or mesh.type != 'MESH':
    raise SystemExit
names = [g.name for g in mesh.vertex_groups]
groups = {g.index:g.name for g in mesh.vertex_groups}
left_names = ['Scapula_L','Shoulder_L','Elbow_L','Chest_M','RootPart1_M','Spine1_M']
right_names = ['Scapula_R','Shoulder_R','Elbow_R','Chest_M','RootPart1_M','Spine1_M']
idx = {name:i for i,name in enumerate(names)}
print('MESH_BOUNDS', [(min(v.co[k] for v in mesh.data.vertices), max(v.co[k] for v in mesh.data.vertices)) for k in range(3)])
print('MESH_TRANSFORM', tuple(mesh.location), tuple(mesh.rotation_euler), tuple(mesh.scale))
print('ARM_TRANSFORM', tuple(arm.location), tuple(arm.rotation_euler), tuple(arm.scale))
to_arm = arm.matrix_world.inverted() @ mesh.matrix_world
arm_coords = {v.index: to_arm @ v.co for v in mesh.data.vertices}
points = [(v.index, p.copy()) for v in mesh.data.vertices if (p := arm_coords[v.index]).x > 0.0001]
kd = KDTree(len(points))
for i,p in points:
    kd.insert(p,i)
kd.balance()
records=[]
for v in mesh.data.vertices:
    co_arm = arm_coords[v.index]
    if co_arm.x >= -0.0001 or abs(co_arm.z) > 1.5 or co_arm.y < 7.0:
        continue
    mirror = co_arm.copy(); mirror.x = -mirror.x
    _, j, dist = kd.find(mirror)
    if dist > 0.15:
        continue
    w=defaultdict(float); wm=defaultdict(float)
    for g in mesh.data.vertices[v.index].groups:
        w[groups[g.group]] += g.weight
    for g in mesh.data.vertices[j].groups:
        wm[groups[g.group]] += g.weight
    diffs={ln:w[ln]-wm[rn] for ln,rn in zip(left_names,right_names)}
    score=sum(abs(x) for x in diffs.values())
    records.append((score,v.index,j,tuple(co_arm),dict(w),dict(wm),diffs))
records.sort(reverse=True)
print('MIRRORED_VERTICES',len(records))
for score,i,j,co,w,wm,diffs in records[:25]:
    print('DIFF',round(score,4),'L',i,'R',j,'pos',tuple(round(x,4) for x in co),'diffs',{k:round(x,4) for k,x in diffs.items() if abs(x)>0.001})
    print(' LWEIGHTS',{k:round(x,4) for k,x in w.items() if x>0.001})
    print(' RWEIGHTS',{k:round(x,4) for k,x in wm.items() if x>0.001})
