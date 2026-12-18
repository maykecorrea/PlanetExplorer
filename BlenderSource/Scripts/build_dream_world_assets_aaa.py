#!/usr/bin/env python3
"""
Blender 4.0.2 AAA Asset Builder for Sub-Milestone M4d (Dream World F17):
  - 20 Sculpted AAA FBXs flat in Game/Assets/Resources/DreamAssets/
    (9 Hero Assets + 11 Modular/Veil/Fallback Assets; ZERO primitives in Dream World!)
  - Game/Assets/Resources/DreamAssets.meta + 20 Unity 6 ModelImporter .fbx.meta files
    (serializedVersion: 24300, materialImportMode: 2, isReadable: 1, 0 GUID collisions)
  - NEVER touches Game/Assets/Resources/Models/Dream/DreamKit.fbx{,.meta}!
  - Automated re-import geometry, binary FBX v7400+, bounds (<24m), GroundTokens,
    pivot/grounding, multi-mesh hierarchy & UV/Col verification.
  - Cycles CPU (use_denoising=False, samples=14, -t 2) 3 labeled QA contact sheets
    written strictly to --qa-out outside the repository.

Canonical Invocation:
  /usr/bin/blender --background -t 2 --python-exit-code 1 \
    --python BlenderSource/Scripts/build_dream_world_assets_aaa.py \
    -- --qa-out /home/antigravity/.gemini/jetski/brain/ca3438c65b700d203d025e1422eb3393/scratch/m4d_dream_qa
"""

import argparse
import hashlib
import math
import os
import re
import sys
from pathlib import Path

if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")
if "/usr/share/blender/scripts/addons" not in sys.path:
    sys.path.append("/usr/share/blender/scripts/addons")

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw, ImageFont
from io_scene_fbx import parse_fbx

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
DREAM_ASSETS_DIR = ASSETS_ROOT / "Resources" / "DreamAssets"

# InteractableVisualGuard.GroundTokens ban list (never appear in mesh names)
GROUND_TOKENS = (
    "terrain", "ground", "floor_tile", "grass", "vegetation", "veg_",
    "dryearth", "bedrock", "horizon", "water", "skydome", "skybox",
    "mist", "fogcard", "dustcloud", "decal", "shadowblob", "_collision", "collider",
)

FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

# Exact Unity 6 ModelImporter v24300 template with materialImportMode: 2 AND isReadable: 1
DREAM_FBX_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
    searchTexturesGlobally: 0
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: 1
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 1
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
  importAnimation: 0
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
  animationType: 0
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


def srgb_to_lin(rgb):
    return tuple(max(0.0, float(c)) ** 2.2 for c in rgb)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_pbr_mat(name, base_srgb, metallic=0.55, roughness=0.35, emission_srgb=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*srgb_to_lin(base_srgb), 1.0)
    bsdf.inputs["Metallic"].default_value = float(metallic)
    bsdf.inputs["Roughness"].default_value = float(roughness)
    if emission_srgb is not None and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = (*srgb_to_lin(emission_srgb), 1.0)
        bsdf.inputs["Emission Strength"].default_value = float(emission_strength)
    else:
        bsdf.inputs["Emission Strength"].default_value = 0.0
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def collect_existing_guids():
    guids = set()
    rx = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
    for p in ASSETS_ROOT.rglob("*.meta"):
        try:
            txt = p.read_text(encoding="utf-8", errors="ignore")
            m = rx.search(txt)
            if m:
                guids.add(m.group(1).lower())
        except Exception:
            pass
    return guids


def alloc_guid(seed_key, existing_guids, meta_path):
    if meta_path.exists():
        m = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", meta_path.read_text(encoding="utf-8", errors="ignore"), re.MULTILINE)
        if m:
            return m.group(1).lower()
    salt = 0
    while True:
        cand = hashlib.md5(f"PlanetDiscover::M4d::DreamAssets::{seed_key}::{salt}".encode("utf-8")).hexdigest()
        if cand not in existing_guids:
            existing_guids.add(cand)
            return cand
        salt += 1


# ==============================================================================
# WATERTIGHT MANIFOLD SCULPTURAL BMESH BUILDER
# Exact Axis Mapping (export axis_forward='-Z', axis_up='Y', bake_space_transform=True):
#   Blender -Y -> Unity +Z (Forward / Front)
#   Blender +Z -> Unity +Y (Up)
#   Blender -X -> Unity +X (Right)
# ==============================================================================

class MeshBuilder:
    def __init__(self, name, materials):
        self.name = name
        self.materials = list(materials)
        self.bm = bmesh.new()

    def _merge_sub(self, sub_bm, mat_idx, matrix=None):
        if matrix is not None:
            bmesh.ops.transform(sub_bm, matrix=matrix, verts=sub_bm.verts)
        bmesh.ops.recalc_face_normals(sub_bm, faces=sub_bm.faces)
        ngons = [f for f in sub_bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(sub_bm, faces=ngons, quad_method="BEAUTY", ngon_method="BEAUTY")

        vmap = {}
        for v in sub_bm.verts:
            vmap[v.index] = self.bm.verts.new(v.co)
        self.bm.verts.ensure_lookup_table()
        for f in sub_bm.faces:
            if f.calc_area() < 1e-9:
                continue
            verts = [vmap[v.index] for v in f.verts]
            try:
                nf = self.bm.faces.new(verts)
                nf.material_index = mat_idx
                nf.smooth = True
            except ValueError:
                pass
        sub_bm.free()

    @staticmethod
    def _xform(center=(0, 0, 0), rot_euler=(0, 0, 0), scale=(1, 1, 1)):
        m_t = Matrix.Translation(Vector(center))
        m_r = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        m_s = Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        return m_t @ m_r @ m_s

    def add_box(self, center, size, mat_idx, bevel=0.0, bevel_segs=2, rot_euler=(0, 0, 0)):
        sub = bmesh.new()
        bmesh.ops.create_cube(sub, size=1.0)
        bmesh.ops.scale(sub, vec=Vector(size), verts=sub.verts)
        if bevel > 0.0:
            max_b = min(abs(size[0]), abs(size[1]), abs(size[2])) * 0.40
            b_amt = min(bevel, max_b)
            if b_amt > 1e-4:
                bmesh.ops.bevel(
                    sub, geom=list(sub.edges), offset=b_amt,
                    segments=bevel_segs, profile=0.5, affect="EDGES", clamp_overlap=True,
                )
        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler))

    def add_sym_box(self, center, size, mat_idx, bevel=0.0, bevel_segs=2, rot_euler=(0, 0, 0)):
        self.add_box(center, size, mat_idx, bevel=bevel, bevel_segs=bevel_segs, rot_euler=rot_euler)
        if abs(center[0]) > 1e-5:
            self.add_box((-center[0], center[1], center[2]), size, mat_idx, bevel=bevel, bevel_segs=bevel_segs,
                         rot_euler=(rot_euler[0], -rot_euler[1], -rot_euler[2]))

    def add_prism(self, n_sides, r_bot, r_top, height, center, mat_idx, bevel=0.0, rot_euler=(0, 0, 0), phase=0.0):
        sub = bmesh.new()
        bmesh.ops.create_cone(
            sub, cap_ends=True, cap_tris=False, segments=n_sides,
            radius1=max(1e-4, r_bot), radius2=max(1e-4, r_top), depth=max(1e-4, height),
        )
        if abs(phase) > 1e-6:
            bmesh.ops.rotate(sub, cent=(0, 0, 0), matrix=Matrix.Rotation(phase, 3, "Z"), verts=sub.verts)
        if bevel > 0.0:
            max_b = min(r_bot, r_top, height * 0.4) * 0.40
            b_amt = min(bevel, max_b)
            if b_amt > 1e-4:
                cap_edges = [e for e in sub.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4]
                if cap_edges:
                    bmesh.ops.bevel(sub, geom=cap_edges, offset=b_amt, segments=2, profile=0.5, affect="EDGES", clamp_overlap=True)
        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler))

    def add_icosphere(self, center, radius, subdiv, mat_idx, scale=(1, 1, 1), rot_euler=(0, 0, 0)):
        sub = bmesh.new()
        bmesh.ops.create_icosphere(sub, subdivisions=subdiv, radius=radius)
        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler, scale))

    def add_uvsphere(self, center, radius, segs, rings, mat_idx, scale=(1, 1, 1), rot_euler=(0, 0, 0)):
        sub = bmesh.new()
        bmesh.ops.create_uvsphere(sub, u_segments=segs, v_segments=rings, radius=radius)
        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler, scale))

    def add_lathe(self, profile_rz, segments, mat_idx, center=(0, 0, 0), rot_euler=(0, 0, 0),
                  scale=(1, 1, 1), closed_loop=False, flute_amp=0.0, flute_freq=0):
        sub = bmesh.new()
        pts = [(max(1e-4, float(r)), float(z)) for r, z in profile_rz]
        rings = []
        for idx_p, (r, z) in enumerate(pts):
            ring = []
            # Taper fluting cleanly to 0 at end caps so top/bottom stay exact
            edge_k = 1.0 if (closed_loop or (0 < idx_p < len(pts) - 1)) else 0.0
            for s in range(segments):
                a = s * 2.0 * math.pi / segments
                rr = r * (1.0 + flute_amp * edge_k * math.cos(flute_freq * a)) if flute_freq > 0 else r
                ring.append(sub.verts.new((math.cos(a) * rr, math.sin(a) * rr, z)))
            rings.append(ring)

        n_rings = len(rings)
        pair_count = n_rings if closed_loop else (n_rings - 1)
        for i in range(pair_count):
            r0 = rings[i]
            r1 = rings[(i + 1) % n_rings]
            for s in range(segments):
                sn = (s + 1) % segments
                try:
                    sub.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                except ValueError:
                    pass

        if not closed_loop:
            v_bot = sub.verts.new((0.0, 0.0, pts[0][1]))
            for s in range(segments):
                sn = (s + 1) % segments
                sub.faces.new((v_bot, rings[0][sn], rings[0][s]))
            v_top = sub.verts.new((0.0, 0.0, pts[-1][1]))
            for s in range(segments):
                sn = (s + 1) % segments
                sub.faces.new((v_top, rings[-1][s], rings[-1][sn]))

        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler, scale))

    def add_torus(self, major_r, minor_rx, minor_rz, major_seg, minor_seg, mat_idx,
                  center=(0, 0, 0), rot_euler=(0, 0, 0), scale=(1, 1, 1), twist=0.0, phase=0.0):
        sub = bmesh.new()
        rings = []
        for i in range(major_seg):
            u = i * 2.0 * math.pi / major_seg
            cu, su = math.cos(u), math.sin(u)
            ring = []
            for j in range(minor_seg):
                v = j * 2.0 * math.pi / minor_seg + phase + twist * u
                cv, sv = math.cos(v), math.sin(v)
                rr = major_r + cv * minor_rx
                ring.append(sub.verts.new((cu * rr, su * rr, sv * minor_rz)))
            rings.append(ring)
        for i in range(major_seg):
            r0 = rings[i]
            r1 = rings[(i + 1) % major_seg]
            for j in range(minor_seg):
                jn = (j + 1) % minor_seg
                sub.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler, scale))

    def add_arc_tube(self, radius, tube_rx, tube_rz, ang_start, ang_end, segs, minor_seg, mat_idx,
                     center=(0, 0, 0), rot_euler=(0, 0, 0), scale=(1, 1, 1)):
        """Open swept arc tube in XY plane with cleanly capped ends (watertight manifold)."""
        sub = bmesh.new()
        rings = []
        for i in range(segs + 1):
            u = ang_start + (ang_end - ang_start) * (i / segs)
            cu, su = math.cos(u), math.sin(u)
            ring = []
            for j in range(minor_seg):
                v = j * 2.0 * math.pi / minor_seg
                rr = radius + math.cos(v) * tube_rx
                ring.append(sub.verts.new((cu * rr, su * rr, math.sin(v) * tube_rz)))
            rings.append(ring)
        for i in range(segs):
            r0, r1 = rings[i], rings[i + 1]
            for j in range(minor_seg):
                jn = (j + 1) % minor_seg
                sub.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
        # Cap start & end
        c0 = sum((v.co for v in rings[0]), Vector()) / minor_seg
        v0 = sub.verts.new(c0)
        for j in range(minor_seg):
            jn = (j + 1) % minor_seg
            sub.faces.new((v0, rings[0][jn], rings[0][j]))
        c1 = sum((v.co for v in rings[-1]), Vector()) / minor_seg
        v1 = sub.verts.new(c1)
        for j in range(minor_seg):
            jn = (j + 1) % minor_seg
            sub.faces.new((v1, rings[-1][j], rings[-1][jn]))
        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler, scale))

    def add_loft(self, sections, mat_idx, mirror_x=False):
        def _one(sec_list):
            sub = bmesh.new()
            k = len(sec_list[0])
            rings = [[sub.verts.new(Vector(p)) for p in sec] for sec in sec_list]
            for i in range(len(rings) - 1):
                r0, r1 = rings[i], rings[i + 1]
                for j in range(k):
                    jn = (j + 1) % k
                    try:
                        sub.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
                    except ValueError:
                        pass
            c0 = sum((v.co for v in rings[0]), Vector()) / k
            v0 = sub.verts.new(c0)
            for j in range(k):
                jn = (j + 1) % k
                try:
                    sub.faces.new((v0, rings[0][jn], rings[0][j]))
                except ValueError:
                    pass
            c1 = sum((v.co for v in rings[-1]), Vector()) / k
            v1 = sub.verts.new(c1)
            for j in range(k):
                jn = (j + 1) % k
                try:
                    sub.faces.new((v1, rings[-1][j], rings[-1][jn]))
                except ValueError:
                    pass
            self._merge_sub(sub, mat_idx)

        _one(sections)
        if mirror_x:
            mir = [[(-p[0], p[1], p[2]) for p in reversed(sec)] for sec in sections]
            _one(mir)

    def add_tube_path(self, pts_radii, minor_seg, mat_idx, mirror_x=False):
        """Sweep a circular cross-section along 3D curve [(Vector, radius), ...] with capped ends."""
        def _one(pr_list):
            secs = []
            pts = [Vector(p) for p, _ in pr_list]
            rads = [max(1e-4, float(r)) for _, r in pr_list]
            n_pts = len(pts)
            for i in range(n_pts):
                if i == 0:
                    tang = (pts[1] - pts[0]).normalized()
                elif i == n_pts - 1:
                    tang = (pts[-1] - pts[-2]).normalized()
                else:
                    tang = (pts[i + 1] - pts[i - 1]).normalized()
                ref = Vector((0, 0, 1)) if abs(tang.z) < 0.92 else Vector((1, 0, 0))
                bn = tang.cross(ref).normalized()
                nm = bn.cross(tang).normalized()
                ring = []
                for j in range(minor_seg):
                    a = j * 2.0 * math.pi / minor_seg
                    off = (bn * math.cos(a) + nm * math.sin(a)) * rads[i]
                    ring.append(pts[i] + off)
                secs.append(ring)
            self.add_loft(secs, mat_idx)

        _one(pts_radii)
        if mirror_x:
            _one([((-p[0], p[1], p[2]), r) for p, r in pts_radii])

    def add_tube_between(self, p0, p1, r0, r1, segs, mat_idx, mirror_x=False):
        def _one(a, b):
            va, vb = Vector(a), Vector(b)
            vec = vb - va
            length = vec.length
            if length < 1e-5:
                return
            mid = (va + vb) * 0.5
            quat = Vector((0, 0, 1)).rotation_difference(vec.normalized())
            sub = bmesh.new()
            bmesh.ops.create_cone(
                sub, cap_ends=True, cap_tris=False, segments=segs,
                radius1=max(1e-4, r0), radius2=max(1e-4, r1), depth=length,
            )
            mat = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
            self._merge_sub(sub, mat_idx, mat)

        _one(p0, p1)
        if mirror_x:
            _one((-p0[0], p0[1], p0[2]), (-p1[0], p1[1], p1[2]))

    def finalize_object(self, target_unity_dims=None, pivot_mode="centered", uv_mode="box", location=(0, 0, 0)):
        """
        Finalize bmesh into a Blender Object with clean UVMap + 'Col' vertex colors.
        pivot_mode:
          - 'centered': bounds centered at (0,0,0)
          - 'grounded': X/Y centered, minZ = 0.0 (Unity minY = 0.0)
          - 'top_zero': X/Y centered, maxZ = 0.0 (Unity maxY = 0.0)
          - 'preserve': keep exact authored coordinates (used for custom pivots / multi-mesh parts!)
        uv_mode: 'box', 'spherical', 'planar_xz' (exact [0,1]x[0,1] on Blender X,Z = Unity X,Y!)
        """
        if target_unity_dims is not None and pivot_mode != "preserve":
            xs = [v.co.x for v in self.bm.verts]
            ys = [v.co.y for v in self.bm.verts]
            zs = [v.co.z for v in self.bm.verts]
            cx = 0.5 * (min(xs) + max(xs))
            cy = 0.5 * (min(ys) + max(ys))
            if pivot_mode == "grounded":
                cz = min(zs)
            elif pivot_mode == "top_zero":
                cz = max(zs)
            else:
                cz = 0.5 * (min(zs) + max(zs))
            cur_x = max(1e-5, max(xs) - min(xs))
            cur_y = max(1e-5, max(ys) - min(ys))
            cur_z = max(1e-5, max(zs) - min(zs))
            tx, ty_u, tz_u = target_unity_dims
            sx, sy, sz = tx / cur_x, tz_u / cur_y, ty_u / cur_z
            for v in self.bm.verts:
                v.co.x = (v.co.x - cx) * sx
                v.co.y = (v.co.y - cy) * sy
                v.co.z = (v.co.z - cz) * sz

        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)

        # Clean UVs
        uv_layer = self.bm.loops.layers.uv.verify()
        xs = [v.co.x for v in self.bm.verts]
        zs = [v.co.z for v in self.bm.verts]
        min_x, max_x = min(xs), max(xs)
        min_z, max_z = min(zs), max(zs)
        dx_span = max(1e-5, max_x - min_x)
        dz_span = max(1e-5, max_z - min_z)

        if uv_mode == "planar_xz":
            # Exact [0,1]x[0,1] UV across front face (Unity X,Y = Blender -X,+Z) for PD_DreamVeil!
            for f in self.bm.faces:
                for loop in f.loops:
                    co = loop.vert.co
                    u = max(0.0, min(1.0, (co.x - min_x) / dx_span))
                    v = max(0.0, min(1.0, (co.z - min_z) / dz_span))
                    loop[uv_layer].uv = (u, v)
        elif uv_mode == "spherical":
            for f in self.bm.faces:
                for loop in f.loops:
                    co = loop.vert.co
                    r = co.length + 1e-6
                    u = 0.5 + math.atan2(co.y, co.x) / (2.0 * math.pi)
                    v = 0.5 + math.asin(max(-1.0, min(1.0, co.z / r))) / math.pi
                    loop[uv_layer].uv = (u, v)
        else:
            for f in self.bm.faces:
                n = f.normal
                ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
                for loop in f.loops:
                    co = loop.vert.co
                    if az >= ax and az >= ay:
                        uv = (co.x * 0.5 + 0.5, co.y * 0.5 + 0.5)
                    elif ax >= ay:
                        uv = (co.y * 0.5 + 0.5, co.z * 0.5 + 0.5)
                    else:
                        uv = (co.x * 0.5 + 0.5, co.z * 0.5 + 0.5)
                    loop[uv_layer].uv = uv

        # Bake sculptural 'Col' vertex colors (RGB = cavity/height AO, A = 1 - edge convex highlight)
        # Makes assets 100% compatible with BOTH URP Lit AND PD_DreamIridescent.shader!
        col_layer = self.bm.loops.layers.color.new("Col")
        for f in self.bm.faces:
            for loop in f.loops:
                v = loop.vert
                # Subtle height & curvature estimate for clean AO + edge sheen
                h01 = max(0.0, min(1.0, (v.co.z - min_z) / dz_span))
                ao = 0.72 + 0.24 * h01
                sharp = 0.0
                for e in v.link_edges:
                    if len(e.link_faces) == 2:
                        dot = max(-1.0, min(1.0, e.link_faces[0].normal.dot(e.link_faces[1].normal)))
                        if dot < 0.85:
                            sharp = max(sharp, (0.85 - dot) / 0.85)
                alpha_edge = max(0.18, min(0.95, 0.90 - 0.55 * sharp))
                loop[col_layer] = (ao, ao, ao, alpha_edge)

        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()

        for mat in self.materials:
            me.materials.append(mat)

        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        if hasattr(me, "use_auto_smooth"):
            me.use_auto_smooth = True
            me.auto_smooth_angle = math.radians(44.0)
        me.update()

        obj = bpy.data.objects.new(self.name, me)
        obj.location = Vector(location)
        bpy.context.collection.objects.link(obj)
        return obj


