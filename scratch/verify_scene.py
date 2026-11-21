import re, sys

def verify_scene(path):
    print(f"=== VERIFYING: {path} ===")
    with open(path, 'r', encoding='utf-8', errors='ignore') as f:
        text = f.read()

    # 1. Check YAML header
    first_line = text.split('\n', 1)[0].strip()
    if first_line != '%YAML 1.1':
        print(f"  [ERROR] Invalid YAML header: '{first_line}' (expected '%YAML 1.1')")
    else:
        print("  [OK] Valid YAML 1.1 header")

    # 2. Check SceneRoots
    roots = re.findall(r'--- !u!1660057539 &9223372036854775807\nSceneRoots:\n  m_ObjectHideFlags: 0\n  m_Roots:\n(.*?)(?=\n[a-zA-Z]|\Z)', text, re.DOTALL)
    if not roots:
        print("  [ERROR] SceneRoots not found or corrupted!")
    else:
        root_lines = [l.strip() for l in roots[0].strip().split('\n') if l.strip()]
        print(f"  [OK] SceneRoots found with {len(root_lines)} roots:")
        for line in root_lines:
            fid_m = re.search(r'fileID:\s*(\d+)', line)
            if fid_m:
                fid = fid_m.group(1)
                hm = re.search(r'--- !u!(\d+) &' + fid + r'(?: stripped)?\n([a-zA-Z0-9]+):', text)
                if hm:
                    cid, ctype = hm.group(1), hm.group(2)
                    name = "unknown"
                    if cid == '1001':
                        nm = re.search(r'--- !u!1001 &' + fid + r'\nPrefabInstance:.*?propertyPath: m_Name\n\s+value: (.*?)\n', text, re.DOTALL)
                        if nm: name = nm.group(1)
                    else:
                        gom = re.search(r'--- !u!' + cid + r' &' + fid + r'\n.*?m_GameObject: \{fileID: (\d+)\}', text, re.DOTALL)
                        if gom:
                            gnm = re.search(r'--- !u!1 &' + gom.group(1) + r'\nGameObject:.*?m_Name: (.*?)\n', text, re.DOTALL)
                            if gnm: name = gnm.group(1)
                    print(f"    - {fid} ({ctype}): {name}")
                else:
                    print(f"    - [MISSING] {fid} NOT FOUND in file!")

    # 3. Check Camera setup
    has_cam = bool(re.search(r'm_TagString: MainCamera', text))
    has_brain = bool(re.search(r'guid: 72ece51f2901e7445ab60da3685d6b5f', text))
    has_cf = bool(re.search(r'guid: 19175218a7834a44b944a6e3cab6ba56', text))
    has_cm = bool(re.search(r'guid: 3e65036a99635dd4bb5b44af1ffdc101', text))
    print(f"  Camera: MainCam={has_cam}, Brain={has_brain}, CameraFocus={has_cf}, CM_Cam={has_cm}")

    # 4. Check Gameplay rig
    has_player = bool(re.search(r'guid: 9d3d6666e0ec13e49a565f0da4e776e1', text))
    has_shadow = bool(re.search(r'guid: 3d9b5454ea6198348a0864bb8c831f64', text))
    has_sm = bool(re.search(r'guid: 3eb7c9c55162acc418b73ad7d5efc957', text))
    has_tether = bool(re.search(r'guid: 01ccb109a0188a04d83e4b5146199164', text))
    print(f"  Gameplay: Player={has_player}, Shadow={has_shadow}, StateMachine={has_sm}, Tether={has_tether}")

    # 5. Check ExitTrigger
    exit_m = re.search(r'--- !u!114 &\d+\nMonoBehaviour:.*?EditorClassIdentifier: Assembly-CSharp::ExitTrigger.*?(?=---|\\Z)', text, re.DOTALL)
    if exit_m:
        lid = re.search(r'levelId: (\d+)', exit_m.group(0))
        print(f"  ExitTrigger: levelId={lid.group(1) if lid else 'unknown'}")
    else:
        print("  ExitTrigger: NONE")

if __name__ == '__main__':
    for p in sys.argv[1:]:
        verify_scene(p)
