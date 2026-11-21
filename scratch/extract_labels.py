import re

with open('Assets/StealMan/stealman.unity', 'r', encoding='utf-8', errors='ignore') as f:
    text = f.read()

# Map RectTransform to x, y, z
rect_pos = {}
for m in re.finditer(r'--- !u!224 &(\d+)\nRectTransform:.*?\n  m_GameObject: \{fileID: (\d+)\}.*?\n  m_LocalPosition: \{x: [-\d.]+, y: [-\d.]+, z: ([-\d.]+)\}.*?\n  m_AnchoredPosition: \{x: ([-\d.]+), y: ([-\d.]+)\}', text, re.DOTALL):
    gid = m.group(2)
    z = float(m.group(3))
    x = float(m.group(4))
    y = float(m.group(5))
    rect_pos[gid] = (x, y, z)

# Find all TextMeshPro texts
blocks = re.findall(r'--- !u!114 &(\d+)\nMonoBehaviour:.*?\n  m_GameObject: \{fileID: (\d+)\}.*?\n  m_text:\s*([^\n\r]+)', text, re.DOTALL)

# Go names
go_names = dict(re.findall(r'--- !u!1 &(\d+)\nGameObject:.*?\n  m_Name:\s*([^\n\r]+)', text, re.DOTALL))

results = []
for mid, gid, txt in blocks:
    name = go_names.get(gid, 'Unknown')
    pos = rect_pos.get(gid)
    if pos:
        results.append((txt.strip('\'"'), pos, name))

print(f'Total labeled points found: {len(results)}\n')
for txt, pos, name in sorted(results, key=lambda x: (x[0], x[1][2])):
    print(f'{txt:40} | ({pos[0]:7.2f}, {pos[1]:6.2f}, {pos[2]:7.2f}) | {name}')
