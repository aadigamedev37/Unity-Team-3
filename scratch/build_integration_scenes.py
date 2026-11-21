import re, os, uuid

gameplay_blocks_template = '''--- !u!1001 &1850000030
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {fileID: 0}
    m_Modifications:
    - target: {fileID: 2998495158142122689, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
      propertyPath: m_Name
      value: Player
      objectReference: {fileID: 0}
    - target: {fileID: 7903460324093200790, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
      propertyPath: m_LocalPosition.x
      value: 0
      objectReference: {fileID: 0}
    - target: {fileID: 7903460324093200790, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
      propertyPath: m_LocalPosition.y
      value: 0.1
      objectReference: {fileID: 0}
    - target: {fileID: 7903460324093200790, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
      propertyPath: m_LocalPosition.z
      value: 2
      objectReference: {fileID: 0}
    - target: {fileID: 7903460324093200790, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
      propertyPath: m_LocalRotation.w
      value: 1
      objectReference: {fileID: 0}
    - target: {fileID: 7903460324093200790, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
      propertyPath: m_LocalRotation.x
      value: 0
      objectReference: {fileID: 0}
    - target: {fileID: 7903460324093200790, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
      propertyPath: m_LocalRotation.y
      value: 0
      objectReference: {fileID: 0}
    - target: {fileID: 7903460324093200790, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
      propertyPath: m_LocalRotation.z
      value: 0
      objectReference: {fileID: 0}
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {fileID: 100100000, guid: 9d3d6666e0ec13e49a565f0da4e776e1, type: 3}
--- !u!1001 &1850000040
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {fileID: 0}
    m_Modifications:
    - target: {fileID: 5571842603712978686, guid: 3d9b5454ea6198348a0864bb8c831f64, type: 3}
      propertyPath: m_Name
      value: Shadow
      objectReference: {fileID: 0}
    - target: {fileID: 5571842603712978686, guid: 3d9b5454ea6198348a0864bb8c831f64, type: 3}
      propertyPath: m_LocalPosition.x
      value: 0
      objectReference: {fileID: 0}
    - target: {fileID: 5571842603712978686, guid: 3d9b5454ea6198348a0864bb8c831f64, type: 3}
      propertyPath: m_LocalPosition.y
      value: 0.1
      objectReference: {fileID: 0}
    - target: {fileID: 5571842603712978686, guid: 3d9b5454ea6198348a0864bb8c831f64, type: 3}
      propertyPath: m_LocalPosition.z
      value: 2
      objectReference: {fileID: 0}
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {fileID: 100100000, guid: 3d9b5454ea6198348a0864bb8c831f64, type: 3}
--- !u!1001 &1850000050
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {fileID: 0}
    m_Modifications:
    - target: {fileID: 4504532817394768749, guid: 3eb7c9c55162acc418b73ad7d5efc957, type: 3}
      propertyPath: m_Name
      value: PlayerShadowStateMachine
      objectReference: {fileID: 0}
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {fileID: 100100000, guid: 3eb7c9c55162acc418b73ad7d5efc957, type: 3}
--- !u!1001 &1850000060
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {fileID: 0}
    m_Modifications:
    - target: {fileID: 3376442023860609653, guid: 01ccb109a0188a04d83e4b5146199164, type: 3}
      propertyPath: m_Name
      value: ShadowTether
      objectReference: {fileID: 0}
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {fileID: 100100000, guid: 01ccb109a0188a04d83e4b5146199164, type: 3}
'''

stripped_cf = '''--- !u!4 &1850000011 stripped
Transform:
  m_CorrespondingSourceObject: {fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}
  m_PrefabInstance: {fileID: 1850000010}
  m_PrefabAsset: {fileID: 0}
'''

for i in range(6, 11):
    src_path = f'Assets/Scenes/LevelBlockoutReference/L{i:02d}_Blockout.unity'
    dst_path = f'Assets/Scenes/LevelBlockoutReference/L{i:02d}_Integration.unity'
    meta_path = f'Assets/Scenes/LevelBlockoutReference/L{i:02d}_Integration.unity.meta'
    
    with open(src_path, 'r', encoding='utf-8', errors='ignore') as f:
        text = f.read()

    # 1. Ensure CameraFocus stripped transform exists
    if '1850000011 stripped' not in text:
        idx = text.rfind('--- !u!1660057539')
        text = text[:idx] + stripped_cf + text[idx:]

    # 2. Add AuthoritativePlayer, AuthoritativeShadow, PlayerShadowStateMachine, ShadowTether
    if '1850000030' not in text:
        idx = text.rfind('--- !u!1660057539')
        text = text[:idx] + gameplay_blocks_template + text[idx:]

    # 3. Add to SceneRoots if not already present
    roots_match = re.search(r'(--- !u!1660057539 &9223372036854775807\nSceneRoots:\n  m_ObjectHideFlags: 0\n  m_Roots:\n)(.*?)(?=\n[a-zA-Z]|\Z)', text, re.DOTALL)
    if roots_match:
        header = roots_match.group(1)
        current_roots = roots_match.group(2).strip().split('\n')
        # clean any duplicate or invalid entries
        root_set = set(current_roots)
        for req in ['  - {fileID: 1850000002}', '  - {fileID: 1850000010}', '  - {fileID: 1850000020}', '  - {fileID: 1850000030}', '  - {fileID: 1850000040}', '  - {fileID: 1850000050}', '  - {fileID: 1850000060}']:
            if req not in root_set:
                current_roots.append(req)
        new_roots_block = header + '\n'.join(current_roots) + '\n'
        text = text[:roots_match.start()] + new_roots_block + text[roots_match.end():]

    # Write destination scene
    with open(dst_path, 'w', encoding='utf-8') as f:
        f.write(text)

    # Generate meta file if not exists
    if not os.path.exists(meta_path):
        guid = uuid.uuid4().hex
        meta_content = f'''fileFormatVersion: 2
guid: {guid}
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''
        with open(meta_path, 'w', encoding='utf-8') as mf:
            mf.write(meta_content)
        print(f"Created {dst_path} and meta with guid {guid}")
    else:
        print(f"Updated {dst_path}")

print("All integration scenes L06-L10 built successfully!")
