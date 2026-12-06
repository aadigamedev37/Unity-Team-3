import re, os

for lvl in [2, 3, 5, 6]:
    scene_path = f'Assets/Scenes/LevelBlockoutReference/L{lvl:02d}_Integration.unity'
    if not os.path.exists(scene_path):
        continue
    with open(scene_path, 'r', encoding='utf-8', errors='ignore') as f:
        text = f.read()

    # Find all root transforms (m_Father: {fileID: 0})
    roots = re.findall(r'--- !u!4 &(\d+)\nTransform:.*?\n  m_GameObject: \{fileID: (\d+)\}.*?\n  m_Father: \{fileID: 0\}', text, re.DOTALL)
    go_names = dict(re.findall(r'--- !u!1 &(\d+)\nGameObject:.*?\n  m_Name:\s*([^\n\r]+)', text, re.DOTALL))
    print(f'=== L{lvl:02d} Root GameObjects ===')
    for tid, gid in roots:
        name = go_names.get(gid, 'Prefab/Unknown')
        print(f'  Root: {name} (GO: {gid}, Transform: {tid})')
