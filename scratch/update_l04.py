import re

l04_path = r'C:\DEVELOPMENT\GAME_DEV\Unity\RG_Team_3\Unity-Team-3\Assets\Scenes\LevelBlockoutReference\L04_Integration.unity'

with open(l04_path, 'r', encoding='utf-8', errors='ignore') as f:
    c = f.read()

# 1. Update Transform 173357597 on drawbridgeroot
tr_block = """--- !u!4 &173357597
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 173357596}
  serializedVersion: 2
  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}
  m_LocalPosition: {x: 0, y: 0.1, z: 9}
  m_LocalScale: {x: 1, y: 1, z: 1}
  m_ConstrainProportionsScale: 0
  m_Children:
  - {fileID: 1353780245}
  m_Father: {fileID: 0}
  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}
"""

c = re.sub(r'--- !u!4 &173357597\r?\nTransform:.*?(?=--- !u!|\Z)', tr_block, c, flags=re.DOTALL)

# 2. Update BoxCollider 173357598 (blocking collider on drawbridgeroot)
col_block = """--- !u!65 &173357598
BoxCollider:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 173357596}
  m_Material: {fileID: 0}
  m_IncludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_ExcludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_LayerOverridePriority: 0
  m_IsTrigger: 0
  m_ProvidesContacts: 0
  m_Enabled: 1
  serializedVersion: 3
  m_Size: {x: 5.2, y: 3.5, z: 0.4}
  m_Center: {x: 0, y: 1.75, z: 0.2}
"""

c = re.sub(r'--- !u!65 &173357598\r?\nBoxCollider:.*?(?=--- !u!|\Z)', col_block, c, flags=re.DOTALL)

# 3. Update GameObject 173357596 component list to include StealableDrawbridge and Trigger BoxCollider
go_block = """--- !u!1 &173357596
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  serializedVersion: 6
  m_Component:
  - component: {fileID: 173357597}
  - component: {fileID: 173357598}
  - component: {fileID: 173357599}
  - component: {fileID: 173357600}
  m_Layer: 0
  m_Name: drawbridgeroot
  m_TagString: Untagged
  m_Icon: {fileID: 0}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
"""

c = re.sub(r'--- !u!1 &173357596\r?\nGameObject:.*?(?=--- !u!|\Z)', go_block, c, flags=re.DOTALL)

# 4. Update BoxCollider 1353780247 (walkable collider on the bridge leaf)
leaf_box = """--- !u!65 &1353780247
BoxCollider:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 1353780244}
  m_Material: {fileID: 0}
  m_IncludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_ExcludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_LayerOverridePriority: 0
  m_IsTrigger: 0
  m_ProvidesContacts: 0
  m_Enabled: 0
  serializedVersion: 3
  m_Size: {x: 5.2, y: 0.25, z: 6}
  m_Center: {x: 0, y: 0, z: 3}
"""

c = re.sub(r'--- !u!65 &1353780247\r?\nBoxCollider:.*?(?=--- !u!|\Z)', leaf_box, c, flags=re.DOTALL)

# 5. Update PrefabInstance 1997484679 (drawbridge arm) initial rotation to -60 degrees (raised)
m_inst = re.search(r'--- !u!1001 &1997484679\r?\n(.*?)(?=--- !u!|\Z)', c, re.DOTALL)
if m_inst:
    orig = m_inst.group(0)
    new_inst = re.sub(r'(target: \{fileID: 1958142649120151105.*?propertyPath: m_LocalPosition\.z\r?\n\s*value: )-2\.56', r'\g<1>0', orig, flags=re.DOTALL)
    new_inst = re.sub(r'(target: \{fileID: 1958142649120151105.*?propertyPath: m_LocalPosition\.y\r?\n\s*value: )0\.17', r'\g<1>0', new_inst, flags=re.DOTALL)
    new_inst = re.sub(r'(target: \{fileID: 1958142649120151105.*?propertyPath: m_LocalRotation\.w\r?\n\s*value: )0\.7071068', r'\g<1>0.8660254', new_inst, flags=re.DOTALL)
    new_inst = re.sub(r'(target: \{fileID: 1958142649120151105.*?propertyPath: m_LocalRotation\.x\r?\n\s*value: )-0', r'\g<1>-0.5', new_inst, flags=re.DOTALL)
    new_inst = re.sub(r'(target: \{fileID: 1958142649120151105.*?propertyPath: m_LocalRotation\.y\r?\n\s*value: )0\.7071068', r'\g<1>0', new_inst, flags=re.DOTALL)
    new_inst = re.sub(r'(target: \{fileID: 1958142649120151105.*?propertyPath: m_LocalEulerAnglesHint\.x\r?\n\s*value: )0', r'\g<1>-60', new_inst, flags=re.DOTALL)
    new_inst = re.sub(r'(target: \{fileID: 1958142649120151105.*?propertyPath: m_LocalEulerAnglesHint\.y\r?\n\s*value: )90', r'\g<1>0', new_inst, flags=re.DOTALL)
    c = c.replace(orig, new_inst)

# 6. Build the new blocks to be added before SceneRoots
new_blocks = """--- !u!114 &173357599
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 173357596}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 434992cb38941f546a4b8662141c8590, type: 3}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::StealableDrawbridge
  currentState: 0
  walkableCollider: {fileID: 1353780247}
  blockingCollider: {fileID: 173357598}
  bridgeArm: {fileID: 1353780245}
  raisedEuler: {x: -60, y: 0, z: 0}
  loweredEuler: {x: 0, y: 0, z: 0}
  transitionDuration: 0.8
--- !u!65 &173357600
BoxCollider:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 173357596}
  m_Material: {fileID: 0}
  m_IncludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_ExcludeLayers:
    serializedVersion: 2
    m_Bits: 0
  m_LayerOverridePriority: 0
  m_IsTrigger: 1
  m_ProvidesContacts: 0
  m_Enabled: 1
  serializedVersion: 3
  m_Size: {x: 6.5, y: 4, z: 5}
  m_Center: {x: 2.5, y: 2, z: 1.5}
--- !u!1001 &1850000030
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
"""

# Insert new_blocks right before SceneRoots
scene_roots_match = re.search(r'--- !u!1660057539 &9223372036854775807\r?\nSceneRoots:.*', c, re.DOTALL)
if scene_roots_match:
    clean_roots = """--- !u!1660057539 &9223372036854775807
SceneRoots:
  m_ObjectHideFlags: 0
  m_Roots:
  - {fileID: 1786878686}
  - {fileID: 173357597}
  - {fileID: 1850000002}
  - {fileID: 1850000010}
  - {fileID: 1850000020}
  - {fileID: 1850000030}
  - {fileID: 1850000040}
  - {fileID: 1850000050}
  - {fileID: 1850000060}
"""
    c = c[:scene_roots_match.start()] + new_blocks + clean_roots
else:
    print('Error: Could not locate SceneRoots block!')

with open(l04_path, 'w', encoding='utf-8') as f:
    f.write(c)

print('L04_Integration.unity updated successfully with full drawbridge & gameplay integration!')
