import re

for i in range(6, 11):
    path = f'Assets/Scenes/LevelBlockoutReference/L{i:02d}_Blockout.unity'
    with open(path, 'r', encoding='utf-8', errors='ignore') as f:
        text = f.read()
    
    has_cam = '1850000002' in text
    has_cf = '1850000010' in text
    has_cm = '1850000020' in text
    has_p = '1850000030' in text or 'AuthoritativePlayer' in text
    print(f"L{i:02d}_Blockout: MainCam={has_cam}, CameraFocus={has_cf}, CM_Cam={has_cm}, Player={has_p}")
