import re

path = 'Assets/Scenes/LevelBlockoutReference/L05_Integration.unity'
with open(path, 'r', encoding='utf-8', errors='ignore') as f:
    text = f.read()

# 1. Remove Hung test objects:
hung_ids = ['34829578', '34829579', '683902171', '848011136', '460781907', '755023542']
for hid in hung_ids:
    text = re.sub(r'--- !u!\d+ &' + hid + r'(?: stripped)?\n.*?(?=\n--- !u!|\Z)', '', text, flags=re.DOTALL)

# 2. In CameraFocus (1850000010), update position to (0, 1.2, 2) and rotation to (0, 0, 0, 1)
text = re.sub(r'(target: \{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3\}\n\s+propertyPath: m_LocalPosition\.x\n\s+value: ).*', r'\g<1>0', text)
text = re.sub(r'(target: \{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3\}\n\s+propertyPath: m_LocalPosition\.y\n\s+value: ).*', r'\g<1>1.2', text)
text = re.sub(r'(target: \{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3\}\n\s+propertyPath: m_LocalPosition\.z\n\s+value: ).*', r'\g<1>2', text)
text = re.sub(r'(target: \{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3\}\n\s+propertyPath: m_LocalRotation\.w\n\s+value: ).*', r'\g<1>1', text)
text = re.sub(r'(target: \{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3\}\n\s+propertyPath: m_LocalRotation\.x\n\s+value: ).*', r'\g<1>0', text)
text = re.sub(r'(target: \{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3\}\n\s+propertyPath: m_LocalRotation\.y\n\s+value: ).*', r'\g<1>0', text)
text = re.sub(r'(target: \{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3\}\n\s+propertyPath: m_LocalRotation\.z\n\s+value: ).*', r'\g<1>0', text)

# 3. In Main Camera Transform 1850000002:
mc_tf = '''--- !u!4 &1850000002
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 1850000001}
  serializedVersion: 2
  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}
  m_LocalPosition: {x: 0, y: 2.5, z: -1.6}
  m_LocalScale: {x: 1, y: 1, z: 1}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {fileID: 0}
  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}'''
text = re.sub(r'--- !u!4 &1850000002\nTransform:.*?(?=\n--- !u!|\Z)', mc_tf, text, flags=re.DOTALL)

# 4. In CM_GameplayCamera (1850000020), update position to (0, 2.5, -1.6) and rotation to (0, 0, 0, 1)
text = re.sub(r'(target: \{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3\}\n\s+propertyPath: m_LocalPosition\.x\n\s+value: ).*', r'\g<1>0', text)
text = re.sub(r'(target: \{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3\}\n\s+propertyPath: m_LocalPosition\.y\n\s+value: ).*', r'\g<1>2.5', text)
text = re.sub(r'(target: \{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3\}\n\s+propertyPath: m_LocalPosition\.z\n\s+value: ).*', r'\g<1>-1.6', text)
text = re.sub(r'(target: \{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3\}\n\s+propertyPath: m_LocalRotation\.w\n\s+value: ).*', r'\g<1>1', text)
text = re.sub(r'(target: \{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3\}\n\s+propertyPath: m_LocalRotation\.x\n\s+value: ).*', r'\g<1>0', text)
text = re.sub(r'(target: \{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3\}\n\s+propertyPath: m_LocalRotation\.y\n\s+value: ).*', r'\g<1>0', text)
text = re.sub(r'(target: \{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3\}\n\s+propertyPath: m_LocalRotation\.z\n\s+value: ).*', r'\g<1>0', text)

# 5. Ensure stripped 1850000011 exists
if '1850000011 stripped' not in text:
    stripped_cf = '''--- !u!4 &1850000011 stripped
Transform:
  m_CorrespondingSourceObject: {fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}
  m_PrefabInstance: {fileID: 1850000010}
  m_PrefabAsset: {fileID: 0}
'''
    idx = text.rfind('--- !u!1660057539')
    text = text[:idx] + stripped_cf + text[idx:]

# 6. Ensure AuthoritativePlayer, AuthoritativeShadow, PlayerShadowStateMachine, ShadowTether are present
gameplay_blocks = '''--- !u!1001 &1850000030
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

if '1850000030' not in text:
    idx = text.rfind('--- !u!1660057539')
    text = text[:idx] + gameplay_blocks + text[idx:]

# 7. Update SceneRoots.m_Roots
roots_block = '''--- !u!1660057539 &9223372036854775807
SceneRoots:
  m_ObjectHideFlags: 0
  m_Roots:
  - {fileID: 861769815}
  - {fileID: 1850000002}
  - {fileID: 1850000010}
  - {fileID: 1850000020}
  - {fileID: 1850000030}
  - {fileID: 1850000040}
  - {fileID: 1850000050}
  - {fileID: 1850000060}
'''
idx = text.rfind('--- !u!1660057539')
text = text[:idx] + roots_block

with open(path, 'w', encoding='utf-8') as f:
    f.write(text)

print('L05_Integration updated successfully!')