def export_unity_fbx_multi(objs, out_path):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    out_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(out_path),
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        use_space_transform=True,
        bake_space_transform=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=False,
        colors_type="LINEAR",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )


# ==============================================================================
# PART A — 9 HERO DREAM LANDMARK & ENTITY ASSETS
# ==============================================================================

def build_dream_nightmare_boss():
    """
    1. dream_nightmare_boss.fbx — Echo of Malakor (4 named meshes):
       - NightmareBoss_Body (sculpted towering obsidian sovereign mantle, spiked pauldrons,
         armored abyss ribcage, floating jagged shard halo, hooded cowl & clawed gauntlets)
       - NightmareBoss_HalfMask (sculpted Anunnaki asymmetric golden half-mask facing Blender -Y -> Unity +Z)
       - NightmareBoss_EyeL / NightmareBoss_EyeR (pivots at exact eye centers for radial telegraph pulse!)
       Combined Unity dims: ~(2.20, 3.25, 1.75), grounded minY=0.000m.
    """
    m_cloak = make_pbr_mat("Mat_Nightmare_Cloak", (0.07, 0.03, 0.055), metallic=0.25, roughness=0.58)
    m_gold = make_pbr_mat("Mat_Nightmare_MaskGold", (0.86, 0.65, 0.24), metallic=0.92, roughness=0.22,
                          emission_srgb=(0.95, 0.58, 0.14), emission_strength=0.45)
    m_obs = make_pbr_mat("Mat_Nightmare_ObsidianShard", (0.14, 0.11, 0.18), metallic=0.78, roughness=0.24)
    m_glow = make_pbr_mat("Mat_Nightmare_AbyssGlow", (0.45, 0.95, 0.22), metallic=0.10, roughness=0.18,
                          emission_srgb=(0.55, 1.00, 0.24), emission_strength=4.8)
    m_eye = make_pbr_mat("Mat_Nightmare_EyeCore", (1.00, 0.24, 0.18), metallic=0.05, roughness=0.12,
                         emission_srgb=(1.00, 0.35, 0.12), emission_strength=6.5)

    body_mats = [m_cloak, m_gold, m_obs, m_glow]
    mb = MeshBuilder("NightmareBoss_Body", body_mats)

    # 1. Sweeping fluted tattered sovereign cloak (grounded at z=0.000 up to shoulders z=2.38)
    cloak_levels = [
        (0.00, 0.94, 0.72, 0.14),
        (0.28, 0.98, 0.76, 0.12),
        (0.72, 0.80, 0.62, 0.09),
        (1.22, 0.62, 0.48, 0.07),
        (1.68, 0.56, 0.44, 0.06),
        (2.12, 0.68, 0.50, 0.05),
        (2.38, 0.44, 0.38, 0.03),
    ]
    n_seg = 24
    cloak_secs = []
    for z, rx, ry, pleat in cloak_levels:
        ring = []
        for s in range(n_seg):
            a = s * 2.0 * math.pi / n_seg
            # Deep organic cloak folds + trailing train toward +Y (rear)
            fold = 1.0 + pleat * math.cos(7.0 * a + z * 0.9) + 0.06 * math.sin(11.0 * a)
            rear_sweep = 1.18 if math.sin(a) > 0.0 else 0.92
            x = math.cos(a) * rx * fold
            y = math.sin(a) * ry * fold * rear_sweep + (0.14 * (1.0 - z / 2.4) if math.sin(a) > 0.0 else 0.0)
            ring.append((x, y, z))
        cloak_secs.append(ring)
    mb.add_loft(cloak_secs, 0)

    # 2. Open-front draped abyssal hood / cowl (frames face from behind & above, NEVER buries mask or eyes!)
    # Sculpted crescent hood arch sweeping around back (+Y) and sides (±X), open toward front (-Y)
    cowl_levels = [
        (2.26, 0.42, 0.34, 0.16),
        (2.44, 0.50, 0.40, 0.18),
        (2.68, 0.48, 0.42, 0.16),
        (2.90, 0.34, 0.36, 0.14),
        (3.04, 0.14, 0.22, 0.14),
    ]
    cowl_secs = []
    for z, rx, ry, y_off in cowl_levels:
        ring = []
        # Thick horseshoe cowl profile open in front (-Y): outer arc (-0.20pi .. +1.20pi), inner return
        for s in range(9):
            a = -0.18 * math.pi + (s / 8.0) * (1.36 * math.pi)
            x = math.cos(a) * rx
            y = math.sin(a) * ry + y_off
            ring.append((x, y, z))
        for s in range(8, -1, -1):
            a = -0.18 * math.pi + (s / 8.0) * (1.36 * math.pi)
            x = math.cos(a) * (rx * 0.78)
            y = math.sin(a) * (ry * 0.78) + y_off
            ring.append((x, y, z))
        cowl_secs.append(ring)
    mb.add_loft(cowl_secs, 0)
    # Overhanging pointed hood peak crest arching cleanly ABOVE the brow (z=2.84..3.04)
    mb.add_box((0.0, -0.14, 2.94), (0.56, 0.44, 0.14), 0, bevel=0.04, rot_euler=(0.24, 0.0, 0.0))
    mb.add_torus(0.42, 0.032, 0.032, 24, 8, 1, center=(0.0, -0.18, 2.58), rot_euler=(math.pi * 0.5, 0, 0))

    # Dark sculpted visage core recessed inside the open hood (front face sits at y=-0.26)
    mb.add_uvsphere((0.0, -0.02, 2.54), 0.24, 16, 12, 2, scale=(0.90, 1.00, 1.16))

    # 3. Armored obsidian chest cuirass, rib spikes & glowing abyss heart core (facing -Y)
    mb.add_box((0.0, -0.36, 1.88), (0.56, 0.24, 0.68), 2, bevel=0.05)
    mb.add_icosphere((0.0, -0.45, 1.92), 0.14, 2, 3, scale=(0.9, 0.65, 1.35))
    mb.add_torus(0.20, 0.032, 0.032, 20, 8, 1, center=(0.0, -0.46, 1.92), rot_euler=(math.pi * 0.5, 0, 0))
    for k in range(3):
        rz = 1.62 + k * 0.18
        mb.add_sym_box((0.26 + k * 0.04, -0.34, rz), (0.34, 0.14, 0.06), 1, bevel=0.015, rot_euler=(0.15, 0.25, -0.32))

    # 4. Towering spiked gothic pauldrons & floating spectral claw arms
    for side in (-1.0, 1.0):
        mb.add_box((side * 0.68, 0.00, 2.24), (0.48, 0.52, 0.26), 2, bevel=0.05, rot_euler=(0.08, side * 0.34, 0.0))
        mb.add_box((side * 0.78, 0.00, 2.38), (0.34, 0.42, 0.16), 1, bevel=0.03, rot_euler=(0.05, side * 0.48, 0.0))
        mb.add_tube_path([
            ((side * 0.74, 0.02, 2.34), 0.095),
            ((side * 0.96, 0.08, 2.60), 0.065),
            ((side * 1.06, 0.14, 2.90), 0.022),
        ], 8, 2)
        mb.add_tube_path([
            ((side * 0.62, -0.02, 2.08), 0.18),
            ((side * 0.80, -0.22, 1.68), 0.15),
            ((side * 0.72, -0.52, 1.48), 0.10),
        ], 10, 0)
        mb.add_torus(0.11, 0.028, 0.035, 14, 8, 1, center=(side * 0.73, -0.48, 1.50), rot_euler=(0.8, side * 0.3, 0.0))
        for fi in (-1, 0, 1):
            p_start = (side * 0.71 + fi * 0.045, -0.54, 1.46 + fi * 0.02)
            p_end = (side * 0.68 + fi * 0.06, -0.76, 1.34 + fi * 0.03)
            mb.add_tube_between(p_start, p_end, 0.024, 0.006, 6, 2)

    # 5. Floating jagged obsidian shard crown / abyssal halo behind cowl (reaching z=3.25)
    mb.add_torus(0.68, 0.035, 0.035, 32, 8, 1, center=(0.0, 0.24, 2.52), rot_euler=(math.pi * 0.5, 0, 0))
    for k in range(7):
        ang = -0.75 * math.pi + k * (1.50 * math.pi / 6.0) + math.pi * 0.5
        sx = math.cos(ang) * 0.80
        sz = 2.48 + math.sin(ang) * 0.72
        if sz < 1.95:
            continue
        dir_v = Vector((math.cos(ang), 0.15, math.sin(ang))).normalized()
        tip = Vector((sx, 0.24, sz)) + dir_v * (0.28 if k % 2 == 0 else 0.18)
        base_p = Vector((sx, 0.24, sz)) - dir_v * 0.12
        mb.add_tube_between(base_p, tip, 0.065, 0.010, 6, 2 if k % 2 == 0 else 3)

    # Floating abyssal energy girdle & hem rune nodes
    mb.add_torus(0.58, 0.04, 0.05, 24, 8, 1, center=(0.0, -0.02, 1.42))
    for k in range(8):
        a = k * 2.0 * math.pi / 8.0
        mb.add_icosphere((math.cos(a) * 0.62, math.sin(a) * 0.52, 1.42), 0.052, 1, 3)

    body_obj = mb.finalize_object(target_unity_dims=None, pivot_mode="preserve")

    # 6. NightmareBoss_HalfMask — prominently visible sculpted Anunnaki golden half-mask facing Blender -Y (= Unity +Z)
    mm = MeshBuilder("NightmareBoss_HalfMask", [m_gold, m_obs, m_glow])
    mask_secs = []
    for zi, (z, w_span, y_curve) in enumerate([
        (2.30, 0.16, -0.28),
        (2.42, 0.26, -0.34),
        (2.56, 0.30, -0.36),
        (2.70, 0.28, -0.35),
        (2.82, 0.18, -0.30),
    ]):
        ring = []
        for s in range(5):
            t = s / 4.0
            ang = -0.15 + t * 1.15
            x = -math.sin(ang) * w_span - 0.01
            y = y_curve + (1.0 - math.cos(ang)) * 0.16
            ring.append((x, y, z))
        for s in range(4, -1, -1):
            t = s / 4.0
            ang = -0.15 + t * 1.15
            x = -math.sin(ang) * (w_span - 0.035) - 0.01
            y = y_curve + 0.05 + (1.0 - math.cos(ang)) * 0.15
            ring.append((x, y, z))
        mask_secs.append(ring)
    mm.add_loft(mask_secs, 0)
    # Filigree sunburst crown spikes + carved brow gem proudly visible on front!
    for k in range(5):
        ang = -0.08 + k * 0.24
        p0 = (-0.03 - math.sin(ang) * 0.20, -0.34 + (1.0 - math.cos(ang)) * 0.12, 2.76)
        p1 = (-0.05 - math.sin(ang) * 0.32, -0.36 + (1.0 - math.cos(ang)) * 0.14, 2.98 + (0.07 if k == 2 else 0.0))
        mm.add_tube_between(p0, p1, 0.025, 0.006, 6, 0)
    mm.add_icosphere((-0.14, -0.37, 2.74), 0.042, 1, 2)
    mask_obj = mm.finalize_object(target_unity_dims=None, pivot_mode="preserve")

    # 7. NightmareBoss_EyeL & NightmareBoss_EyeR (proudly gleaming in front of face cavity at y=-0.38!)
    eye_objs = []
    for ename, eloc in (("NightmareBoss_EyeL", (0.12, -0.38, 2.57)), ("NightmareBoss_EyeR", (-0.12, -0.38, 2.57))):
        me = MeshBuilder(ename, [m_eye, m_glow, m_gold])
        me.add_icosphere((0.0, 0.0, 0.0), 0.068, 2, 0, scale=(1.22, 0.72, 0.72))
        me.add_torus(0.080, 0.014, 0.014, 16, 6, 1, center=(0.0, 0.01, 0.0), rot_euler=(math.pi * 0.5, 0, 0))
        eye_objs.append(me.finalize_object(target_unity_dims=None, pivot_mode="preserve", location=eloc))

    return [body_obj, mask_obj] + eye_objs


