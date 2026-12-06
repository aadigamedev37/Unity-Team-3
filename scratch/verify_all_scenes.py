import os, re

def check_scene(path):
    with open(path, 'r', encoding='utf-8', errors='ignore') as f:
        text = f.read()

    errors = []
    # 1. Header
    if not text.startswith('%YAML 1.1'):
        errors.append("Invalid YAML header")

    # 2. SceneRoots
    rm = re.search(r'--- !u!1660057539 &9223372036854775807\nSceneRoots:\n  m_ObjectHideFlags: 0\n  m_Roots:\n(.*?)(?=\n[a-zA-Z]|\Z)', text, re.DOTALL)
    if not rm:
        errors.append("Missing SceneRoots")
    else:
        for line in rm.group(1).strip().split('\n'):
            fid_m = re.search(r'fileID:\s*(\d+)', line)
            if fid_m:
                fid = fid_m.group(1)
                if not re.search(r'--- !u!\d+ &' + fid + r'(?: stripped)?\n', text):
                    errors.append(f"Dangling root fileID: {fid}")

    # 3. Check for AuthoritativePlayer in Integration scenes
    is_integration = "Integration" in path
    if is_integration:
        if not re.search(r'guid: 9d3d6666e0ec13e49a565f0da4e776e1', text):
            errors.append("Missing AuthoritativePlayer")
        if not re.search(r'guid: 3d9b5454ea6198348a0864bb8c831f64', text):
            errors.append("Missing AuthoritativeShadow")
        if not re.search(r'guid: 3eb7c9c55162acc418b73ad7d5efc957', text):
            errors.append("Missing PlayerShadowStateMachine")
        if not re.search(r'guid: 19175218a7834a44b944a6e3cab6ba56', text):
            errors.append("Missing CameraFocus")
        if not re.search(r'guid: 3e65036a99635dd4bb5b44af1ffdc101', text):
            errors.append("Missing CM_GameplayCamera")
        if not re.search(r'guid: 72ece51f2901e7445ab60da3685d6b5f', text):
            errors.append("Missing CinemachineBrain on Main Camera")
        if not re.search(r'EditorClassIdentifier: Assembly-CSharp::ExitTrigger', text):
            errors.append("Missing ExitTrigger")

    return errors

print("=" * 60)
print("COMPREHENSIVE AUDIT OF ALL 20 SCENES IN LevelBlockoutReference")
print("=" * 60)

all_passed = True
for i in range(1, 11):
    for kind in ['Blockout', 'Integration']:
        p = f'Assets/Scenes/LevelBlockoutReference/L{i:02d}_{kind}.unity'
        if not os.path.exists(p):
            print(f"[FAIL] Missing file: {p}")
            all_passed = False
            continue
        errs = check_scene(p)
        if errs:
            print(f"[FAIL] {p}: {errs}")
            all_passed = False
        else:
            print(f"[PASS] {p}")

print("=" * 60)
if all_passed:
    print("ALL 20 CANONICAL SCENES PASSED AUDIT WITH ZERO ERRORS!")
else:
    print("SOME SCENES FAILED AUDIT!")
print("=" * 60)
