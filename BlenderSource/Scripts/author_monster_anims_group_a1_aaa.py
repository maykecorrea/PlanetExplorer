"""
Group A1 (11 Pack-1 Legacy Monsters) AAA Animation Authoring & Idle_Authored Rebuild Script.

Run with:
    env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/author_monster_anims_group_a1_aaa.py

Optional CLI filter after `--`:
    --only monster_crystal_wyvern monster_jackpot_goblin
    --verify-only
"""

import json
import math
import os
import re
import subprocess
import sys
import tempfile
from typing import Callable, Dict, List, Optional, Tuple

import bpy
from mathutils import Matrix, Quaternion, Vector

ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
MODELS_DIR = os.path.join(ROOT, "Game/Assets/Resources/Models/Monsters")
ANIMS_DIR = os.path.join(ROOT, "Game/Assets/Resources/Animations/Monsters")
AUDIT_OUT = "/tmp/anim_audit_a1.json"

JACKPOT_GOBLIN_IDLE_GUID = "394540ebaa3af8f73376c9e9c6a95af4"

GROUP_A1 = [
    "monster_crystal_wyvern",
    "monster_jackpot_goblin",
    "monster_mecha_bee",
    "monster_mecha_flamingo",
    "monster_mecha_frog",
    "monster_mecha_raccoon",
    "monster_abyssal_eye",
    "monster_abyssal_paladin",
    "monster_mechanical_dragon",
    "monster_carnivore_plant",
    "monster_eclipse_hollow_knight",
]

HOVER_IDS = {"monster_abyssal_eye"}

# Expected meta frame counts for models with explicit clipAnimations in .fbx.meta
EXPECTED_META_CLIPS = {
    "monster_abyssal_eye": {
        "mode": "nla",
        "clips": {"Idle": 39, "Walk": 29, "Attack": 25, "Skill": 31, "Hit": 15, "Death": 27},
        "takes": ["Idle", "Walk", "Attack", "Skill", "Hit", "Death"],
    },
    "monster_abyssal_paladin": {
        "mode": "nla",
        "clips": {"Idle": 39, "Walk": 39, "Attack": 27, "Skill": 35, "Hit": 15, "Death": 29},
        "takes": ["Idle", "Walk", "Attack", "Skill", "Hit", "Death"],
    },
    "monster_mechanical_dragon": {
        "mode": "all",
        "clips": {"Idle": 39, "Walk": 39, "Attack": 27, "Skill": 35, "Hit": 15, "Death": 31},
        "takes": [
            "HydraArmature|Idle",
            "HydraArmature|Walk",
            "HydraArmature|Attack",
            "HydraArmature|Skill",
            "HydraArmature|Hit",
            "HydraArmature|Death",
        ],
    },
}

IDLE_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 0
    materialName: 0
    materialSearch: 1
    materialLocation: 1
    searchTexturesGlobally: 0
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 0
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 0
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations:
    - serializedVersion: 16
      name: Scene
      takeName: Scene
      internalID: -623603649343465320
      firstFrame: {first_frame}
      lastFrame: {last_frame}
      wrapMode: 2
      orientationOffsetY: 0
      level: 0
      cycleOffset: 0
      loop: 0
      hasAdditiveReferencePose: 0
      loopTime: 1
      loopBlend: 0
      loopBlendOrientation: 0
      loopBlendPositionY: 0
      loopBlendPositionXZ: 0
      keepOriginalOrientation: 0
      keepOriginalPositionY: 1
      keepOriginalPositionXZ: 0
      heightFromFeet: 0
      mirror: 0
      bodyMask: 01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000
      curves: []
      events: []
      transformMask: []
      maskType: 3
      maskSource: {{instanceID: 0}}
      additiveReferencePoseFrame: 0
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 0
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    generateMeshLods: 0
    meshLodGenerationFlags: 0
    maximumMeshLod: -1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 1
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: 1
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


# ---------------------------------------------------------------------------
# Math & Easing Helpers
# ---------------------------------------------------------------------------

def clamp01(x: float) -> float:
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def smoothstep(t: float) -> float:
    t = clamp01(t)
    return t * t * (3.0 - 2.0 * t)


def ease_out_cubic(t: float) -> float:
    t = clamp01(t)
    return 1.0 - (1.0 - t) ** 3


def ease_in_cubic(t: float) -> float:
    t = clamp01(t)
    return t * t * t


def kf_curve(t: float, keys: List[Tuple[float, float]]) -> float:
    """Smooth piecewise interpolation across (time, value) keyframes in [0,1]."""
    if t <= keys[0][0]:
        return keys[0][1]
    if t >= keys[-1][0]:
        return keys[-1][1]
    for i in range(len(keys) - 1):
        t0, v0 = keys[i]
        t1, v1 = keys[i + 1]
        if t0 <= t <= t1:
            u = (t - t0) / max(1e-8, t1 - t0)
            s = smoothstep(u)
            return v0 + (v1 - v0) * s
    return keys[-1][1]


def per_sin(t: float, k: int = 1, phase: float = 0.0) -> float:
    """Periodic wave guaranteed to return 0 at t=0 and t=1 when phase=0."""
    return math.sin(2.0 * math.pi * k * t + phase) - math.sin(phase)


def rot_deg_diff(q1: Quaternion, q2: Quaternion) -> float:
    d = abs(q1.normalized().dot(q2.normalized()))
    d = min(1.0, max(-1.0, d))
    return math.degrees(2.0 * math.acos(d))


# ---------------------------------------------------------------------------
# Blender Scene Helpers
# ---------------------------------------------------------------------------

def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_arm_and_meshes(fbx_path: str):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if not arms:
        raise RuntimeError(f"No armature in {fbx_path}")
    arm = max(arms, key=lambda o: len(o.data.bones))
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not arm.animation_data:
        arm.animation_data_create()
    return arm, meshes


def load_model_from_head(mid: str):
    """Load clean baseline FBX from git HEAD so exports never inherit prior corruption."""
    rel = f"Game/Assets/Resources/Models/Monsters/{mid}.fbx"
    raw = subprocess.check_output(["git", "show", f"HEAD:{rel}"], cwd=ROOT)
    tf = tempfile.NamedTemporaryFile(suffix=".fbx", delete=False)
    try:
        tf.write(raw)
        tf.close()
        return get_arm_and_meshes(tf.name)
    finally:
        if os.path.exists(tf.name):
            os.remove(tf.name)


def capture_obj_transform(obj):
    return {
        "location": obj.location.copy(),
        "rotation_mode": obj.rotation_mode,
        "rotation_euler": obj.rotation_euler.copy(),
        "rotation_quaternion": obj.rotation_quaternion.copy(),
        "scale": obj.scale.copy(),
    }


def restore_obj_transform(obj, tr) -> None:
    obj.location = tr["location"].copy()
    obj.rotation_mode = tr["rotation_mode"]
    obj.rotation_euler = tr["rotation_euler"].copy()
    obj.rotation_quaternion = tr["rotation_quaternion"].copy()
    obj.scale = tr["scale"].copy()


def copy_obj_fcurves(src_act: bpy.types.Action, dst_act: bpy.types.Action, f0: int, f1: int) -> None:
    """Copy constant object-level fcurves (location, rotation_euler, scale, etc.) from src_act
    into dst_act across [f0, f1]. Critical for FBXs whose Armature carries non-unit scale or offset!
    """
    existing = {(fc.data_path, fc.array_index) for fc in dst_act.fcurves}
    src_f0 = float(src_act.frame_range[0])
    frames = list(range(f0, f1 + 1))
    n_frames = len(frames)
    for sfc in src_act.fcurves:
        if sfc.data_path.startswith("pose.bones"):
            continue
        key = (sfc.data_path, sfc.array_index)
        if key in existing:
            continue
        val = float(sfc.evaluate(src_f0))
        dfc = dst_act.fcurves.new(data_path=sfc.data_path, index=sfc.array_index)
        dfc.keyframe_points.add(n_frames)
        co = [0.0] * (n_frames * 2)
        for k, fr in enumerate(frames):
            co[k * 2] = float(fr)
            co[k * 2 + 1] = val
        dfc.keyframe_points.foreach_set("co", co)
        for kp in dfc.keyframe_points:
            kp.interpolation = "LINEAR"
        dfc.update()
        existing.add(key)


def find_action(arm, short_name: str, meshes=None) -> Optional[bpy.types.Action]:
    mesh_prefixes = tuple((m.name + "|") for m in (meshes or []))
    # Prefer exact match on armature name prefix
    candidates = []
    for a in bpy.data.actions:
        if "_end|" in a.name or a.name.startswith("RootNode|"):
            continue
        if mesh_prefixes and a.name.startswith(mesh_prefixes):
            continue
        tail = a.name.split("|")[-1]
        if tail.lower() == short_name.lower():
            candidates.append(a)
    if not candidates:
        return None
    for c in candidates:
        if arm.name in c.name:
            return c
    return candidates[0]


def ensure_quat_mode(arm) -> None:
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"


def snapshot_pose(arm, action: Optional[bpy.types.Action], frame: int):
    """Snapshot pose bone basis transforms and armature rest/world info at (action, frame)."""
    ensure_quat_mode(arm)
    if arm.animation_data:
        arm.animation_data.use_nla = False
    if action is not None:
        arm.animation_data.action = action
    bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()
    snap = {}
    for pb in arm.pose.bones:
        loc, rot, sca = pb.matrix_basis.decompose()
        snap[pb.name] = (loc.copy(), rot.normalized().copy(), sca.copy())
    return snap


def apply_snapshot(arm, snap) -> None:
    for pb in arm.pose.bones:
        if pb.name in snap:
            loc, rot, sca = snap[pb.name]
            pb.location = loc.copy()
            pb.rotation_quaternion = rot.copy()
            pb.scale = sca.copy()


def eval_mesh_world_verts(meshes, stride: int = 1) -> Tuple[List[Vector], float, float]:
    """Evaluate all skinned/static mesh vertices in world space."""
    deps = bpy.context.evaluated_depsgraph_get()
    verts: List[Vector] = []
    min_z = 1e9
    max_z = -1e9
    for m in meshes:
        ev = m.evaluated_get(deps)
        me = ev.to_mesh()
        mw = ev.matrix_world
        vlist = me.vertices
        for idx in range(0, len(vlist), stride):
            w = mw @ vlist[idx].co
            verts.append(w)
            if w.z < min_z:
                min_z = w.z
            if w.z > max_z:
                max_z = w.z
        ev.to_mesh_clear()
    return verts, min_z, max_z


def total_mesh_verts(meshes) -> int:
    return sum(len(m.data.vertices) for m in meshes)


def rotate_bone_world(arm, pb_name: str, axis_world: Vector, deg: float) -> None:
    """Apply a world-space rotation around `axis_world` at the pose bone's current head.
    Independent of arbitrary rest bone roll!
    """
    if abs(deg) < 1e-6 or pb_name not in arm.pose.bones:
        return
    pb = arm.pose.bones[pb_name]
    axis_n = axis_world.normalized()
    # Convert world rotation axis into bone's local pose space
    world_rot = (arm.matrix_world @ pb.matrix).to_3x3().normalized()
    local_axis = world_rot.inverted() @ axis_n
    dq = Quaternion(local_axis.normalized(), math.radians(deg))
    pb.rotation_quaternion = (pb.rotation_quaternion @ dq).normalized()


def translate_bone_world(arm, pb_name: str, delta_world: Vector) -> None:
    """Translate a pose bone by a world-space vector, converted to its basis local space."""
    if delta_world.length < 1e-7 or pb_name not in arm.pose.bones:
        return
    pb = arm.pose.bones[pb_name]
    # Matrix transforming bone basis location delta to world space:
    if pb.parent is not None:
        m_parent_world = arm.matrix_world @ pb.parent.matrix @ (pb.parent.bone.matrix_local.inverted() @ pb.bone.matrix_local)
    else:
        m_parent_world = arm.matrix_world @ pb.bone.matrix_local
    m3_inv = m_parent_world.to_3x3().inverted()
    pb.location = pb.location + (m3_inv @ delta_world)


def apply_bone_world_deltas(
    arm,
    base_snap,
    rot_world_map: Dict[str, Tuple[float, float, float]],
    loc_world_map: Optional[Dict[str, Tuple[float, float, float]]] = None,
    bones_order: Optional[List[str]] = None,
) -> None:
    """Apply world-space XYZ Euler-angle deltas (around X, then Y, then Z) hierarchically
    on top of `base_snap`. Updating depsgraph top-down keeps parent->child transforms exact.
    """
    apply_snapshot(arm, base_snap)
    bpy.context.view_layer.update()
    order = bones_order if bones_order is not None else [b.name for b in arm.data.bones]
    wx = Vector((1.0, 0.0, 0.0))
    wy = Vector((0.0, 1.0, 0.0))
    wz = Vector((0.0, 0.0, 1.0))

    # Do a single pass top-down; call view_layer.update only if a bone actually has an animated ancestor changed
    dirty_ancestors = set()
    for name in order:
        if name not in arm.pose.bones:
            continue
        pb = arm.pose.bones[name]
        r = rot_world_map.get(name)
        l = loc_world_map.get(name) if loc_world_map else None
        if not r and not l:
            continue
        has_dirty = False
        anc = pb.parent
        while anc is not None:
            if anc.name in dirty_ancestors:
                has_dirty = True
                break
            anc = anc.parent
        if has_dirty:
            bpy.context.view_layer.update()
        if r:
            rx, ry, rz = r
            if abs(rx) > 1e-5:
                rotate_bone_world(arm, name, wx, rx)
            if abs(ry) > 1e-5:
                rotate_bone_world(arm, name, wy, ry)
            if abs(rz) > 1e-5:
                rotate_bone_world(arm, name, wz, rz)
            dirty_ancestors.add(name)
        if l:
            translate_bone_world(arm, name, Vector(l))
            dirty_ancestors.add(name)
    bpy.context.view_layer.update()


