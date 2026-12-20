from pathlib import Path
import re
for name in ['SoccerTackleStart','SoccerTackleHold','SoccerTackleEnd']:
    path=Path('Assets/Game/Animation')/(name+'.anim')
    text=path.read_text()
    pattern=re.compile(r'(?ms)^  - serializedVersion: 2\n    curve:\n(.*?)(?=^  - serializedVersion: 2\n    curve:|^  m_ClipBindingConstant:)')
    def center(match):
        block=match.group(0)
        attr=re.search(r'^    attribute: (.+)$',block,re.M)
        if not attr or attr.group(1).strip() not in ('RootT.x','RootT.z'):
            return block
        block=re.sub(r'(?m)^(        value: )[^\n]+',r'\g<1>0',block)
        block=re.sub(r'(?m)^(        inSlope: )[^\n]+',r'\g<1>0',block)
        block=re.sub(r'(?m)^(        outSlope: )[^\n]+',r'\g<1>0',block)
        return block
    updated=pattern.sub(center,text)
    path.write_text(updated)
    print('Centered RootT.x/z:',path)
