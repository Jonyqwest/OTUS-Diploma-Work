from pathlib import Path
import re, json, math
ROOT=Path('Assets/Game/Animation')
clips={}
for name in ['SoccerTackleStart','SoccerTackleHold','SoccerTackleEnd']:
    text=(ROOT/(name+'.anim')).read_text()
    curves={}
    for block in re.findall(r'(?ms)^  - serializedVersion: 2\n    curve:\n(.*?)(?=^  - serializedVersion: 2\n    curve:|^  m_ClipBindingConstant:)',text):
        attr=re.search(r'^    attribute: (.+)$',block,re.M)
        if not attr: continue
        keys=[(float(t),float(v)) for t,v in re.findall(r'(?m)^        time: ([^\n]+)\n        value: ([^\n]+)',block)]
        if keys: curves[attr.group(1).strip()]=keys
    clips[name]=curves
    roots={}
    for key in ['RootT.x','RootT.y','RootT.z','RootQ.x','RootQ.y','RootQ.z','RootQ.w']:
        keys=curves.get(key,[])
        if keys:
            roots[key]={'first':keys[0],'last':keys[-1], 'min':min(v for t,v in keys),'max':max(v for t,v in keys)}
    print(name, 'curves',len(curves),json.dumps(roots,indent=2))

for a,b,ta,tb in [('SoccerTackleStart','SoccerTackleHold',-1,0),('SoccerTackleHold','SoccerTackleEnd',-1,0)]:
    deltas=[]
    for key in clips[a].keys() & clips[b].keys():
        va=clips[a][key][ta][1]; vb=clips[b][key][tb][1]
        deltas.append((abs(va-vb),key,va,vb))
    print('\nBOUNDARY',a,'->',b)
    for d,key,va,vb in sorted(deltas,reverse=True)[:15]:
        print(f'{d:9.5f} {key:35s} {va:9.5f} -> {vb:9.5f}')
