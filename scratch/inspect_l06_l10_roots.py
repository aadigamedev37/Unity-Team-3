import re

for i in range(6, 11):
    path = f'Assets/Scenes/LevelBlockoutReference/L{i:02d}_Blockout.unity'
    with open(path, 'r', encoding='utf-8', errors='ignore') as f:
        text = f.read()
    
    pattern = rf'--- !u!1 &(\d+)\nGameObject:(?:(?!---).)*?m_Name: _LEVEL_L{i:02d}_ROOT'
    m = re.search(pattern, text, re.DOTALL)
    if m:
        gid = m.group(1)
        tf = re.search(r'--- !u!4 &(\d+)\nTransform:.*?m_GameObject: \{fileID: ' + gid + r'\}', text, re.DOTALL)
        print(f"L{i:02d}: GO={gid}, Transform={tf.group(1) if tf else None}")
    else:
        print(f"L{i:02d}: _LEVEL_L{i:02d}_ROOT not found!")
