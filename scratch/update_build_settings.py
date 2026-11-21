import os, re

# Find GUIDs for all scenes
scene_guids = {}
for root, dirs, files in os.walk('Assets'):
    for f in files:
        if f.endswith('.unity.meta'):
            p = os.path.join(root, f)
            with open(p, 'r') as mf:
                m = re.search(r'guid:\s*([0-9a-fA-F]+)', mf.read())
                if m:
                    unity_path = p[:-5].replace('\\', '/')
                    scene_guids[unity_path] = m.group(1)

# List of scenes in build order
canonical_scenes = [
    "Assets/Scenes/Developer/Mohit/MainMenu.unity",
    "Assets/Scenes/Developer/Mohit/LevelSelect.unity",
    "Assets/Scenes/Integration - finals/M1_CriticalTechnicalProof/M1_CriticalTechnicalProof.unity",
]

# Add L01_Integration to L10_Integration
for i in range(1, 11):
    canonical_scenes.append(f"Assets/Scenes/LevelBlockoutReference/L{i:02d}_Integration.unity")

# Add L01_Blockout to L10_Blockout
for i in range(1, 11):
    canonical_scenes.append(f"Assets/Scenes/LevelBlockoutReference/L{i:02d}_Blockout.unity")

# Add L11_Blockout to L15_Blockout in Phase03_Master
for i in range(11, 16):
    canonical_scenes.append(f"Assets/Scenes/Levels/Phase03_Master/L{i:02d}_Blockout.unity")

# Read current build settings to keep m_configObjects
with open('ProjectSettings/EditorBuildSettings.asset', 'r', encoding='utf-8') as f:
    text = f.read()

config_objs_m = re.search(r'(  m_configObjects:.*)', text, re.DOTALL)
config_objs = config_objs_m.group(1) if config_objs_m else ""

scenes_yaml = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!1045 &1\nEditorBuildSettings:\n  m_ObjectHideFlags: 0\n  serializedVersion: 2\n  m_Scenes:\n"
for sp in canonical_scenes:
    guid = scene_guids.get(sp)
    if not guid:
        print(f"Warning: GUID not found for {sp}")
        continue
    scenes_yaml += f"  - enabled: 1\n    path: {sp}\n    guid: {guid}\n"

if config_objs:
    scenes_yaml += config_objs

with open('ProjectSettings/EditorBuildSettings.asset', 'w', encoding='utf-8') as f:
    f.write(scenes_yaml)

print("EditorBuildSettings.asset updated successfully!")