def build_dream_chest():
    """
    2. dream_chest.fbx — Sculpted Astral Dream Chest (2 named meshes, ~1,650 tris for 350x performance):
       - DreamChest_Base (grounded minY=0.000m, front lock facing Blender -Y = Unity +Z)
       - DreamChest_Lid (pivot at back hinge Blender (0, +0.44, 0.78) = Unity (0, 0.78, -0.44))
       Combined Unity dims: ~(1.42, 1.16, 1.00).
    """
    m_body = make_pbr_mat("Mat_DreamChest_Body", (0.28, 0.24, 0.44), metallic=0.42, roughness=0.38)
    m_gold = make_pbr_mat("Mat_DreamChest_Gold", (0.90, 0.72, 0.30), metallic=0.92, roughness=0.22)
    m_gem = make_pbr_mat("Mat_DreamChest_RuneGem", (0.35, 0.90, 1.00), metallic=0.15, roughness=0.12,
                         emission_srgb=(0.45, 0.92, 1.00), emission_strength=4.2)
    m_int = make_pbr_mat("Mat_DreamChest_Interior", (0.10, 0.07, 0.16), metallic=0.18, roughness=0.65)
    mats = [m_body, m_gold, m_gem, m_int]

    # --- Base (Z: 0.00 to 0.78, X: -0.71..+0.71, Y: -0.50..+0.50) ---
    mb = MeshBuilder("DreamChest_Base", mats)
    # 4 Corner plinth feet (grounded at z=0.0)
    for sx in (-0.58, 0.58):
        for sy in (-0.37, 0.37):
            mb.add_box((sx, sy, 0.06), (0.22, 0.20, 0.12), 1, bevel=0.025, bevel_segs=1)
    # Tapered sculpted coffer hull
    hull_secs = [
        [(-0.62, -0.40, 0.10), (0.62, -0.40, 0.10), (0.62, 0.40, 0.10), (-0.62, 0.40, 0.10)],
        [(-0.68, -0.45, 0.74), (0.68, -0.45, 0.74), (0.68, 0.45, 0.74), (-0.68, 0.45, 0.74)],
    ]
    mb.add_loft(hull_secs, 0)
    # Recessed interior top pad + gilded upper rim molding
    mb.add_box((0.0, 0.0, 0.745), (1.22, 0.76, 0.05), 3)
    mb.add_box((0.0, -0.44, 0.74), (1.38, 0.09, 0.08), 1, bevel=0.015, bevel_segs=1)
    mb.add_box((0.0, 0.44, 0.74), (1.38, 0.09, 0.08), 1, bevel=0.015, bevel_segs=1)
    mb.add_sym_box((0.66, 0.0, 0.74), (0.09, 0.90, 0.08), 1, bevel=0.015, bevel_segs=1)
    # Vertical gilded corner pilasters & center front lock escutcheon (-Y front)
    for sx in (-0.65, 0.65):
        for sy in (-0.43, 0.43):
            mb.add_box((sx, sy, 0.42), (0.10, 0.10, 0.62), 1, bevel=0.015, bevel_segs=1)
    # Front star-lock plate & glowing astral rune crystal facing Blender -Y (Unity +Z)
    mb.add_box((0.0, -0.47, 0.60), (0.30, 0.06, 0.28), 1, bevel=0.015, bevel_segs=1)
    mb.add_icosphere((0.0, -0.50, 0.60), 0.085, 1, 2, scale=(1.0, 0.55, 1.25))
    # Side carrying rings
    for sx in (-0.70, 0.70):
        mb.add_torus(0.11, 0.022, 0.022, 12, 6, 1, center=(sx, 0.0, 0.46), rot_euler=(0.0, math.pi * 0.5, 0.0))
    base_obj = mb.finalize_object(target_unity_dims=None, pivot_mode="preserve")

    # --- Lid (origin at back hinge Blender (0, +0.44, 0.78) -> Unity (0, 0.78, -0.44)) ---
    ml = MeshBuilder("DreamChest_Lid", mats)
    # Vaulted arch loft running along X from -0.69 to +0.69, relative to hinge Y=0, Z=0 (front is Y=-0.88)
    arch_profile = [
        (-0.88, 0.00), (-0.88, 0.14), (-0.76, 0.28), (-0.58, 0.35),
        (-0.44, 0.37), (-0.30, 0.35), (-0.12, 0.28), (0.00, 0.14), (0.00, 0.00),
    ]
    lid_secs = [[(x, y, z) for y, z in arch_profile] for x in (-0.69, -0.64, 0.64, 0.69)]
    ml.add_loft(lid_secs, 0)
    # 3 Arched gilded iron-gold reinforcement bands across the lid
    for bx in (-0.64, 0.0, 0.64):
        band_secs = [[(bx + dx, y * 1.03 + 0.013, z * 1.05 + 0.005) for y, z in arch_profile] for dx in (-0.055, 0.055)]
        ml.add_loft(band_secs, 1)
    # Crown crest spine + glowing top gem + front clasp tongue
    ml.add_box((0.0, -0.44, 0.365), (1.36, 0.10, 0.05), 1, bevel=0.012, bevel_segs=1)
    ml.add_icosphere((0.0, -0.44, 0.38), 0.075, 1, 2, scale=(1.5, 0.85, 0.65))
    ml.add_box((0.0, -0.90, 0.06), (0.16, 0.05, 0.16), 1, bevel=0.01, bevel_segs=1)
    lid_obj = ml.finalize_object(target_unity_dims=None, pivot_mode="preserve", location=(0.0, 0.44, 0.78))

    return [base_obj, lid_obj]