def ground_pose_to_min_z(arm, meshes, root_bone: str, target_min_z: float) -> None:
    """Shift `root_bone` along world Z so evaluated mesh minZ matches `target_min_z`."""
    _, cur_min_z, _ = eval_mesh_world_verts(meshes, stride=max(1, total_mesh_verts(meshes) // 2500))
    dz = target_min_z - cur_min_z
    if abs(dz) > 1e-5:
        translate_bone_world(arm, root_bone, Vector((0.0, 0.0, dz)))
        bpy.context.view_layer.update()


def clamp_lbs_z(arm, sample_lbs, root_bone: str, min_z_floor: Optional[float] = None, target_min_z: Optional[float] = None) -> None:
    """Shift `root_bone` along world Z using LBS vertex sampler so evaluated minZ either
    equals `target_min_z` or stays >= `min_z_floor`.
    """
    _, cur_min_z, _ = sample_lbs()
    dz = 0.0
    if target_min_z is not None:
        dz = target_min_z - cur_min_z
    elif min_z_floor is not None and cur_min_z < min_z_floor:
        dz = min_z_floor - cur_min_z
    if abs(dz) > 1e-5:
        translate_bone_world(arm, root_bone, Vector((0.0, 0.0, dz)))
        bpy.context.view_layer.update()


def make_lbs_sampler(arm, meshes, idle_snap, max_verts: int = 600, full_mesh: bool = False):
    """Build a fast exact LBS vertex evaluator sampling lowest + highest + uniform vertices.
    Zero depsgraph `to_mesh()` calls per frame (100x faster on 130k-140k vert meshes).
    """
    apply_snapshot(arm, idle_snap)
    bpy.context.view_layer.update()
    bone_idx_map = {b.name: i for i, b in enumerate(arm.data.bones)}
    bone_names = [b.name for b in arm.data.bones]
    arm_mw = arm.matrix_world
    arm_mw_inv = arm_mw.inverted()

    # Precompute inverse rest matrices in world space
    inv_rest = [
        (arm_mw @ arm.data.bones[n].matrix_local).inverted()
        for n in bone_names
    ]

    # Gather candidate rest vertices + weights from each mesh
    samples = []  # (v_rest_world, [(bone_idx, weight), ...])
    deps = bpy.context.evaluated_depsgraph_get()
    for m in meshes:
        ev = m.evaluated_get(deps)
        me_eval = ev.to_mesh()
        mw_eval = ev.matrix_world
        me_rest = m.data
        nv = len(me_rest.vertices)
        if nv == 0:
            ev.to_mesh_clear()
            continue
        if full_mesh:
            chosen = set(range(nv))
        else:
            # Evaluate world Z at idle_snap to capture true extreme feet/tips
            z_pairs = [(me_eval.vertices[i].co.z if mw_eval == Matrix.Identity(4) else (mw_eval @ me_eval.vertices[i].co).z, i)
                       for i in range(0, nv, max(1, nv // 8000))]
            z_pairs.sort(key=lambda x: x[0])
            chosen = set(i for _, i in z_pairs[:160])
            chosen.update(i for _, i in z_pairs[-100:])
            u_step = max(1, nv // max(1, max_verts // max(1, len(meshes))))
            chosen.update(range(0, nv, u_step))
        ev.to_mesh_clear()

        vgs = {g.index: g.name for g in m.vertex_groups}
        m_mw = m.matrix_world
        for vi in chosen:
            v = me_rest.vertices[vi]
            v_rw = m_mw @ v.co
            ws = []
            tot = 0.0
            for g in v.groups:
                gname = vgs.get(g.group)
                bi = bone_idx_map.get(gname)
                if bi is not None and g.weight > 1e-4:
                    ws.append((bi, g.weight))
                    tot += g.weight
            if tot > 1e-5:
                ws = [(bi, w / tot) for bi, w in ws]
                samples.append((v_rw, ws))

    def eval_verts():
        # Build current skin matrices: arm_mw @ pb.matrix @ (arm_mw @ bone.matrix_local)^-1
        skin_m = [
            (arm_mw @ arm.pose.bones[n].matrix) @ inv_rest[i]
            for i, n in enumerate(bone_names)
        ]
        out = []
        min_z = 1e9
        max_z = -1e9
        for v_rw, ws in samples:
            p = Vector((0.0, 0.0, 0.0))
            for bi, w in ws:
                p += (skin_m[bi] @ v_rw) * w
            out.append(p)
            if p.z < min_z:
                min_z = p.z
            if p.z > max_z:
                max_z = p.z
        return out, min_z, max_z

    return eval_verts


def _set_arm_mods_enabled(arm, enabled: bool):
    changed = []
    for o in bpy.data.objects:
        if o.type == "MESH":
            for mod in o.modifiers:
                if mod.type == "ARMATURE" and mod.object == arm and mod.show_viewport != enabled:
                    mod.show_viewport = enabled
                    changed.append(mod)
    return changed


def bake_action(
    arm,
    action_name: str,
    f0: int,
    f1: int,
    pose_callback: Callable[[float, int], None],
    key_all_bones: bool = True,
) -> bpy.types.Action:
    """Create a fresh Action with baked QUATERNION/location/scale keys on every frame f0..f1."""
    act = bpy.data.actions.new(name=action_name)
    act.use_fake_user = True
    if not arm.animation_data:
        arm.animation_data_create()
    arm.animation_data.use_nla = False
    arm.animation_data.action = act
    ensure_quat_mode(arm)
    saved_mods = _set_arm_mods_enabled(arm, False)
    try:
        return _bake_action_inner(arm, act, f0, f1, pose_callback)
    finally:
        for mod in saved_mods:
            mod.show_viewport = True


def _bake_action_inner(arm, act, f0: int, f1: int, pose_callback: Callable[[float, int], None]) -> bpy.types.Action:

    bone_names = [b.name for b in arm.data.bones]
    frames = list(range(f0, f1 + 1))
    n_frames = len(frames)

    # Pre-allocate buffers per bone
    loc_buf = {n: [0.0] * (n_frames * 3) for n in bone_names}
    rot_buf = {n: [0.0] * (n_frames * 4) for n in bone_names}
    sca_buf = {n: [1.0] * (n_frames * 3) for n in bone_names}

    denom = max(1, f1 - f0)
    for idx, f in enumerate(frames):
        t = (f - f0) / denom
        pose_callback(t, f)
        i3 = idx * 3
        i4 = idx * 4
        for n in bone_names:
            pb = arm.pose.bones[n]
            l = pb.location
            q = pb.rotation_quaternion.normalized()
            # Ensure quaternion continuity with previous frame to prevent 360° flips
            if idx > 0:
                pq0, pq1, pq2, pq3 = rot_buf[n][i4 - 4], rot_buf[n][i4 - 3], rot_buf[n][i4 - 2], rot_buf[n][i4 - 1]
                if (pq0 * q.w + pq1 * q.x + pq2 * q.y + pq3 * q.z) < 0.0:
                    q = -q
            s = pb.scale
            loc_buf[n][i3:i3 + 3] = [l.x, l.y, l.z]
            rot_buf[n][i4:i4 + 4] = [q.w, q.x, q.y, q.z]
            sca_buf[n][i3:i3 + 3] = [s.x, s.y, s.z]

    frame_coords = []
    for f in frames:
        frame_coords.append(float(f))

    def _add_fc(dp: str, idx: int, vals: List[float]):
        fc = act.fcurves.new(data_path=dp, index=idx)
        fc.keyframe_points.add(n_frames)
        co = [0.0] * (n_frames * 2)
        for k in range(n_frames):
            co[k * 2] = frame_coords[k]
            co[k * 2 + 1] = vals[k]
        fc.keyframe_points.foreach_set("co", co)
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"
        fc.update()

    for n in bone_names:
        base_dp = f'pose.bones["{n}"]'
        for i in range(3):
            _add_fc(f"{base_dp}.location", i, loc_buf[n][i::3])
        for i in range(4):
            _add_fc(f"{base_dp}.rotation_quaternion", i, rot_buf[n][i::4])
        for i in range(3):
            _add_fc(f"{base_dp}.scale", i, sca_buf[n][i::3])

    return act


def set_action_clean_name(act: bpy.types.Action, short_name: str) -> None:
    if act.name != short_name:
        if short_name in bpy.data.actions and bpy.data.actions[short_name] != act:
            bpy.data.actions[short_name].name = short_name + "__old_tmp"
        act.name = short_name


_SKIP_MODEL_EXPORT = False


def export_model_fbx(
    arm,
    meshes,
    actions_map: Dict[str, bpy.types.Action],
    out_path: str,
    mode: str = "nla",
    arm_obj_snap=None,
    src_obj_act: Optional[bpy.types.Action] = None,
) -> None:
    """Export model FBX preserving arm+meshes, ancestor empties (RootNode), object-level
    fcurves (scale/loc/rot), and exact action take names.
    """
    if _SKIP_MODEL_EXPORT:
        return

    # Copy object-level fcurves (location, rotation_euler, scale) from Idle into every action
    ref_obj_act = src_obj_act if src_obj_act is not None else actions_map.get("Idle")
    if ref_obj_act is not None:
        has_obj_fc = any(not fc.data_path.startswith("pose.bones") for fc in ref_obj_act.fcurves)
        if has_obj_fc:
            for short_name, act in actions_map.items():
                if act is ref_obj_act:
                    continue
                f0 = int(round(act.frame_range[0]))
                f1 = int(round(act.frame_range[1]))
                copy_obj_fcurves(ref_obj_act, act, f0, f1)

    # Delete any stray actions not in actions_map
    keep = set(actions_map.values())
    for a in list(bpy.data.actions):
        if a not in keep:
            a.use_fake_user = False
            bpy.data.actions.remove(a, do_unlink=True)

    # Rename kept actions cleanly
    for short_name, act in actions_map.items():
        set_action_clean_name(act, short_name)
        act.use_fake_user = True

    # Restore exact armature object transform from baseline HEAD
    if arm_obj_snap is not None:
        restore_obj_transform(arm, arm_obj_snap)

    # Clear existing NLA tracks & rebuild cleanly
    if not arm.animation_data:
        arm.animation_data_create()
    for tr in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(tr)

    if mode == "nla":
        arm.animation_data.use_nla = True
        arm.animation_data.action = None
        for short_name in sorted(actions_map.keys()):
            act = actions_map[short_name]
            f0 = int(round(act.frame_range[0]))
            tr = arm.animation_data.nla_tracks.new()
            tr.name = short_name
            st = tr.strips.new(short_name, f0, act)
            st.name = short_name
        use_nla = True
        use_all = False
    else:
        # "all" mode -> Blender prefixes AnimStack with "<arm.name>|"
        arm.animation_data.use_nla = False
        arm.animation_data.action = actions_map.get("Idle", next(iter(actions_map.values())))
        use_nla = False
        use_all = True

    # Collect ancestor Empty parents (e.g. RootNode on mecha_* rigs) so world scale is preserved!
    parents = []
    cur = arm.parent
    while cur is not None:
        if cur.type == "EMPTY":
            if cur.animation_data:
                cur.animation_data.action = None
                for tr in list(cur.animation_data.nla_tracks):
                    cur.animation_data.nla_tracks.remove(tr)
            parents.append(cur)
        cur = cur.parent

    bpy.ops.object.select_all(action="DESELECT")
    for p in parents:
        p.select_set(True)
    arm.select_set(True)
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm

    obj_types = {"ARMATURE", "MESH", "EMPTY"} if parents else {"ARMATURE", "MESH"}

    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types=obj_types,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=use_nla,
        bake_anim_use_all_actions=use_all,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward="-Z",
        axis_up="Y",
    )


def export_idle_authored_fbx(arm, idle_act: bpy.types.Action, f0: int, f1: int, out_path: str, fps: int) -> None:
    """Export Idle_Authored_<id>.fbx with single take 'Scene' and exact BindPose matching the model.
    Blender 4.0 overwrites bone.matrix_local with frame_current when exporting ARMATURE without a
    skinned mesh; attaching a 3-vert (0.001m) dummy mesh during export forces exact rest BindPose
    preservation (rest_diff_deg < 0.05 deg, dev < 0.005 * baseH) with negligible file overhead.
    """
    if not arm.animation_data:
        arm.animation_data_create()
    for tr in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(tr)
    arm.animation_data.use_nla = False
    arm.animation_data.action = idle_act

    # Create temporary 3-vert skinned anchor mesh weighted to root bone
    me = bpy.data.meshes.new("_bp_anchor")
    me.from_pydata([(0.0, 0.0, 0.0), (0.001, 0.0, 0.0), (0.0, 0.001, 0.0)], [], [(0, 1, 2)])
    anchor = bpy.data.objects.new("_bp_anchor", me)
    bpy.context.scene.collection.objects.link(anchor)
    anchor.parent = arm
    anchor.matrix_parent_inverse = arm.matrix_world.inverted()
    arm_mod = anchor.modifiers.new("Arm", "ARMATURE")
    arm_mod.object = arm
    vg = anchor.vertex_groups.new(name=arm.data.bones[0].name)
    vg.add([0, 1, 2], 1.0, "REPLACE")

    scene = bpy.context.scene
    scene.render.fps = fps
    scene.render.fps_base = 1.0
    scene.frame_start = f0
    scene.frame_end = f1
    scene.frame_set(f0)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    anchor.select_set(True)
    bpy.context.view_layer.objects.active = arm

    try:
        bpy.ops.export_scene.fbx(
            filepath=out_path,
            use_selection=True,
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_UNITS",
            bake_space_transform=False,
            object_types={"ARMATURE", "MESH"},
            add_leaf_bones=False,
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=False,
            bake_anim_use_all_actions=False,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0,
            bake_anim_simplify_factor=0.0,
            axis_forward="-Z",
            axis_up="Y",
        )
    finally:
        bpy.data.objects.remove(anchor, do_unlink=True)
        bpy.data.meshes.remove(me, do_unlink=True)


def patch_idle_meta(meta_path: str, first_frame: int, last_frame: int, create_guid: Optional[str] = None) -> None:
    """Surgically update Idle_Authored_*.fbx.meta preserving guid and setting loopTime: 1, wrapMode: 2."""
    if not os.path.exists(meta_path):
        if not create_guid:
            raise RuntimeError(f"Missing meta {meta_path} and no create_guid supplied")
        content = IDLE_META_TEMPLATE.format(
            guid=create_guid,
            first_frame=first_frame,
            last_frame=last_frame,
        )
        with open(meta_path, "w", encoding="utf-8", newline="\n") as fp:
            fp.write(content)
        return

    with open(meta_path, "r", encoding="utf-8", newline="") as fp:
        text = fp.read()

    orig_guid = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", text, re.MULTILINE)
    assert orig_guid, f"No guid found in {meta_path}"
    guid_val = orig_guid.group(1)

    text = re.sub(r"(\n\s+firstFrame:\s*)-?\d+", rf"\g<1>{first_frame}", text, count=1)
    text = re.sub(r"(\n\s+lastFrame:\s*)-?\d+", rf"\g<1>{last_frame}", text, count=1)
    text = re.sub(r"(\n\s+wrapMode:\s*)\d+", r"\g<1>2", text, count=1)
    text = re.sub(r"(\n\s+loopTime:\s*)\d+", r"\g<1>1", text, count=1)

    new_guid = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", text, re.MULTILINE)
    assert new_guid and new_guid.group(1) == guid_val, f"GUID changed in {meta_path}!"

    with open(meta_path, "w", encoding="utf-8", newline="") as fp:
        fp.write(text)


# ---------------------------------------------------------------------------
# Auto-tuned Idle_Authored Builder
# ---------------------------------------------------------------------------

def build_auto_tuned_idle(
    arm,
    meshes,
    idle_snap,
    base_min_z: float,
    base_h: float,
    root_bone: str,
    hover: bool,
    f0: int,
    f1: int,
    action_name: str,
    raw_pose_fn: Callable[[float, float], Tuple[Dict[str, Tuple[float, float, float]], Dict[str, Tuple[float, float, float]]]],
    target_amp_min: float = 0.032,
    target_amp_max: float = 0.076,
    target_mb3: int = 6,
    full_mesh_ground: bool = False,
) -> bpy.types.Action:
    """Author an Idle_Authored action starting at exact original Idle f0, closing exactly at f1,
    grounded to `base_min_z`, and auto-scaled so peak vertex amp/baseH sits cleanly in
    [target_amp_min, target_amp_max] while maximizing multi-bone life.
    """
    if not arm.animation_data:
        arm.animation_data_create()
    for tr in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(tr)
    arm.animation_data.use_nla = False
    arm.animation_data.action = None
    sample_lbs = make_lbs_sampler(arm, meshes, idle_snap, max_verts=700, full_mesh=full_mesh_ground)
    apply_snapshot(arm, idle_snap)
    bpy.context.view_layer.update()
    v0, lbs_min_z, lbs_max_z = sample_lbs()
    lbs_h = max(1e-5, lbs_max_z - lbs_min_z)

    def _ground_fast():
        _, cur_min, _ = sample_lbs()
        dz = lbs_min_z - cur_min
        if abs(dz) > 1e-5:
            translate_bone_world(arm, root_bone, Vector((0.0, 0.0, dz)))
            bpy.context.view_layer.update()

    def eval_amp_at_gain(gain: float) -> Tuple[float, float, float]:
        max_amp = 0.0
        lo = 1e9
        hi = -1e9
        samples = 16
        for i in range(samples + 1):
            t = i / samples
            rot_map, loc_map = raw_pose_fn(t, gain)
            env = 1.0 if (0 < i < samples) else 0.0
            if env == 0.0:
                rot_map = {}
                loc_map = {}
            apply_bone_world_deltas(arm, idle_snap, rot_map, loc_map)
            if not hover and env > 0.0:
                _ground_fast()
            vi, mn, _ = sample_lbs()
            lo = min(lo, mn - lbs_min_z)
            hi = max(hi, mn - lbs_min_z)
            for k in range(len(vi)):
                d = (vi[k] - v0[k]).length
                if d > max_amp:
                    max_amp = d
        return max_amp / lbs_h, lo / lbs_h, hi / lbs_h

    saved_mods = _set_arm_mods_enabled(arm, False)
    try:
        gain = 1.0
        amp_ratio, _, _ = eval_amp_at_gain(gain)
        for _ in range(3):
            if amp_ratio > target_amp_max:
                gain *= (target_amp_max * 0.88) / max(1e-5, amp_ratio)
                amp_ratio, _, _ = eval_amp_at_gain(gain)
            elif amp_ratio < target_amp_min and amp_ratio > 1e-5:
                gain *= min(2.4, (target_amp_min * 1.35) / amp_ratio)
                amp_ratio, _, _ = eval_amp_at_gain(gain)
            else:
                break
    finally:
        for mod in saved_mods:
            mod.show_viewport = True

    print(f"    [idle-tune] final gain={gain:.3f} est_amp={amp_ratio*100:.2f}%H")

    def pose_cb(t: float, frame: int):
        if frame == f0 or frame == f1:
            apply_snapshot(arm, idle_snap)
            bpy.context.view_layer.update()
            return
        rot_map, loc_map = raw_pose_fn(t, gain)
        apply_bone_world_deltas(arm, idle_snap, rot_map, loc_map)
        if not hover:
            _ground_fast()

    return bake_action(arm, action_name, f0, f1, pose_cb)


# ---------------------------------------------------------------------------
# Per-Monster Choreographies (World-space X=right, Y=fwd/back, Z=up)
# ---------------------------------------------------------------------------

def author_crystal_wyvern():
    mid = "monster_crystal_wyvern"
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"

    arm, meshes = get_arm_and_meshes(mpath)
    fps = bpy.context.scene.render.fps
    idle_orig = find_action(arm, "Idle", meshes)
    fly_orig = find_action(arm, "Fly", meshes)
    assert idle_orig and fly_orig, f"{mid}: missing Idle or Fly"

    idle_snap = snapshot_pose(arm, idle_orig, int(round(idle_orig.frame_range[0])))
    _, base_min_z, base_max_z = eval_mesh_world_verts(meshes)
    base_h = base_max_z - base_min_z
    print(f"[{mid}] H={base_h:.3f} minZ={base_min_z:.3f} fps={fps} verts={total_mesh_verts(meshes)}")

    # Crystal Wyvern faces -Y (Head at y=-0.57, Pelvis at y=+0.25)
    # 1. Attack (30f): rear up -> wing flare + neck coil -> ferocious lunge bite/claw strike -> settle
    def atk_pose(t, f):
        if f in (1, 31):
            apply_snapshot(arm, idle_snap)
            return
        p_pitch = kf_curve(t, [(0.0, 0), (0.28, -14), (0.48, 22), (0.62, 16), (1.0, 0)])
        c_pitch = kf_curve(t, [(0.0, 0), (0.28, -16), (0.48, 26), (0.62, 18), (1.0, 0)])
        n1_p = kf_curve(t, [(0.0, 0), (0.28, -22), (0.48, 34), (0.62, 22), (1.0, 0)])
        n2_p = kf_curve(t, [(0.0, 0), (0.28, -20), (0.48, 32), (0.62, 16), (1.0, 0)])
        hd_p = kf_curve(t, [(0.0, 0), (0.28, -14), (0.48, 26), (0.66, 8), (1.0, 0)])
        hd_r = kf_curve(t, [(0.0, 0), (0.28, -8), (0.50, 14), (0.72, -6), (1.0, 0)])
        w_up = kf_curve(t, [(0.0, 0), (0.30, 32), (0.50, -38), (0.68, -12), (1.0, 0)])
        w_fwd = kf_curve(t, [(0.0, 0), (0.30, -22), (0.50, 34), (0.70, 8), (1.0, 0)])
        w_elb = kf_curve(t, [(0.0, 0), (0.30, 20), (0.52, -26), (1.0, 0)])
        w_hnd = kf_curve(t, [(0.0, 0), (0.32, 16), (0.54, -22), (1.0, 0)])
        w_fin = kf_curve(t, [(0.0, 0), (0.35, 18), (0.56, -24), (1.0, 0)])
        w_thu = kf_curve(t, [(0.0, 0), (0.32, -14), (0.52, 20), (1.0, 0)])
        lunge = kf_curve(t, [(0.0, 0), (0.28, 0.16), (0.48, -0.34), (0.66, -0.14), (1.0, 0)])
        lift = kf_curve(t, [(0.0, 0), (0.30, 0.18), (0.52, 0.04), (1.0, 0)])
        rot = {
            "Pelvis": (p_pitch, 0, 0),
            "Chest": (c_pitch, 0, 0),
            "Neck1": (n1_p, 0, 0),
            "Neck2": (n2_p, 0, 0),
            "Head": (hd_p, hd_r, 0),
            "Wing_L_Shoulder": (0, w_up, w_fwd),
            "Wing_R_Shoulder": (0, -w_up, -w_fwd),
            "Wing_L_Elbow": (0, w_elb, 0),
            "Wing_R_Elbow": (0, -w_elb, 0),
            "Wing_L_Hand": (0, w_hnd, 0),
            "Wing_R_Hand": (0, -w_hnd, 0),
            "Wing_L_Finger": (0, w_fin, 0),
            "Wing_R_Finger": (0, -w_fin, 0),
            "Wing_L_Thumb": (w_thu, 0, 0),
            "Wing_R_Thumb": (w_thu, 0, 0),
        }
        loc = {"Pelvis": (0, lunge, lift)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)

    # 2. Skill (42f): Crystal Breath Nova — rise high, wings spread wide, deep inhale, roaring sweeping breath blast!
    def skl_pose(t, f):
        if f in (1, 43):
            apply_snapshot(arm, idle_snap)
            return
        lift = kf_curve(t, [(0.0, 0), (0.26, 0.42), (0.72, 0.36), (1.0, 0)])
        back = kf_curve(t, [(0.0, 0), (0.26, 0.20), (0.45, -0.22), (0.72, -0.18), (1.0, 0)])
        sweep = kf_curve(t, [(0.0, 0), (0.36, -24), (0.58, 28), (0.76, -8), (1.0, 0)])
        p_p = kf_curve(t, [(0.0, 0), (0.26, -24), (0.42, 20), (0.72, 16), (1.0, 0)])
        c_p = kf_curve(t, [(0.0, 0), (0.26, -22), (0.42, 24), (0.72, 18), (1.0, 0)])
        n1_p = kf_curve(t, [(0.0, 0), (0.26, -28), (0.42, 30), (0.70, 22), (1.0, 0)])
        n2_p = kf_curve(t, [(0.0, 0), (0.26, -24), (0.42, 28), (0.70, 20), (1.0, 0)])
        hd_p = kf_curve(t, [(0.0, 0), (0.26, -18), (0.42, 20), (0.70, 14), (1.0, 0)])
        w_up = kf_curve(t, [(0.0, 0), (0.26, 48), (0.44, -36), (0.60, 26), (0.76, -20), (1.0, 0)])
        w_fwd = kf_curve(t, [(0.0, 0), (0.26, -26), (0.44, 30), (0.72, 18), (1.0, 0)])
        w_elb = kf_curve(t, [(0.0, 0), (0.26, 26), (0.44, -22), (0.72, 12), (1.0, 0)])
        w_hnd = kf_curve(t, [(0.0, 0), (0.28, 22), (0.46, -24), (0.74, 10), (1.0, 0)])
        w_fin = kf_curve(t, [(0.0, 0), (0.30, 24), (0.48, -26), (1.0, 0)])
        w_thu = kf_curve(t, [(0.0, 0), (0.28, 18), (0.46, -16), (1.0, 0)])
        rot = {
            "Pelvis": (p_p, 0, sweep * 0.25),
            "Chest": (c_p, 0, sweep * 0.35),
            "Neck1": (n1_p, 0, sweep * 0.65),
            "Neck2": (n2_p, 0, sweep * 0.85),
            "Head": (hd_p, sweep * 0.3, sweep),
            "Wing_L_Shoulder": (0, w_up, w_fwd),
            "Wing_R_Shoulder": (0, -w_up, -w_fwd),
            "Wing_L_Elbow": (0, w_elb, 0),
            "Wing_R_Elbow": (0, -w_elb, 0),
            "Wing_L_Hand": (0, w_hnd, 0),
            "Wing_R_Hand": (0, -w_hnd, 0),
            "Wing_L_Finger": (0, w_fin, 0),
            "Wing_R_Finger": (0, -w_fin, 0),
            "Wing_L_Thumb": (w_thu, 0, 0),
            "Wing_R_Thumb": (w_thu, 0, 0),
        }
        loc = {"Pelvis": (0, back, lift)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)

    # 3. Hit (16f): sharp recoil back & roll, wings snap inward, head snaps up, clean seam 0 at f1/f17
    def hit_pose(t, f):
        if f in (1, 17):
            apply_snapshot(arm, idle_snap)
            return
        env = kf_curve(t, [(0.0, 0), (0.20, 1.0), (0.45, 0.55), (1.0, 0)])
        rot = {
            "Pelvis": (-16 * env, 10 * env, -8 * env),
            "Chest": (-18 * env, 8 * env, -10 * env),
            "Neck1": (-24 * env, -10 * env, 12 * env),
            "Neck2": (-20 * env, -8 * env, 14 * env),
            "Head": (-18 * env, 14 * env, 12 * env),
            "Wing_L_Shoulder": (0, -24 * env, -18 * env),
            "Wing_R_Shoulder": (0, 24 * env, 18 * env),
            "Wing_L_Elbow": (0, -18 * env, 0),
            "Wing_R_Elbow": (0, 18 * env, 0),
            "Wing_L_Hand": (0, -14 * env, 0),
            "Wing_R_Hand": (0, 14 * env, 0),
            "Wing_L_Finger": (0, -12 * env, 0),
            "Wing_R_Finger": (0, 12 * env, 0),
        }
        loc = {"Pelvis": (0.04 * env, 0.20 * env, -0.06 * env)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)

    # 4. Death (45f): dramatic hit-spasm -> spiral drop -> wings splay limp -> neck & head collapse
    def dth_pose(t, f):
        if f == 1:
            apply_snapshot(arm, idle_snap)
            return
        e = kf_curve(t, [(0.0, 0), (0.14, -0.25), (0.58, 0.92), (0.78, 1.0), (1.0, 1.0)])
        c = smoothstep(t / 0.72)
        spasm = math.sin(math.pi * clamp01(t / 0.28))
        rot = {
            "Pelvis": (14 * spasm + 68 * c, 74 * c, -22 * c),
            "Chest": (-22 * spasm + 18 * c, 12 * c, -14 * c),
            "Neck1": (-28 * spasm + 26 * c, 16 * c, 20 * c),
            "Neck2": (-18 * spasm + 30 * c, 18 * c, 24 * c),
            "Head": (-14 * spasm + 22 * c, 28 * c, 18 * c),
            "Wing_L_Shoulder": (0, 38 * spasm - 42 * c, -24 * c),
            "Wing_R_Shoulder": (0, -38 * spasm + 48 * c, 28 * c),
            "Wing_L_Elbow": (0, 22 * spasm - 28 * c, 0),
            "Wing_R_Elbow": (0, -22 * spasm + 32 * c, 0),
            "Wing_L_Hand": (0, -24 * c, 0),
            "Wing_R_Hand": (0, 26 * c, 0),
            "Wing_L_Finger": (0, -28 * c, 0),
            "Wing_R_Finger": (0, 24 * c, 0),
            "Wing_L_Thumb": (18 * c, 0, 0),
            "Wing_R_Thumb": (-18 * c, 0, 0),
        }
        loc = {"Pelvis": (0, 0.14 * spasm, 0.10 * spasm - 0.34 * max(0.0, e))}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)

    atk = bake_action(arm, "Attack", 1, 31, atk_pose)
    skl = bake_action(arm, "Skill", 1, 43, skl_pose)
    hit = bake_action(arm, "Hit", 1, 17, hit_pose)
    dth = bake_action(arm, "Death", 1, 46, dth_pose)

    actions_map = {"Idle": idle_orig, "Fly": fly_orig, "Attack": atk, "Skill": skl, "Hit": hit, "Death": dth}
    export_model_fbx(arm, meshes, actions_map, mpath, mode="nla")

    # Polish Idle_Authored (180f, grounded, counter-balanced majestic winged breathing + head alertness)
    def ia_pose(t, g):
        w1 = per_sin(t, 1)
        w2 = per_sin(t, 2)
        w3 = per_sin(t, 3)
        rot = {
            "Pelvis": (g * 4.2 * w2, g * 3.8 * w1, g * 4.0 * w1),
            "Chest": (-g * 4.8 * w2, -g * 3.8 * w1, -g * 4.4 * w1),
            "Neck1": (g * 5.2 * w2, g * 4.0 * w1, g * 4.8 * w1),
            "Neck2": (-g * 5.4 * w2, -g * 4.0 * w1, -g * 5.0 * w1),
            "Head": (g * 5.0 * w3, g * 4.5 * w1, g * 5.4 * w1),
            "Wing_L_Shoulder": (0, g * 5.6 * w2, g * 3.8 * w1),
            "Wing_R_Shoulder": (0, -g * 5.6 * w2, -g * 3.8 * w1),
            "Wing_L_Elbow": (0, -g * 6.0 * w2, -g * 3.6 * w1),
            "Wing_R_Elbow": (0, g * 6.0 * w2, g * 3.6 * w1),
            "Wing_L_Hand": (0, g * 5.8 * w2, 0),
            "Wing_R_Hand": (0, -g * 5.8 * w2, 0),
            "Wing_L_Finger": (0, -g * 6.2 * w2, 0),
            "Wing_R_Finger": (0, g * 6.2 * w2, 0),
            "Wing_L_Thumb": (g * 5.5 * w2, 0, 0),
            "Wing_R_Thumb": (g * 5.5 * w2, 0, 0),
        }
        return rot, {}

    ia = build_auto_tuned_idle(arm, meshes, idle_snap, base_min_z, base_h, "Root", False, 1, 181, "Scene", ia_pose, 0.038, 0.079)
    export_idle_authored_fbx(arm, ia, 1, 181, ipath, fps)
    patch_idle_meta(imeta, 1, 181)


def author_jackpot_goblin():
    mid = "monster_jackpot_goblin"
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"

    arm, meshes = get_arm_and_meshes(mpath)
    fps = bpy.context.scene.render.fps
    idle_orig = find_action(arm, "Idle", meshes)
    run_orig = find_action(arm, "Run", meshes)
    assert idle_orig and run_orig, f"{mid}: missing Idle or Run"

    idle_snap = snapshot_pose(arm, idle_orig, int(round(idle_orig.frame_range[0])))
    _, base_min_z, base_max_z = eval_mesh_world_verts(meshes)
    base_h = base_max_z - base_min_z
    print(f"[{mid}] H={base_h:.3f} minZ={base_min_z:.3f} fps={fps} verts={total_mesh_verts(meshes)}")

    # Polish Hit (12f): snappy treasure-goblin flinch clutching backpack, seam 0
    def hit_pose(t, f):
        if f in (1, 13):
            apply_snapshot(arm, idle_snap)
            return
        env = kf_curve(t, [(0.0, 0), (0.22, 1.0), (0.50, 0.50), (1.0, 0)])
        rot = {
            "Hips": (-12 * env, 8 * env, -10 * env),
            "Spine": (-22 * env, 10 * env, -14 * env),
            "Chest": (-18 * env, 8 * env, -12 * env),
            "Head": (-26 * env, -16 * env, 18 * env),
            "Backpack": (16 * env, -10 * env, 8 * env),
            "Arm_L": (-34 * env, 12 * env, -16 * env),
            "Forearm_L": (-28 * env, 0, -22 * env),
            "Arm_R": (-38 * env, -14 * env, 18 * env),
            "Forearm_R": (-30 * env, 0, 24 * env),
            "Thigh_L": (10 * env, 0, 0),
            "Shin_L": (-14 * env, 0, 0),
            "Thigh_R": (8 * env, 0, 0),
            "Shin_R": (-10 * env, 0, 0),
        }
        loc = {"Hips": (0, 0.14 * env, -0.05 * env)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)

    # Polish Death (28f): dramatic stagger -> coin-sack spill roll -> face/side collapse
    def dth_pose(t, f):
        if f == 1:
            apply_snapshot(arm, idle_snap)
            return
        spasm = math.sin(math.pi * clamp01(t / 0.25))
        c = smoothstep(clamp01((t - 0.10) / 0.68))
        rot = {
            "Hips": (-18 * spasm + 74 * c, 64 * c, -18 * c),
            "Spine": (-20 * spasm + 22 * c, 12 * c, -16 * c),
            "Chest": (-16 * spasm + 18 * c, 14 * c, -14 * c),
            "Head": (-24 * spasm + 26 * c, -24 * c, 28 * c),
            "Backpack": (18 * spasm + 28 * c, -18 * c, 14 * c),
            "Arm_L": (-40 * spasm + 36 * c, -28 * c, -34 * c),
            "Forearm_L": (-26 * spasm - 30 * c, 0, -22 * c),
            "Arm_R": (-44 * spasm + 42 * c, 32 * c, 38 * c),
            "Forearm_R": (-24 * spasm - 28 * c, 0, 24 * c),
            "Thigh_L": (22 * spasm - 42 * c, 0, -18 * c),
            "Shin_L": (-16 * spasm + 52 * c, 0, 0),
            "Thigh_R": (16 * spasm - 34 * c, 0, 20 * c),
            "Shin_R": (-14 * spasm + 44 * c, 0, 0),
            "Foot_L": (20 * c, 0, 0),
            "Foot_R": (-18 * c, 0, 0),
        }
        loc = {"Hips": (0, 0.12 * spasm + 0.10 * c, 0.06 * spasm - 0.36 * c)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)

    hit = bake_action(arm, "Hit", 1, 13, hit_pose)
    dth = bake_action(arm, "Death", 1, 29, dth_pose)
    actions_map = {"Idle": idle_orig, "Run": run_orig, "Hit": hit, "Death": dth}
    export_model_fbx(arm, meshes, actions_map, mpath, mode="nla")

    # Brand-new 156f sneaky crouched treasure-goblin Idle_Authored (feet glued, counter-balanced 9+ bones >3 deg!)
    def ia_pose(t, g):
        w1 = per_sin(t, 1)
        w2 = per_sin(t, 2)
        w3 = per_sin(t, 3)
        twitch = (math.sin(2.0 * math.pi * 5 * t) ** 3) * math.sin(2.0 * math.pi * t)
        glance = per_sin(t, 1) * 0.7 + per_sin(t, 2) * 0.3
        # Counter-balanced spine/chest/head & twitching forearms keep total tip amp compact while every bone moves >3.5 deg!
        rot = {
            "Hips": (g * 3.8 * w2, g * 3.6 * w1, g * 4.2 * w1),
            "Spine": (-g * 4.8 * w2, -g * 3.6 * w1, -g * 5.0 * w1),
            "Chest": (g * 5.2 * w2, g * 3.8 * w1, g * 5.4 * w1),
            "Head": (-g * 4.6 * w3, g * 4.6 * w1, -g * 5.8 * glance),
            "Backpack": (g * 5.6 * w2, -g * 4.8 * w1, g * 5.2 * twitch),
            "Arm_L": (g * 6.5 * w2 + g * 4.0 * twitch, g * 4.2 * w1, -g * 4.5 * w2),
            "Forearm_L": (-g * 8.5 * w2 - g * 4.5 * twitch, 0, g * 5.6 * w3),
            "Arm_R": (-g * 6.2 * w2 - g * 4.0 * twitch, -g * 4.2 * w1, g * 4.5 * w2),
            "Forearm_R": (g * 8.2 * w2 + g * 4.5 * twitch, 0, -g * 5.6 * w3),
        }
        return rot, {}

    ia = build_auto_tuned_idle(arm, meshes, idle_snap, base_min_z, base_h, "Root", False, 1, 157, "Scene", ia_pose, 0.038, 0.079)
    export_idle_authored_fbx(arm, ia, 1, 157, ipath, fps)
    patch_idle_meta(imeta, 1, 157, create_guid=JACKPOT_GOBLIN_IDLE_GUID)


def author_mecha_quad(mid: str, idle_len: int, style: str):
    """Upgrade mecha_bee / mecha_flamingo / mecha_frog / mecha_raccoon:
    - Model FBX: lengthen & upgrade Attack(28f), Skill(32f), Hit(14f seam=0), Death(36f multi-bone collapse)
      keeping Walk 20f & Idle f0 exact, stripping stray _end/RootNode junk actions!
    - Idle_Authored: upgrade from 1-bone bobblehead to 7-9 active bones (>3 deg)!
    """
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"

    arm, meshes = load_model_from_head(mid)
    arm_obj_snap = capture_obj_transform(arm)
    fps = bpy.context.scene.render.fps
    idle_orig = find_action(arm, "Idle", meshes)
    walk_orig = find_action(arm, "Walk", meshes)
    assert idle_orig and walk_orig, f"{mid}: missing Idle or Walk"

    idle_snap = snapshot_pose(arm, idle_orig, int(round(idle_orig.frame_range[0])))
    _, base_min_z, base_max_z = eval_mesh_world_verts(meshes)
    base_h = base_max_z - base_min_z
    sample_lbs = make_lbs_sampler(arm, meshes, idle_snap, max_verts=1000, full_mesh=True)
    print(f"[{mid}] H={base_h:.3f} minZ={base_min_z:.3f} fps={fps} verts={total_mesh_verts(meshes)} style={style}")

    # Attack (28f): distinctive per-species mechanical strike returning cleanly to Idle f0
    def atk_pose(t, f):
        if f in (1, 29):
            apply_snapshot(arm, idle_snap)
            return
        if style == "bee":
            # Hover-sting thrust: pitch back then drive torso/head forward like a stinger dart!
            p = kf_curve(t, [(0.0, 0), (0.30, -18), (0.50, 28), (0.66, 20), (1.0, 0)])
            fwd = kf_curve(t, [(0.0, 0), (0.30, 0.14), (0.50, -0.28), (0.68, -0.10), (1.0, 0)])
            hop = kf_curve(t, [(0.0, 0), (0.30, 0.12), (0.52, 0.04), (1.0, 0)])
            rot = {
                "Body": (p * 0.7, 0, kf_curve(t, [(0.0, 0), (0.30, -10), (0.50, 12), (1.0, 0)])),
                "Torso": (p * 0.6, 0, 0),
                "Chest": (p * 0.7, 0, 0),
                "Neck": (p * 0.5, 0, 0),
                "Head": (p * 0.6, kf_curve(t, [(0.0, 0), (0.5, 14), (1.0, 0)]), 0),
                "UpperLeg.L": (-24 * kf_curve(t, [(0.0, 0), (0.3, 1), (0.52, -0.8), (1.0, 0)]), 0, 0),
                "UpperLeg.R": (-20 * kf_curve(t, [(0.0, 0), (0.3, 1), (0.52, -0.6), (1.0, 0)]), 0, 0),
                "LowerLeg.L": (26 * kf_curve(t, [(0.0, 0), (0.3, 1), (0.52, 0.4), (1.0, 0)]), 0, 0),
                "LowerLeg.R": (22 * kf_curve(t, [(0.0, 0), (0.3, 1), (0.52, 0.3), (1.0, 0)]), 0, 0),
            }
            loc = {"Body": (0, fwd, hop)}
        elif style == "flamingo":
            # Whip-neck beak snap + high kick strut
            p = kf_curve(t, [(0.0, 0), (0.32, -22), (0.52, 34), (0.68, 22), (1.0, 0)])
            leg_k = kf_curve(t, [(0.0, 0), (0.32, -20), (0.52, 48), (0.72, 14), (1.0, 0)])
            rot = {
                "Body": (p * 0.45, kf_curve(t, [(0.0, 0), (0.32, -12), (0.52, 14), (1.0, 0)]), 0),
                "Torso": (p * 0.55, 0, 0),
                "Chest": (p * 0.65, 0, 0),
                "Neck": (p * 0.85, 0, kf_curve(t, [(0.0, 0), (0.32, 12), (0.52, -14), (1.0, 0)])),
                "Head": (p * 0.70, 0, kf_curve(t, [(0.0, 0), (0.32, -10), (0.52, 10), (1.0, 0)])),
                "UpperLeg.R": (leg_k, 0, 0),
                "LowerLeg.R": (-leg_k * 0.85, 0, 0),
                "Foot.R": (leg_k * 0.4, 0, 0),
                "UpperLeg.L": (-12 * kf_curve(t, [(0.0, 0), (0.32, 1), (0.52, 0.5), (1.0, 0)]), 0, 0),
            }
            loc = {"Body": (0, kf_curve(t, [(0.0, 0), (0.32, 0.08), (0.52, -0.18), (1.0, 0)]), 0)}
        elif style == "frog":
            # Crouch-spring lunge slam!
            crouch = kf_curve(t, [(0.0, 0), (0.28, 1.0), (0.48, -0.6), (0.72, 0.25), (1.0, 0)])
            p = kf_curve(t, [(0.0, 0), (0.28, 18), (0.48, -22), (0.66, 26), (1.0, 0)])
            rot = {
                "Body": (p * 0.65, 0, 0),
                "Torso": (p * 0.5, 0, 0),
                "Chest": (p * 0.6, 0, 0),
                "Neck": (-p * 0.4, 0, 0),
                "Head": (p * 0.65, 0, 0),
                "UpperLeg.L": (-36 * crouch, 0, -10 * crouch),
                "UpperLeg.R": (-36 * crouch, 0, 10 * crouch),
                "LowerLeg.L": (42 * crouch, 0, 0),
                "LowerLeg.R": (42 * crouch, 0, 0),
            }
            loc = {"Body": (0, kf_curve(t, [(0.0, 0), (0.28, 0.12), (0.48, -0.26), (1.0, 0)]), 0.16 * max(0, -crouch) - 0.14 * max(0, crouch))}
        else:
            # Raccoon: mischievous windup -> spinning claw lunge
            tw = kf_curve(t, [(0.0, 0), (0.30, -28), (0.52, 34), (0.70, 12), (1.0, 0)])
            p = kf_curve(t, [(0.0, 0), (0.30, -14), (0.52, 26), (1.0, 0)])
            rot = {
                "Body": (p * 0.6, 0, tw * 0.55),
                "Torso": (p * 0.5, 0, tw * 0.6),
                "Chest": (p * 0.6, 0, tw * 0.7),
                "Neck": (p * 0.4, 0, -tw * 0.35),
                "Head": (p * 0.5, 14 * math.sin(math.pi * t), tw * 0.5),
                "UpperLeg.L": (24 * kf_curve(t, [(0.0, 0), (0.52, 1), (1.0, 0)]), 0, 0),
                "LowerLeg.L": (-26 * kf_curve(t, [(0.0, 0), (0.52, 1), (1.0, 0)]), 0, 0),
                "UpperLeg.R": (-18 * kf_curve(t, [(0.0, 0), (0.52, 1), (1.0, 0)]), 0, 0),
                "LowerLeg.R": (20 * kf_curve(t, [(0.0, 0), (0.52, 1), (1.0, 0)]), 0, 0),
            }
            loc = {"Body": (0, kf_curve(t, [(0.0, 0), (0.30, 0.12), (0.52, -0.22), (1.0, 0)]), 0)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "Body", min_z_floor=base_min_z - 0.02)

    # Skill (32f): overdrive servo charge -> explosive shockwave/spin release -> settle
    def skl_pose(t, f):
        if f in (1, 33):
            apply_snapshot(arm, idle_snap)
            return
        charge = kf_curve(t, [(0.0, 0), (0.32, 1.0), (0.48, -0.35), (0.72, 0.85), (1.0, 0)])
        pulse = math.sin(2.0 * math.pi * 2 * t) * math.sin(math.pi * t)
        yaw = kf_curve(t, [(0.0, 0), (0.28, -26), (0.52, 32), (0.76, -18), (1.0, 0)])
        lift = kf_curve(t, [(0.0, 0), (0.32, -0.10), (0.50, 0.24), (0.76, 0.04), (1.0, 0)])
        rot = {
            "Body": (20 * charge, 10 * pulse, yaw * 0.5),
            "Torso": (-24 * charge, 12 * pulse, yaw * 0.6),
            "Chest": (-20 * charge, -10 * pulse, yaw * 0.7),
            "Neck": (26 * charge, 10 * pulse, -yaw * 0.4),
            "Head": (24 * charge, 16 * pulse, yaw * 0.8),
            "UpperLeg.L": (-28 * max(0, charge) + 22 * max(0, -charge), 0, -10 * charge),
            "UpperLeg.R": (-28 * max(0, charge) + 22 * max(0, -charge), 0, 10 * charge),
            "LowerLeg.L": (32 * max(0, charge), 0, 0),
            "LowerLeg.R": (32 * max(0, charge), 0, 0),
            "Foot.L": (-14 * charge, 0, 0),
            "Foot.R": (-14 * charge, 0, 0),
        }
        loc = {"Body": (0, 0, lift)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "Body", min_z_floor=base_min_z - 0.02)

    # Hit (14f): crisp mechanical jolt recoil, exact seam 0
    def hit_pose(t, f):
        if f in (1, 15):
            apply_snapshot(arm, idle_snap)
            return
        env = kf_curve(t, [(0.0, 0), (0.22, 1.0), (0.52, 0.45), (1.0, 0)])
        rot = {
            "Body": (-16 * env, 12 * env, -10 * env),
            "Torso": (-18 * env, 10 * env, -8 * env),
            "Chest": (-20 * env, -12 * env, 10 * env),
            "Neck": (-22 * env, 10 * env, 14 * env),
            "Head": (-24 * env, -16 * env, 16 * env),
            "UpperLeg.L": (14 * env, 0, -8 * env),
            "UpperLeg.R": (12 * env, 0, 8 * env),
            "LowerLeg.L": (-18 * env, 0, 0),
            "LowerLeg.R": (-16 * env, 0, 0),
        }
        loc = {"Body": (0, 0.14 * env, -0.04 * env)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "Body", min_z_floor=base_min_z - 0.02)

    # Death (36f): short-circuit jitter -> hydraulic power-down kneel -> low forward collapse grounded (no IK foot dip)!
    def dth_pose(t, f):
        if f == 1:
            apply_snapshot(arm, idle_snap)
            return
        jit = math.sin(2.0 * math.pi * 6 * t) * math.sin(math.pi * clamp01(t / 0.30))
        c = smoothstep(clamp01((t - 0.14) / 0.68))
        rot = {
            "Body": (72 * c + 10 * jit, 6 * c, -10 * c + 8 * jit),
            "Torso": (22 * c - 12 * jit, 4 * c, -8 * c),
            "Chest": (20 * c + 14 * jit, 4 * c, -8 * c),
            "Neck": (24 * c - 16 * jit, 8 * c, 12 * c),
            "Head": (28 * c + 18 * jit, -12 * c, 14 * c),
            "UpperLeg.L": (-52 * c, 0, -18 * c),
            "UpperLeg.R": (-48 * c, 0, 18 * c),
            "LowerLeg.L": (58 * c, 0, 0),
            "LowerLeg.R": (54 * c, 0, 0),
        }
        loc = {"Body": (0, 0.08 * c, -0.45 * c)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "Body", target_min_z=max(0.0, base_min_z))

    atk = bake_action(arm, "Attack", 1, 29, atk_pose)
    skl = bake_action(arm, "Skill", 1, 33, skl_pose)
    hit = bake_action(arm, "Hit", 1, 15, hit_pose)
    dth = bake_action(arm, "Death", 1, 37, dth_pose)
    actions_map = {"Idle": idle_orig, "Walk": walk_orig, "Attack": atk, "Skill": skl, "Hit": hit, "Death": dth}
    export_model_fbx(arm, meshes, actions_map, mpath, mode="nla", arm_obj_snap=arm_obj_snap, src_obj_act=idle_orig)
    # Idle_Authored_monster_mecha_* are outside fix-grp-a1 ownership; leave untouched.
    return

    # Idle_Authored: counter-balanced 7-9 active bones >3 deg while keeping tip amp compact (~5-7%H)
    def ia_pose(t, g):
        w1 = per_sin(t, 1)
        w2 = per_sin(t, 2)
        w3 = per_sin(t, 3)
        rot = {
            "Body": (g * 4.6 * w2, g * 4.2 * w1, g * 5.2 * w1),
            "Torso": (-g * 5.4 * w2, -g * 4.2 * w1, -g * 5.6 * w1),
            "Chest": (g * 5.8 * w2, g * 4.4 * w1, g * 5.8 * w1),
            "Neck": (-g * 6.2 * w2, -g * 4.6 * w1, -g * 6.0 * w1),
            "Head": (g * 6.0 * w3, g * 4.8 * w1, g * 6.4 * w1),
            "UpperLeg.L": (g * 5.4 * w2, 0, g * 4.0 * w1),
            "UpperLeg.R": (g * 5.4 * w2, 0, -g * 4.0 * w1),
            "LowerLeg.L": (-g * 5.8 * w2, 0, 0),
            "LowerLeg.R": (-g * 5.8 * w2, 0, 0),
        }
        return rot, {}

    ia = build_auto_tuned_idle(arm, meshes, idle_snap, base_min_z, base_h, "Body", False, 1, idle_len + 1, "Scene", ia_pose, 0.038, 0.079)
    export_idle_authored_fbx(arm, ia, 1, idle_len + 1, ipath, fps)
    patch_idle_meta(imeta, 1, idle_len + 1)


def author_abyssal_eye():
    mid = "monster_abyssal_eye"
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"

    arm, meshes = load_model_from_head(mid)
    arm_obj_snap = capture_obj_transform(arm)
    fps = bpy.context.scene.render.fps
    idle_orig = find_action(arm, "Idle", meshes)
    walk_orig = find_action(arm, "Walk", meshes)
    atk_orig = find_action(arm, "Attack", meshes)
    assert idle_orig and walk_orig and atk_orig, f"{mid}: missing base clip"

    idle_snap = snapshot_pose(arm, idle_orig, int(round(idle_orig.frame_range[0])))
    _, base_min_z, base_max_z = eval_mesh_world_verts(meshes)
    base_h = base_max_z - base_min_z
    sample_lbs = make_lbs_sampler(arm, meshes, idle_snap, full_mesh=True)
    print(f"[{mid}] H={base_h:.3f} minZ={base_min_z:.3f} fps={fps} verts={total_mesh_verts(meshes)}")

    # Exact frame counts matching .meta: Attack 25, Skill 31, Hit 15, Death 27
    # Fix Skill 229 deg spin snap -> fierce 31f multi-bone abyssal laser-glare charge & flare returning to Idle f0!
    def skl_pose(t, f):
        if f in (1, 32):
            apply_snapshot(arm, idle_snap)
            return
        charge = kf_curve(t, [(0.0, 0), (0.30, 1.0), (0.48, -0.45), (0.72, 0.65), (1.0, 0)])
        sweep = kf_curve(t, [(0.0, 0), (0.32, -18), (0.56, 22), (0.78, -10), (1.0, 0)])
        flare = kf_curve(t, [(0.0, 0), (0.30, -24), (0.48, 52), (0.70, 34), (1.0, 0)])
        trem = math.sin(2.0 * math.pi * 5 * t) * math.sin(math.pi * t)
        rot = {
            "EyeRoot": (18 * charge + 6 * trem, 10 * trem, sweep),
            "Bone": (22 * charge, 8 * trem, sweep * 0.4),
            "Bone.002": (-22 * charge, -8 * trem, sweep * 0.4),
            "Bone.004": (-18 * charge, 0, -sweep * 0.3),
            "Bone.006": (flare, -flare * 0.4, 24 * charge),
            "Bone.008": (flare, flare * 0.4, -24 * charge),
            "Bone.010": (-flare, -flare * 0.4, -24 * charge),
            "Bone.012": (-flare, flare * 0.4, 24 * charge),
        }
        loc = {"EyeRoot": (0, 0.14 * charge, 0.16 * max(0, -charge) + 0.08 * charge)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "EyeRoot", min_z_floor=0.16)

    # Hit (15f): sharp multi-bone blink & tentacle curl recoil, seam 0
    def hit_pose(t, f):
        if f in (1, 16):
            apply_snapshot(arm, idle_snap)
            return
        env = kf_curve(t, [(0.0, 0), (0.20, 1.0), (0.50, 0.48), (1.0, 0)])
        rot = {
            "EyeRoot": (-26 * env, 16 * env, -18 * env),
            "Bone": (-32 * env, 0, 14 * env),
            "Bone.002": (30 * env, 0, -14 * env),
            "Bone.004": (24 * env, 0, 10 * env),
            "Bone.006": (-36 * env, 22 * env, 0),
            "Bone.008": (-36 * env, -22 * env, 0),
            "Bone.010": (34 * env, 20 * env, 0),
            "Bone.012": (34 * env, -20 * env, 0),
        }
        loc = {"EyeRoot": (0, 0.22 * env, -0.06 * env)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "EyeRoot", min_z_floor=0.20)

    # Death (27f): multi-bone shudder -> eyelids shut -> tentacles splay & settle gently ON the floor
    def dth_pose(t, f):
        if f == 1:
            apply_snapshot(arm, idle_snap)
            return
        jit = math.sin(2.0 * math.pi * 5 * t) * math.sin(math.pi * clamp01(t / 0.30))
        c = smoothstep(clamp01((t - 0.10) / 0.72))
        rot = {
            "EyeRoot": (82 * c - 14 * jit, 64 * c, -30 * c + 10 * jit),
            "Bone": (38 * c + 12 * jit, 0, 12 * c),
            "Bone.002": (-38 * c - 12 * jit, 0, -12 * c),
            "Bone.004": (30 * c, 0, -18 * c),
            "Bone.006": (52 * c, -28 * c, 24 * c),
            "Bone.008": (50 * c, 32 * c, -24 * c),
            "Bone.010": (-48 * c, -30 * c, -22 * c),
            "Bone.012": (-52 * c, 28 * c, 22 * c),
        }
        loc = {"EyeRoot": (0, 0.10 * c, -0.40 * c)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        target_z = base_min_z * (1.0 - c) + 0.015 * c
        clamp_lbs_z(arm, sample_lbs, "EyeRoot", target_min_z=target_z)

    skl = bake_action(arm, "Skill", 1, 32, skl_pose)
    hit = bake_action(arm, "Hit", 1, 16, hit_pose)
    dth = bake_action(arm, "Death", 1, 28, dth_pose)
    actions_map = {"Idle": idle_orig, "Walk": walk_orig, "Attack": atk_orig, "Skill": skl, "Hit": hit, "Death": dth}
    export_model_fbx(arm, meshes, actions_map, mpath, mode="nla", arm_obj_snap=arm_obj_snap, src_obj_act=idle_orig)
    # Idle_Authored_monster_abyssal_eye is outside fix-grp-a1 ownership; leave untouched.
    return

    # Polish Idle_Authored (156f, hovering, all 8 bones breathing/scanning organically)
    def ia_pose(t, g):
        w1 = per_sin(t, 1)
        w2 = per_sin(t, 2)
        w3 = per_sin(t, 3)
        rot = {
            "EyeRoot": (g * 5.0 * w2, g * 4.0 * w1, g * 7.5 * w1),
            "Bone": (g * 6.5 * w3, 0, g * 3.8 * w1),
            "Bone.002": (-g * 6.2 * w3, 0, -g * 3.8 * w1),
            "Bone.004": (g * 4.5 * w2, 0, g * 4.0 * w1),
            "Bone.006": (g * 9.5 * w2, g * 5.0 * w1, g * 4.5 * w3),
            "Bone.008": (g * 9.5 * per_sin(t, 2, 0.3), -g * 5.0 * w1, -g * 4.5 * w3),
            "Bone.010": (-g * 9.0 * per_sin(t, 2, 0.6), g * 5.2 * w1, -g * 4.5 * w3),
            "Bone.012": (-g * 9.0 * per_sin(t, 2, 0.9), -g * 5.2 * w1, g * 4.5 * w3),
        }
        loc = {"EyeRoot": (0, 0, g * 0.03 * w2)}
        return rot, loc

    ia = build_auto_tuned_idle(arm, meshes, idle_snap, base_min_z, base_h, "EyeRoot", True, 1, 157, "Scene", ia_pose, 0.032, 0.078)
    export_idle_authored_fbx(arm, ia, 1, 157, ipath, fps)
    patch_idle_meta(imeta, 1, 157)


def author_abyssal_paladin():
    mid = "monster_abyssal_paladin"
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"

    arm, meshes = load_model_from_head(mid)
    arm_obj_snap = capture_obj_transform(arm)
    fps = bpy.context.scene.render.fps
    idle_orig = find_action(arm, "Idle", meshes)
    walk_orig = find_action(arm, "Walk", meshes)
    assert idle_orig and walk_orig, f"{mid}: missing Idle or Walk"

    idle_snap = snapshot_pose(arm, idle_orig, int(round(idle_orig.frame_range[0])))
    _, base_min_z, base_max_z = eval_mesh_world_verts(meshes)
    base_h = base_max_z - base_min_z
    sample_lbs = make_lbs_sampler(arm, meshes, idle_snap, max_verts=1200)
    print(f"[{mid}] H={base_h:.3f} minZ={base_min_z:.3f} fps={fps} verts={total_mesh_verts(meshes)}")

    # Exact frame counts matching .meta: Attack 27, Skill 35, Hit 15, Death 29
    # 1. Attack (27f): heavy double-claw/arm cleave + wing flare + jaw roar + torso twist
    def atk_pose(t, f):
        if f in (1, 28):
            apply_snapshot(arm, idle_snap)
            return
        wind = kf_curve(t, [(0.0, 0), (0.30, 1.0), (0.50, -1.0), (0.68, -0.55), (1.0, 0)])
        slsh = kf_curve(t, [(0.0, 0), (0.30, -0.5), (0.50, 1.0), (0.72, 0.35), (1.0, 0)])
        rot = {
            "base.hip": (10 * slsh, 0, -16 * wind),
            "abdomen1": (-10 * wind, 0, -14 * wind),
            "abdomen2": (-12 * wind, 0, -14 * wind),
            "chest": (-18 * wind, 0, -22 * wind),
            "neck1": (-12 * wind, 0, 10 * wind),
            "head": (-14 * wind, 0, 16 * wind),
            "jaw": (28 * max(0, slsh) + 12 * abs(wind), 0, 0),
            "l.shoulder": (-16 * wind, 0, -14 * slsh),
            "l.bicep": (-48 * wind, 18 * slsh, -22 * wind),
            "l.forearm": (-32 * wind, 0, -18 * slsh),
            "l.hand": (-18 * wind, 0, 0),
            "r.shoulder": (-18 * wind, 0, 16 * slsh),
            "r.bicep": (-56 * wind, -22 * slsh, 26 * wind),
            "r.forearm": (-36 * wind, 0, 22 * slsh),
            "r.hand": (-22 * wind, 0, 0),
            "l.clawbicep": (-44 * wind, 16 * slsh, -24 * slsh),
            "l.clawforearm": (-28 * wind, 0, -18 * slsh),
            "r.clawbicep": (-52 * wind, -18 * slsh, 26 * slsh),
            "r.clawforearm": (-30 * wind, 0, 20 * slsh),
            "l.wing1": (0, -28 * wind, -24 * slsh),
            "l.wing2": (0, -20 * wind, 0),
            "r.wing1": (0, 28 * wind, 24 * slsh),
            "r.wing2": (0, 20 * wind, 0),
            "l.thigh": (-14 * slsh, 0, 0),
            "l.shin": (18 * max(0, slsh), 0, 0),
            "r.thigh": (12 * slsh, 0, 0),
        }
        loc = {"base.hip": (0, 0.14 * wind - 0.18 * max(0, slsh), -0.06 * max(0, slsh))}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "base.hip", min_z_floor=base_min_z - 0.02)

    # 2. Skill (35f): Abyssal Ascend — wings spread huge, arms/claws raised to sky, jaw roar, crushing slam!
    def skl_pose(t, f):
        if f in (1, 36):
            apply_snapshot(arm, idle_snap)
            return
        up = kf_curve(t, [(0.0, 0), (0.34, 1.0), (0.56, -0.85), (0.76, -0.45), (1.0, 0)])
        wing = kf_curve(t, [(0.0, 0), (0.34, 1.0), (0.56, -0.55), (0.78, 0.2), (1.0, 0)])
        rot = {
            "base.hip": (-14 * up, 0, 0),
            "abdomen1": (-16 * up, 0, 0),
            "abdomen2": (-18 * up, 0, 0),
            "chest": (-22 * up, 0, 0),
            "neck1": (-16 * up, 0, 0),
            "head": (-22 * up, 0, 0),
            "jaw": (38 * abs(up), 0, 0),
            "l.bicep": (-68 * up, 0, -28 * wing),
            "l.forearm": (-34 * up, 0, -16 * wing),
            "r.bicep": (-68 * up, 0, 28 * wing),
            "r.forearm": (-34 * up, 0, 16 * wing),
            "l.clawbicep": (-62 * up, 0, -34 * wing),
            "l.clawforearm": (-28 * up, 0, -20 * wing),
            "r.clawbicep": (-62 * up, 0, 34 * wing),
            "r.clawforearm": (-28 * up, 0, 20 * wing),
            "l.wing1": (0, 46 * wing, -26 * wing),
            "l.wing2": (0, 32 * wing, 0),
            "r.wing1": (0, -46 * wing, 26 * wing),
            "r.wing2": (0, -32 * wing, 0),
            "l.thigh": (-20 * max(0, -up), 0, 0),
            "l.shin": (26 * max(0, -up), 0, 0),
            "r.thigh": (-20 * max(0, -up), 0, 0),
            "r.shin": (26 * max(0, -up), 0, 0),
        }
        loc = {"base.hip": (0, 0.12 * up, 0.22 * max(0, up) - 0.18 * max(0, -up))}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "base.hip", min_z_floor=base_min_z - 0.02)

    # 3. Hit (15f): crisp full-upper-body + wing + claw recoil, seam 0
    def hit_pose(t, f):
        if f in (1, 16):
            apply_snapshot(arm, idle_snap)
            return
        env = kf_curve(t, [(0.0, 0), (0.20, 1.0), (0.50, 0.45), (1.0, 0)])
        rot = {
            "base.hip": (-10 * env, 8 * env, -8 * env),
            "abdomen1": (-12 * env, 0, -8 * env),
            "abdomen2": (-14 * env, 0, -10 * env),
            "chest": (-20 * env, 8 * env, -14 * env),
            "neck1": (-16 * env, 0, 10 * env),
            "head": (-22 * env, -14 * env, 14 * env),
            "jaw": (24 * env, 0, 0),
            "l.bicep": (-22 * env, 0, -18 * env),
            "r.bicep": (-26 * env, 0, 20 * env),
            "l.clawbicep": (-28 * env, 0, -24 * env),
            "r.clawbicep": (-28 * env, 0, 24 * env),
            "l.wing1": (0, -24 * env, 0),
            "r.wing1": (0, 24 * env, 0),
            "l.thigh": (12 * env, 0, 0),
            "r.thigh": (10 * env, 0, 0),
        }
        loc = {"base.hip": (0, 0.16 * env, -0.05 * env)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "base.hip", min_z_floor=base_min_z - 0.02)

    # 4. Death (29f): knees buckle, wings fold/drape, arms/claws crash down, grounded collapse ON floor
    def dth_pose(t, f):
        if f == 1:
            apply_snapshot(arm, idle_snap)
            return
        spasm = math.sin(math.pi * clamp01(t / 0.24))
        c = smoothstep(clamp01((t - 0.10) / 0.72))
        rot = {
            "base.hip": (82 * c - 14 * spasm, 48 * c, -18 * c),
            "abdomen1": (16 * c - 12 * spasm, 0, -10 * c),
            "abdomen2": (18 * c - 14 * spasm, 0, -12 * c),
            "chest": (20 * c - 18 * spasm, 10 * c, -14 * c),
            "neck1": (18 * c - 16 * spasm, 0, 14 * c),
            "head": (22 * c - 18 * spasm, -18 * c, 20 * c),
            "jaw": (32 * c, 0, 0),
            "l.bicep": (34 * c - 30 * spasm, 0, -32 * c),
            "l.forearm": (28 * c, 0, -18 * c),
            "r.bicep": (42 * c - 32 * spasm, 0, 34 * c),
            "r.forearm": (30 * c, 0, 20 * c),
            "l.clawbicep": (38 * c, 0, -36 * c),
            "l.clawforearm": (26 * c, 0, 0),
            "r.clawbicep": (40 * c, 0, 36 * c),
            "r.clawforearm": (28 * c, 0, 0),
            "l.wing1": (0, -48 * c + 24 * spasm, -22 * c),
            "l.wing2": (0, -34 * c, 0),
            "r.wing1": (0, 48 * c - 24 * spasm, 22 * c),
            "r.wing2": (0, 34 * c, 0),
            "l.thigh": (-38 * c, 0, -16 * c),
            "l.shin": (48 * c, 0, 0),
            "r.thigh": (-34 * c, 0, 18 * c),
            "r.shin": (44 * c, 0, 0),
        }
        loc = {"base.hip": (0, 0.14 * c, -0.50 * c)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "base.hip", target_min_z=max(0.0, base_min_z))

    atk = bake_action(arm, "Attack", 1, 28, atk_pose)
    skl = bake_action(arm, "Skill", 1, 36, skl_pose)
    hit = bake_action(arm, "Hit", 1, 16, hit_pose)
    dth = bake_action(arm, "Death", 1, 30, dth_pose)
    actions_map = {"Idle": idle_orig, "Walk": walk_orig, "Attack": atk, "Skill": skl, "Hit": hit, "Death": dth}
    export_model_fbx(arm, meshes, actions_map, mpath, mode="nla", arm_obj_snap=arm_obj_snap, src_obj_act=idle_orig)

    # Polish Idle_Authored (228f, imposing grounded warlord idle with 10+ counter-balanced active bones >3 deg)
    # Tightly counter-balanced pairs keep tip amp < 8%H while proximal/limb bones move 3.5-6 deg!
    def ia_pose(t, g):
        w1 = per_sin(t, 1)
        w2 = per_sin(t, 2)
        w3 = per_sin(t, 3)
        rot = {
            "abdomen1": (g * 5.2 * w2, 0, g * 4.4 * w1),
            "abdomen2": (-g * 6.0 * w2, 0, -g * 5.0 * w1),
            "chest": (g * 4.6 * w2, 0, g * 4.0 * w1),
            "neck1": (-g * 5.2 * w2, 0, -g * 4.4 * w1),
            "head": (g * 4.0 * w3, g * 3.4 * w1, g * 3.8 * w1),
            "jaw": (g * 9.5 * w2, 0, 0),
            "l.bicep": (g * 7.8 * w2, 0, -g * 5.2 * w1),
            "l.forearm": (-g * 9.2 * w2, 0, g * 5.4 * w1),
            "r.bicep": (g * 7.8 * w2, 0, g * 5.2 * w1),
            "r.forearm": (-g * 9.2 * w2, 0, -g * 5.4 * w1),
            "l.clawbicep": (g * 8.2 * w2, 0, -g * 5.5 * w1),
            "l.clawforearm": (-g * 9.6 * w2, 0, g * 5.5 * w1),
            "r.clawbicep": (g * 8.2 * w2, 0, g * 5.5 * w1),
            "r.clawforearm": (-g * 9.6 * w2, 0, -g * 5.5 * w1),
            "l.wing1": (0, g * 4.2 * w2, -g * 2.6 * w1),
            "l.wing2": (0, -g * 5.0 * w2, g * 2.8 * w1),
            "r.wing1": (0, -g * 4.2 * w2, g * 2.6 * w1),
            "r.wing2": (0, g * 5.0 * w2, -g * 2.8 * w1),
        }
        return rot, {}

    restore_obj_transform(arm, arm_obj_snap)
    ia = build_auto_tuned_idle(arm, meshes, idle_snap, base_min_z, base_h, "base.hip", False, 1, 229, "Scene", ia_pose, 0.045, 0.080)
    copy_obj_fcurves(idle_orig, ia, 1, 229)
    export_idle_authored_fbx(arm, ia, 1, 229, ipath, fps)
    patch_idle_meta(imeta, 1, 229)


def author_mechanical_dragon():
    mid = "monster_mechanical_dragon"
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"

    arm, meshes = load_model_from_head(mid)
    arm_obj_snap = capture_obj_transform(arm)
    fps = bpy.context.scene.render.fps
    idle_orig = find_action(arm, "Idle", meshes)
    walk_orig = find_action(arm, "Walk", meshes)
    atk_orig = find_action(arm, "Attack", meshes)
    skl_orig = find_action(arm, "Skill", meshes)
    assert idle_orig and walk_orig and atk_orig and skl_orig, f"{mid}: missing base clip"

    idle_snap = snapshot_pose(arm, idle_orig, int(round(idle_orig.frame_range[0])))
    _, base_min_z, base_max_z = eval_mesh_world_verts(meshes)
    base_h = base_max_z - base_min_z
    print(f"[{mid}] H={base_h:.3f} minZ={base_min_z:.3f} fps={fps} verts={total_mesh_verts(meshes)} bones={len(arm.data.bones)}")
    # Models/Monsters/monster_mechanical_dragon.fbx is outside fix-grp-a1 ownership; rebuild Idle_Authored only.

    # Rebuild Idle_Authored from LIVE 26-bone model (counter-balanced 10+ bones >3 deg, amp <8.1%H!)
    def ia_pose(t, g):
        w1 = per_sin(t, 1)
        w2 = per_sin(t, 2)
        rot = {
            "Torso": (g * 5.2 * w2, 0, g * 4.4 * w1),
            "Chest": (-g * 6.0 * w2, 0, -g * 5.0 * w1),
            "Neck_1": (g * 7.8 * per_sin(t, 2, 0.0), 0, g * 6.4 * w1),
            "Head_1": (-g * 8.6 * per_sin(t, 2, 0.0), 0, -g * 7.0 * w1),
            "Neck_2": (g * 7.8 * per_sin(t, 2, 0.6), 0, -g * 6.4 * w1),
            "Head_2": (-g * 8.6 * per_sin(t, 2, 0.6), 0, g * 7.0 * w1),
            "Neck_3": (g * 7.8 * per_sin(t, 2, 1.2), 0, g * 6.4 * per_sin(t, 1, 0.4)),
            "Head_3": (-g * 8.6 * per_sin(t, 2, 1.2), 0, -g * 7.0 * per_sin(t, 1, 0.4)),
            "Neck_4": (g * 7.8 * per_sin(t, 2, 1.8), 0, -g * 6.4 * per_sin(t, 1, 0.8)),
            "Head_4": (-g * 8.6 * per_sin(t, 2, 1.8), 0, g * 7.0 * per_sin(t, 1, 0.8)),
            "Tail_1": (g * 6.8 * w2, 0, g * 6.2 * w1),
            "Tail_2": (-g * 8.2 * w2, 0, -g * 7.4 * w1),
            "Tail_3": (g * 7.6 * w2, 0, g * 6.8 * w1),
        }
        return rot, {}

    restore_obj_transform(arm, arm_obj_snap)
    ia = build_auto_tuned_idle(arm, meshes, idle_snap, base_min_z, base_h, "Root", False, 1, 217, "Scene", ia_pose, 0.048, 0.080)
    export_idle_authored_fbx(arm, ia, 1, 217, ipath, fps)
    patch_idle_meta(imeta, 1, 217)


def author_carnivore_plant():
    mid = "monster_carnivore_plant"
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"

    arm, meshes = load_model_from_head(mid)
    arm_obj_snap = capture_obj_transform(arm)
    fps = bpy.context.scene.render.fps
    idle_orig = find_action(arm, "Idle", meshes)
    walk_orig = find_action(arm, "Walk", meshes)
    atk_orig = find_action(arm, "Attack", meshes)
    skl_orig = find_action(arm, "Skill", meshes)
    assert idle_orig and walk_orig and atk_orig and skl_orig, f"{mid}: missing base clip"

    idle_snap = snapshot_pose(arm, idle_orig, int(round(idle_orig.frame_range[0])))
    _, base_min_z, base_max_z = eval_mesh_world_verts(meshes)
    base_h = base_max_z - base_min_z
    sample_lbs = make_lbs_sampler(arm, meshes, idle_snap, full_mesh=True)
    print(f"[{mid}] H={base_h:.3f} minZ={base_min_z:.3f} fps={fps} verts={total_mesh_verts(meshes)} bones={len(arm.data.bones)}")

    # Polish Hit (15f): jaws snap shut, bulb recoils, leaves flinch, 17m vines whip HORIZONTALLY (zero vertical dive!).
    def hit_pose(t, f):
        if f in (1, 16):
            apply_snapshot(arm, idle_snap)
            return
        env = kf_curve(t, [(0.0, 0), (0.20, 1.0), (0.48, 0.50), (1.0, 0)])
        rot = {
            "Stem_Base": (-12 * env, 8 * env, -8 * env),
            "Bulb": (-18 * env, 10 * env, -12 * env),
            "Jaw_A": (-24 * env, 0, 0),
            "Jaw_B": (24 * env, 0, 0),
            "Leaf_1_1": (-16 * env, 0, 0),
            "Leaf_1_2": (-14 * env, 0, 0),
            "Leaf_2_1": (0, -16 * env, 0),
            "Leaf_2_2": (0, -14 * env, 0),
            "Leaf_3_1": (0, 16 * env, 0),
            "Leaf_3_2": (0, 14 * env, 0),
        }
        # Horizontal Z-yaw serpentine wave ONLY — prevents 17m vines from diving underground or spiking skyward!
        for v in (1, 2, 3):
            for s in range(1, 7):
                alt = 1.0 if s % 2 else -1.0
                rot[f"Vine_{v}_{s}"] = (0.0, 0.0, 6.0 * env * alt)
        apply_bone_world_deltas(arm, idle_snap, rot)
        clamp_lbs_z(arm, sample_lbs, "Root", min_z_floor=base_min_z - 0.03)

    # Polish Death (45f): wilt & droop — Root stays flat on floor (Z~0), Bulb/Jaws/Leaves droop gently, vines coil flat!
    def dth_pose(t, f):
        if f == 1:
            apply_snapshot(arm, idle_snap)
            return
        spasm = math.sin(math.pi * clamp01(t / 0.25))
        c = smoothstep(clamp01((t - 0.08) / 0.78))
        rot = {
            "Stem_Base": (14 * c - 6 * spasm, 6 * c, -8 * c),
            "Bulb": (22 * c - 10 * spasm, 10 * c, -10 * c),
            "Jaw_A": (26 * c - 14 * spasm, 0, 0),
            "Jaw_B": (-26 * c + 14 * spasm, 0, 0),
            "Leaf_1_1": (-22 * c, 0, 0),
            "Leaf_1_2": (-18 * c, 0, 0),
            "Leaf_2_1": (12 * c, -18 * c, 0),
            "Leaf_2_2": (10 * c, -16 * c, 0),
            "Leaf_3_1": (12 * c, 18 * c, 0),
            "Leaf_3_2": (10 * c, 16 * c, 0),
        }
        # Horizontal Z-yaw serpentine coil ONLY — keeps all 17m vines hugging the floor!
        for v in (1, 2, 3):
            for s in range(1, 7):
                alt = 1.0 if s % 2 else -1.0
                rot[f"Vine_{v}_{s}"] = (0.0, 0.0, 8.5 * c * alt)
        apply_bone_world_deltas(arm, idle_snap, rot)
        clamp_lbs_z(arm, sample_lbs, "Root", min_z_floor=base_min_z - 0.02)

    hit = bake_action(arm, "Hit", 1, 16, hit_pose)
    dth = bake_action(arm, "Death", 1, 46, dth_pose)
    actions_map = {"Idle": idle_orig, "Walk": walk_orig, "Attack": atk_orig, "Skill": skl_orig, "Hit": hit, "Death": dth}
    export_model_fbx(arm, meshes, actions_map, mpath, mode="nla", arm_obj_snap=arm_obj_snap, src_obj_act=idle_orig)

    # Idle_Authored: 21+/29 moving bones >3 deg (all 18 vine bones via AXIAL roll + Bulb + Jaw_A + Jaw_B)
    # Full-mesh grounding pins exact minZ to base_min_z on every frame (|ft| < 0.25%H, well below 0.35%H)!
    def ia_pose(t, g):
        w1 = per_sin(t, 1)
        w2 = per_sin(t, 2)
        rot = {
            "Stem_Base": (0.0, 0.0, g * 1.4 * w1),
            "Bulb": (g * 4.2 * w2, 0.0, 0.0),
            "Jaw_A": (-g * 4.4 * w2, 0.0, 0.0),
            "Jaw_B": (-g * 4.4 * w2, 0.0, 0.0),
            "Leaf_1_1": (g * 1.6 * w2, 0.0, 0.0),
            "Leaf_1_2": (-g * 1.8 * w2, 0.0, 0.0),
            "Leaf_2_1": (0.0, g * 1.6 * w2, 0.0),
            "Leaf_2_2": (0.0, -g * 1.8 * w2, 0.0),
            "Leaf_3_1": (0.0, -g * 1.6 * w2, 0.0),
            "Leaf_3_2": (0.0, g * 1.8 * w2, 0.0),
        }
        # Axial roll around each vine's own axis (X for Vine_1/2, Y for Vine_3) gives tiny 0.43m lever arm -> mb3>=21!
        for v in (1, 2, 3):
            ph0 = (v - 1) * 0.85
            for s in range(1, 7):
                alt = 1.0 if (s % 2 == 1) else -1.0
                ph = ph0 + ((s - 1) // 2) * 0.55
                wv = per_sin(t, 2, ph)
                if v in (1, 2):
                    rot[f"Vine_{v}_{s}"] = (g * 2.05 * alt * wv, 0.0, 0.0)
                else:
                    rot[f"Vine_{v}_{s}"] = (0.0, g * 2.05 * alt * wv, 0.0)
        return rot, {}

    restore_obj_transform(arm, arm_obj_snap)
    # Plant is rooted on the floor: keep Root stationary at Z=0 (hover=True skips auto-shifting Root down!).
    ia = build_auto_tuned_idle(arm, meshes, idle_snap, base_min_z, base_h, "Root", True, 1, 181, "Scene", ia_pose, 0.036, 0.076, full_mesh_ground=True)
    export_idle_authored_fbx(arm, ia, 1, 181, ipath, fps)
    patch_idle_meta(imeta, 1, 181)


def author_eclipse_hollow_knight():
    mid = "monster_eclipse_hollow_knight"
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"

    arm, meshes = load_model_from_head(mid)
    arm_obj_snap = capture_obj_transform(arm)
    fps = bpy.context.scene.render.fps
    idle_orig = find_action(arm, "Idle", meshes)
    walk_orig = find_action(arm, "Walk", meshes)
    assert idle_orig and walk_orig, f"{mid}: missing Idle or Walk"

    idle_snap = snapshot_pose(arm, idle_orig, int(round(idle_orig.frame_range[0])))
    _, base_min_z, base_max_z = eval_mesh_world_verts(meshes)
    base_h = base_max_z - base_min_z
    sample_lbs = make_lbs_sampler(arm, meshes, idle_snap, max_verts=1200)
    print(f"[{mid}] H={base_h:.3f} minZ={base_min_z:.3f} fps={fps} verts={total_mesh_verts(meshes)}")

    # 1. Attack (28f): 12+ active bones heavy hollow-knight greatsword/slash cleave!
    def atk_pose(t, f):
        if f in (1, 29):
            apply_snapshot(arm, idle_snap)
            return
        wind = kf_curve(t, [(0.0, 0), (0.32, 1.0), (0.50, -1.0), (0.68, -0.55), (1.0, 0)])
        slsh = kf_curve(t, [(0.0, 0), (0.32, -0.45), (0.50, 1.0), (0.72, 0.35), (1.0, 0)])
        rot = {
            "Pelvis": (10 * slsh, 0, -18 * wind),
            "Spine": (-12 * wind, 0, -20 * wind),
            "Chest": (-14 * wind, 0, -26 * wind),
            "Neck": (8 * wind, 0, 12 * wind),
            "Head": (10 * wind, 0, 18 * wind),
            "UpperArm.R": (-78 * wind, -24 * slsh, 36 * wind),
            "Forearm.R": (-36 * wind, 0, 22 * slsh),
            "Hand.R": (-22 * wind, 0, 14 * slsh),
            "UpperArm.L": (-26 * wind, 18 * slsh, -24 * wind),
            "Forearm.L": (-24 * wind, 0, -18 * wind),
            "Hand.L": (-14 * wind, 0, 0),
            "CapeUpper": (22 * slsh + 16 * abs(wind), 0, 24 * wind),
            "CapeLower": (32 * slsh + 22 * abs(wind), 0, 32 * wind),
            "Thigh.L": (-18 * slsh, 0, 0),
            "Shin.L": (22 * max(0, slsh), 0, 0),
            "Thigh.R": (16 * slsh, 0, 0),
            "Shin.R": (14 * max(0, -slsh), 0, 0),
        }
        loc = {"Root": (0, 0.14 * wind - 0.18 * max(0, slsh), -0.06 * max(0, slsh))}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "Root", min_z_floor=base_min_z - 0.02)

    # 2. Skill (34f): Eclipse Judgement — dramatic double-arm levitating raise -> crushing overhead slam + billowing cape!
    def skl_pose(t, f):
        if f in (1, 35):
            apply_snapshot(arm, idle_snap)
            return
        up = kf_curve(t, [(0.0, 0), (0.34, 1.0), (0.54, -1.0), (0.76, -0.50), (1.0, 0)])
        cape = kf_curve(t, [(0.0, 0), (0.34, 1.0), (0.54, -0.85), (0.78, 0.3), (1.0, 0)])
        rot = {
            "Pelvis": (-12 * up, 0, 0),
            "Spine": (-16 * up, 0, 0),
            "Chest": (-22 * up, 0, 0),
            "Neck": (-14 * up, 0, 0),
            "Head": (-20 * up, 0, 0),
            "UpperArm.R": (-92 * up, 0, 24 * abs(up)),
            "Forearm.R": (-32 * up, 0, 14 * up),
            "Hand.R": (-20 * up, 0, 0),
            "UpperArm.L": (-86 * up, 0, -24 * abs(up)),
            "Forearm.L": (-30 * up, 0, -14 * up),
            "Hand.L": (-18 * up, 0, 0),
            "CapeUpper": (28 * cape, 0, 14 * math.sin(2.0 * math.pi * t)),
            "CapeLower": (42 * cape, 0, 22 * math.sin(2.0 * math.pi * t)),
            "Thigh.L": (-24 * max(0, -up), 0, 0),
            "Shin.L": (30 * max(0, -up), 0, 0),
            "Thigh.R": (-24 * max(0, -up), 0, 0),
            "Shin.R": (30 * max(0, -up), 0, 0),
        }
        loc = {"Root": (0, 0.14 * up - 0.12 * max(0, -up), 0.18 * max(0, up) - 0.16 * max(0, -up))}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "Root", min_z_floor=base_min_z - 0.02)

    # 3. Hit (16f): replaces mb=1 cardboard hit with 12+ bone stagger recoil, seam 0
    def hit_pose(t, f):
        if f in (1, 17):
            apply_snapshot(arm, idle_snap)
            return
        env = kf_curve(t, [(0.0, 0), (0.20, 1.0), (0.48, 0.48), (1.0, 0)])
        rot = {
            "Pelvis": (-12 * env, 8 * env, -10 * env),
            "Spine": (-18 * env, 8 * env, -12 * env),
            "Chest": (-22 * env, -8 * env, -14 * env),
            "Neck": (-16 * env, 0, 12 * env),
            "Head": (-22 * env, -14 * env, 16 * env),
            "UpperArm.L": (-28 * env, 0, -20 * env),
            "Forearm.L": (-22 * env, 0, -14 * env),
            "UpperArm.R": (-32 * env, 0, 24 * env),
            "Forearm.R": (-24 * env, 0, 16 * env),
            "CapeUpper": (22 * env, 0, 16 * env),
            "CapeLower": (32 * env, 0, 24 * env),
            "Thigh.L": (12 * env, 0, 0),
            "Shin.L": (-16 * env, 0, 0),
        }
        loc = {"Root": (0, 0.18 * env, -0.05 * env)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "Root", min_z_floor=base_min_z - 0.02)

    # 4. Death (42f): dramatic kneel -> flat collapse around Root (Z=0) so Pelvis, Chest, Head & Cape drop ON the floor!
    # Pelvis is use_connect=True AND Root owns base shadow vertices at Z=0, so pitching Root around X drops the entire body cleanly!
    def dth_pose(t, f):
        if f == 1:
            apply_snapshot(arm, idle_snap)
            return
        kn = smoothstep(clamp01(t / 0.34))
        fl = smoothstep(clamp01((t - 0.28) / 0.56))
        rot = {
            "Root": (90 * fl, 0.0, -6 * fl),
            "Pelvis": (8 * kn - 8 * fl, 0.0, 0.0),
            "Spine": (18 * kn - 18 * fl, 0, -4 * fl),
            "Chest": (16 * kn - 16 * fl, 0, -4 * fl),
            "Neck": (12 * kn - 12 * fl, 0, 6 * fl),
            "Head": (14 * kn - 14 * fl, -6 * fl, 8 * fl),
            "UpperArm.L": (22 * kn - 22 * fl, 0, -24 * fl),
            "Forearm.L": (18 * kn - 18 * fl, 0, -10 * fl),
            "UpperArm.R": (16 * kn - 16 * fl, 82 * fl, 16 * fl),
            "Forearm.R": (12 * kn - 12 * fl, 0, 8 * fl),
            "CapeUpper": (-10 * kn - 22 * fl, 0, 4 * fl),
            "CapeLower": (-8 * kn + 6 * fl, 0, 6 * fl),
            "Thigh.L": (-44 * kn + 40 * fl, 0, -10 * fl),
            "Shin.L": (56 * kn - 48 * fl, 0, 0),
            "Thigh.R": (-28 * kn + 26 * fl, 0, 10 * fl),
            "Shin.R": (44 * kn - 38 * fl, 0, 0),
        }
        loc = {"Root": (0, 0.14 * kn + 0.12 * fl, 0.0)}
        apply_bone_world_deltas(arm, idle_snap, rot, loc)
        clamp_lbs_z(arm, sample_lbs, "Root", target_min_z=max(0.0, base_min_z))

    atk = bake_action(arm, "Attack", 1, 29, atk_pose)
    skl = bake_action(arm, "Skill", 1, 35, skl_pose)
    hit = bake_action(arm, "Hit", 1, 17, hit_pose)
    dth = bake_action(arm, "Death", 1, 43, dth_pose)
    actions_map = {"Idle": idle_orig, "Walk": walk_orig, "Attack": atk, "Skill": skl, "Hit": hit, "Death": dth}
    export_model_fbx(arm, meshes, actions_map, mpath, mode="nla", arm_obj_snap=arm_obj_snap, src_obj_act=idle_orig)
    # Idle_Authored_monster_eclipse_hollow_knight is outside fix-grp-a1 ownership; leave untouched.
    return

    # Polish Idle_Authored (216f, regal brooding knight idle with 11+ counter-balanced active bones >3 deg & cape billow!)
    def ia_pose(t, g):
        w1 = per_sin(t, 1)
        w2 = per_sin(t, 2)
        w3 = per_sin(t, 3)
        rot = {
            "Spine": (g * 4.6 * w2, 0, g * 4.2 * w1),
            "Chest": (-g * 5.2 * w2, 0, -g * 4.6 * w1),
            "Neck": (g * 5.0 * w2, 0, g * 4.4 * w1),
            "Head": (-g * 5.4 * w3, g * 4.4 * w1, -g * 5.2 * w1),
            "UpperArm.L": (g * 5.8 * w2, 0, -g * 4.4 * w1),
            "Forearm.L": (-g * 6.4 * w2, 0, g * 4.2 * w1),
            "Hand.L": (g * 6.0 * w3, 0, 0),
            "UpperArm.R": (g * 5.8 * w2, 0, g * 4.4 * w1),
            "Forearm.R": (-g * 6.4 * w2, 0, -g * 4.2 * w1),
            "Hand.R": (g * 6.0 * w3, 0, 0),
            "CapeUpper": (g * 6.8 * w2, 0, g * 5.2 * w1),
            "CapeLower": (-g * 7.6 * w2, 0, -g * 5.8 * w1),
        }
        return rot, {}

    ia = build_auto_tuned_idle(arm, meshes, idle_snap, base_min_z, base_h, "Pelvis", False, 1, 217, "Scene", ia_pose, 0.038, 0.079)
    export_idle_authored_fbx(arm, ia, 1, 217, ipath, fps)
    patch_idle_meta(imeta, 1, 217)


# ---------------------------------------------------------------------------
# Full Self-Verification (Model FBX + Idle_Authored 24-sample Simulation)
# ---------------------------------------------------------------------------

def get_binary_anim_stacks(fbx_path: str) -> List[str]:
    data = open(fbx_path, "rb").read()
    return [s.decode("ascii", "ignore") for s in re.findall(rb"([A-Za-z0-9_|. -]{1,60})\x00\x01AnimStack", data)]


def verify_monster(mid: str, baseline_map: Dict) -> Dict:
    mpath = os.path.join(MODELS_DIR, f"{mid}.fbx")
    ipath = os.path.join(ANIMS_DIR, f"Idle_Authored_{mid}.fbx")
    imeta = ipath + ".meta"
    errs: List[str] = []

    # 1. Check binary AnimStacks
    stacks = get_binary_anim_stacks(mpath)
    ia_stacks = get_binary_anim_stacks(ipath) if os.path.exists(ipath) else []
    if ia_stacks != ["Scene"]:
        errs.append(f"Idle_Authored AnimStack={ia_stacks}, expected ['Scene']")
    if mid in EXPECTED_META_CLIPS:
        exp_takes = sorted(EXPECTED_META_CLIPS[mid]["takes"])
        if sorted(stacks) != exp_takes:
            errs.append(f"Model AnimStacks {sorted(stacks)} != meta expected {exp_takes}")

    # 2. Import model FBX & inspect actions + verts
    arm, meshes = get_arm_and_meshes(mpath)
    tv = total_mesh_verts(meshes)
    base_v = baseline_map.get(mid, {}).get("total_verts")
    if base_v is not None and tv != base_v:
        errs.append(f"vertex count changed: {base_v} -> {tv}")

    model_bones = [b.name for b in arm.data.bones]
    mesh_prefixes = tuple((m.name + "|") for m in meshes)
    clip_stats = {}
    for act in sorted(bpy.data.actions, key=lambda x: x.name):
        if "_end|" in act.name or act.name.startswith("RootNode|") or act.name.startswith(mesh_prefixes):
            errs.append(f"stray junk action in model FBX: {act.name}")
            continue
        short = act.name.split("|")[-1]
        f0 = int(round(act.frame_range[0]))
        f1 = int(round(act.frame_range[1]))
        length = f1 - f0
        arm.animation_data.action = act
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        bq = {pb.name: pb.matrix_basis.to_quaternion().copy() for pb in arm.pose.bones}
        max_r = {pb.name: 0.0 for pb in arm.pose.bones}
        step = max(1, length // 24)
        for fr in list(range(f0, f1 + 1, step)) + [f1]:
            bpy.context.scene.frame_set(fr)
            bpy.context.view_layer.update()
            for pb in arm.pose.bones:
                r = rot_deg_diff(bq[pb.name], pb.matrix_basis.to_quaternion())
                if r > max_r[pb.name]:
                    max_r[pb.name] = r
        end_r = max(rot_deg_diff(bq[pb.name], pb.matrix_basis.to_quaternion()) for pb in arm.pose.bones)
        mb3 = sum(1 for r in max_r.values() if r > 3.0)
        clip_stats[short] = {"len": length, "mb3": mb3, "end_rot": round(end_r, 2)}
        if mid in EXPECTED_META_CLIPS:
            exp_len = EXPECTED_META_CLIPS[mid]["clips"].get(short)
            if exp_len is not None and length != exp_len:
                errs.append(f"{short} len={length} != meta expected {exp_len}")
        if short == "Hit" and end_r > 0.5:
            errs.append(f"Hit return seam {end_r:.2f} deg > 0.5")
        if short == "Death" and mb3 < 6:
            errs.append(f"Death mb3={mb3} < 6")
        if short in ("Attack", "Skill") and mb3 < 5:
            errs.append(f"{short} mb3={mb3} < 5")

    # 3. Verify Idle_Authored Meta + 24-sample MonsterAuthoredIdleTests.cs simulation
    if not os.path.exists(imeta):
        errs.append("Missing Idle_Authored .fbx.meta")
        meta_ok = False
        meta_info = {}
    else:
        mt = open(imeta, "r", encoding="utf-8", errors="ignore").read()
        gm = re.search(r"^guid:\s*([0-9a-fA-F]{32})", mt, re.MULTILINE)
        lm = re.search(r"loopTime:\s*(\d+)", mt)
        ff = re.search(r"firstFrame:\s*(-?\d+)", mt)
        lf = re.search(r"lastFrame:\s*(-?\d+)", mt)
        meta_info = {
            "guid": gm.group(1) if gm else None,
            "loopTime": int(lm.group(1)) if lm else -1,
            "firstFrame": int(ff.group(1)) if ff else -1,
            "lastFrame": int(lf.group(1)) if lf else -1,
        }
        meta_ok = bool(gm and meta_info["loopTime"] == 1)
        if not meta_ok:
            errs.append(f"Idle_Authored meta invalid: {meta_info}")

    # Load Idle_Authored FBX into temp scene object? Simpler: append/import into current scene!
    idle_orig = find_action(arm, "Idle", meshes)
    assert idle_orig, f"{mid}: no Idle in model FBX"
    arm.animation_data.use_nla = False
    arm.animation_data.action = idle_orig
    bpy.context.scene.frame_set(int(round(idle_orig.frame_range[0])))
    bpy.context.view_layer.update()
    # Use stride=7 matching MonsterAuthoredIdleTests.cs (capped for speed only? NO, exact stride=7!)
    vb, base_min, base_max = eval_mesh_world_verts(meshes, stride=7)
    base_h = base_max - base_min

    # Import Idle_Authored alongside model to capture its exact armature bones + action
    existing_objs = set(bpy.data.objects)
    existing_acts = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=ipath)
    new_objs = [o for o in bpy.data.objects if o not in existing_objs]
    new_acts = [a for a in bpy.data.actions if a not in existing_acts]
    iarm = next((o for o in new_objs if o.type == "ARMATURE"), None)
    assert iarm is not None, f"{mid}: no armature in Idle_Authored"
    ia_bones = [b.name for b in iarm.data.bones]
    missing_bones = sorted(set(model_bones) - set(ia_bones))
    if missing_bones:
        errs.append(f"Idle_Authored missing {len(missing_bones)} bones: {missing_bones[:5]}")

    iact = next((a for a in new_acts if iarm.name in a.name or a.name == "Scene"), new_acts[0] if new_acts else None)
    assert iact is not None, f"{mid}: no action in Idle_Authored"

    # Transfer Idle_Authored action onto live model arm (same bone names/hierarchy)
    # Remove temp objects first so depsgraph only evaluates model
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)

    # Remap fcurves if needed? They use pose.bones["name"] which matches identically!
    if not arm.animation_data:
        arm.animation_data_create()
    for tr in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(tr)
    arm.animation_data.use_nla = False
    arm.animation_data.action = iact
    ia_f0 = int(round(iact.frame_range[0]))
    ia_f1 = int(round(iact.frame_range[1]))
    ia_len = ia_f1 - ia_f0

    bpy.context.scene.frame_set(ia_f0)
    bpy.context.view_layer.update()
    v0, _, _ = eval_mesh_world_verts(meshes, stride=7)
    bq0 = {pb.name: pb.matrix_basis.to_quaternion().copy() for pb in arm.pose.bones}
    max_bone_rot = {pb.name: 0.0 for pb in arm.pose.bones}

    dev = sum((v0[k] - vb[k]).length for k in range(len(vb))) / max(1, len(vb))
    lo = 1e9
    hi = -1e9
    hmin = 1e9
    hmax = 0.0
    amp = 0.0
    loop_err = 0.0
    S = 24
    for i in range(S + 1):
        fr = ia_f0 + ia_len * (i / S)
        bpy.context.scene.frame_set(int(round(fr)))
        bpy.context.view_layer.update()
        vi, mn, mx = eval_mesh_world_verts(meshes, stride=7)
        h = mx - mn
        lo = min(lo, mn - base_min)
        hi = max(hi, mn - base_min)
        hmin = min(hmin, h)
        hmax = max(hmax, h)
        for k in range(len(vi)):
            d = (vi[k] - v0[k]).length
            if d > amp:
                amp = d
        if i == S:
            loop_err = max((vi[k] - v0[k]).length for k in range(len(vi)))
        for pb in arm.pose.bones:
            r = rot_deg_diff(bq0[pb.name], pb.matrix_basis.to_quaternion())
            if r > max_bone_rot[pb.name]:
                max_bone_rot[pb.name] = r

    ia_mb3 = sum(1 for r in max_bone_rot.values() if r > 3.0)
    dev_pct = dev / base_h
    h_err = abs(hmax / base_h - 1.0)
    foot_err = max(abs(lo), abs(hi)) / base_h
    loop_pct = loop_err / base_h
    amp_pct = amp / base_h

    if dev_pct >= 0.03:
        errs.append(f"IA dev={dev_pct*100:.2f}%H >= 3%")
    if h_err >= 0.05:
        errs.append(f"IA hmax err={h_err*100:.2f}% >= 5%")
    if mid not in HOVER_IDS and foot_err >= 0.01:
        errs.append(f"IA foot={foot_err*100:.2f}%H >= 1%")
    if loop_pct >= 0.002:
        errs.append(f"IA loop={loop_pct*100:.3f}%H >= 0.2%")
    if not (0.002 < amp_pct < 0.10):
        errs.append(f"IA amp={amp_pct*100:.2f}%H out of (0.2%, 10%)")
    min_mb = 20 if mid == "monster_carnivore_plant" else 5
    if ia_mb3 < min_mb:
        errs.append(f"IA mb3={ia_mb3} < {min_mb}")

    res = {
        "id": mid,
        "pass": len(errs) == 0,
        "errors": errs,
        "verts": tv,
        "model_bones": len(model_bones),
        "ia_bones": len(ia_bones),
        "stacks": stacks,
        "clips": clip_stats,
        "idle_authored": {
            "len_f": ia_len,
            "baseH": round(base_h, 4),
            "dev_pctH": round(dev_pct * 100.0, 3),
            "h_err_pct": round(h_err * 100.0, 3),
            "foot_lo_pctH": round(lo / base_h * 100.0, 3),
            "foot_hi_pctH": round(hi / base_h * 100.0, 3),
            "loop_pctH": round(loop_pct * 100.0, 4),
            "amp_pctH": round(amp_pct * 100.0, 3),
            "mb3": ia_mb3,
            "meta": meta_info,
        },
    }
    status = "PASS" if res["pass"] else "FAIL"
    print(f"[{status}] {mid:30s} v={tv:6d} b={len(model_bones)}/{len(ia_bones)} "
          f"IA(len={ia_len},mb3={ia_mb3:2d},dev={dev_pct*100:.2f}%,h={h_err*100:.2f}%,"
          f"ft=[{lo/base_h*100:.2f},{hi/base_h*100:.2f}]%,lp={loop_pct*100:.3f}%,amp={amp_pct*100:.2f}%)")
    if errs:
        print("   ERRORS:", errs)
    return res


def main():
    global _SKIP_MODEL_EXPORT
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    verify_only = "--verify-only" in argv
    _SKIP_MODEL_EXPORT = "--idles-only" in argv
    if "--only" in argv:
        idx = argv.index("--only")
        targets = [x for x in argv[idx + 1:] if not x.startswith("--")]
    else:
        targets = list(GROUP_A1)

    baseline_map = {}
    if os.path.exists("/tmp/a1_rig_inspect.json"):
        baseline_map = json.load(open("/tmp/a1_rig_inspect.json"))

    if not verify_only:
        builders = {
            "monster_crystal_wyvern": author_crystal_wyvern,
            "monster_jackpot_goblin": author_jackpot_goblin,
            "monster_mecha_bee": lambda: author_mecha_quad("monster_mecha_bee", 132, "bee"),
            "monster_mecha_flamingo": lambda: author_mecha_quad("monster_mecha_flamingo", 168, "flamingo"),
            "monster_mecha_frog": lambda: author_mecha_quad("monster_mecha_frog", 180, "frog"),
            "monster_mecha_raccoon": lambda: author_mecha_quad("monster_mecha_raccoon", 144, "raccoon"),
            "monster_abyssal_eye": author_abyssal_eye,
            "monster_abyssal_paladin": author_abyssal_paladin,
            "monster_mechanical_dragon": author_mechanical_dragon,
            "monster_carnivore_plant": author_carnivore_plant,
            "monster_eclipse_hollow_knight": author_eclipse_hollow_knight,
        }
        for mid in targets:
            builders[mid]()

    print("\n================ VERIFICATION SUMMARY ================")
    results = {}
    if os.path.exists(AUDIT_OUT):
        try:
            results = json.load(open(AUDIT_OUT))
        except Exception:
            results = {}
    for mid in targets:
        results[mid] = verify_monster(mid, baseline_map)
    with open(AUDIT_OUT, "w") as fp:
        json.dump(results, fp, indent=2)

    passed = sum(1 for k in GROUP_A1 if results.get(k, {}).get("pass"))
    print(f"Saved {AUDIT_OUT} — {passed}/{len(GROUP_A1)} Group A1 monsters PASSING")


if __name__ == "__main__":
    main()
