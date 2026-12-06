import re, os, sys

def fix_scene(scene_path):
    print(f"Processing: {scene_path}")
    with open(scene_path, 'r', encoding='utf-8', errors='ignore') as f:
        content = f.read()

    # 1. Clean header
    if content.startswith('--- !u!%YAML'):
        content = content.replace('--- !u!%YAML 1.1', '%YAML 1.1', 1)
    elif not content.startswith('%YAML 1.1'):
        content = '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n' + content.lstrip()

    # Split into chunks
    raw_chunks = content.split('--- !u!')
    header = raw_chunks[0]

    valid_chunks = []
    sr_chunk = None
    all_fids = set()

    for c in raw_chunks[1:]:
        hl = c.split('\n', 1)[0].strip().split()
        if not hl:
            continue
        try:
            tid = int(hl[0])
            fid = int(hl[1][1:])
        except Exception:
            continue

        # Skip chunks with overflowed fileID > 9e18 (except SceneRoots)
        if fid > 9000000000000000000 and fid != 9223372036854775807:
            continue

        if tid == 1660057539:
            sr_chunk = c
            continue

        # Deactivate OverviewCamera if present
        if 'm_Name: OverviewCamera' in c:
            c = re.sub(r'm_IsActive:\s*1', 'm_IsActive: 0', c)
            c = re.sub(r'm_TagString:\s*MainCamera', 'm_TagString: Untagged', c)

        all_fids.add(fid)
        valid_chunks.append((tid, fid, c))

    # Find player position
    px, py, pz = 0.0, 1.0, 0.0
    m_pos = re.search(r'propertyPath: m_LocalPosition\.x\s*\n\s*value: ([-\d.]+).*?propertyPath: m_LocalPosition\.y\s*\n\s*value: ([-\d.]+).*?propertyPath: m_LocalPosition\.z\s*\n\s*value: ([-\d.]+).*?value: (?:Player|AuthoritativePlayer|Player_Controller)', content, re.DOTALL)
    if m_pos:
        px = float(m_pos.group(1))
        py = float(m_pos.group(2))
        pz = float(m_pos.group(3))
    else:
        m_pos2 = re.search(r'm_LocalPosition:\s*{x:\s*([-\d.]+),\s*y:\s*([-\d.]+),\s*z:\s*([-\d.]+)}', content)
        if m_pos2:
            px = float(m_pos2.group(1))
            py = float(m_pos2.group(2))
            pz = float(m_pos2.group(3))

    cam_x = px - 3.6
    cam_y = py + 1.4
    cam_z = pz
    focus_x = px
    focus_y = py + 0.9
    focus_z = pz

    # Choose clean unused base ID
    base_id = 1850000000
    while any(base_id + offset in all_fids for offset in range(30)):
        base_id += 1000

    cam_go = base_id + 1
    cam_trans = base_id + 2
    cam_cam = base_id + 3
    cam_audio = base_id + 4
    cam_urp = base_id + 5
    cam_brain = base_id + 6
    focus_prefab = base_id + 10
    focus_trans_stripped = base_id + 11
    cm_prefab = base_id + 20

    # Build camera chunks
    new_chunks_text = f"""--- !u!1 &{cam_go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {cam_trans}}}
  - component: {{fileID: {cam_cam}}}
  - component: {{fileID: {cam_audio}}}
  - component: {{fileID: {cam_urp}}}
  - component: {{fileID: {cam_brain}}}
  m_Layer: 0
  m_Name: Main Camera
  m_TagString: MainCamera
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{cam_trans}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0.073912784, y: 0.7032332, z: -0.073912784, w: 0.7032332}}
  m_LocalPosition: {{x: {cam_x:.4f}, y: {cam_y:.4f}, z: {cam_z:.4f}}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!20 &{cam_cam}
Camera:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  m_Enabled: 1
  serializedVersion: 2
  m_ClearFlags: 1
  m_BackGroundColor: {{r: 0.19215687, g: 0.3019608, b: 0.4745098, a: 0}}
  m_projectionMatrixMode: 1
  m_GateFitMode: 2
  m_FOVAxisMode: 0
  m_Iso: 200
  m_ShutterSpeed: 0.005
  m_Aperture: 16
  m_FocusDistance: 10
  m_FocalLength: 50
  m_BladeCount: 5
  m_Curvature: {{x: 2, y: 11}}
  m_BarrelClipping: 0.25
  m_Anamorphism: 0
  m_SensorSize: {{x: 36, y: 24}}
  m_LensShift: {{x: 0, y: 0}}
  m_NormalizedViewPortRect:
    serializedVersion: 2
    x: 0
    y: 0
    width: 1
    height: 1
  near clip plane: 0.1
  far clip plane: 5000
  field of view: 60
  orthographic: 0
  orthographic size: 10
  m_Depth: 0
  m_CullingMask:
    serializedVersion: 2
    m_Bits: 4294967295
  m_RenderingPath: -1
  m_TargetTexture: {{fileID: 0}}
  m_TargetDisplay: 0
  m_TargetEye: 3
  m_HDR: 1
  m_AllowMSAA: 1
  m_AllowDynamicResolution: 0
  m_ForceIntoRT: 0
  m_OcclusionCulling: 1
  m_StereoConvergence: 10
  m_StereoSeparation: 0.022
--- !u!81 &{cam_audio}
AudioListener:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  m_Enabled: 1
--- !u!114 &{cam_urp}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: a79441f348de89743a2939f4d699eac1, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Runtime::UnityEngine.Rendering.Universal.UniversalAdditionalCameraData
  m_RenderShadows: 1
  m_RequiresDepthTextureOption: 2
  m_RequiresOpaqueTextureOption: 2
  m_CameraType: 0
  m_Cameras: []
  m_RendererIndex: -1
  m_VolumeLayerMask:
    serializedVersion: 2
    m_Bits: 1
  m_VolumeTrigger: {{fileID: 0}}
  m_VolumeFrameworkUpdateModeOption: 2
  m_RenderPostProcessing: 0
  m_Antialiasing: 0
  m_AntialiasingQuality: 2
  m_StopNaN: 0
  m_Dithering: 0
  m_ClearDepth: 1
  m_AllowXRRendering: 1
  m_AllowHDROutput: 1
  m_UseScreenCoordOverride: 0
  m_ScreenSizeOverride: {{x: 0, y: 0, z: 0, w: 0}}
  m_ScreenCoordScaleBias: {{x: 0, y: 0, z: 0, w: 0}}
  m_RequiresDepthTexture: 0
  m_RequiresColorTexture: 0
  m_TaaSettings:
    m_Quality: 3
    m_FrameInfluence: 0.1
    m_JitterScale: 1
    m_MipBias: 0
    m_VarianceClampScale: 0.9
    m_ContrastAdaptiveSharpening: 0
  m_Version: 2
--- !u!114 &{cam_brain}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {cam_go}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: 72ece51f2901e7445ab60da3685d6b5f, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Unity.Cinemachine::Unity.Cinemachine.CinemachineBrain
  ShowDebugText: 0
  ShowCameraFrustum: 1
  IgnoreTimeScale: 0
  WorldUpOverride: {{fileID: 0}}
  ChannelMask: -1
  UpdateMethod: 2
  BlendUpdateMethod: 1
  LensModeOverride:
    Enabled: 0
    DefaultMode: 2
  DefaultBlend:
    Style: 1
    Time: 2
    CustomCurve:
      serializedVersion: 2
      m_Curve: []
      m_PreInfinity: 2
      m_PostInfinity: 2
      m_RotationOrder: 4
  CustomBlends: {{fileID: 0}}
--- !u!1001 &{focus_prefab}
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {{fileID: 0}}
    m_Modifications:
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalPosition.x
      value: {focus_x:.4f}
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalPosition.y
      value: {focus_y:.4f}
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalPosition.z
      value: {focus_z:.4f}
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalRotation.w
      value: 0.7032332
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalRotation.x
      value: 0.073912784
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalRotation.y
      value: 0.7032332
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalRotation.z
      value: -0.073912784
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.z
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5104461775753466542, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: focusHeight
      value: 1.1
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5104461775753466542, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: followSmoothTime
      value: 0.12
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5104461775753466542, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: transitionDuration
      value: 0.6
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5104461775753466542, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: transitionSmoothTime
      value: 0.35
      objectReference: {{fileID: 0}}
    - target: {{fileID: 6628763898295278439, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
      propertyPath: m_Name
      value: CameraFocus
      objectReference: {{fileID: 0}}
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {{fileID: 100100000, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
--- !u!4 &{focus_trans_stripped} stripped
Transform:
  m_CorrespondingSourceObject: {{fileID: 3060712603141455837, guid: 19175218a7834a44b944a6e3cab6ba56, type: 3}}
  m_PrefabInstance: {{fileID: {focus_prefab}}}
  m_PrefabAsset: {{fileID: 0}}
--- !u!1001 &{cm_prefab}
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {{fileID: 0}}
    m_Modifications:
    - target: {{fileID: 2732103454074999466, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_Name
      value: CM_GameplayCamera
      objectReference: {{fileID: 0}}
    - target: {{fileID: 4305129201880852140, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: Target.LookAtTarget
      value: 
      objectReference: {{fileID: 0}}
    - target: {{fileID: 4305129201880852140, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: Target.TrackingTarget
      value: 
      objectReference: {{fileID: {focus_trans_stripped}}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalPosition.x
      value: {cam_x:.4f}
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalPosition.y
      value: {cam_y:.4f}
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalPosition.z
      value: {cam_z:.4f}
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalRotation.w
      value: 0.7032332
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalRotation.x
      value: 0.073912784
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalRotation.y
      value: 0.7032332
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalRotation.z
      value: -0.073912784
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 5647624787131794066, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: m_LocalEulerAnglesHint.z
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 6579572423737013675, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: CameraDistance
      value: 3.6
      objectReference: {{fileID: 0}}
    - target: {{fileID: 6579572423737013675, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: ShoulderOffset.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 6579572423737013675, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: ShoulderOffset.y
      value: 0.5
      objectReference: {{fileID: 0}}
    - target: {{fileID: 6579572423737013675, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: ShoulderOffset.z
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 6579572423737013675, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: Damping.x
      value: 0.25
      objectReference: {{fileID: 0}}
    - target: {{fileID: 6579572423737013675, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: Damping.y
      value: 0.25
      objectReference: {{fileID: 0}}
    - target: {{fileID: 6579572423737013675, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
      propertyPath: Damping.z
      value: 0.25
      objectReference: {{fileID: 0}}
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {{fileID: 100100000, guid: 3e65036a99635dd4bb5b44af1ffdc101, type: 3}}
"""

    # Update SceneRoots
    if sr_chunk is None:
        sr_lines = [
            "1660057539 &9223372036854775807",
            "SceneRoots:",
            "  m_ObjectHideFlags: 0",
            "  m_Roots:"
        ]
    else:
        sr_lines = sr_chunk.splitlines()

    # Filter out any old overflow IDs from m_Roots
    cleaned_sr_lines = []
    roots_started = False
    for line in sr_lines:
        if 'm_Roots:' in line:
            roots_started = True
            cleaned_sr_lines.append(line)
            continue
        if roots_started and '- {fileID:' in line:
            fid_m = re.search(r'- {fileID:\s*(\d+)}', line)
            if fid_m and int(fid_m.group(1)) > 9000000000000000000:
                continue
        cleaned_sr_lines.append(line)

    # Append new root fileIDs
    new_roots = [
        f"  - {{fileID: {cam_trans}}}",
        f"  - {{fileID: {focus_prefab}}}",
        f"  - {{fileID: {cm_prefab}}}"
    ]
    for nr in new_roots:
        if nr not in cleaned_sr_lines:
            cleaned_sr_lines.append(nr)

    updated_sr_chunk = '\n'.join(cleaned_sr_lines)

    # Reconstruct document
    body_parts = []
    for tid, fid, c in valid_chunks:
        body_parts.append('--- !u!' + c.rstrip())

    # Add new camera chunks
    body_parts.append(new_chunks_text.strip())

    # Add SceneRoots chunk
    body_parts.append('--- !u!' + updated_sr_chunk.strip())

    full_text = header.strip() + '\n' + '\n'.join(body_parts) + '\n'
    # Normalize CRLF line endings
    full_text = full_text.replace('\r\n', '\n').replace('\n', '\r\n')

    with open(scene_path, 'wb') as f:
        f.write(full_text.encode('utf-8'))

    print(f"  Fixed {scene_path}: CamGO={cam_go}, Focus={focus_prefab}, CM={cm_prefab}")

if __name__ == '__main__':
    scenes = [
        'Assets/Scenes/LevelBlockoutReference/L04_Integration.unity',
        'Assets/Scenes/LevelBlockoutReference/L04_Intergration.unity',
        'Assets/Scenes/LevelBlockoutReference/L05_Integration.unity',
        'Assets/Scenes/LevelBlockoutReference/L05_Intergration.unity',
        'Assets/Scenes/LevelBlockoutReference/L06_Blockout.unity',
        'Assets/Scenes/LevelBlockoutReference/L07_Blockout.unity',
        'Assets/Scenes/LevelBlockoutReference/L08_Blockout.unity',
        'Assets/Scenes/LevelBlockoutReference/L09_Blockout.unity',
        'Assets/Scenes/LevelBlockoutReference/L10_Blockout.unity'
    ]
    for s in scenes:
        if os.path.exists(s):
            fix_scene(s)
