import re

for i in range(6, 11):
    path = f'Assets/Scenes/LevelBlockoutReference/L{i:02d}_Blockout.unity'
    with open(path, 'r', encoding='utf-8', errors='ignore') as f:
        text = f.read()
    
    roots = re.findall(r'  m_Roots:\n(.*?)(?=\n[a-zA-Z]|\Z)', text, re.DOTALL)
    print(f"=== L{i:02d}_Blockout SceneRoots ===")
    if roots:
        for line in roots[0].strip().split('\n'):
            fid_m = re.search(r'fileID:\s*(\d+)', line)
            if fid_m:
                fid = fid_m.group(1)
                hm = re.search(r'--- !u!(\d+) &' + fid + r'(?: stripped)?\n([a-zA-Z0-9]+):', text)
                cid, ctype = (hm.group(1), hm.group(2)) if hm else ('?', '?')
                name = 'unknown'
                if cid == '1001':
                    nm = re.search(r'--- !u!1001 &' + fid + r'\nPrefabInstance:.*?propertyPath: m_Name\n\s+value: (.*?)\n', text, re.DOTALL)
                    if nm: name = nm.group(1)
                else:
                    gom = re.search(r'--- !u!' + cid + r' &' + fid + r'\n.*?m_GameObject: \{fileID: (\d+)\}', text, re.DOTALL)
                    if gom:
                        gnm = re.search(r'--- !u!1 &' + gom.group(1) + r'\nGameObject:.*?m_Name: (.*?)\n', text, re.DOTALL)
                        if gnm: name = gnm.group(1)
                print(f"  {fid} ({ctype}): {name}")