def build_dream_floating_tome():
    """3. dream_floating_tome.fbx — Sculpted open levitating grimoire (1.36, 0.88, 1.05), centered."""
    mats = [
        make_pbr_mat("Mat_DreamTome_Leather", (0.24, 0.11, 0.36), metallic=0.22, roughness=0.48),
        make_pbr_mat("Mat_DreamTome_GoldTrim", (0.92, 0.74, 0.30), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_DreamTome_Pages", (0.94, 0.88, 0.76), metallic=0.02, roughness=0.72),
        make_pbr_mat("Mat_DreamTome_RuneGlow", (0.40, 0.92, 1.00), metallic=0.10, roughness=0.15,
                     emission_srgb=(0.45, 0.92, 1.00), emission_strength=4.5),
    ]
    mb = MeshBuilder("DreamFloatingTome", mats)
    # Spine trough along Y
    mb.add_box((0.0, 0.0, -0.18), (0.18, 1.00, 0.10), 0, bevel=0.025)
    for ry in (-0.36, -0.12, 0.12, 0.36):
        mb.add_box((0.0, ry, -0.23), (0.22, 0.055, 0.045), 1, bevel=0.01)

    # Open wing covers (left & right angled upward at ~22 deg) + gilded corner clasps
    for side in (-1.0, 1.0):
        ang = side * 0.36
        cx = side * 0.36
        mb.add_box((cx, 0.0, -0.06), (0.62, 1.02, 0.06), 0, bevel=0.018, rot_euler=(0.0, -ang, 0.0))
        # Gilded outer border bars & corner filigree medallions
        mb.add_box((side * 0.64, 0.0, 0.045), (0.06, 1.04, 0.07), 1, bevel=0.015, rot_euler=(0.0, -ang, 0.0))
        for sy in (-0.48, 0.48):
            mb.add_box((cx, sy, -0.06), (0.62, 0.06, 0.07), 1, bevel=0.015, rot_euler=(0.0, -ang, 0.0))
            mb.add_icosphere((side * 0.62, sy, 0.05), 0.048, 1, 1)

        # Curved stacked parchment page blocks (lofted smooth arch from spine to outer edge)
        page_secs = []
        for y in (-0.45, 0.0, 0.45):
            ring = []
            # Top arched curve of open pages
            for k in range(6):
                t = k / 5.0
                px = side * (0.04 + t * 0.56)
                pz = -0.04 + 0.17 * math.sin(t * math.pi * 0.78) + t * 0.11
                ring.append((px, y, pz))
            # Bottom surface hugging cover
            for k in range(5, -1, -1):
                t = k / 5.0
                px = side * (0.04 + t * 0.56)
                pz = -0.14 + t * 0.20
                ring.append((px, y, pz))
            page_secs.append(ring)
        mb.add_loft(page_secs, 2)

    # Two fanned turning pages hovering mid-turn
    for side, tilt in ((-1.0, 0.72), (1.0, 1.05)):
        mb.add_box((side * 0.18, 0.0, 0.16), (0.44, 0.86, 0.016), 2, bevel=0.004, rot_euler=(0.0, -side * tilt, 0.0))

    # Glowing levitating astral sigil crystal + orbiting rune ring hovering above the open pages!
    mb.add_torus(0.24, 0.018, 0.018, 28, 8, 1, center=(0.0, 0.0, 0.42), rot_euler=(0.25, -0.15, 0.0))
    mb.add_icosphere((0.0, 0.0, 0.44), 0.11, 1, 3, scale=(0.8, 0.8, 1.45))
    # Flowing gilded bookmark ribbon draping off front (-Y)
    mb.add_tube_path([((0.0, -0.44, -0.14), 0.026), ((0.05, -0.58, -0.26), 0.022), ((-0.04, -0.66, -0.40), 0.016)], 6, 1)

    return [mb.finalize_object(target_unity_dims=(1.36, 0.88, 1.05), pivot_mode="centered")]


def build_dream_escher_stairway():
    """4. dream_escher_stairway.fbx — Impossible surreal Escher terraced staircase module (4.80, 3.60, 4.80), centered."""
    mats = [
        make_pbr_mat("Mat_DreamEscher_Porcelain", (0.86, 0.84, 0.94), metallic=0.14, roughness=0.28),
        make_pbr_mat("Mat_DreamEscher_Gold", (0.90, 0.73, 0.32), metallic=0.92, roughness=0.20),
        make_pbr_mat("Mat_DreamEscher_Obsidian", (0.14, 0.13, 0.24), metallic=0.68, roughness=0.30),
        make_pbr_mat("Mat_DreamEscher_RuneGlow", (0.42, 0.88, 1.00), metallic=0.10, roughness=0.16,
                     emission_srgb=(0.45, 0.90, 1.00), emission_strength=4.2),
    ]
    mb = MeshBuilder("DreamEscherStairway", mats)

    # Central impossible keystone nexus plinth + glowing prism core
    mb.add_box((0.0, 0.0, 0.0), (1.35, 1.35, 1.35), 2, bevel=0.08)
    mb.add_torus(0.95, 0.075, 0.075, 28, 8, 1, center=(0.0, 0.0, 0.0))
    mb.add_torus(0.95, 0.075, 0.075, 28, 8, 1, center=(0.0, 0.0, 0.0), rot_euler=(math.pi * 0.5, 0.0, 0.0))
    mb.add_icosphere((0.0, 0.0, 0.0), 0.42, 2, 3)

    # 3 Orthogonal gravity-defying stair flights (upright + inverted + sideways)
    flight_rots = [
        (0.0, 0.0, 0.0),
        (math.pi * 0.5, 0.0, math.pi * 0.5),
        (math.pi, 0.0, math.pi * 0.5),
    ]
    for rot in flight_rots:
        mr = Euler(rot, "XYZ").to_matrix()
        # Landing arch slab at flight top
        lp = mr @ Vector((1.75, 1.35, 1.15))
        mb.add_box(lp, (1.10, 1.10, 0.24), 0, bevel=0.03, rot_euler=rot)
        mb.add_box(mr @ Vector((1.75, 1.35, 0.92)), (0.95, 0.95, 0.12), 1, bevel=0.02, rot_euler=rot)
        # 7 Sculpted marble treads + gilded stringer rails + baluster orb posts
        for s in range(7):
            u = -1.6 + s * 0.52
            z = -1.15 + s * 0.34
            p_step = mr @ Vector((u, 1.35, z))
            mb.add_box(p_step, (0.56, 1.05, 0.20), 0, bevel=0.025, rot_euler=rot)
            # Glowing rune strip inset on riser
            mb.add_box(mr @ Vector((u - 0.25, 1.35, z - 0.02)), (0.04, 0.82, 0.08), 3, rot_euler=rot)
            # Outer gilded balustrade post every 2 steps
            if s % 2 == 0:
                mb.add_prism(8, 0.045, 0.035, 0.65, mr @ Vector((u, 1.82, z + 0.38)), 1, rot_euler=rot)
                mb.add_icosphere(mr @ Vector((u, 1.82, z + 0.74)), 0.075, 1, 3)
        # Continuous angled handrail connecting flight
        p0 = mr @ Vector((-1.65, 1.82, -0.44))
        p1 = mr @ Vector((1.55, 1.82, 1.62))
        mb.add_tube_between(p0, p1, 0.055, 0.055, 10, 1)
        # Supporting gothic obelisk pillar underneath flight
        mb.add_tube_between(mr @ Vector((1.75, 1.35, 1.00)), mr @ Vector((1.75, 1.35, -1.25)), 0.16, 0.22, 8, 2)

    return [mb.finalize_object(target_unity_dims=(4.80, 3.60, 4.80), pivot_mode="centered")]


def build_dream_lucid_archway_door():
    """
    5. dream_lucid_archway_door.fbx — Ethereal moonlit astral archway (2.66, 5.10, 0.56), grounded minY=0.
       Guarantees clear 1.92m × 3.10m central doorway opening passing through Unity ±Z (= Blender ±Y).
    """
    mats = [
        make_pbr_mat("Mat_DreamArch_Marble", (0.86, 0.85, 0.94), metallic=0.14, roughness=0.28),
        make_pbr_mat("Mat_DreamArch_Gold", (0.92, 0.74, 0.30), metallic=0.92, roughness=0.20),
        make_pbr_mat("Mat_DreamArch_MoonCrystal", (0.48, 0.88, 1.00), metallic=0.20, roughness=0.14,
                     emission_srgb=(0.52, 0.92, 1.00), emission_strength=3.8),
        make_pbr_mat("Mat_DreamArch_RuneGlow", (0.98, 0.78, 0.36), metallic=0.15, roughness=0.18,
                     emission_srgb=(1.00, 0.82, 0.38), emission_strength=4.2),
    ]
    mb = MeshBuilder("DreamLucidArchway", mats)

    # Twin fluted columns at X = ±1.14 (leaving inner clear span X in [-0.96, +0.96] = 1.92m!)
    col_prof = [
        (0.24, 0.00), (0.24, 0.24), (0.20, 0.34), (0.16, 0.44),
        (0.15, 2.86), (0.19, 2.98), (0.24, 3.12), (0.22, 3.24),
    ]
    for sx in (-1.14, 1.14):
        # Stepped square base plinth (grounded at z=0.0)
        mb.add_box((sx, 0.0, 0.12), (0.50, 0.54, 0.24), 0, bevel=0.03)
        mb.add_box((sx, 0.0, 0.28), (0.42, 0.46, 0.12), 1, bevel=0.02)
        # Fluted shaft + capital
        mb.add_lathe(col_prof, 16, 0, center=(sx, 0.0, 0.0), flute_amp=0.07, flute_freq=8)
        # Decorative golden collar rings + glowing moon rune nodes along column
        for rz in (0.95, 1.75, 2.55):
            mb.add_torus(0.175, 0.028, 0.028, 16, 8, 1, center=(sx, 0.0, rz))
            mb.add_icosphere((sx, -0.18, rz), 0.038, 1, 3)
            mb.add_icosphere((sx, 0.18, rz), 0.038, 1, 3)
        # Capital cornice block & corner finials
        mb.add_box((sx, 0.0, 3.22), (0.48, 0.50, 0.16), 1, bevel=0.025)
        mb.add_prism(6, 0.08, 0.01, 0.42, (sx * 1.12, 0.0, 3.50), 2)

    # Sculpted grand semicircular double-molded arch above Z=3.15 (radius 1.14 -> inner clearance ~3.10..4.10m!)
    mb.add_arc_tube(1.14, 0.17, 0.22, 0.0, math.pi, 26, 10, 0, center=(0.0, 0.0, 3.15), rot_euler=(math.pi * 0.5, 0, 0))
    mb.add_arc_tube(1.28, 0.075, 0.12, -0.05, math.pi + 0.05, 26, 8, 1, center=(0.0, 0.0, 3.15), rot_euler=(math.pi * 0.5, 0, 0))
    mb.add_arc_tube(0.99, 0.045, 0.08, 0.0, math.pi, 24, 8, 3, center=(0.0, 0.0, 3.15), rot_euler=(math.pi * 0.5, 0, 0))

    # Radial solar-moon sunburst rays + keystone crystal spire at apex (reaches Z = 5.10m)
    for k in range(7):
        ang = 0.22 + k * ((math.pi - 0.44) / 6.0)
        p0 = (math.cos(ang) * 1.24, 0.0, 3.15 + math.sin(ang) * 1.24)
        len_r = 0.44 if k == 3 else (0.30 if k in (2, 4) else 0.22)
        p1 = (math.cos(ang) * (1.24 + len_r), 0.0, 3.15 + math.sin(ang) * (1.24 + len_r))
        mb.add_tube_between(p0, p1, 0.042, 0.008, 6, 1)

    # Keystone crest & suspended crescent-star spire at top
    mb.add_box((0.0, 0.0, 4.35), (0.36, 0.46, 0.42), 1, bevel=0.04)
    mb.add_torus(0.24, 0.036, 0.036, 20, 8, 1, center=(0.0, 0.0, 4.76), rot_euler=(math.pi * 0.5, 0, 0))
    mb.add_icosphere((0.0, 0.0, 4.76), 0.14, 1, 2, scale=(0.8, 0.7, 1.55))

    return [mb.finalize_object(target_unity_dims=(2.66, 5.10, 0.56), pivot_mode="grounded")]


def build_dream_astral_portal():
    """
    6. dream_astral_portal.fbx — Random Astral Portal (3 named meshes):
       - AstralPortal_Frame (grounded crescent-mirror plinth + outer obsidian-gold halo, minY=0)
       - AstralPortal_Ring (inner astrolabe spinning ring, pivot at Blender (0, 0, 2.00) = Unity (0, 2.00, 0))
       - AstralPortal_Membrane (rippled circular vortex disc at (0, 0, 2.00) with planar [0,1] UV for PD_DreamVeil)
       Combined Unity dims: ~(3.80, 4.20, 0.85).
    """
    m_obs = make_pbr_mat("Mat_DreamPortal_Obsidian", (0.12, 0.11, 0.20), metallic=0.72, roughness=0.28)
    m_gold = make_pbr_mat("Mat_DreamPortal_Gold", (0.94, 0.75, 0.30), metallic=0.94, roughness=0.20)
    m_core = make_pbr_mat("Mat_DreamPortal_StarCore", (0.58, 0.42, 1.00), metallic=0.15, roughness=0.15,
                          emission_srgb=(0.68, 0.50, 1.00), emission_strength=4.5)
    m_veil = make_pbr_mat("Mat_DreamPortal_VortexVeil", (0.42, 0.72, 1.00), metallic=0.05, roughness=0.12,
                          emission_srgb=(0.48, 0.78, 1.00), emission_strength=3.8)

    # --- Frame (grounded at z=0.0, reaches z=4.20, x in [-1.90, +1.90], y in [-0.425, +0.425]) ---
    mf = MeshBuilder("AstralPortal_Frame", [m_obs, m_gold, m_core])
    # Stepped octagonal threshold dais (grounded at z=0)
    mf.add_box((0.0, 0.0, 0.12), (2.75, 0.84, 0.24), 0, bevel=0.04)
    mf.add_box((0.0, 0.0, 0.28), (2.35, 0.68, 0.10), 1, bevel=0.025)
    # Outer obsidian-and-gold monolithic ring framing center (0, 0, 2.00)
    mf.add_torus(1.76, 0.14, 0.22, 36, 10, 0, center=(0.0, 0.0, 2.00), rot_euler=(math.pi * 0.5, 0, 0))
    mf.add_torus(1.90, 0.055, 0.08, 36, 8, 1, center=(0.0, 0.0, 2.00), rot_euler=(math.pi * 0.5, 0, 0), twist=2.0)
    # Flanking crystal obelisk buttresses on left & right
    for sx in (-1.64, 1.64):
        mf.add_prism(6, 0.26, 0.14, 1.35, (sx, 0.0, 0.80), 0, bevel=0.025)
        mf.add_icosphere((sx, 0.0, 1.62), 0.14, 1, 2, scale=(0.8, 0.8, 1.6))
    # Crown star finial at top (z=3.85..4.20)
    mf.add_box((0.0, 0.0, 3.88), (0.36, 0.34, 0.26), 1, bevel=0.03)
    mf.add_icosphere((0.0, 0.0, 4.08), 0.12, 1, 2, scale=(0.85, 0.75, 1.2))
    frame_obj = mf.finalize_object(target_unity_dims=None, pivot_mode="preserve")

    # --- Inner Spinning Astrolabe Ring (origin at (0, 0, 2.00)) ---
    mr = MeshBuilder("AstralPortal_Ring", [m_gold, m_obs, m_core])
    mr.add_torus(1.52, 0.085, 0.10, 36, 10, 0, center=(0.0, 0.0, 0.0), rot_euler=(math.pi * 0.5, 0, 0))
    mr.add_torus(1.38, 0.032, 0.038, 32, 8, 2, center=(0.0, 0.0, 0.0), rot_euler=(math.pi * 0.5, 0, 0))
    # 8 Astrolabe pointer chevrons pointing inward around the spinning ring
    for k in range(8):
        a = k * 2.0 * math.pi / 8.0
        p0 = (math.cos(a) * 1.56, 0.0, math.sin(a) * 1.56)
        p1 = (math.cos(a) * 1.24, 0.0, math.sin(a) * 1.24)
        mr.add_tube_between(p0, p1, 0.055 if k % 2 == 0 else 0.036, 0.008, 6, 0 if k % 2 == 0 else 2)
    ring_obj = mr.finalize_object(target_unity_dims=None, pivot_mode="preserve", location=(0.0, 0.0, 2.00))

    # --- Rippled Star-Vortex Membrane Disc (origin at (0, 0, 2.00), exact [0,1] planar XZ UV!) ---
    mm = MeshBuilder("AstralPortal_Membrane", [m_veil, m_core, m_gold])
    # Sculpted double-sided thin rippled lens disc (radius 1.46, thickness 0.04)
    sub = bmesh.new()
    rings_n = 5
    segs_n = 28
    front_rings = []
    back_rings = []
    vf_c = sub.verts.new((0.0, -0.028, 0.0))
    vb_c = sub.verts.new((0.0, 0.028, 0.0))
    for ri in range(1, rings_n + 1):
        frac = ri / rings_n
        rad = 1.46 * frac
        ripple = 0.018 * math.sin(frac * math.pi * 3.0) * (1.0 - 0.5 * frac)
        fr, br = [], []
        for s in range(segs_n):
            a = s * 2.0 * math.pi / segs_n
            x, z = math.cos(a) * rad, math.sin(a) * rad
            th = 0.016 * (1.0 - 0.4 * frac) + 0.006
            fr.append(sub.verts.new((x, -th + ripple, z)))
            br.append(sub.verts.new((x, th + ripple, z)))
        front_rings.append(fr)
        back_rings.append(br)
    # Center fans
    for s in range(segs_n):
        sn = (s + 1) % segs_n
        sub.faces.new((vf_c, front_rings[0][s], front_rings[0][sn]))
        sub.faces.new((vb_c, back_rings[0][sn], back_rings[0][s]))
    # Concentric quads
    for ri in range(rings_n - 1):
        for s in range(segs_n):
            sn = (s + 1) % segs_n
            sub.faces.new((front_rings[ri][s], front_rings[ri + 1][s], front_rings[ri + 1][sn], front_rings[ri][sn]))
            sub.faces.new((back_rings[ri][sn], back_rings[ri + 1][sn], back_rings[ri + 1][s], back_rings[ri][s]))
    # Outer watertight stitched rim
    for s in range(segs_n):
        sn = (s + 1) % segs_n
        sub.faces.new((front_rings[-1][s], back_rings[-1][s], back_rings[-1][sn], front_rings[-1][sn]))
    mm._merge_sub(sub, 0)
    mem_obj = mm.finalize_object(target_unity_dims=None, pivot_mode="preserve", uv_mode="planar_xz", location=(0.0, 0.0, 2.00))

    return [frame_obj, ring_obj, mem_obj]


def build_dream_abyss_pillar():
    """
    7. dream_abyss_pillar.fbx — Fluted fractured floating abyss/landing column (2.34, 2.00, 2.43):
       Centered at y=0 with PERFECTLY FLAT walkable top cap at y=+1.000m and base at y=-1.000m!
    """
    mats = [
        make_pbr_mat("Mat_DreamPillar_Obsidian", (0.18, 0.16, 0.28), metallic=0.45, roughness=0.40),
        make_pbr_mat("Mat_DreamPillar_GoldTrim", (0.90, 0.72, 0.30), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_DreamPillar_CrackGlow", (0.55, 0.92, 1.00), metallic=0.10, roughness=0.18,
                     emission_srgb=(0.55, 0.92, 1.00), emission_strength=3.8),
    ]
    mb = MeshBuilder("DreamAbyssPillar", mats)
    # Exact profile spanning Z = -1.000 to +1.000 with flat top at +1.000!
    prof = [
        (0.55, -1.00), (0.82, -0.82), (0.76, -0.60), (0.86, -0.25),
        (0.84, 0.35), (0.96, 0.68), (1.16, 0.84), (1.18, 0.96), (1.12, 1.00),
    ]
    mb.add_lathe(prof, 24, 0, flute_amp=0.055, flute_freq=12)
    # Beveled golden capital collar & mid-shaft fractured rings (strictly below z=0.96 so top stays flat!)
    mb.add_torus(1.14, 0.045, 0.045, 24, 8, 1, center=(0.0, 0.0, 0.88))
    mb.add_torus(0.92, 0.040, 0.036, 24, 8, 1, center=(0.0, 0.0, 0.12), rot_euler=(0.06, -0.04, 0.0))
    mb.add_torus(0.94, 0.025, 0.025, 24, 8, 2, center=(0.0, 0.0, -0.35), rot_euler=(-0.05, 0.05, 0.0))
    # 6 Vertical glowing astral fracture ribs recessed around shaft
    for k in range(6):
        a = k * 2.0 * math.pi / 6.0
        p0 = (math.cos(a) * 0.84, math.sin(a) * 0.84, -0.52)
        p1 = (math.cos(a) * 0.92, math.sin(a) * 0.92, 0.72)
        mb.add_tube_between(p0, p1, 0.032, 0.042, 6, 2)

    return [mb.finalize_object(target_unity_dims=(2.34, 2.00, 2.43), pivot_mode="centered")]


def build_dream_giant_astral_key():
    """
    8. dream_giant_astral_key.fbx — Colossal Celestial Skeleton Key (8.70, 21.65, 1.75) (< 24m!):
       Pivot at bow center (0,0,0): bow spans z=[-4.35, +4.35], shaft extends down to z=-17.30.
    """
    mats = [
        make_pbr_mat("Mat_DreamKey_Gold", (0.94, 0.75, 0.28), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_DreamKey_ObsidianInlay", (0.14, 0.13, 0.24), metallic=0.72, roughness=0.28),
        make_pbr_mat("Mat_DreamKey_StarCrystal", (0.48, 0.90, 1.00), metallic=0.15, roughness=0.14,
                     emission_srgb=(0.55, 0.94, 1.00), emission_strength=4.5),
    ]
    mb = MeshBuilder("DreamGiantAstralKey", mats)

    # 1. Grand celestial ring bow centered at (0, 0, 0), outer radius ~3.65m (+ spikes to 4.35m)
    mb.add_torus(3.35, 0.42, 0.56, 40, 12, 0, center=(0.0, 0.0, 0.0), rot_euler=(math.pi * 0.5, 0, 0))
    mb.add_torus(2.75, 0.18, 0.26, 36, 10, 1, center=(0.0, 0.0, 0.0), rot_euler=(math.pi * 0.5, 0, 0))
    # Quatrefoil inner rings + suspended star-prism core at bow center
    for k in range(4):
        a = k * math.pi * 0.5 + math.pi * 0.25
        mb.add_torus(0.95, 0.16, 0.22, 20, 8, 0, center=(math.cos(a) * 1.75, 0.0, math.sin(a) * 1.75), rot_euler=(math.pi * 0.5, 0, 0))
    mb.add_icosphere((0.0, 0.0, 0.0), 0.72, 1, 2, scale=(1.0, 0.75, 1.35))
    # 8 Radial solar spikes around bow rim (reaching ±4.35 in X & +4.35 in Z)
    for k in range(8):
        a = k * 2.0 * math.pi / 8.0
        if abs(math.sin(a) + 1.0) < 0.08:
            continue  # leave bottom open for shaft collar
        p0 = (math.cos(a) * 3.55, 0.0, math.sin(a) * 3.55)
        p1 = (math.cos(a) * 4.35, 0.0, math.sin(a) * 4.35)
        mb.add_tube_between(p0, p1, 0.24, 0.04, 8, 0)

    # 2. Tapered fluted shaft extending from z=-3.60 down to z=-17.30
    shaft_prof = [
        (0.16, -17.30), (0.44, -16.80), (0.54, -15.80), (0.48, -11.00),
        (0.56, -6.50), (0.70, -4.30), (0.76, -3.70), (0.62, -3.45),
    ]
    mb.add_lathe(shaft_prof, 18, 0, flute_amp=0.06, flute_freq=6)
    # Astrolabe shaft collar rings (outer diameter <= 1.75m in Unity Z)
    for rz, rr in ((-4.2, 0.76), (-7.4, 0.66), (-11.2, 0.62), (-16.2, 0.58)):
        mb.add_torus(rr, 0.10, 0.16, 22, 8, 1, center=(0.0, 0.0, rz))
        mb.add_torus(rr + 0.07, 0.045, 0.06, 22, 8, 2, center=(0.0, 0.0, rz))

    # 3. Ornate gothic filigree ward teeth on Blender -X (= Unity +X) side
    mb.add_box((-1.65, 0.0, -14.80), (2.75, 0.56, 0.72), 0, bevel=0.08)
    mb.add_box((-1.35, 0.0, -12.60), (2.15, 0.52, 0.64), 0, bevel=0.08)
    mb.add_box((-2.75, 0.0, -13.70), (0.56, 0.52, 2.85), 0, bevel=0.08)
    mb.add_box((-1.80, 0.0, -13.70), (0.42, 0.42, 2.15), 1, bevel=0.05)
    mb.add_icosphere((-2.75, 0.0, -13.70), 0.36, 1, 2)
    # Finial diamond at tip of shaft (z=-17.30)
    mb.add_icosphere((0.0, 0.0, -16.95), 0.42, 1, 2, scale=(0.8, 0.8, 1.25))

    return [mb.finalize_object(target_unity_dims=None, pivot_mode="preserve")]


def build_dream_ethereal_jellyfish():
    """
    9. dream_ethereal_jellyfish.fbx — Sculpted bioluminescent celestial jellyfish (2.60, 3.80, 2.60):
       Pivot at upper bell (0, 0, 0): bell apex at z=+0.50, scalloped dome to z=-0.65,
       sinuous flowing tentacles draping gracefully down to z=-3.30!
    """
    mats = [
        make_pbr_mat("Mat_DreamJelly_BellVeil", (0.48, 0.82, 1.00), metallic=0.10, roughness=0.18,
                     emission_srgb=(0.45, 0.78, 1.00), emission_strength=2.2),
        make_pbr_mat("Mat_DreamJelly_CoreGlow", (0.98, 0.65, 1.00), metallic=0.08, roughness=0.14,
                     emission_srgb=(1.00, 0.62, 1.00), emission_strength=5.2),
        make_pbr_mat("Mat_DreamJelly_TentacleVeil", (0.38, 0.96, 0.92), metallic=0.08, roughness=0.20,
                     emission_srgb=(0.35, 0.92, 0.95), emission_strength=3.0),
    ]
    mb = MeshBuilder("DreamEtherealJellyfish", mats)

    # 1. Hollow thick sculpted scalloped dome bell (closed loop lathe -> 100% watertight manifold!)
    bell_prof = [
        (0.08, 0.50), (0.58, 0.42), (1.02, 0.16), (1.28, -0.22), (1.30, -0.56),
        (1.18, -0.64), (1.06, -0.48), (0.90, -0.10), (0.52, 0.24), (0.08, 0.34),
    ]
    mb.add_lathe(bell_prof, 28, 0, closed_loop=True, flute_amp=0.065, flute_freq=10)

    # Glowing star-nucleus gonads & floating crystal core inside the bell
    mb.add_icosphere((0.0, 0.0, 0.08), 0.36, 2, 1, scale=(1.1, 1.1, 0.78))
    mb.add_torus(0.58, 0.055, 0.045, 22, 8, 1, center=(0.0, 0.0, -0.14))

    # 4 Ruffled central oral arms spiraling down to z=-2.35
    for k in range(4):
        a0 = k * math.pi * 0.5 + 0.4
        pts = []
        for s in range(9):
            t = s / 8.0
            a = a0 + t * 2.1
            rad = 0.28 * (1.0 - 0.55 * t) + 0.09 * math.sin(t * math.pi * 3.0)
            z = -0.15 - t * 2.25
            r_tube = 0.095 * (1.0 - 0.72 * t) + 0.018
            pts.append(((math.cos(a) * rad, math.sin(a) * rad, z), r_tube))
        mb.add_tube_path(pts, 7, 1)

    # 8 Sinuous flowing spiral outer tentacles draping from bell margin down to z=-3.30
    for k in range(8):
        a0 = k * 2.0 * math.pi / 8.0
        pts = []
        max_drop = 3.30 if k % 2 == 0 else 2.75
        for s in range(10):
            t = s / 9.0
            a = a0 + 0.45 * math.sin(t * math.pi * 2.0 + k)
            rad = 1.06 * (1.0 - 0.52 * t) + 0.14 * math.sin(t * math.pi * 3.0)
            z = -0.52 - t * (max_drop - 0.52)
            r_tube = 0.052 * (1.0 - 0.70 * t) + 0.012
            pts.append(((math.cos(a) * rad, math.sin(a) * rad, z), r_tube))
        mb.add_tube_path(pts, 6, 2)

    return [mb.finalize_object(target_unity_dims=None, pivot_mode="preserve")]


# ==============================================================================
# PART B — 11 MODULAR ARCHITECTURAL, VEIL & FALLBACK ASSETS
# ==============================================================================

def build_dream_aura_orb():
    """10. dream_aura_orb.fbx — Faceted astral crystal halo (~420 tris for 350x chests!), (1.0, 1.0, 1.0)."""
    mats = [
        make_pbr_mat("Mat_DreamAura_Core", (1.00, 0.86, 0.45), metallic=0.10, roughness=0.14,
                     emission_srgb=(1.00, 0.85, 0.42), emission_strength=4.8),
        make_pbr_mat("Mat_DreamAura_Halo", (0.58, 0.90, 1.00), metallic=0.20, roughness=0.18,
                     emission_srgb=(0.55, 0.90, 1.00), emission_strength=3.2),
        make_pbr_mat("Mat_DreamAura_Spark", (0.98, 0.65, 1.00), metallic=0.10, roughness=0.16,
                     emission_srgb=(1.00, 0.68, 1.00), emission_strength=3.8),
    ]
    mb = MeshBuilder("DreamAuraOrb", mats)
    mb.add_icosphere((0.0, 0.0, 0.0), 0.24, 1, 0, scale=(0.85, 0.85, 1.25))
    mb.add_torus(0.45, 0.032, 0.032, 16, 6, 1, center=(0.0, 0.0, 0.0), rot_euler=(0.55, 0.35, 0.0))
    mb.add_torus(0.45, 0.028, 0.028, 16, 6, 2, center=(0.0, 0.0, 0.0), rot_euler=(-0.60, 0.95, 0.0))
    return [mb.finalize_object(target_unity_dims=(1.00, 1.00, 1.00), pivot_mode="centered", uv_mode="spherical")]


def build_dream_veil_membrane():
    """
    11. dream_veil_membrane.fbx — Rippled astral curtain panel (1.00, 1.00, 0.06), centered:
        Exact [0,1]x[0,1] planar XZ UVMap so PD_DreamVeil scroll/swirl/fresnel renders flawlessly!
    """
    mats = [
        make_pbr_mat("Mat_DreamVeil_Curtain", (0.52, 0.88, 1.00), metallic=0.05, roughness=0.14,
                     emission_srgb=(0.55, 0.90, 1.00), emission_strength=3.4),
        make_pbr_mat("Mat_DreamVeil_RimEdge", (0.98, 0.82, 0.42), metallic=0.25, roughness=0.20,
                     emission_srgb=(1.00, 0.84, 0.42), emission_strength=4.0),
        make_pbr_mat("Mat_DreamVeil_Filigree", (0.78, 0.56, 1.00), metallic=0.15, roughness=0.16,
                     emission_srgb=(0.82, 0.60, 1.00), emission_strength=3.8),
    ]
    mb = MeshBuilder("DreamVeilMembrane", mats)

    # Sculpted watertight thin rippled slab grid (8x10)
    sub = bmesh.new()
    nx, nz = 8, 10
    fg = []
    bg = []
    for iz in range(nz + 1):
        v = iz / nz
        z = -0.5 + v
        frow, brow = [], []
        for ix in range(nx + 1):
            u = ix / nx
            x = -0.5 + u
            wave = 0.018 * math.sin(u * math.pi * 2.0) * math.sin(v * math.pi)
            th = 0.012
            frow.append(sub.verts.new((x, -th + wave, z)))
            brow.append(sub.verts.new((x, th + wave, z)))
        fg.append(frow)
        bg.append(brow)
    for iz in range(nz):
        for ix in range(nx):
            sub.faces.new((fg[iz][ix], fg[iz][ix + 1], fg[iz + 1][ix + 1], fg[iz + 1][ix]))
            sub.faces.new((bg[iz][ix + 1], bg[iz][ix], bg[iz + 1][ix], bg[iz + 1][ix + 1]))
    # Stitch all 4 perimeter edges watertight
    for ix in range(nx):
        sub.faces.new((fg[0][ix + 1], fg[0][ix], bg[0][ix], bg[0][ix + 1]))
        sub.faces.new((fg[nz][ix], fg[nz][ix + 1], bg[nz][ix + 1], bg[nz][ix]))
    for iz in range(nz):
        sub.faces.new((fg[iz][0], fg[iz + 1][0], bg[iz + 1][0], bg[iz][0]))
        sub.faces.new((fg[iz + 1][nx], fg[iz][nx], bg[iz][nx], bg[iz + 1][nx]))
    mb._merge_sub(sub, 0)

    # Subtle glowing side edge trims & center astral diamond filigree
    mb.add_sym_box((0.49, 0.0, 0.0), (0.022, 0.045, 0.99), 1)
    mb.add_icosphere((0.0, 0.0, 0.0), 0.09, 1, 2, scale=(0.65, 0.32, 1.35))

    return [mb.finalize_object(target_unity_dims=(1.00, 1.00, 0.06), pivot_mode="centered", uv_mode="planar_xz")]


def build_dream_door_leaf():
    """12. dream_door_leaf.fbx — Carved double-sided gothic astral door panel (1.90, 3.05, 0.26), centered."""
    mats = [
        make_pbr_mat("Mat_DreamDoor_WoodObsidian", (0.20, 0.14, 0.30), metallic=0.35, roughness=0.42),
        make_pbr_mat("Mat_DreamDoor_GoldTrim", (0.92, 0.74, 0.30), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_DreamDoor_RuneInlay", (0.45, 0.90, 1.00), metallic=0.12, roughness=0.16,
                     emission_srgb=(0.48, 0.92, 1.00), emission_strength=4.0),
    ]
    mb = MeshBuilder("DreamDoorLeaf", mats)
    # Main heavy carved slab
    mb.add_box((0.0, 0.0, 0.0), (1.86, 0.14, 3.00), 0, bevel=0.025)
    # Raised perimeter frame rails & center stile on both faces
    for sy in (-0.085, 0.085):
        mb.add_box((0.0, sy, 1.38), (1.84, 0.05, 0.22), 1, bevel=0.012)
        mb.add_box((0.0, sy, -1.38), (1.84, 0.05, 0.22), 1, bevel=0.012)
        mb.add_box((0.0, sy, 0.0), (1.84, 0.05, 0.18), 1, bevel=0.012)
        mb.add_sym_box((0.82, sy, 0.0), (0.20, 0.05, 2.98), 1, bevel=0.012)
        # Upper & lower recessed molded gothic relief panels
        for pz in (-0.70, 0.70):
            mb.add_box((0.0, sy * 0.92, pz), (1.18, 0.04, 0.96), 0, bevel=0.02)
            mb.add_box((0.0, sy * 1.15, pz), (0.98, 0.025, 0.78), 1, bevel=0.01)
            mb.add_icosphere((0.0, sy * 1.30, pz), 0.14, 1, 2, scale=(1.0, 0.35, 1.35))
        # Sculpted astral ring-knocker on handle side (x=+0.66)
        mb.add_icosphere((0.64, sy * 1.15, -0.04), 0.08, 1, 1, scale=(1.0, 0.65, 1.0))
        mb.add_torus(0.11, 0.022, 0.022, 16, 6, 1, center=(0.64, sy * 1.35, -0.14), rot_euler=(math.pi * 0.5, 0, 0))
    return [mb.finalize_object(target_unity_dims=(1.90, 3.05, 0.26), pivot_mode="centered")]


def build_dream_labyrinth_wall():
    """13. dream_labyrinth_wall.fbx — Ornate dream hall labyrinth wall (6.50, 4.80, 0.88), centered."""
    mats = [
        make_pbr_mat("Mat_DreamWall_Stone", (0.76, 0.62, 0.82), metallic=0.14, roughness=0.42),
        make_pbr_mat("Mat_DreamWall_TrimGold", (0.92, 0.74, 0.30), metallic=0.90, roughness=0.22),
        make_pbr_mat("Mat_DreamWall_AlcoveGlow", (0.98, 0.56, 0.88), metallic=0.10, roughness=0.18,
                     emission_srgb=(1.00, 0.60, 0.90), emission_strength=3.4),
    ]
    mb = MeshBuilder("DreamLabyrinthWall", mats)
    # Core wall slab
    mb.add_box((0.0, 0.0, 0.0), (6.36, 0.56, 4.42), 0, bevel=0.04)
    # Stepped base plinth & molded upper dentil cornice
    mb.add_box((0.0, 0.0, -2.18), (6.50, 0.84, 0.44), 0, bevel=0.04)
    mb.add_box((0.0, 0.0, -1.92), (6.46, 0.74, 0.12), 1, bevel=0.02)
    mb.add_box((0.0, 0.0, 2.18), (6.50, 0.88, 0.42), 0, bevel=0.04)
    mb.add_box((0.0, 0.0, 1.94), (6.46, 0.76, 0.12), 1, bevel=0.02)
    # 3 Fluted vertical pilasters (left, center, right)
    for px in (-2.95, 0.0, 2.95):
        mb.add_box((px, 0.0, 0.0), (0.54, 0.78, 4.24), 0, bevel=0.04)
        mb.add_box((px, 0.0, 1.76), (0.62, 0.84, 0.18), 1, bevel=0.02)
        mb.add_box((px, 0.0, -1.76), (0.62, 0.84, 0.18), 1, bevel=0.02)
    # Twin arched alcove frames & central solar medallion on both faces
    for sy in (-0.32, 0.32):
        for ax in (-1.48, 1.48):
            mb.add_arc_tube(0.88, 0.07, 0.09, 0.0, math.pi, 18, 8, 1, center=(ax, sy, 0.62), rot_euler=(math.pi * 0.5, 0, 0))
            mb.add_box((ax - 0.88, sy, -0.35), (0.12, 0.14, 2.00), 1, bevel=0.02)
            mb.add_box((ax + 0.88, sy, -0.35), (0.12, 0.14, 2.00), 1, bevel=0.02)
            mb.add_icosphere((ax, sy * 1.12, 0.62), 0.22, 1, 2, scale=(1.0, 0.35, 1.35))
        mb.add_torus(0.36, 0.045, 0.05, 20, 8, 1, center=(0.0, sy * 1.30, 0.15), rot_euler=(math.pi * 0.5, 0, 0))
        mb.add_icosphere((0.0, sy * 1.34, 0.15), 0.18, 1, 2, scale=(1.0, 0.45, 1.0))
    return [mb.finalize_object(target_unity_dims=(6.50, 4.80, 0.88), pivot_mode="centered")]


def build_dream_hall_platform():
    """
    14. dream_hall_platform.fbx — Ornate octagonal celestial porcelain sanctuary disc (20.00, 0.50, 20.00) (< 24m!):
        Flat walkable top at y=0.000m, base at y=-0.500m! Mesh named DreamHallMedallion (0 GroundTokens!).
    """
    mats = [
        make_pbr_mat("Mat_DreamHall_Porcelain", (0.86, 0.84, 0.94), metallic=0.14, roughness=0.26),
        make_pbr_mat("Mat_DreamHall_GoldInlay", (0.92, 0.74, 0.30), metallic=0.92, roughness=0.20),
        make_pbr_mat("Mat_DreamHall_StarRim", (0.48, 0.88, 1.00), metallic=0.18, roughness=0.16,
                     emission_srgb=(0.50, 0.90, 1.00), emission_strength=3.0),
    ]
    mb = MeshBuilder("DreamHallMedallion", mats)
    # Main octagonal sanctuary dais slab (porcelain top recessed -0.025 so golden astrolabe inlay gleams flush at z=0.000!)
    prof = [(8.6, -0.50), (9.6, -0.34), (10.0, -0.14), (10.0, -0.04), (9.85, -0.025)]
    mb.add_lathe(prof, 32, 0)
    # Visible gleaming concentric astrolabe golden inlay rings & 8-point star rays topping cleanly at z=0.000!
    for rr in (2.8, 5.8, 8.8, 9.75):
        mb.add_torus(rr, 0.16, 0.024, 40, 8, 1, center=(0.0, 0.0, -0.024))
    mb.add_torus(9.92, 0.10, 0.08, 40, 8, 2, center=(0.0, 0.0, -0.12))
    mb.add_torus(1.45, 0.10, 0.024, 32, 8, 2, center=(0.0, 0.0, -0.024))
    for k in range(8):
        a = k * math.pi * 0.25
        mb.add_box((math.cos(a) * 5.6, math.sin(a) * 5.6, -0.018), (6.8, 0.28, 0.036), 1, rot_euler=(0, 0, a))
        mb.add_prism(8, 0.52, 0.44, 0.08, (math.cos(a) * 9.25, math.sin(a) * 9.25, -0.04), 2)
    return [mb.finalize_object(target_unity_dims=(20.00, 0.50, 20.00), pivot_mode="top_zero")]


def build_dream_tome_closed():
    """15. dream_tome_closed.fbx — Monumental closed arcane tome (1.00, 1.00, 1.00), centered."""
    mats = [
        make_pbr_mat("Mat_DreamTome_Leather", (0.28, 0.14, 0.40), metallic=0.20, roughness=0.48),
        make_pbr_mat("Mat_DreamTome_GoldTrim", (0.92, 0.74, 0.30), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_DreamTome_Pages", (0.94, 0.88, 0.76), metallic=0.02, roughness=0.72),
    ]
    mb = MeshBuilder("DreamTomeClosed", mats)
    # Recessed parchment page block
    mb.add_box((0.03, 0.0, 0.0), (0.86, 0.74, 0.90), 2, bevel=0.02)
    # Front & back hardcover boards + rounded spine on -X (outer surface at y = ±0.45)
    mb.add_box((0.0, -0.40, 0.0), (0.94, 0.10, 0.98), 0, bevel=0.02)
    mb.add_box((0.0, 0.40, 0.0), (0.94, 0.10, 0.98), 0, bevel=0.02)
    mb.add_box((-0.44, 0.0, 0.0), (0.14, 0.92, 0.98), 0, bevel=0.035)
    # Raised golden spine ribs, proud cover border rails & corner guards (strictly non-coplanar!)
    for rz in (-0.34, -0.11, 0.11, 0.34):
        mb.add_box((-0.49, 0.0, rz), (0.06, 0.94, 0.055), 1, bevel=0.01)
    for sy in (-0.47, 0.47):
        # Outer gilded border frame strips + central star medallion
        mb.add_box((0.02, sy, 0.36), (0.68, 0.035, 0.06), 1, bevel=0.008)
        mb.add_box((0.02, sy, -0.36), (0.68, 0.035, 0.06), 1, bevel=0.008)
        mb.add_box((-0.29, sy, 0.0), (0.06, 0.035, 0.76), 1, bevel=0.008)
        mb.add_box((0.33, sy, 0.0), (0.06, 0.035, 0.76), 1, bevel=0.008)
        mb.add_torus(0.16, 0.024, 0.018, 18, 6, 1, center=(0.02, sy, 0.0), rot_euler=(math.pi * 0.5, 0, 0))
        for sz in (-0.43, 0.43):
            mb.add_box((0.40, sy, sz), (0.16, 0.045, 0.14), 1, bevel=0.01)
    mb.add_box((0.47, 0.0, 0.0), (0.08, 0.94, 0.18), 1, bevel=0.02)
    return [mb.finalize_object(target_unity_dims=(1.00, 1.00, 1.00), pivot_mode="centered")]


def build_dream_stair_step():
    """
    16. dream_stair_step.fbx — Sculpted cantilevered marble stair tread (2.66, 2.26, 1.33):
        Pivot at step deck center (0,0,0), flat walkable top at y=+0.18m (matches BoxCollider(2.6, 0.36, 1.25)!).
    """
    mats = [
        make_pbr_mat("Mat_DreamStep_Porcelain", (0.88, 0.86, 0.95), metallic=0.14, roughness=0.26),
        make_pbr_mat("Mat_DreamStep_Gold", (0.92, 0.74, 0.30), metallic=0.92, roughness=0.20),
        make_pbr_mat("Mat_DreamStep_OrbGlow", (0.48, 0.92, 1.00), metallic=0.12, roughness=0.14,
                     emission_srgb=(0.52, 0.94, 1.00), emission_strength=4.5),
    ]
    mb = MeshBuilder("DreamStairStep", mats)
    # Main bullnose marble tread (top at z=+0.18, bottom at z=-0.18)
    mb.add_box((0.0, 0.0, 0.0), (2.62, 1.26, 0.36), 0, bevel=0.045)
    mb.add_box((0.0, -0.60, 0.12), (2.66, 0.12, 0.10), 1, bevel=0.02)
    # Sculpted underside scroll corbel volute (z = -0.70 to -0.18)
    mb.add_box((0.0, 0.0, -0.34), (2.15, 0.78, 0.32), 0, bevel=0.06)
    mb.add_box((0.0, 0.0, -0.56), (1.35, 0.52, 0.24), 1, bevel=0.05)
    # Outer gilded baluster post & glowing crystal orb finial on outer end (-X -> Unity +X, z up to +1.56)
    bal_prof = [(0.16, 0.18), (0.14, 0.30), (0.08, 0.45), (0.11, 0.85), (0.07, 1.15), (0.13, 1.28)]
    mb.add_lathe(bal_prof, 14, 1, center=(-1.12, 0.0, 0.0))
    mb.add_icosphere((-1.12, 0.0, 1.44), 0.12, 2, 2)
    mb.add_torus(0.16, 0.022, 0.022, 16, 6, 1, center=(-1.12, 0.0, 1.44), rot_euler=(0.4, 0.2, 0.0))
    return [mb.finalize_object(target_unity_dims=None, pivot_mode="preserve")]


def build_dream_crystal_beam():
    """17. dream_crystal_beam.fbx — Chamfered fluted gilded-obsidian structural beam (1.00, 1.00, 1.00), centered."""
    mats = [
        make_pbr_mat("Mat_DreamBeam_Gold", (0.92, 0.74, 0.30), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_DreamBeam_Obsidian", (0.16, 0.15, 0.26), metallic=0.72, roughness=0.28),
        make_pbr_mat("Mat_DreamBeam_Energy", (0.48, 0.90, 1.00), metallic=0.12, roughness=0.16,
                     emission_srgb=(0.52, 0.92, 1.00), emission_strength=4.0),
    ]
    mb = MeshBuilder("DreamCrystalBeam", mats)
    # Core chamfered obsidian spar along Y (= Unity Z)
    mb.add_box((0.0, 0.0, 0.0), (0.80, 0.96, 0.80), 1, bevel=0.14)
    # 4 Longitudinal gilded edge rails + glowing energy inlays
    for sx in (-0.42, 0.42):
        for sz in (-0.42, 0.42):
            mb.add_box((sx, 0.0, sz), (0.16, 0.98, 0.16), 0, bevel=0.03)
    for sy in (-0.44, 0.0, 0.44):
        mb.add_box((0.0, sy, 0.0), (0.98, 0.12, 0.98), 0, bevel=0.025)
    mb.add_box((0.0, 0.0, 0.44), (0.20, 0.82, 0.06), 2)
    mb.add_box((0.0, 0.0, -0.44), (0.20, 0.82, 0.06), 2)
    return [mb.finalize_object(target_unity_dims=(1.00, 1.00, 1.00), pivot_mode="centered")]


def build_dream_hourglass_frame():
    """
    18. dream_hourglass_frame.fbx — Monumental astronomical hourglass monument (8.50, 17.35, 8.50) (< 24m!):
        Grounded minY=0.000m, clear hollow interior r < 3.55m for the procedural sand & glass bulb!
    """
    mats = [
        make_pbr_mat("Mat_DreamHG_Gold", (0.94, 0.76, 0.32), metallic=0.92, roughness=0.20),
        make_pbr_mat("Mat_DreamHG_Bronze", (0.46, 0.34, 0.22), metallic=0.84, roughness=0.32),
        make_pbr_mat("Mat_DreamHG_StarCrystal", (0.45, 0.90, 1.00), metallic=0.15, roughness=0.14,
                     emission_srgb=(0.48, 0.92, 1.00), emission_strength=4.2),
    ]
    mb = MeshBuilder("DreamHourglassFrame", mats)

    # Bottom octagonal dentil plinth plate (grounded z=0.00..0.75) & upper crown plate (z=14.65..15.40)
    mb.add_prism(8, 4.25, 4.05, 0.42, (0.0, 0.0, 0.21), 1, bevel=0.08)
    mb.add_prism(8, 4.00, 3.85, 0.32, (0.0, 0.0, 0.56), 0, bevel=0.06)
    mb.add_prism(8, 3.85, 4.05, 0.32, (0.0, 0.0, 14.82), 0, bevel=0.06)
    mb.add_prism(8, 4.10, 4.25, 0.42, (0.0, 0.0, 15.18), 1, bevel=0.08)
    # Outer astrolabe torus crowns + central waist ring around hourglass neck (z=7.50)
    mb.add_torus(4.02, 0.18, 0.16, 32, 8, 0, center=(0.0, 0.0, 0.68))
    mb.add_torus(4.02, 0.18, 0.16, 32, 8, 0, center=(0.0, 0.0, 14.70))
    mb.add_torus(3.75, 0.14, 0.18, 36, 10, 0, center=(0.0, 0.0, 7.50))
    mb.add_torus(3.52, 0.06, 0.07, 36, 8, 2, center=(0.0, 0.0, 7.50))

    # 4 Sculpted helical twisted golden columns (at radius 3.72, leaving center 100% open for glass bulb!)
    for k in range(4):
        a0 = k * math.pi * 0.5 + 0.4
        cx, cy = math.cos(a0) * 3.72, math.sin(a0) * 3.72
        # Main column shaft + helical wrap ribbon
        mb.add_prism(12, 0.32, 0.32, 14.0, (cx, cy, 7.68), 0)
        mb.add_prism(8, 0.52, 0.42, 0.65, (cx, cy, 0.92), 1, bevel=0.05)
        mb.add_prism(8, 0.42, 0.52, 0.65, (cx, cy, 14.42), 1, bevel=0.05)
        # Helical twist ornament coiling around column
        helix_pts = []
        for s in range(18):
            t = s / 17.0
            ha = a0 + t * math.pi * 6.0
            hz = 1.2 + t * 12.9
            helix_pts.append(((cx + math.cos(ha) * 0.35, cy + math.sin(ha) * 0.35, hz), 0.085))
        mb.add_tube_path(helix_pts, 6, 1)
        # Glowing crystal finial & clawed outer scroll foot
        mb.add_icosphere((cx, cy, 15.88), 0.36, 1, 2, scale=(0.85, 0.85, 1.45))
        mb.add_box((math.cos(a0) * 4.05, math.sin(a0) * 4.05, 0.24), (0.65, 0.45, 0.48), 1, bevel=0.08, rot_euler=(0, 0, a0))

    # Grand astronomical crown astrolabe finial atop upper plate (z=15.40..17.35)
    mb.add_torus(1.25, 0.12, 0.12, 24, 8, 0, center=(0.0, 0.0, 16.25), rot_euler=(math.pi * 0.5, 0, 0))
    mb.add_torus(1.25, 0.12, 0.12, 24, 8, 0, center=(0.0, 0.0, 16.25), rot_euler=(math.pi * 0.5, 0, math.pi * 0.5))
    mb.add_icosphere((0.0, 0.0, 16.35), 0.48, 2, 2, scale=(0.8, 0.8, 1.55))

    return [mb.finalize_object(target_unity_dims=(8.50, 17.35, 8.50), pivot_mode="grounded")]


def build_dream_sky_monolith():
    """19. dream_sky_monolith.fbx — Fractured floating obsidian-crystal obelisk (2.20, 8.00, 2.20), centered."""
    mats = [
        make_pbr_mat("Mat_DreamMono_Crystal", (0.36, 0.78, 1.00), metallic=0.22, roughness=0.14,
                     emission_srgb=(0.42, 0.84, 1.00), emission_strength=3.6),
        make_pbr_mat("Mat_DreamMono_Obsidian", (0.14, 0.12, 0.24), metallic=0.72, roughness=0.28),
        make_pbr_mat("Mat_DreamMono_Gold", (0.92, 0.74, 0.30), metallic=0.92, roughness=0.20),
    ]
    mb = MeshBuilder("DreamSkyMonolith", mats)
    # Double-pointed faceted crystal obelisk spine
    mono_prof = [
        (0.03, -4.00), (0.48, -2.50), (0.82, -0.80), (0.88, 0.60), (0.58, 2.60), (0.03, 4.00),
    ]
    mb.add_lathe(mono_prof, 6, 0)
    # Fractured obsidian armor fins clasping the obelisk
    for k in range(3):
        a = k * 2.0 * math.pi / 3.0 + 0.3
        cx, cy = math.cos(a) * 0.74, math.sin(a) * 0.74
        mb.add_box((cx, cy, -0.35 + k * 0.25), (0.34, 0.56, 3.40), 1, bevel=0.05, rot_euler=(0.08, -0.06, a))
    # Orbiting tilted golden runic halo rings + floating satellite crystal shards
    mb.add_torus(1.02, 0.055, 0.055, 24, 8, 2, center=(0.0, 0.0, 0.65), rot_euler=(0.35, -0.25, 0.0))
    mb.add_torus(0.95, 0.045, 0.045, 24, 8, 2, center=(0.0, 0.0, -0.75), rot_euler=(-0.30, 0.38, 0.0))
    for k in range(4):
        a = k * math.pi * 0.5 + 0.6
        mb.add_prism(5, 0.18, 0.02, 1.25, (math.cos(a) * 1.02, math.sin(a) * 1.02, 1.4 - k * 0.8), 0, rot_euler=(0.2, 0.15, a))

    return [mb.finalize_object(target_unity_dims=(2.20, 8.00, 2.20), pivot_mode="centered")]


def build_dream_astral_avatar_fallback():
    """20. dream_astral_avatar_fallback.fbx — Sculpted cloaked astral humanoid silhouette (0.85, 1.80, 0.55), grounded minY=0."""
    mats = [
        make_pbr_mat("Mat_DreamAvatar_Cloak", (0.20, 0.24, 0.42), metallic=0.35, roughness=0.40),
        make_pbr_mat("Mat_DreamAvatar_Gold", (0.92, 0.74, 0.32), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_DreamAvatar_Core", (0.48, 0.92, 1.00), metallic=0.12, roughness=0.14,
                     emission_srgb=(0.52, 0.94, 1.00), emission_strength=4.2),
    ]
    mb = MeshBuilder("DreamAstralAvatar", mats)
    # Grounded flowing traveler cloak & armored torso (z = 0.00..1.42)
    body_prof = [
        (0.32, 0.00), (0.34, 0.24), (0.26, 0.72), (0.21, 1.02), (0.28, 1.32), (0.14, 1.44),
    ]
    mb.add_lathe(body_prof, 18, 0, flute_amp=0.06, flute_freq=6)
    # Sculpted shoulders, chest star emblem (front = -Y), hooded head & floating halo
    mb.add_sym_box((0.28, 0.0, 1.32), (0.24, 0.26, 0.14), 1, bevel=0.04, rot_euler=(0.0, 0.25, 0.0))
    mb.add_box((0.0, -0.18, 1.18), (0.26, 0.10, 0.32), 1, bevel=0.03)
    mb.add_icosphere((0.0, -0.22, 1.22), 0.065, 1, 2)
    mb.add_torus(0.24, 0.025, 0.025, 18, 6, 1, center=(0.0, 0.0, 0.96))
    mb.add_uvsphere((0.0, -0.02, 1.56), 0.15, 16, 12, 0, scale=(0.92, 1.05, 1.16))
    mb.add_icosphere((0.0, -0.13, 1.57), 0.065, 1, 2, scale=(1.1, 0.55, 0.65))
    mb.add_torus(0.18, 0.018, 0.018, 20, 6, 1, center=(0.0, 0.06, 1.74), rot_euler=(0.25, 0.0, 0.0))
    return [mb.finalize_object(target_unity_dims=(0.85, 1.80, 0.55), pivot_mode="grounded")]


# ==============================================================================
# ASSET REGISTRY (ALL 20 DREAM ASSETS)
# (name, builder_fn, expected_unity_dims, pivot_check, expected_mesh_names, min_tris)
# ==============================================================================

ASSETS_HERO = [
    ("dream_nightmare_boss", build_dream_nightmare_boss, (2.20, 3.25, 1.75), "grounded",
     ["NightmareBoss_Body", "NightmareBoss_HalfMask", "NightmareBoss_EyeL", "NightmareBoss_EyeR"], 2400),
    ("dream_chest", build_dream_chest, (1.42, 1.16, 1.00), "grounded",
     ["DreamChest_Base", "DreamChest_Lid"], 700),
    ("dream_astral_portal", build_dream_astral_portal, (3.80, 4.20, 0.85), "grounded",
     ["AstralPortal_Frame", "AstralPortal_Ring", "AstralPortal_Membrane"], 1800),
]

ASSETS_LANDMARKS = [
    ("dream_floating_tome", build_dream_floating_tome, (1.36, 0.88, 1.05), "centered", ["DreamFloatingTome"], 800),
    ("dream_escher_stairway", build_dream_escher_stairway, (4.80, 3.60, 4.80), "centered", ["DreamEscherStairway"], 1600),
    ("dream_lucid_archway_door", build_dream_lucid_archway_door, (2.66, 5.10, 0.56), "grounded", ["DreamLucidArchway"], 1800),
    ("dream_abyss_pillar", build_dream_abyss_pillar, (2.34, 2.00, 2.43), "top_one", ["DreamAbyssPillar"], 1200),
    ("dream_giant_astral_key", build_dream_giant_astral_key, (8.70, 21.65, 1.75), "key_pivot", ["DreamGiantAstralKey"], 1800),
    ("dream_ethereal_jellyfish", build_dream_ethereal_jellyfish, (2.60, 3.80, 2.60), "jelly_pivot", ["DreamEtherealJellyfish"], 1400),
    ("dream_hourglass_frame", build_dream_hourglass_frame, (8.50, 17.35, 8.50), "grounded", ["DreamHourglassFrame"], 2200),
    ("dream_sky_monolith", build_dream_sky_monolith, (2.20, 8.00, 2.20), "centered", ["DreamSkyMonolith"], 600),
]

ASSETS_MODULAR = [
    ("dream_aura_orb", build_dream_aura_orb, (1.00, 1.00, 1.00), "centered", ["DreamAuraOrb"], 240),
    ("dream_veil_membrane", build_dream_veil_membrane, (1.00, 1.00, 0.06), "centered", ["DreamVeilMembrane"], 240),
    ("dream_door_leaf", build_dream_door_leaf, (1.90, 3.05, 0.26), "centered", ["DreamDoorLeaf"], 800),
    ("dream_labyrinth_wall", build_dream_labyrinth_wall, (6.50, 4.80, 0.88), "centered", ["DreamLabyrinthWall"], 1200),
    ("dream_hall_platform", build_dream_hall_platform, (20.00, 0.50, 20.00), "top_zero", ["DreamHallMedallion"], 1000),
    ("dream_tome_closed", build_dream_tome_closed, (1.00, 1.00, 1.00), "centered", ["DreamTomeClosed"], 500),
    ("dream_stair_step", build_dream_stair_step, (2.66, 2.26, 1.33), "step_pivot", ["DreamStairStep"], 450),
    ("dream_crystal_beam", build_dream_crystal_beam, (1.00, 1.00, 1.00), "centered", ["DreamCrystalBeam"], 300),
    ("dream_astral_avatar_fallback", build_dream_astral_avatar_fallback, (0.85, 1.80, 0.55), "grounded", ["DreamAstralAvatar"], 600),
]

ALL_ASSETS = ASSETS_HERO + ASSETS_LANDMARKS + ASSETS_MODULAR


# ==============================================================================
# AUTOMATED RE-IMPORT VERIFICATION (MULTI-MESH, MANIFOLD, <24M, BINARY FBX)
# ==============================================================================

def verify_exported_fbx(fbx_path, expected_unity_dims, pivot_check, expected_mesh_names, min_tris):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    objs = list(bpy.context.scene.objects)
    cams = [o for o in objs if o.type == "CAMERA"]
    lights = [o for o in objs if o.type == "LIGHT"]
    meshes = [o for o in objs if o.type == "MESH"]

    assert len(cams) == 0, f"{fbx_path.name}: unexpected cameras ({len(cams)})"
    assert len(lights) == 0, f"{fbx_path.name}: unexpected lights ({len(lights)})"
    got_names = sorted(o.name for o in meshes)
    exp_names = sorted(expected_mesh_names)
    assert got_names == exp_names, f"{fbx_path.name}: mesh names {got_names} != expected {exp_names}"

    total_tris = 0
    total_nan = 0
    total_non_manifold = 0
    total_degen = 0
    all_mat_names = set()
    world_pts = []

    for obj in meshes:
        lname = obj.name.lower()
        for tok in GROUND_TOKENS:
            assert tok not in lname, f"{fbx_path.name}: banned GroundToken '{tok}' in mesh '{obj.name}'"
        me = obj.data
        assert len(me.uv_layers) >= 1, f"{fbx_path.name}/{obj.name}: missing UVMap"
        assert len(me.color_attributes) >= 1, f"{fbx_path.name}/{obj.name}: missing Col vertex color"
        for m in me.materials:
            if m is not None:
                all_mat_names.add(m.name)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        total_tris += len(bm.faces)
        for v in bm.verts:
            if any(math.isnan(c) or math.isinf(c) for c in v.co):
                total_nan += 1
            world_pts.append(obj.matrix_world @ v.co)
        total_non_manifold += sum(1 for e in bm.edges if not e.is_manifold)
        total_degen += sum(1 for f in bm.faces if f.calc_area() < 1e-8)
        bm.free()

    assert total_nan == 0, f"{fbx_path.name}: nan_verts={total_nan}"
    assert total_non_manifold == 0, f"{fbx_path.name}: non_manifold_edges={total_non_manifold}"
    assert total_degen == 0, f"{fbx_path.name}: degen_faces={total_degen}"
    assert len(all_mat_names) >= 3, f"{fbx_path.name}: materials={len(all_mat_names)} < 3 ({all_mat_names})"
    assert total_tris >= min_tris, f"{fbx_path.name}: tris={total_tris} < min_tris={min_tris}"

    xs = [p.x for p in world_pts]
    ys = [p.y for p in world_pts]
    zs = [p.z for p in world_pts]
    dx, dy, dz = max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)
    min_z, max_z = min(zs), max(zs)
    unity_dims = (dx, dz, dy)

    assert max(unity_dims) < 24.0, f"{fbx_path.name}: exceeds 24m strict bound: {unity_dims}"
    # Tolerance slightly looser for unscaled custom-pivot multi-mesh sculpts
    tol = 0.25 if pivot_check in ("key_pivot", "jelly_pivot", "step_pivot") or len(meshes) > 1 else 0.08
    for got, exp, axis in zip(unity_dims, expected_unity_dims, ("X", "Y", "Z")):
        assert abs(got - exp) < tol, f"{fbx_path.name}: Unity {axis}={got:.3f} vs expected {exp:.3f} (tol={tol})"

    if pivot_check == "grounded":
        assert abs(min_z) < 0.015, f"{fbx_path.name}: grounded minY={min_z:.4f} != 0"
    elif pivot_check == "top_zero":
        assert abs(max_z) < 0.015, f"{fbx_path.name}: top_zero maxY={max_z:.4f} != 0"
    elif pivot_check == "top_one":
        assert abs(max_z - 1.0) < 0.015, f"{fbx_path.name}: top_one maxY={max_z:.4f} != 1.0"
    elif pivot_check == "key_pivot":
        assert max_z > 3.5 and min_z < -16.5, f"{fbx_path.name}: key pivot range ({min_z:.2f}..{max_z:.2f})"
    elif pivot_check == "jelly_pivot":
        assert max_z > 0.35 and min_z < -2.8, f"{fbx_path.name}: jelly pivot range ({min_z:.2f}..{max_z:.2f})"
    elif pivot_check == "step_pivot":
        assert abs(max_z - 1.56) < 0.20 and min_z < -0.5, f"{fbx_path.name}: step pivot range ({min_z:.2f}..{max_z:.2f})"

    # Binary FBX version check
    elem, ver = parse_fbx.parse(str(fbx_path))
    assert ver >= 7400, f"{fbx_path.name}: unexpected FBX version {ver}"

    return {
        "name": fbx_path.stem,
        "meshes": len(meshes),
        "size_kb": fbx_path.stat().st_size / 1024.0,
        "tris": total_tris,
        "mats": len(all_mat_names),
        "unity_dims": unity_dims,
        "min_y": min_z,
        "max_y": max_z,
    }


# ==============================================================================
# CYCLES CPU STUDIO QA RENDERER (samples=14, use_denoising=False, scratch only!)
# ==============================================================================

def configure_cycles_studio(scene, res_x=320, res_y=320):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 14
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.04
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"

    world = bpy.data.worlds.new("DreamStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.018, 0.015, 0.038, 1.0)
        bg.inputs["Strength"].default_value = 0.65

    def add_light(name, ltype, energy, color, loc, rot, size=2.4):
        ld = bpy.data.lights.new(name=name, type=ltype)
        ld.energy = energy
        ld.color = color
        if ltype == "AREA":
            ld.size = size
        lo = bpy.data.objects.new(name=name, object_data=ld)
        lo.location = loc
        lo.rotation_euler = rot
        scene.collection.objects.link(lo)
        return lo

    add_light("KeyLight", "AREA", 520.0, (1.0, 0.94, 0.84), (4.5, -5.2, 5.2), (0.85, 0.0, 0.65), size=3.4)
    add_light("FillLight", "AREA", 260.0, (0.58, 0.82, 1.0), (-5.2, -3.5, 2.8), (1.15, 0.0, -0.95), size=4.2)
    add_light("RimLight", "AREA", 360.0, (0.95, 0.65, 1.0), (0.0, 5.8, 4.0), (-1.05, 0.0, 3.14), size=3.6)

    cam_data = bpy.data.cameras.new("StudioCam")
    cam_data.lens = 45.0
    cam_data.clip_start = 0.05
    cam_data.clip_end = 500.0
    cam_obj = bpy.data.objects.new("StudioCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def combined_bounds(meshes):
    corners = []
    for o in meshes:
        for c in o.bound_box:
            corners.append(o.matrix_world @ Vector(c))
    bmin = Vector((min(v.x for v in corners), min(v.y for v in corners), min(v.z for v in corners)))
    bmax = Vector((max(v.x for v in corners), max(v.y for v in corners), max(v.z for v in corners)))
    return bmin, bmax


def render_fbx_tile(fbx_path, view_dir, tmp_png, res=320):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    cam = configure_cycles_studio(bpy.context.scene, res, res)
    bmin, bmax = combined_bounds(meshes)
    center = (bmin + bmax) * 0.5
    rad = max(0.35, (bmax - bmin).length * 0.52)
    scale_f = rad / 2.2
    for o in bpy.context.scene.objects:
        if o.type == "LIGHT":
            o.location = center + Vector(o.location) * scale_f
            o.data.energy *= (scale_f ** 2)
            if o.data.type == "AREA":
                o.data.size *= scale_f
    vd = Vector(view_dir).normalized()
    cam.location = center + vd * (rad * 2.55)
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.render.filepath = str(tmp_png)
    bpy.ops.render.render(write_still=True)
    return Image.open(tmp_png).convert("RGB")


def save_contact_sheet(tiles, cols, title, out_png, tile_size=320):
    rows = math.ceil(len(tiles) / cols)
    pad = 12
    lbl_h = 40
    hdr_h = 54
    w = pad + cols * (tile_size + pad)
    h = hdr_h + pad + rows * (tile_size + lbl_h + pad)
    sheet = Image.new("RGB", (w, h), (12, 10, 26))
    dr = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 16)
    except Exception:
        font = font_sm = font_hdr = ImageFont.load_default()

    dr.text((16, 15), title, fill=(246, 212, 128), font=font_hdr)
    for idx, (img, line1, line2) in enumerate(tiles):
        r, c = idx // cols, idx % cols
        x = pad + c * (tile_size + pad)
        y = hdr_h + pad + r * (tile_size + lbl_h + pad)
        sheet.paste(img.resize((tile_size, tile_size), Image.Resampling.LANCZOS), (x, y))
        dr.rectangle((x - 1, y - 1, x + tile_size, y + tile_size), outline=(112, 92, 178), width=1)
        dr.text((x + 4, y + tile_size + 4), line1, fill=(238, 240, 255), font=font)
        dr.text((x + 4, y + tile_size + 21), line2, fill=(154, 210, 245), font=font_sm)

    sheet.save(out_png, format="PNG")
    print(f"[QA] Saved contact sheet: {out_png}")


def main():
    argv = sys.argv
    extra = argv[argv.index("--") + 1:] if "--" in argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--step", default="all", choices=("all", "build", "qa"))
    parser.add_argument("--qa-out", required=True)
    args = parser.parse_args(extra)

    qa_out = Path(args.qa_out).resolve()
    try:
        qa_out.relative_to(REPO_ROOT.resolve())
        raise SystemExit(f"ERROR: --qa-out ({qa_out}) MUST NOT be inside repository root ({REPO_ROOT})!")
    except ValueError:
        pass
    qa_out.mkdir(parents=True, exist_ok=True)

    # Guard DreamKit.fbx{,.meta} byte-for-byte
    dreamkit_fbx = ASSETS_ROOT / "Resources" / "Models" / "Dream" / "DreamKit.fbx"
    dreamkit_meta = ASSETS_ROOT / "Resources" / "Models" / "Dream" / "DreamKit.fbx.meta"
    pre_dk_fbx = hashlib.sha256(dreamkit_fbx.read_bytes()).hexdigest() if dreamkit_fbx.exists() else None
    pre_dk_meta = hashlib.sha256(dreamkit_meta.read_bytes()).hexdigest() if dreamkit_meta.exists() else None

    existing_guids = collect_existing_guids()
    stats = {}

    if args.step in ("all", "build"):
        print("=== Building & Verifying 20 Dream World AAA FBXs + Unity 6 .meta (isReadable: 1) ===")
        DREAM_ASSETS_DIR.mkdir(parents=True, exist_ok=True)
        folder_meta = ASSETS_ROOT / "Resources" / "DreamAssets.meta"
        f_guid = alloc_guid("DreamAssets_folder", existing_guids, folder_meta)
        folder_meta.write_text(FOLDER_META_TEMPLATE.format(guid=f_guid), encoding="utf-8", newline="\n")

        for name, fn, dims, pcheck, mnames, min_tris in ALL_ASSETS:
            clear_scene()
            objs = fn()
            out_fbx = DREAM_ASSETS_DIR / f"{name}.fbx"
            export_unity_fbx_multi(objs, out_fbx)
            meta_p = DREAM_ASSETS_DIR / f"{name}.fbx.meta"
            g = alloc_guid(f"DreamAssets/{name}.fbx", existing_guids, meta_p)
            meta_p.write_text(DREAM_FBX_META_TEMPLATE.format(guid=g), encoding="utf-8", newline="\n")
            st = verify_exported_fbx(out_fbx, dims, pcheck, mnames, min_tris)
            stats[name] = st
            print(
                f"  [OK] {name}.fbx | meshes={st['meshes']} | {st['size_kb']:.1f} KB | "
                f"{st['tris']} tris | {st['mats']} mats | Unity {tuple(round(v, 2) for v in st['unity_dims'])} | "
                f"Y=[{st['min_y']:.2f}..{st['max_y']:.2f}]"
            )

        if pre_dk_fbx is not None:
            assert hashlib.sha256(dreamkit_fbx.read_bytes()).hexdigest() == pre_dk_fbx, "FATAL: DreamKit.fbx modified!"
        if pre_dk_meta is not None:
            assert hashlib.sha256(dreamkit_meta.read_bytes()).hexdigest() == pre_dk_meta, "FATAL: DreamKit.fbx.meta modified!"
        print("  [OK] DreamKit.fbx & DreamKit.fbx.meta preserved byte-for-byte!")

    if args.step in ("all", "qa"):
        print("=== Rendering 3 Cycles CPU QA Contact Sheets (samples=14, use_denoising=False) ===")
        tmp_png = qa_out / "_tile_tmp.png"

        # Sheet 01: 3-angle views (3/4 Front, Profile, 3/4 Rear) of Hero Boss, Dream Chest & Astral Portal
        s1_tiles = []
        angles = [
            ("3/4 Front", (-1.15, -1.65, 0.65)),
            ("Profile", (-1.85, -0.20, 0.40)),
            ("3/4 Rear", (1.20, 1.65, 0.72)),
        ]
        for name, _, dims, pcheck, mnames, min_tris in ASSETS_HERO:
            fbx_p = DREAM_ASSETS_DIR / f"{name}.fbx"
            st = stats.get(name) or verify_exported_fbx(fbx_p, dims, pcheck, mnames, min_tris)
            for lbl, vdir in angles:
                img = render_fbx_tile(fbx_p, vdir, tmp_png, res=340)
                s1_tiles.append((
                    img,
                    f"{name} ({lbl})",
                    f"{st['meshes']}m | {st['tris']} tris | {st['mats']} mats | {st['unity_dims'][0]:.2f}x{st['unity_dims'][1]:.2f}x{st['unity_dims'][2]:.2f}m",
                ))
        save_contact_sheet(s1_tiles, 3, "M4d Cycles CPU QA — Sheet 01: Hero Boss, Dream Chest & Astral Portal (Front / Profile / Rear)",
                           qa_out / "sheet_01_dream_boss_hero.png", tile_size=340)

        # Sheet 02: 8 Surreal Dream Landmarks
        s2_tiles = []
        for name, _, dims, pcheck, mnames, min_tris in ASSETS_LANDMARKS:
            fbx_p = DREAM_ASSETS_DIR / f"{name}.fbx"
            st = stats.get(name) or verify_exported_fbx(fbx_p, dims, pcheck, mnames, min_tris)
            vdir = (-0.95, -1.65, 0.80) if "tome" in name else (-1.05, -1.65, 0.55)
            img = render_fbx_tile(fbx_p, vdir, tmp_png, res=300)
            s2_tiles.append((
                img,
                name,
                f"{st['tris']} tris | {st['mats']} mats | {st['unity_dims'][0]:.2f}x{st['unity_dims'][1]:.2f}x{st['unity_dims'][2]:.2f}m",
            ))
        save_contact_sheet(s2_tiles, 4, "M4d Cycles CPU QA — Sheet 02: 8 Dream World Landmarks (Tome, Escher, Arch, Pillar, Key, Jelly, Hourglass, Monolith)",
                           qa_out / "sheet_02_dream_landmarks.png", tile_size=300)

        # Sheet 03: 9 Modular Architectural, Veil & Fallback Props
        s3_tiles = []
        for name, _, dims, pcheck, mnames, min_tris in ASSETS_MODULAR:
            fbx_p = DREAM_ASSETS_DIR / f"{name}.fbx"
            st = stats.get(name) or verify_exported_fbx(fbx_p, dims, pcheck, mnames, min_tris)
            vdir = (-0.90, -1.35, 1.15) if "platform" in name else (-1.05, -1.60, 0.62)
            img = render_fbx_tile(fbx_p, vdir, tmp_png, res=300)
            s3_tiles.append((
                img,
                name,
                f"{st['tris']} tris | {st['mats']} mats | {st['unity_dims'][0]:.2f}x{st['unity_dims'][1]:.2f}x{st['unity_dims'][2]:.2f}m",
            ))
        save_contact_sheet(s3_tiles, 3, "M4d Cycles CPU QA — Sheet 03: 9 Modular Dream Props, Veils & Astral Avatar Fallback",
                           qa_out / "sheet_03_dream_modular_props.png", tile_size=300)

        if tmp_png.exists():
            tmp_png.unlink()

    print("=== M4d Dream World Blender Build & QA COMPLETE (20/20 FBXs PASS) ===")


if __name__ == "__main__":
    main()
