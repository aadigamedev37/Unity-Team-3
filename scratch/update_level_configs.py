import os, re

for i in range(4, 11):
    path = f'Assets/ScriptableObjects/Levels/Level_{i:02d}.asset'
    with open(path, 'r', encoding='utf-8') as f:
        text = f.read()
    
    old_scene = f'sceneName: L{i:02d}_Blockout'
    new_scene = f'sceneName: L{i:02d}_Integration'
    text = re.sub(r'sceneName:\s*L\d+_Blockout', new_scene, text)
    
    with open(path, 'w', encoding='utf-8') as f:
        f.write(text)
    
    print(f"Updated {path} -> {new_scene}")
