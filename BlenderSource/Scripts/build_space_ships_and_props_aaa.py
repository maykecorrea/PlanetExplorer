#!/usr/bin/env python3
"""
Blender 4.0.2 AAA Asset Builder for Sub-Milestone M4a:
  - 3 Upgraded Enemy Ships in Game/Assets/Resources/Models/Ships/Enemies/
    (STRICTLY preserves existing .fbx.meta GUID files byte-for-byte!)
  - 23 Modular SpaceProps in Game/Assets/Resources/Models/SpaceProps/
    (+ SpaceProps.meta + 23 Unity 6 ModelImporter serializedVersion 24300 .fbx.meta files)
  - Automated re-import geometry, binary FBX, bounds (<24m), GroundTokens & SHA-256 verification
  - Cycles CPU (use_denoising=False, samples=14, -t 2) multi-angle labeled QA contact sheets
    written strictly to --qa-out outside the repository.

Canonical Invocation:
  /usr/bin/blender --background -t 2 --python-exit-code 1 \
    --python BlenderSource/Scripts/build_space_ships_and_props_aaa.py \
    -- --qa-out /home/antigravity/.gemini/jetski/brain/94ee7ff568095f7b627d96e09b89abfb/scratch/m4a_qa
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
ENEMIES_DIR = ASSETS_ROOT / "Resources" / "Models" / "Ships" / "Enemies"
SPACE_PROPS_DIR = ASSETS_ROOT / "Resources" / "Models" / "SpaceProps"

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

PROP_FBX_META_TEMPLATE = """fileFormatVersion: 2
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
    return tuple(c ** 2.2 for c in rgb)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_pbr_mat(name, base_srgb, metallic=0.72, roughness=0.34, emission_srgb=None, emission_strength=0.0):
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


# ==============================================================================
# WATERTIGHT MANIFOLD HARD-SURFACE BMESH BUILDER
# ==============================================================================

class MeshBuilder:
    """Builds multi-material watertight solid sub-components in Blender space
    (Nose = -Y, Tail = +Y, Up/Dorsal = +Z, Right = -X -> Unity +Z/+Y/+X baked FBX)."""

    def __init__(self, name, materials):
        self.name = name
        self.materials = list(materials)
        self.bm = bmesh.new()

    def _merge_sub(self, sub_bm, mat_idx, matrix=None):
        if matrix is not None:
            bmesh.ops.transform(sub_bm, matrix=matrix, verts=sub_bm.verts)
        bmesh.ops.recalc_face_normals(sub_bm, faces=sub_bm.faces)
        # Triangulate any n-gons (len > 4) so Unity & Cycles get zero degenerate faces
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
            max_b = min(abs(size[0]), abs(size[1]), abs(size[2])) * 0.42
            b_amt = min(bevel, max_b)
            if b_amt > 1e-4:
                bmesh.ops.bevel(
                    sub, geom=list(sub.edges), offset=b_amt,
                    segments=bevel_segs, profile=0.5, affect="EDGES", clamp_overlap=True,
                )
        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler))

    def add_prism(self, n_sides, r_bot, r_top, height, center, mat_idx, bevel=0.0, rot_euler=(0, 0, 0), phase=0.0):
        sub = bmesh.new()
        bmesh.ops.create_cone(
            sub, cap_ends=True, cap_tris=False, segments=n_sides,
            radius1=max(1e-4, r_bot), radius2=max(1e-4, r_top), depth=max(1e-4, height),
        )
        if abs(phase) > 1e-6:
            bmesh.ops.rotate(sub, cent=(0, 0, 0), matrix=Matrix.Rotation(phase, 3, "Z"), verts=sub.verts)
        if bevel > 0.0:
            max_b = min(r_bot, r_top, height * 0.4) * 0.42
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

    def add_lathe(self, profile_rz, segments, mat_idx, center=(0, 0, 0), rot_euler=(0, 0, 0), scale=(1, 1, 1), closed_loop=False):
        """Revolve (r, z) points around local Z axis.
        If closed_loop=True, connects last point back to first (e.g., hollow thick nozzle/collar).
        If closed_loop=False, caps bottom and top cleanly (watertight manifold solid)."""
        sub = bmesh.new()
        pts = [(max(1e-4, float(r)), float(z)) for r, z in profile_rz]
        rings = []
        for r, z in pts:
            ring = []
            for s in range(segments):
                a = s * 2.0 * math.pi / segments
                ring.append(sub.verts.new((math.cos(a) * r, math.sin(a) * r, z)))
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
            # Cap bottom & top with central pole vertex -> guaranteed clean triangles
            z_bot = pts[0][1]
            v_bot = sub.verts.new((0.0, 0.0, z_bot))
            for s in range(segments):
                sn = (s + 1) % segments
                sub.faces.new((v_bot, rings[0][sn], rings[0][s]))
            z_top = pts[-1][1]
            v_top = sub.verts.new((0.0, 0.0, z_top))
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
                x = cu * rr
                y = su * rr
                z = sv * minor_rz
                ring.append(sub.verts.new((x, y, z)))
            rings.append(ring)
        for i in range(major_seg):
            r0 = rings[i]
            r1 = rings[(i + 1) % major_seg]
            for j in range(minor_seg):
                jn = (j + 1) % minor_seg
                sub.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
        self._merge_sub(sub, mat_idx, self._xform(center, rot_euler, scale))

    def add_loft(self, sections, mat_idx, mirror_x=False):
        """Loft a list of closed 3D vertex rings (all same length K >= 3) with clean capped ends."""
        def _build_one(sec_list):
            sub = bmesh.new()
            k = len(sec_list[0])
            rings = []
            for sec in sec_list:
                rings.append([sub.verts.new(Vector(p)) for p in sec])
            for i in range(len(rings) - 1):
                r0, r1 = rings[i], rings[i + 1]
                for j in range(k):
                    jn = (j + 1) % k
                    try:
                        sub.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
                    except ValueError:
                        pass
            # Cap start & end using centroid poles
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

        _build_one(sections)
        if mirror_x:
            mir = [[(-p[0], p[1], p[2]) for p in reversed(sec)] for sec in sections]
            _build_one(mir)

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

    def add_sym_box(self, center, size, mat_idx, bevel=0.0, rot_euler=(0, 0, 0)):
        self.add_box(center, size, mat_idx, bevel=bevel, rot_euler=rot_euler)
        if abs(center[0]) > 1e-5:
            self.add_box((-center[0], center[1], center[2]), size, mat_idx, bevel=bevel,
                         rot_euler=(rot_euler[0], -rot_euler[1], -rot_euler[2]))

    def finalize_object(self, target_unity_dims, grounded=False, spherical_uv=False):
        """Normalize geometry to exact target Unity (X, Y, Z) bounds
        (Blender X = Unity X, Blender Z = Unity Y, Blender Y = Unity Z),
        generate clean UVMap, apply smooth shading + auto_smooth, and return Blender Object."""
        # Compute current Blender bounds
        xs = [v.co.x for v in self.bm.verts]
        ys = [v.co.y for v in self.bm.verts]
        zs = [v.co.z for v in self.bm.verts]
        cx = 0.5 * (min(xs) + max(xs))
        cy = 0.5 * (min(ys) + max(ys))
        cz = min(zs) if grounded else 0.5 * (min(zs) + max(zs))
        cur_x = max(1e-5, max(xs) - min(xs))
        cur_y = max(1e-5, max(ys) - min(ys))
        cur_z = max(1e-5, max(zs) - min(zs))

        # Target Blender dims: bx = unity_x, bz = unity_y, by = unity_z
        tx, ty_u, tz_u = target_unity_dims
        sx = tx / cur_x
        sy = tz_u / cur_y
        sz = ty_u / cur_z

        for v in self.bm.verts:
            v.co.x = (v.co.x - cx) * sx
            v.co.y = (v.co.y - cy) * sy
            v.co.z = (v.co.z - cz) * sz

        # Clean normals & triangulate any remaining >4 polygons
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)

        # Author clean UVs directly on bmesh
        uv_layer = self.bm.loops.layers.uv.verify()
        if spherical_uv:
            for f in self.bm.faces:
                for loop in f.loops:
                    co = loop.vert.co
                    r = co.length + 1e-6
                    u = 0.5 + math.atan2(co.y, co.x) / (2.0 * math.pi)
                    v = 0.5 + math.asin(max(-1.0, min(1.0, co.z / r))) / math.pi
                    loop[uv_layer].uv = (u, v)
        else:
            # Clean world-metric triplanar box projection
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

        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()

        for mat in self.materials:
            me.materials.append(mat)

        # Smooth shading + crisp hard-surface crease auto-smooth
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        if hasattr(me, "use_auto_smooth"):
            me.use_auto_smooth = True
            me.auto_smooth_angle = math.radians(42.0)
        me.update()

        obj = bpy.data.objects.new(self.name, me)
        bpy.context.collection.objects.link(obj)
        return obj


def export_unity_fbx(obj, out_path):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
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
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )


# ==============================================================================
# PART A — 3 UPGRADED ENEMY SHIPS (AAA MULTI-SLOT SCULPTED SPACECRAFT)
# Nose = -Y (Unity +Z), Dorsal = +Z (Unity +Y), Centered (0,0,0)
# ==============================================================================

def build_enemy_void_interceptor():
    mats = [
        make_pbr_mat("Mat_EnemyObsidianHull", (0.16, 0.17, 0.23), metallic=0.82, roughness=0.28),
        make_pbr_mat("Mat_EnemyGraphiteArmor", (0.28, 0.30, 0.38), metallic=0.80, roughness=0.32),
        make_pbr_mat("Mat_EnemyTitaniumTrim", (0.68, 0.72, 0.80), metallic=0.92, roughness=0.20),
        make_pbr_mat("Mat_EnemyCanopyDark", (0.06, 0.08, 0.14), metallic=0.95, roughness=0.08),
        make_pbr_mat("Mat_EnemyCrimsonCore", (1.00, 0.14, 0.36), metallic=0.10, roughness=0.20,
                     emission_srgb=(1.00, 0.18, 0.44), emission_strength=4.5),
    ]
    mb = MeshBuilder("EnemyVoidInterceptor", mats)

    # 1. Lofted razor stealth fuselage (Nose at -Y = -1.9, Tail at +Y = +1.7)
    fuse_specs = [
        (-1.90, 0.05, 0.04, 0.00),
        (-1.45, 0.26, 0.16, 0.04),
        (-0.80, 0.56, 0.34, 0.08),
        (-0.10, 0.78, 0.46, 0.10),
        (0.65, 0.72, 0.44, 0.08),
        (1.28, 0.52, 0.30, 0.05),
        (1.65, 0.34, 0.20, 0.02),
    ]
    fuse_secs = []
    for y, wx, hz, zc in fuse_specs:
        fuse_secs.append([
            (0.0, y, zc + hz),
            (-wx * 0.58, y, zc + hz * 0.62),
            (-wx, y, zc),
            (-wx * 0.62, y, zc - hz * 0.52),
            (0.0, y, zc - hz * 0.68),
            (wx * 0.62, y, zc - hz * 0.52),
            (wx, y, zc),
            (wx * 0.58, y, zc + hz * 0.62),
        ])
    mb.add_loft(fuse_secs, 0)

    # Layered dorsal armor plates & ridge spine
    for i, (y0, y1, w, h) in enumerate([(-1.2, -0.4, 0.36, 0.14), (-0.35, 0.55, 0.52, 0.18), (0.6, 1.35, 0.44, 0.14)]):
        mb.add_box((0.0, 0.5 * (y0 + y1), 0.36 + (0.04 if i == 1 else 0.0)), (w, y1 - y0, h), 1, bevel=0.03)
    # Armored cockpit canopy + glowing crimson sensor eye recessed on dorsal spine
    mb.add_box((0.0, -0.45, 0.44), (0.38, 0.85, 0.22), 3, bevel=0.06, rot_euler=(0.14, 0, 0))
    mb.add_torus(0.24, 0.055, 0.045, 24, 10, 2, center=(0.0, 0.20, 0.46))
    mb.add_icosphere((0.0, 0.20, 0.46), 0.16, 2, 4, scale=(1.0, 1.2, 0.62))

    # 2. Twin forward-swept curved crescent scythe wings (lofted airfoil + glowing blade edges)
    wing_path = [
        (0.55, 0.15, 0.02, 0.85, 0.22),
        (1.15, 0.22, 0.05, 0.72, 0.15),
        (1.75, -0.10, 0.04, 0.56, 0.11),
        (2.15, -0.78, 0.00, 0.40, 0.08),
        (2.26, -1.42, -0.04, 0.22, 0.05),
        (2.02, -1.82, -0.06, 0.06, 0.025),
    ]
    wing_secs = []
    edge_secs = []
    for x, y, z, chord, th in wing_path:
        wing_secs.append([
            (x, y - chord * 0.55, z),
            (x, y - chord * 0.18, z + th),
            (x, y + chord * 0.35, z + th * 0.55),
            (x, y + chord * 0.62, z),
            (x, y + chord * 0.30, z - th * 0.45),
            (x, y - chord * 0.18, z - th * 0.65),
        ])
        edge_secs.append([
            (x + 0.03, y - chord * 0.62, z),
            (x, y - chord * 0.45, z + th * 0.32),
            (x - 0.02, y - chord * 0.38, z),
            (x, y - chord * 0.45, z - th * 0.32),
        ])
    mb.add_loft(wing_secs, 0, mirror_x=True)
    mb.add_loft(edge_secs, 4, mirror_x=True)

    # Secondary upper/lower armored wing shoulder plates & stabilizer winglets
    mb.add_sym_box((1.12, 0.18, 0.18), (0.78, 0.66, 0.12), 1, bevel=0.03, rot_euler=(0.0, -0.18, 0.16))
    mb.add_sym_box((1.65, 0.16, 0.26), (0.10, 0.76, 0.42), 2, bevel=0.02, rot_euler=(0.15, 0.32, 0.0))
    # Ventral keel fin
    mb.add_box((0.0, 0.35, -0.44), (0.10, 1.45, 0.38), 1, bevel=0.02, rot_euler=(-0.12, 0, 0))

    # 3. Dual forward wing-root ion cannons + barrel cooling collars
    for side in (-1.0, 1.0):
        bx = side * 0.86
        mb.add_box((bx, -0.20, -0.05), (0.28, 1.05, 0.24), 1, bevel=0.04)
        mb.add_tube_between((bx, -0.65, -0.05), (bx, -1.55, -0.05), 0.075, 0.052, 16, 2)
        for ky in (-0.85, -1.12, -1.36):
            mb.add_torus(0.088, 0.022, 0.022, 16, 8, 4, center=(bx, ky, -0.05), rot_euler=(math.pi * 0.5, 0, 0))

    # 4. Twin armored vector-nozzle afterburners at tail (+Y)
    nozzle_prof = [(0.16, -0.35), (0.26, -0.18), (0.24, 0.12), (0.30, 0.32), (0.22, 0.32), (0.17, 0.05), (0.12, -0.25)]
    for side in (-1.0, 1.0):
        tx = side * 0.42
        mb.add_lathe(nozzle_prof, 24, 2, center=(tx, 1.52, 0.04), rot_euler=(-math.pi * 0.5, 0, 0), closed_loop=True)
        mb.add_icosphere((tx, 1.66, 0.04), 0.16, 2, 4, scale=(1.0, 0.55, 1.0))
        # Thruster cowling fins
        for ka in range(4):
            ang = ka * math.pi * 0.5 + 0.4
            mb.add_box((tx + math.cos(ang) * 0.26, 1.48, 0.04 + math.sin(ang) * 0.26), (0.05, 0.52, 0.12), 1, bevel=0.01, rot_euler=(0, -ang, 0))

    # Hull glowing power vein strips, dorsal intake louvers & titanium edge ribs along flanks
    for side in (-1.0, 1.0):
        mb.add_tube_between((side * 0.42, -1.15, 0.16), (side * 0.68, 0.85, 0.18), 0.026, 0.032, 10, 4)
        mb.add_tube_between((side * 0.22, -1.42, 0.24), (side * 0.56, 1.10, 0.28), 0.024, 0.028, 10, 2)
        for ry in (-0.65, -0.30, 0.05, 0.40, 0.75, 1.08):
            mb.add_box((side * 0.54, ry, 0.28), (0.24, 0.09, 0.07), 2, bevel=0.015, rot_euler=(0, side * 0.28, 0))
            mb.add_box((side * 1.18, ry * 0.45 + 0.12, 0.10), (0.36, 0.08, 0.06), 2, bevel=0.012, rot_euler=(0, -side * 0.12, side * 0.18))
    # Forward nose sensor trident & armored intake vents
    mb.add_prism(8, 0.09, 0.015, 0.46, (0.0, -1.78, 0.02), 2, rot_euler=(math.pi * 0.5, 0, 0))
    for ky in (-0.95, -0.55, 0.65, 1.05):
        mb.add_torus(0.28, 0.022, 0.022, 18, 8, 2, center=(0.0, ky, 0.02), rot_euler=(math.pi * 0.5, 0, 0))

    return mb.finalize_object((4.60, 1.35, 3.80), grounded=False)


def build_enemy_archon_cruiser():
    mats = [
        make_pbr_mat("Mat_ArchonBasalt", (0.16, 0.15, 0.22), metallic=0.70, roughness=0.36),
        make_pbr_mat("Mat_ArchonDarkSteel", (0.28, 0.28, 0.36), metallic=0.84, roughness=0.28),
        make_pbr_mat("Mat_ArchonCorruptedGold", (0.86, 0.64, 0.28), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_ArchonVioletGlass", (0.18, 0.08, 0.30), metallic=0.90, roughness=0.10),
        make_pbr_mat("Mat_ArchonVioletPlasma", (0.78, 0.24, 1.00), metallic=0.10, roughness=0.18,
                     emission_srgb=(0.82, 0.26, 1.00), emission_strength=4.8),
    ]
    mb = MeshBuilder("EnemyArchonCruiser", mats)

    # 1. Heavy gothic stepped armored cathedral hull (Nose -Y = -2.4, Tail +Y = +2.3)
    hull_specs = [
        (-2.45, 0.22, 0.28, 0.00),
        (-1.85, 0.72, 0.62, 0.04),
        (-0.90, 1.08, 0.86, 0.06),
        (0.20, 1.18, 0.94, 0.06),
        (1.30, 1.04, 0.84, 0.04),
        (2.05, 0.78, 0.62, 0.00),
        (2.35, 0.54, 0.42, 0.00),
    ]
    hull_secs = []
    for y, wx, hz, zc in hull_specs:
        hull_secs.append([
            (0.0, y, zc + hz),
            (-wx * 0.68, y, zc + hz * 0.78),
            (-wx, y, zc + hz * 0.18),
            (-wx * 0.90, y, zc - hz * 0.52),
            (-wx * 0.45, y, zc - hz * 0.90),
            (0.0, y, zc - hz),
            (wx * 0.45, y, zc - hz * 0.90),
            (wx * 0.90, y, zc - hz * 0.52),
            (wx, y, zc + hz * 0.18),
            (wx * 0.68, y, zc + hz * 0.78),
        ])
    mb.add_loft(hull_secs, 0)

    # Flying-buttress armored ribs along both flanks (5 pairs)
    for ry in (-1.35, -0.68, 0.0, 0.68, 1.35):
        mb.add_sym_box((1.05, ry, 0.05), (0.34, 0.20, 1.48), 1, bevel=0.03)
        mb.add_sym_box((1.16, ry, 0.05), (0.14, 0.12, 1.56), 2, bevel=0.02)
        mb.add_sym_box((1.10, ry, 0.12), (0.28, 0.06, 0.96), 4, bevel=0.01)

    # 2. Four tiered gilded dorsal cathedral spires with gothic plasma lancet windows
    spires = [
        (0.0, -1.05, 0.85, 0.36, 0.95),
        (0.0, -0.20, 0.92, 0.44, 1.45),
        (0.0, 0.65, 0.90, 0.48, 1.65),
        (0.0, 1.45, 0.82, 0.36, 1.05),
    ]
    for sx, sy, sz, rad, h in spires:
        mb.add_prism(8, rad, rad * 0.62, h * 0.52, (sx, sy, sz + h * 0.26), 0, bevel=0.03)
        mb.add_prism(8, rad * 0.58, 0.03, h * 0.58, (sx, sy, sz + h * 0.76), 2, bevel=0.01)
        # 4 glowing gothic windows around tower
        for ka in range(4):
            a = ka * math.pi * 0.5 + math.pi * 0.25
            mb.add_box((sx + math.cos(a) * rad * 0.72, sy + math.sin(a) * rad * 0.72, sz + h * 0.28),
                       (0.08, 0.08, h * 0.36), 4, bevel=0.01, rot_euler=(0, 0, a))
    # Cathedral bridge dome & stained-glass visor at prow
    mb.add_box((0.0, -1.65, 0.65), (0.72, 0.58, 0.42), 3, bevel=0.06)
    mb.add_box((0.0, -1.85, 0.12), (0.64, 0.42, 0.62), 2, bevel=0.05)

    # 3. Canted 360-deg armored gravity-torus accelerator ring braced by 4 pylons
    mb.add_torus(1.72, 0.16, 0.14, 40, 12, 1, center=(0.0, 0.15, 0.0), rot_euler=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(1.72, 0.18, 0.05, 40, 8, 2, center=(0.0, 0.15, 0.0), rot_euler=(math.pi * 0.5, 0.0, 0.0))
    mb.add_torus(1.56, 0.06, 0.06, 40, 10, 4, center=(0.0, 0.15, 0.0), rot_euler=(math.pi * 0.5, 0.0, 0.0))
    for ka in range(4):
        a = ka * math.pi * 0.5 + math.pi * 0.25
        p_in = (math.cos(a) * 0.82, 0.15, math.sin(a) * 0.78)
        p_out = (math.cos(a) * 1.66, 0.15, math.sin(a) * 1.66)
        mb.add_tube_between(p_in, p_out, 0.14, 0.11, 10, 2)

    # 4. Twin heavy broadside plasma lances protruding forward (-Y)
    for side in (-1.0, 1.0):
        lx = side * 1.18
        mb.add_box((lx, -0.55, -0.18), (0.42, 1.85, 0.42), 1, bevel=0.05)
        mb.add_tube_between((lx, -1.45, -0.18), (lx, -2.55, -0.18), 0.13, 0.08, 18, 2)
        for ry in (-1.68, -2.02, -2.32):
            mb.add_torus(0.145, 0.032, 0.032, 18, 8, 4, center=(lx, ry, -0.18), rot_euler=(math.pi * 0.5, 0, 0))

    # 5. Quad recessed aft engine bells (+Y) + ventral keel
    bell_prof = [(0.16, -0.25), (0.28, -0.10), (0.32, 0.24), (0.24, 0.24), (0.18, 0.0), (0.12, -0.18)]
    for sx in (-0.42, 0.42):
        for sz in (-0.28, 0.28):
            mb.add_lathe(bell_prof, 20, 1, center=(sx, 2.26, sz), rot_euler=(-math.pi * 0.5, 0, 0), closed_loop=True)
            mb.add_icosphere((sx, 2.38, sz), 0.18, 2, 4, scale=(1.0, 0.5, 1.0))
    mb.add_box((0.0, 0.20, -1.12), (0.22, 2.65, 0.62), 0, bevel=0.04)

    return mb.finalize_object((3.80, 3.40, 5.00), grounded=False)


def build_enemy_leviathan_dreadnought():
    mats = [
        make_pbr_mat("Mat_LeviathanCarapace", (0.16, 0.15, 0.22), metallic=0.76, roughness=0.32),
        make_pbr_mat("Mat_LeviathanArmorPlate", (0.28, 0.27, 0.35), metallic=0.84, roughness=0.26),
        make_pbr_mat("Mat_LeviathanGoldSpine", (0.88, 0.66, 0.26), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_LeviathanVentDark", (0.06, 0.06, 0.10), metallic=0.88, roughness=0.16),
        make_pbr_mat("Mat_LeviathanSingularity", (1.00, 0.24, 0.14), metallic=0.08, roughness=0.18,
                     emission_srgb=(1.00, 0.28, 0.12), emission_strength=5.2),
    ]
    mb = MeshBuilder("EnemyLeviathanDreadnought", mats)

    # 1. Colossal multi-segmented overlapping armored carapace hull (Nose -Y = -4.5, Tail +Y = +4.5)
    hull_specs = [
        (-2.90, 0.95, 0.65, 0.00),
        (-2.10, 1.55, 0.98, 0.05),
        (-0.90, 1.92, 1.16, 0.08),
        (0.50, 2.04, 1.22, 0.08),
        (1.90, 1.88, 1.10, 0.06),
        (3.20, 1.48, 0.88, 0.04),
        (4.10, 1.05, 0.64, 0.00),
        (4.45, 0.72, 0.45, 0.00),
    ]
    hull_secs = []
    for y, wx, hz, zc in hull_specs:
        hull_secs.append([
            (0.0, y, zc + hz),
            (-wx * 0.58, y, zc + hz * 0.86),
            (-wx * 0.94, y, zc + hz * 0.36),
            (-wx, y, zc - hz * 0.12),
            (-wx * 0.84, y, zc - hz * 0.66),
            (-wx * 0.42, y, zc - hz * 0.94),
            (0.0, y, zc - hz),
            (wx * 0.42, y, zc - hz * 0.94),
            (wx * 0.84, y, zc - hz * 0.66),
            (wx, y, zc - hz * 0.12),
            (wx * 0.94, y, zc + hz * 0.36),
            (wx * 0.58, y, zc + hz * 0.86),
        ])
    mb.add_loft(hull_secs, 0)

    # 6 overlapping sculpted armored carapace segments + golden arched dorsal spine ribs
    for i, ry in enumerate((-2.05, -1.05, -0.05, 0.95, 1.95, 2.95)):
        w_rib = 1.96 - abs(ry - 0.4) * 0.12
        h_rib = 1.18 - abs(ry - 0.4) * 0.06
        mb.add_torus(w_rib, 0.12, 0.16, 32, 10, 2, center=(0.0, ry, 0.08),
                     rot_euler=(math.pi * 0.5, 0.0, 0.0), scale=(1.0, h_rib / w_rib, 1.0))
        mb.add_box((0.0, ry, h_rib + 0.12), (0.58, 0.68, 0.24), 1, bevel=0.05)
        mb.add_box((0.0, ry, h_rib + 0.26), (0.20, 0.54, 0.16), 2, bevel=0.03)
        #Glowing vent slits between carapace ribs
        mb.add_sym_box((w_rib * 0.88, ry + 0.42, 0.18), (0.26, 0.36, 0.12), 4, bevel=0.02)

    # 2. Massive split twin crusher mandibles projecting forward (-Y = -2.4 .. -4.6)
    mand_path = [
        (0.95, -2.30, 0.02, 0.56, 0.58),
        (1.22, -2.95, 0.02, 0.50, 0.50),
        (1.28, -3.65, 0.00, 0.40, 0.38),
        (1.06, -4.25, -0.02, 0.26, 0.24),
        (0.68, -4.62, -0.04, 0.10, 0.10),
    ]
    mand_secs = []
    for x, y, z, wx, hz in mand_path:
        mand_secs.append([
            (x, y, z + hz),
            (x + wx, y, z + hz * 0.45),
            (x + wx * 0.9, y, z - hz * 0.45),
            (x, y, z - hz),
            (x - wx * 0.72, y, z - hz * 0.55),
            (x - wx * 0.82, y, z),
            (x - wx * 0.72, y, z + hz * 0.55),
        ])
    mb.add_loft(mand_secs, 1, mirror_x=True)
    # Golden inner fang plates & serrated plasma teeth on mandibles
    for ty in (-2.95, -3.45, -3.92):
        mb.add_sym_box((0.78, ty, 0.0), (0.24, 0.16, 0.42), 2, bevel=0.03, rot_euler=(0, 0, 0.28))
        mb.add_sym_box((0.68, ty, 0.0), (0.10, 0.10, 0.30), 4, bevel=0.01)

    # 3. Caged orange-crimson singularity maw core cradled between mandibles (-Y = -3.15)
    mb.add_icosphere((0.0, -3.15, 0.0), 0.54, 3, 4)
    mb.add_torus(0.76, 0.065, 0.065, 32, 10, 2, center=(0.0, -3.15, 0.0), rot_euler=(0.55, 0.35, 0.0))
    mb.add_torus(0.84, 0.055, 0.055, 32, 10, 1, center=(0.0, -3.15, 0.0), rot_euler=(-0.62, 0.45, 0.3))
    mb.add_torus(0.66, 0.045, 0.045, 28, 8, 4, center=(0.0, -3.15, 0.0), rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # 4. Dorsal command citadel bridge (aligning with ShieldGenNode) & broadside weapon sponsons (TurretsNode)
    mb.add_box((0.0, 0.15, 1.38), (1.15, 1.65, 0.52), 0, bevel=0.08)
    mb.add_box((0.0, 0.30, 1.72), (0.78, 1.10, 0.34), 1, bevel=0.05)
    mb.add_box((0.0, -0.35, 1.66), (0.86, 0.28, 0.16), 4, bevel=0.02)  # Glowing bridge command viewport
    mb.add_box((0.0, 0.60, 1.98), (0.22, 0.55, 0.32), 2, bevel=0.03)
    # Broadside turret sponsons (left & right with twin barrels each)
    for sy in (-0.75, 0.95):
        mb.add_sym_box((1.95, sy, 0.02), (0.68, 1.12, 0.62), 1, bevel=0.06)
        mb.add_sym_box((2.18, sy, 0.08), (0.36, 0.72, 0.32), 2, bevel=0.04)
        for bz in (-0.10, 0.14):
            mb.add_tube_between((2.18, sy - 0.35, bz), (2.18, sy - 1.15, bz), 0.075, 0.055, 14, 2, mirror_x=True)
            mb.add_tube_between((2.18, sy - 1.05, bz), (2.18, sy - 1.22, bz), 0.042, 0.042, 10, 4, mirror_x=True)

    # 5. Recessed ventral reactor core & 5 heavy battleship ion thrusters (+Y = +4.3)
    mb.add_torus(0.74, 0.10, 0.10, 28, 10, 2, center=(0.0, 0.20, -1.16))
    mb.add_icosphere((0.0, 0.20, -1.14), 0.52, 2, 4, scale=(1.0, 1.25, 0.45))
    bell_prof = [(0.20, -0.35), (0.38, -0.12), (0.44, 0.30), (0.34, 0.30), (0.26, 0.0), (0.16, -0.25)]
    thrusters = [(0.0, 4.35, 0.0, 1.18), (-0.78, 4.18, 0.30, 0.82), (0.78, 4.18, 0.30, 0.82),
                 (-0.78, 4.18, -0.30, 0.82), (0.78, 4.18, -0.30, 0.82)]
    for tx, ty, tz, sc in thrusters:
        mb.add_lathe(bell_prof, 24, 1, center=(tx, ty, tz), rot_euler=(-math.pi * 0.5, 0, 0),
                     scale=(sc, sc, sc), closed_loop=True)
        mb.add_icosphere((tx, ty + 0.18 * sc, tz), 0.24 * sc, 2, 4, scale=(1.0, 0.45, 1.0))

    return mb.finalize_object((4.60, 3.00, 9.20), grounded=False)


# ==============================================================================
# PART B — 16 UNIT-SCALE DYNAMIC / TACTICAL SPACEPROPS (~1.0m, centered 0,0,0)
# ==============================================================================

def build_space_phase_mirror_wall():
    mats = [
        make_pbr_mat("Mat_PM_TitaniumFrame", (0.24, 0.28, 0.36), metallic=0.88, roughness=0.28),
        make_pbr_mat("Mat_PM_GoldTrim", (0.90, 0.72, 0.28), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_PM_PrismGlass", (0.22, 0.84, 1.00), metallic=0.18, roughness=0.08,
                     emission_srgb=(0.24, 0.86, 1.00), emission_strength=2.6),
        make_pbr_mat("Mat_PM_CyanCore", (0.58, 0.98, 1.00), metallic=0.10, roughness=0.12,
                     emission_srgb=(0.62, 0.98, 1.00), emission_strength=4.8),
    ]
    mb = MeshBuilder("SpacePhaseMirrorWall", mats)
    # Slim open-faced armored outer rails (thin along X so faceted cyan crystal panes gleam visibly from all angles!)
    mb.add_box((0, 0, 0.46), (0.36, 0.96, 0.08), 0, bevel=0.02)
    mb.add_box((0, 0, -0.46), (0.36, 0.96, 0.08), 0, bevel=0.02)
    mb.add_box((0, -0.46, 0), (0.42, 0.08, 0.96), 0, bevel=0.02)
    mb.add_box((0, 0.46, 0), (0.42, 0.08, 0.96), 0, bevel=0.02)
    # 4 gilded corner phase-projector pylons
    for sy in (-0.43, 0.43):
        for sz in (-0.43, 0.43):
            mb.add_box((0, sy, sz), (0.54, 0.14, 0.14), 1, bevel=0.025)
            mb.add_icosphere((0, sy * 0.78, sz * 0.78), 0.068, 2, 3)
    # Prominent faceted hex-crystal prism wall protruding visibly on +-X faces
    for iy in (-0.25, 0.0, 0.25):
        for iz in (-0.25, 0.0, 0.25):
            mb.add_prism(6, 0.135, 0.105, 0.62, (0, iy, iz), 2, bevel=0.02, rot_euler=(0, math.pi * 0.5, 0))
    # Central refraction crystal ring & cross-conduits on both sides
    mb.add_torus(0.28, 0.036, 0.036, 32, 10, 1, center=(0, 0, 0), rot_euler=(0, math.pi * 0.5, 0))
    mb.add_torus(0.22, 0.028, 0.028, 28, 8, 3, center=(0, 0, 0), rot_euler=(0, math.pi * 0.5, 0))
    mb.add_icosphere((0, 0, 0), 0.16, 2, 3, scale=(2.8, 0.85, 0.85))
    return mb.finalize_object((1.00, 1.00, 1.00), grounded=False)


def build_space_gravity_well_core():
    mats = [
        make_pbr_mat("Mat_GW_SingularityObsidian", (0.05, 0.04, 0.09), metallic=0.92, roughness=0.14),
        make_pbr_mat("Mat_GW_ArmorRing", (0.28, 0.26, 0.36), metallic=0.88, roughness=0.28),
        make_pbr_mat("Mat_GW_VioletPlasma", (0.64, 0.18, 1.00), metallic=0.12, roughness=0.18,
                     emission_srgb=(0.72, 0.22, 1.00), emission_strength=4.6),
        make_pbr_mat("Mat_GW_MagentaArc", (1.00, 0.24, 0.72), metallic=0.12, roughness=0.18,
                     emission_srgb=(1.00, 0.26, 0.78), emission_strength=4.2),
    ]
    mb = MeshBuilder("SpaceGravityWellCore", mats)
    # Faceted obsidian singularity sphere
    mb.add_icosphere((0, 0, 0), 0.22, 3, 0)
    # 3 canted interlocking chamfered gyro rings
    mb.add_torus(0.46, 0.042, 0.036, 36, 8, 1, rot_euler=(0.35, 0.22, 0.0))
    mb.add_torus(0.41, 0.036, 0.032, 36, 8, 2, rot_euler=(-0.78, 0.65, 0.2))
    mb.add_torus(0.35, 0.032, 0.028, 32, 8, 3, rot_euler=(1.15, -0.52, 0.7))
    # 6 inward-pointing curved gravity-lens fins around equator
    for k in range(6):
        a = k * math.pi / 3.0
        p0 = (math.cos(a) * 0.48, math.sin(a) * 0.48, 0.0)
        p1 = (math.cos(a) * 0.27, math.sin(a) * 0.27, 0.08 if k % 2 == 0 else -0.08)
        mb.add_tube_between(p0, p1, 0.045, 0.022, 8, 1)
        mb.add_icosphere(p0, 0.048, 2, 2 if k % 2 == 0 else 3)
    return mb.finalize_object((1.00, 1.00, 1.00), grounded=False)


def build_space_crystal_mist_emitter():
    # Mesh name strictly avoids "mist" (InteractableVisualGuard.GroundTokens ban!)
    mats = [
        make_pbr_mat("Mat_CM_ObsidianChassis", (0.14, 0.16, 0.22), metallic=0.82, roughness=0.32),
        make_pbr_mat("Mat_CM_SilverTrim", (0.76, 0.80, 0.88), metallic=0.92, roughness=0.20),
        make_pbr_mat("Mat_CM_AetherCrystal", (0.20, 0.90, 0.96), metallic=0.18, roughness=0.12,
                     emission_srgb=(0.24, 0.94, 1.00), emission_strength=3.6),
        make_pbr_mat("Mat_CM_CorePrism", (0.58, 1.00, 0.96), metallic=0.10, roughness=0.10,
                     emission_srgb=(0.64, 1.00, 0.98), emission_strength=4.8),
    ]
    mb = MeshBuilder("SpaceCrystalEmitter", mats)
    # Hexagonal armored ring hub
    mb.add_torus(0.38, 0.072, 0.065, 24, 8, 0)
    mb.add_torus(0.38, 0.082, 0.022, 24, 6, 1)
    # Central glowing turquoise octa-prism core
    mb.add_prism(6, 0.16, 0.02, 0.34, (0, 0, 0.17), 3)
    mb.add_prism(6, 0.02, 0.16, 0.34, (0, 0, -0.17), 3)
    # 6 angled faceted crystal cluster spires + 12 diffuser louvre fins
    for k in range(6):
        a = k * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_tube_between((ca * 0.22, sa * 0.22, 0.0), (ca * 0.44, sa * 0.44, 0.0), 0.04, 0.05, 8, 1)
        mb.add_prism(6, 0.085, 0.015, 0.42, (ca * 0.38, sa * 0.38, 0.16), 2,
                     rot_euler=(-sa * 0.42, ca * 0.42, a))
        mb.add_prism(6, 0.015, 0.065, 0.28, (ca * 0.38, sa * 0.38, -0.14), 2,
                     rot_euler=(sa * 0.36, -ca * 0.36, a))
    for k in range(12):
        a = k * math.pi / 6.0 + 0.15
        mb.add_box((math.cos(a) * 0.46, math.sin(a) * 0.46, 0.0), (0.09, 0.024, 0.14), 1, bevel=0.006, rot_euler=(0, 0, a))
    return mb.finalize_object((1.00, 0.85, 1.00), grounded=False)


def build_space_solar_eruption_core():
    mats = [
        make_pbr_mat("Mat_SE_ScorchedBasalt", (0.16, 0.11, 0.10), metallic=0.65, roughness=0.46),
        make_pbr_mat("Mat_SE_SolarGold", (0.94, 0.72, 0.22), metallic=0.88, roughness=0.22),
        make_pbr_mat("Mat_SE_CoronaAmber", (1.00, 0.48, 0.10), metallic=0.10, roughness=0.18,
                     emission_srgb=(1.00, 0.52, 0.12), emission_strength=4.8),
        make_pbr_mat("Mat_SE_FlareWhite", (1.00, 0.90, 0.56), metallic=0.05, roughness=0.14,
                     emission_srgb=(1.00, 0.92, 0.62), emission_strength=5.6),
    ]
    mb = MeshBuilder("SpaceSolarEruptionCore", mats)
    # Faceted incandescent molten core
    mb.add_icosphere((0, 0, 0), 0.24, 3, 3)
    # Twisted double coronal prominence wave torus
    mb.add_torus(0.38, 0.058, 0.042, 36, 10, 2, twist=3.0)
    mb.add_torus(0.42, 0.032, 0.068, 36, 8, 1, rot_euler=(0.35, -0.25, 0.4), twist=-2.0)
    # 8 swept coronal flare petals radiating outward
    for k in range(8):
        a = k * math.pi / 4.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_prism(5, 0.095, 0.014, 0.34, (ca * 0.38, sa * 0.38, 0.08 if k % 2 == 0 else -0.08),
                     2 if k % 2 == 0 else 3, rot_euler=(-sa * 1.15, ca * 1.15, a))
        mb.add_box((ca * 0.27, sa * 0.27, 0.0), (0.14, 0.06, 0.14), 0, bevel=0.02, rot_euler=(0, 0, a))
    return mb.finalize_object((1.00, 0.85, 1.00), grounded=False)


def build_space_orbital_turret():
    # Twin barrels pointing Unity +Z (Blender -Y)
    mats = [
        make_pbr_mat("Mat_OT_GunmetalArmor", (0.20, 0.23, 0.29), metallic=0.86, roughness=0.30),
        make_pbr_mat("Mat_OT_DarkSteel", (0.11, 0.13, 0.17), metallic=0.84, roughness=0.38),
        make_pbr_mat("Mat_OT_GoldAccent", (0.86, 0.66, 0.26), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_OT_PlasmaCoil", (1.00, 0.56, 0.16), metallic=0.10, roughness=0.18,
                     emission_srgb=(1.00, 0.60, 0.18), emission_strength=4.5),
    ]
    mb = MeshBuilder("SpaceOrbitalTurret", mats)
    # Chamfered octagonal turret base & armored cupola
    mb.add_prism(8, 0.44, 0.40, 0.18, (0, 0.08, -0.22), 1, bevel=0.03)
    mb.add_prism(8, 0.38, 0.28, 0.30, (0, 0.10, 0.02), 0, bevel=0.035)
    mb.add_box((0, 0.12, 0.20), (0.38, 0.42, 0.12), 2, bevel=0.025)
    # Rear capacitor drums
    mb.add_sym_box((0.24, 0.34, 0.04), (0.16, 0.24, 0.22), 1, bevel=0.03)
    mb.add_prism(14, 0.09, 0.09, 0.36, (0, 0.38, 0.06), 3, rot_euler=(0, math.pi * 0.5, 0))
    # Dual ribbed heavy plasma cannons pointing -Y (Unity +Z)
    for side in (-1.0, 1.0):
        bx = side * 0.16
        mb.add_box((bx, -0.06, 0.06), (0.16, 0.32, 0.18), 0, bevel=0.025)
        mb.add_tube_between((bx, -0.18, 0.06), (bx, -0.68, 0.06), 0.065, 0.048, 16, 1)
        mb.add_tube_between((bx, -0.66, 0.06), (bx, -0.76, 0.06), 0.064, 0.056, 16, 2)
        for ky in (-0.28, -0.42, -0.56):
            mb.add_torus(0.072, 0.018, 0.018, 16, 8, 3, center=(bx, ky, 0.06), rot_euler=(math.pi * 0.5, 0, 0))
    return mb.finalize_object((1.00, 0.72, 1.00), grounded=False)


def build_space_orbital_bomb():
    # Nose pointing Unity +Z (Blender -Y)
    mats = [
        make_pbr_mat("Mat_OB_DarkAlloy", (0.16, 0.16, 0.20), metallic=0.86, roughness=0.32),
        make_pbr_mat("Mat_OB_HazardSteel", (0.34, 0.32, 0.34), metallic=0.80, roughness=0.38),
        make_pbr_mat("Mat_OB_GoldBand", (0.86, 0.64, 0.22), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_OB_MoltenCore", (1.00, 0.42, 0.10), metallic=0.10, roughness=0.16,
                     emission_srgb=(1.00, 0.46, 0.12), emission_strength=4.8),
    ]
    mb = MeshBuilder("SpaceOrbitalBomb", mats)
    # Ogival warhead lathe along Z then rotated +90X so nose points -Y (Unity +Z)
    prof = [(0.02, 0.50), (0.14, 0.42), (0.24, 0.26), (0.28, 0.06), (0.27, -0.18), (0.20, -0.36), (0.14, -0.48)]
    mb.add_lathe(prof, 24, 0, rot_euler=(math.pi * 0.5, 0, 0))
    # Recessed plasma bands & gold lock collars
    for y_pos, r_band, m_idx in [(-0.26, 0.24, 3), (-0.06, 0.285, 2), (0.12, 0.272, 3), (0.30, 0.22, 2)]:
        mb.add_torus(r_band, 0.026, 0.026, 24, 8, m_idx, center=(0, y_pos, 0), rot_euler=(math.pi * 0.5, 0, 0))
    # 4 cruciform swept tail fins
    for k in range(4):
        a = k * math.pi * 0.5 + math.pi * 0.25
        mb.add_box((math.cos(a) * 0.24, 0.28, math.sin(a) * 0.24), (0.22, 0.32, 0.038), 1, bevel=0.01,
                   rot_euler=(0, -a, 0))
    mb.add_torus(0.28, 0.028, 0.028, 24, 8, 1, center=(0, 0.38, 0), rot_euler=(math.pi * 0.5, 0, 0))
    mb.add_icosphere((0, 0.46, 0), 0.12, 2, 3, scale=(1.0, 0.5, 1.0))
    return mb.finalize_object((0.72, 0.72, 1.00), grounded=False)


def build_space_quantum_siphon():
    mats = [
        make_pbr_mat("Mat_QS_ArchonObsidian", (0.10, 0.08, 0.15), metallic=0.78, roughness=0.34),
        make_pbr_mat("Mat_QS_CorruptedGold", (0.78, 0.58, 0.26), metallic=0.92, roughness=0.24),
        make_pbr_mat("Mat_QS_TitaniumRib", (0.28, 0.26, 0.36), metallic=0.86, roughness=0.28),
        make_pbr_mat("Mat_QS_MagentaCore", (0.98, 0.18, 0.76), metallic=0.10, roughness=0.16,
                     emission_srgb=(1.00, 0.20, 0.80), emission_strength=4.8),
    ]
    mb = MeshBuilder("SpaceQuantumSiphon", mats)
    # Central vertical obsidian spire + top antenna needle
    mb.add_prism(8, 0.16, 0.04, 0.44, (0, 0, -0.26), 0, bevel=0.015)
    mb.add_prism(8, 0.08, 0.015, 0.34, (0, 0, 0.34), 1, bevel=0.008)
    # Pulsing magenta singularity crystal in cradle
    mb.add_prism(6, 0.16, 0.02, 0.24, (0, 0, 0.12), 3)
    mb.add_prism(6, 0.02, 0.16, 0.24, (0, 0, -0.12), 3)
    # 4 curved energy-leech claw prongs embracing crystal
    for k in range(4):
        a = k * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        mb.add_tube_between((ca * 0.14, sa * 0.14, -0.34), (ca * 0.36, sa * 0.36, -0.04), 0.052, 0.044, 8, 0)
        mb.add_tube_between((ca * 0.36, sa * 0.36, -0.04), (ca * 0.22, sa * 0.22, 0.34), 0.044, 0.022, 8, 1)
        mb.add_icosphere((ca * 0.36, sa * 0.36, -0.04), 0.055, 2, 3)
    # Armored siphon collector torus
    mb.add_torus(0.38, 0.042, 0.034, 32, 8, 2, center=(0, 0, -0.02))
    mb.add_torus(0.32, 0.024, 0.024, 28, 8, 3, center=(0, 0, 0.18))
    return mb.finalize_object((0.88, 1.00, 0.88), grounded=False)


def build_space_target_planet_beacon():
    # Slot 0 is PlanetSurface with spherical UVs so StarMap / Orbital planet textures wrap cleanly!
    mats = [
        make_pbr_mat("Mat_TB_PlanetSurface", (0.48, 0.64, 0.84), metallic=0.12, roughness=0.58),
        make_pbr_mat("Mat_TB_BrushedGold", (0.88, 0.70, 0.28), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_TB_AnunnakiTitanium", (0.28, 0.34, 0.44), metallic=0.86, roughness=0.28),
        make_pbr_mat("Mat_TB_CyanBeacon", (0.24, 0.94, 1.00), metallic=0.10, roughness=0.16,
                     emission_srgb=(0.28, 0.96, 1.00), emission_strength=4.0),
    ]
    mb = MeshBuilder("SpaceTargetPlanetBeacon", mats)
    # Smooth UV-mapped planetary sphere
    mb.add_uvsphere((0, 0, 0), 0.46, 32, 20, 0)
    # Subtle thin orthogonal astrolabe gimbal collar + 4 cardinal sensor lock fins
    mb.add_torus(0.495, 0.016, 0.016, 36, 8, 1, rot_euler=(0.18, 0.0, 0.0))
    mb.add_torus(0.495, 0.014, 0.014, 36, 8, 2, rot_euler=(math.pi * 0.5, 0.0, 0.25))
    for k in range(4):
        a = k * math.pi * 0.5
        mb.add_box((math.cos(a) * 0.49, math.sin(a) * 0.49, 0.0), (0.06, 0.03, 0.06), 3, bevel=0.008, rot_euler=(0, 0, a))
    return mb.finalize_object((1.00, 1.00, 1.00), grounded=False, spherical_uv=True)


def build_space_starmap_node():
    # Intentionally lean 400-800 tris for 301-instance StarMap rendering speed!
    mats = [
        make_pbr_mat("Mat_SMN_GoldAstrolabe", (0.90, 0.72, 0.28), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_SMN_DarkBronze", (0.34, 0.26, 0.16), metallic=0.84, roughness=0.36),
        make_pbr_mat("Mat_SMN_StarCore", (0.64, 0.96, 1.00), metallic=0.08, roughness=0.14,
                     emission_srgb=(0.74, 0.98, 1.00), emission_strength=4.6),
    ]
    mb = MeshBuilder("SpaceStarMapNode", mats)
    # Crisp faceted octa-star crystal core (low poly)
    mb.add_prism(4, 0.26, 0.01, 0.34, (0, 0, 0.17), 2)
    mb.add_prism(4, 0.01, 0.26, 0.34, (0, 0, -0.17), 2)
    # 2 orthogonal lean meridian rings (14x6 = 168 tris each -> ~336 tris)
    mb.add_torus(0.46, 0.036, 0.028, 14, 6, 0)
    mb.add_torus(0.42, 0.030, 0.024, 14, 6, 1, rot_euler=(math.pi * 0.5, 0.0, 0.4))
    # 4 cardinal star-tips
    for k in range(4):
        a = k * math.pi * 0.5
        mb.add_prism(4, 0.06, 0.01, 0.18, (math.cos(a) * 0.44, math.sin(a) * 0.44, 0.0), 2,
                     rot_euler=(-math.sin(a) * math.pi * 0.5, math.cos(a) * math.pi * 0.5, 0))
    return mb.finalize_object((1.00, 1.00, 1.00), grounded=False)


def build_space_starmap_warp_ring():
    # Horizontal flat Y-up ring in Unity XZ (Blender XY plane, thin Z!)
    mats = [
        make_pbr_mat("Mat_SMW_ObsidianRing", (0.12, 0.14, 0.20), metallic=0.84, roughness=0.30),
        make_pbr_mat("Mat_SMW_ImperialGold", (0.90, 0.72, 0.26), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_SMW_WarpCyan", (0.22, 0.94, 1.00), metallic=0.10, roughness=0.15,
                     emission_srgb=(0.28, 0.96, 1.00), emission_strength=4.6),
        make_pbr_mat("Mat_SMW_SolarAmber", (1.00, 0.74, 0.22), metallic=0.10, roughness=0.18,
                     emission_srgb=(1.00, 0.78, 0.26), emission_strength=4.0),
    ]
    mb = MeshBuilder("SpaceStarMapWarpRing", mats)
    # Main chamfered outer & inner gilded rings in XY plane
    mb.add_torus(0.46, 0.042, 0.052, 48, 8, 1)
    mb.add_torus(0.42, 0.022, 0.064, 48, 8, 0)
    mb.add_torus(0.39, 0.018, 0.032, 48, 8, 2)
    # 8 inward-pointing holographic chevrons + 4 raised cardinal lock brackets
    for k in range(8):
        a = k * math.pi / 4.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_prism(4, 0.045, 0.008, 0.09, (ca * 0.35, sa * 0.35, 0.0), 2 if k % 2 == 0 else 3,
                     rot_euler=(sa * math.pi * 0.5, -ca * math.pi * 0.5, 0))
    for k in range(4):
        a = k * math.pi * 0.5
        mb.add_box((math.cos(a) * 0.47, math.sin(a) * 0.47, 0.0), (0.08, 0.11, 0.14), 1, bevel=0.015, rot_euler=(0, 0, a))
        mb.add_box((math.cos(a) * 0.47, math.sin(a) * 0.47, 0.065), (0.04, 0.07, 0.03), 3, bevel=0.005, rot_euler=(0, 0, a))
    return mb.finalize_object((1.00, 0.16, 1.00), grounded=False)


def build_space_starmap_route_pylon():
    # Sleek wayfinder dart/pylon elongated along Unity +Z (Blender -Y)
    mats = [
        make_pbr_mat("Mat_SMR_IvoryHull", (0.78, 0.82, 0.88), metallic=0.68, roughness=0.26),
        make_pbr_mat("Mat_SMR_GoldTrim", (0.90, 0.72, 0.28), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_SMR_DarkFrame", (0.14, 0.17, 0.24), metallic=0.84, roughness=0.32),
        make_pbr_mat("Mat_SMR_CyanVector", (0.24, 0.94, 1.00), metallic=0.10, roughness=0.15,
                     emission_srgb=(0.28, 0.96, 1.00), emission_strength=4.8),
    ]
    mb = MeshBuilder("SpaceStarMapRoutePylon", mats)
    # Lofted diamond-chevron dart along Y (nose -0.5, tail +0.5)
    dart_specs = [(-0.50, 0.02, 0.02), (-0.18, 0.14, 0.08), (0.18, 0.18, 0.11), (0.42, 0.12, 0.08), (0.50, 0.05, 0.04)]
    secs = []
    for y, wx, hz in dart_specs:
        secs.append([(0, y, hz), (-wx, y, 0), (0, y, -hz), (wx, y, 0)])
    mb.add_loft(secs, 0)
    # Gilded dorsal spine needle + twin stabilizer fins + glowing cyan vector core + 3 accelerator rings
    mb.add_box((0, 0.04, 0.11), (0.035, 0.66, 0.12), 1, bevel=0.008)
    mb.add_box((0, 0.08, -0.10), (0.030, 0.54, 0.08), 2, bevel=0.008)
    mb.add_sym_box((0.14, 0.22, 0.0), (0.12, 0.36, 0.032), 2, bevel=0.008, rot_euler=(0, 0.15, 0.18))
    mb.add_tube_between((0, -0.44, 0), (0, 0.44, 0), 0.032, 0.042, 16, 3)
    for ky, rr in [(-0.24, 0.12), (0.0, 0.16), (0.24, 0.14)]:
        mb.add_torus(rr, 0.022, 0.022, 24, 10, 1, center=(0, ky, 0), rot_euler=(math.pi * 0.5, 0, 0))
        mb.add_torus(rr + 0.015, 0.010, 0.010, 20, 8, 3, center=(0, ky, 0), rot_euler=(math.pi * 0.5, 0, 0))
    return mb.finalize_object((0.36, 0.36, 1.00), grounded=False)


def build_space_skill_aegis_dome():
    mats = [
        make_pbr_mat("Mat_AD_GoldArmillary", (0.90, 0.72, 0.28), metallic=0.94, roughness=0.22),
        make_pbr_mat("Mat_AD_HexLattice", (0.24, 0.90, 1.00), metallic=0.18, roughness=0.14,
                     emission_srgb=(0.28, 0.94, 1.00), emission_strength=3.6),
        make_pbr_mat("Mat_AD_ShieldCore", (0.64, 0.98, 1.00), metallic=0.10, roughness=0.12,
                     emission_srgb=(0.68, 1.00, 1.00), emission_strength=4.5),
    ]
    mb = MeshBuilder("SpaceSkillAegisDome", mats)
    # Geodesic icosphere energy shell
    mb.add_icosphere((0, 0, 0), 0.44, 3, 1)
    # 2 canted golden armillary stabilizer rings
    mb.add_torus(0.48, 0.026, 0.020, 40, 8, 0, rot_euler=(0.45, 0.25, 0.0))
    mb.add_torus(0.48, 0.026, 0.020, 40, 8, 0, rot_euler=(-0.55, 0.65, 0.4))
    # 6 chamfered equatorial shield-projector nodes
    for k in range(6):
        a = k * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_box((ca * 0.47, sa * 0.47, 0.0), (0.075, 0.075, 0.10), 0, bevel=0.015, rot_euler=(0, 0, a))
        mb.add_icosphere((ca * 0.49, sa * 0.49, 0.0), 0.036, 2, 2)
    return mb.finalize_object((1.00, 1.00, 1.00), grounded=False)


def build_space_skill_mine_pod():
    mats = [
        make_pbr_mat("Mat_MP_DarkTitanium", (0.16, 0.18, 0.24), metallic=0.88, roughness=0.30),
        make_pbr_mat("Mat_MP_HazardBrass", (0.86, 0.62, 0.22), metallic=0.90, roughness=0.26),
        make_pbr_mat("Mat_MP_CrimsonCore", (1.00, 0.16, 0.34), metallic=0.10, roughness=0.16,
                     emission_srgb=(1.00, 0.18, 0.38), emission_strength=4.8),
        make_pbr_mat("Mat_MP_AmberSensor", (1.00, 0.64, 0.14), metallic=0.10, roughness=0.16,
                     emission_srgb=(1.00, 0.70, 0.18), emission_strength=4.2),
    ]
    mb = MeshBuilder("SpaceSkillMinePod", mats)
    # Faceted armored casing + equatorial clamp belt
    mb.add_icosphere((0, 0, 0), 0.32, 2, 0)
    mb.add_torus(0.34, 0.055, 0.062, 24, 8, 1)
    # 8 beveled proximity sensor horns (octahedral diagonal directions)
    dirs = [
        (1, 1, 1), (-1, 1, 1), (1, -1, 1), (-1, -1, 1),
        (1, 1, -1), (-1, 1, -1), (1, -1, -1), (-1, -1, -1),
    ]
    for dx, dy, dz in dirs:
        v = Vector((dx, dy, dz)).normalized()
        mb.add_tube_between(v * 0.24, v * 0.46, 0.052, 0.024, 8, 1)
        mb.add_icosphere(v * 0.47, 0.042, 2, 3)
    # 6 cardinal plasma-charge core windows
    for v in [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]:
        vv = Vector(v)
        mb.add_icosphere(vv * 0.31, 0.075, 2, 2)
    return mb.finalize_object((1.00, 1.00, 1.00), grounded=False)


def build_space_skill_torpedo():
    # Pointing Unity +Z (Blender -Y)
    mats = [
        make_pbr_mat("Mat_TP_ArmoredHull", (0.24, 0.28, 0.36), metallic=0.88, roughness=0.26),
        make_pbr_mat("Mat_TP_GoldCollar", (0.90, 0.70, 0.26), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_TP_PlasmaFlute", (0.24, 0.94, 1.00), metallic=0.10, roughness=0.15,
                     emission_srgb=(0.28, 0.96, 1.00), emission_strength=4.8),
        make_pbr_mat("Mat_TP_ThrusterCore", (1.00, 0.62, 0.16), metallic=0.10, roughness=0.16,
                     emission_srgb=(1.00, 0.68, 0.18), emission_strength=5.2),
    ]
    mb = MeshBuilder("SpaceSkillTorpedo", mats)
    # Sleek photon torpedo body along Y (nose -0.5, tail +0.5)
    prof = [(0.015, 0.50), (0.085, 0.38), (0.125, 0.18), (0.130, -0.22), (0.095, -0.40), (0.115, -0.49)]
    mb.add_lathe(prof, 24, 0, rot_euler=(math.pi * 0.5, 0, 0))
    # Ribbed gold guidance rings
    for ky in (-0.22, 0.06, 0.32):
        mb.add_torus(0.132, 0.018, 0.018, 24, 8, 1, center=(0, ky, 0), rot_euler=(math.pi * 0.5, 0, 0))
    # 4 recessed glowing plasma flutes + 4 swept cruciform tail fins
    for k in range(4):
        a = k * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        mb.add_tube_between((ca * 0.11, -0.32, sa * 0.11), (ca * 0.12, 0.22, sa * 0.12), 0.018, 0.018, 8, 2)
        fa = a + math.pi * 0.25
        mb.add_box((math.cos(fa) * 0.14, 0.30, math.sin(fa) * 0.14), (0.14, 0.26, 0.024), 0, bevel=0.006,
                   rot_euler=(0, -fa, 0))
    mb.add_icosphere((0, 0.48, 0), 0.082, 2, 3, scale=(1.0, 0.45, 1.0))
    return mb.finalize_object((0.34, 0.34, 1.00), grounded=False)


def build_space_skill_field_emitter():
    # Vertical Y-up ringed energy accelerator / emitter sheath (Blender Z-up)
    mats = [
        make_pbr_mat("Mat_FE_ObsidianFrame", (0.14, 0.16, 0.22), metallic=0.84, roughness=0.30),
        make_pbr_mat("Mat_FE_BrushedGold", (0.90, 0.72, 0.26), metallic=0.94, roughness=0.22),
        make_pbr_mat("Mat_FE_CyanCoil", (0.22, 0.94, 1.00), metallic=0.10, roughness=0.14,
                     emission_srgb=(0.28, 0.96, 1.00), emission_strength=4.6),
        make_pbr_mat("Mat_FE_CorePrism", (0.70, 0.98, 1.00), metallic=0.08, roughness=0.12,
                     emission_srgb=(0.76, 1.00, 1.00), emission_strength=5.2),
    ]
    mb = MeshBuilder("SpaceSkillFieldEmitter", mats)
    # 3 stacked accelerator rings along Z (Unity Y)
    for kz, r, m_idx in [(-0.40, 0.40, 0), (0.0, 0.44, 1), (0.40, 0.40, 0)]:
        mb.add_torus(r, 0.042, 0.042, 32, 8, m_idx, center=(0, 0, kz))
        mb.add_torus(r - 0.05, 0.020, 0.020, 32, 8, 2, center=(0, 0, kz))
    # 6 vertical emitter pylons linking rings
    for k in range(6):
        a = k * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_tube_between((ca * 0.40, sa * 0.40, -0.44), (ca * 0.40, sa * 0.40, 0.44), 0.036, 0.036, 8, 1)
        mb.add_tube_between((ca * 0.34, sa * 0.34, -0.36), (ca * 0.34, sa * 0.34, 0.36), 0.016, 0.016, 8, 2)
    # Central suspended crystalline diamond prism
    mb.add_prism(6, 0.16, 0.01, 0.34, (0, 0, 0.17), 3)
    mb.add_prism(6, 0.01, 0.16, 0.34, (0, 0, -0.17), 3)
    return mb.finalize_object((0.88, 1.00, 0.88), grounded=False)


def build_space_hangar_thruster_nozzle():
    # Throat at +Y (Blender +Z), exhaust flare at -Y (Blender -Z)
    mats = [
        make_pbr_mat("Mat_TN_CarbonNozzle", (0.14, 0.16, 0.20), metallic=0.86, roughness=0.34),
        make_pbr_mat("Mat_TN_TitaniumActuator", (0.58, 0.64, 0.72), metallic=0.92, roughness=0.24),
        make_pbr_mat("Mat_TN_BrassCollar", (0.86, 0.66, 0.28), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_TN_IonGlow", (0.24, 0.88, 1.00), metallic=0.10, roughness=0.14,
                     emission_srgb=(0.30, 0.94, 1.00), emission_strength=4.8),
    ]
    mb = MeshBuilder("SpaceHangarThrusterNozzle", mats)
    # Outer fluted hollow bell nozzle (closed_loop=True so wall has real thickness!)
    bell = [
        (0.30, 0.48), (0.34, 0.34), (0.31, 0.16), (0.42, -0.14), (0.49, -0.46),
        (0.44, -0.48), (0.36, -0.16), (0.25, 0.16), (0.26, 0.46),
    ]
    mb.add_lathe(bell, 32, 0, closed_loop=True)
    # Upper brass mount collar + glowing internal ion chamber core
    mb.add_torus(0.35, 0.055, 0.065, 32, 10, 2, center=(0, 0, 0.40))
    mb.add_prism(24, 0.30, 0.22, 0.42, (0, 0, 0.04), 3)
    # 12 symmetrically flared beveled vector petals around lower skirt (clean radial matrix transform!)
    for k in range(12):
        a = k * 2.0 * math.pi / 12.0
        ca, sa = math.cos(a), math.sin(a)
        sub = bmesh.new()
        bmesh.ops.create_cube(sub, size=1.0)
        bmesh.ops.scale(sub, vec=Vector((0.042, 0.175, 0.44)), verts=sub.verts)
        bmesh.ops.bevel(sub, geom=list(sub.edges), offset=0.010, segments=2, profile=0.5, affect="EDGES", clamp_overlap=True)
        # First tilt outward along local +X as Z descends, then place radially & spin around Z by a
        mat_p = (
            Matrix.Translation((ca * 0.445, sa * 0.445, -0.24))
            @ Matrix.Rotation(a, 4, "Z")
            @ Matrix.Rotation(-0.20, 4, "Y")
        )
        mb._merge_sub(sub, 0 if k % 2 == 0 else 1, mat_p)
    # 6 perimeter hydraulic actuator struts linking mount collar to petals
    for k in range(6):
        a = k * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_tube_between((ca * 0.38, sa * 0.38, 0.40), (ca * 0.48, sa * 0.48, -0.14), 0.032, 0.026, 10, 1)
        mb.add_box((ca * 0.44, sa * 0.44, 0.12), (0.075, 0.075, 0.10), 2, bevel=0.015, rot_euler=(0, 0, a))
    return mb.finalize_object((1.00, 1.00, 1.00), grounded=False)


# ==============================================================================
# PART C — 7 GROUNDED WORLD-SCALE SPACEPROPS (min_y = 0.000m in Unity, < 24m)
# ==============================================================================

def build_space_hangar_holo_plinth():
    # Exact material slot names matched by HangarInteriorRuntimeController (gold/holo/obsidian)
    mats = [
        make_pbr_mat("Mat_Obsidian_Base", (0.14, 0.16, 0.22), metallic=0.86, roughness=0.30),
        make_pbr_mat("Mat_Gold_Ring", (0.90, 0.72, 0.28), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_Holo_Cyan", (0.20, 0.92, 1.00), metallic=0.12, roughness=0.14,
                     emission_srgb=(0.24, 0.96, 1.00), emission_strength=4.5),
    ]
    mb = MeshBuilder("SpaceHangarHoloPlinth", mats)
    # Stepped octagonal aerospace deck flange flush at Z=0
    mb.add_prism(8, 0.39, 0.36, 0.07, (0, 0, 0.035), 0, bevel=0.012)
    mb.add_prism(8, 0.33, 0.29, 0.08, (0, 0, 0.110), 0, bevel=0.012)
    # Brushed gold Anunnaki trim ring & projector bezel
    mb.add_torus(0.32, 0.026, 0.026, 32, 10, 1, center=(0, 0, 0.155))
    mb.add_prism(16, 0.22, 0.18, 0.055, (0, 0, 0.175), 1, bevel=0.008)
    # 4 corner deck anchor bolts
    for k in range(4):
        a = k * math.pi * 0.5 + math.pi * 0.25
        mb.add_box((math.cos(a) * 0.35, math.sin(a) * 0.35, 0.055), (0.08, 0.08, 0.09), 0, bevel=0.015, rot_euler=(0, 0, a))
        mb.add_box((math.cos(a) * 0.35, math.sin(a) * 0.35, 0.105), (0.04, 0.04, 0.025), 1, bevel=0.005, rot_euler=(0, 0, a))
    # Recessed glowing cyan emitter lens + floating holo guide ring at Z = 0.28..0.34m
    mb.add_prism(24, 0.17, 0.15, 0.032, (0, 0, 0.205), 2)
    mb.add_torus(0.25, 0.018, 0.018, 36, 10, 2, center=(0, 0, 0.315))
    for k in range(4):
        a = k * math.pi * 0.5
        mb.add_tube_between((math.cos(a) * 0.22, math.sin(a) * 0.22, 0.19),
                            (math.cos(a) * 0.25, math.sin(a) * 0.25, 0.31), 0.012, 0.010, 8, 1)
    return mb.finalize_object((0.78, 0.34, 0.78), grounded=True)


def build_space_mothership_checkpoint_pedestal():
    # Exact height 1.85m, Aether crystal orb centered at Y = 1.533m (0.8287 * 1.85)
    # Exact material names auto-upgraded by EnsureCheckpointUrpMaterials & ResolveCheckpointOrbWorldPosition!
    mats = [
        make_pbr_mat("Mat_ShipCP_Obsidian", (0.10, 0.12, 0.18), metallic=0.82, roughness=0.28),
        make_pbr_mat("Mat_ShipCP_ElectrumGold", (0.90, 0.72, 0.28), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_ShipCP_Aether", (0.20, 0.94, 1.00), metallic=0.10, roughness=0.12,
                     emission_srgb=(0.24, 0.96, 1.00), emission_strength=4.8),
        make_pbr_mat("Mat_ShipCP_StarScript", (0.34, 0.96, 1.00), metallic=0.10, roughness=0.16,
                     emission_srgb=(0.38, 0.98, 1.00), emission_strength=3.8),
        make_pbr_mat("Mat_ShipCP_SunScript", (1.00, 0.78, 0.26), metallic=0.10, roughness=0.16,
                     emission_srgb=(1.00, 0.82, 0.30), emission_strength=3.8),
    ]
    mb = MeshBuilder("SpaceMotherShipCheckpointPedestal", mats)
    # Stepped octagonal obsidian plinth base (Z = 0.00 .. 0.32m)
    mb.add_prism(8, 0.56, 0.50, 0.14, (0, 0, 0.07), 0, bevel=0.02)
    mb.add_prism(8, 0.44, 0.36, 0.16, (0, 0, 0.22), 0, bevel=0.02)
    mb.add_torus(0.46, 0.032, 0.032, 32, 10, 1, center=(0, 0, 0.15))
    # Fluted Anunnaki column (Z = 0.30 .. 1.18m) with gilded clasps & glowing rune strips
    mb.add_prism(8, 0.24, 0.19, 0.88, (0, 0, 0.74), 0, bevel=0.02)
    mb.add_torus(0.24, 0.036, 0.036, 28, 10, 1, center=(0, 0, 0.34))
    mb.add_torus(0.22, 0.038, 0.044, 28, 10, 1, center=(0, 0, 1.16))
    for k in range(8):
        a = k * math.pi / 4.0
        ca, sa = math.cos(a), math.sin(a)
        m_rune = 3 if k % 2 == 0 else 4
        mb.add_box((ca * 0.215, sa * 0.215, 0.74), (0.024, 0.045, 0.68), m_rune, bevel=0.005, rot_euler=(0, 0, a))
    # 3 sculpted sweeping electrum cradle claws rising from Z=1.12 to Z=1.52 around the orb
    for k in range(3):
        a = k * 2.0 * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_tube_between((ca * 0.20, sa * 0.20, 1.12), (ca * 0.34, sa * 0.34, 1.38), 0.046, 0.036, 10, 1)
        mb.add_tube_between((ca * 0.34, sa * 0.34, 1.38), (ca * 0.22, sa * 0.22, 1.62), 0.036, 0.018, 10, 1)
        mb.add_icosphere((ca * 0.34, sa * 0.34, 1.38), 0.046, 2, 4)
    # Hovering faceted Aether crystal orb centered at exact Z = 1.533m!
    mb.add_icosphere((0, 0, 1.533), 0.165, 2, 2)
    # 2 angled thin gilded astrolabe halos centered at 1.533m (max Z reaches 1.85m!)
    mb.add_torus(0.30, 0.018, 0.018, 40, 10, 1, center=(0, 0, 1.533), rot_euler=(0.88, 0.32, 0.0))
    mb.add_torus(0.28, 0.015, 0.015, 40, 10, 3, center=(0, 0, 1.533), rot_euler=(-0.92, -0.42, 0.5))
    # Subtle crown finial diamond touching exactly Z = 1.85m
    mb.add_prism(4, 0.032, 0.005, 0.07, (0, 0, 1.815), 1)
    return mb.finalize_object((1.12, 1.85, 1.12), grounded=True)


def build_space_sanctum_platform():
    # Secret Planet Sanctuary Dais (< 18m: 16.00 x 1.80 x 16.00m, flush at Y=0)
    mats = [
        make_pbr_mat("Mat_Sanctum_CrustObsidian", (0.11, 0.09, 0.15), metallic=0.45, roughness=0.52),
        make_pbr_mat("Mat_Sanctum_AetherGold", (0.86, 0.66, 0.26), metallic=0.92, roughness=0.24),
        make_pbr_mat("Mat_Sanctum_PlasmaCore", (0.82, 0.26, 1.00), metallic=0.10, roughness=0.18,
                     emission_srgb=(0.86, 0.28, 1.00), emission_strength=4.2),
        make_pbr_mat("Mat_Sanctum_OrbitalSeal", (1.00, 0.72, 0.28), metallic=0.35, roughness=0.20,
                     emission_srgb=(1.00, 0.74, 0.30), emission_strength=3.6),
    ]
    mb = MeshBuilder("SpaceSanctumPlatform", mats)
    # 3 concentric beveled octagonal stone terraces (Z = 0..1.25m)
    mb.add_prism(8, 8.00, 7.65, 0.45, (0, 0, 0.225), 0, bevel=0.08)
    mb.add_prism(8, 6.75, 6.45, 0.42, (0, 0, 0.660), 0, bevel=0.07)
    mb.add_prism(8, 5.55, 5.35, 0.38, (0, 0, 1.060), 0, bevel=0.06)
    # Golden rim bands on terrace edges
    mb.add_torus(6.60, 0.09, 0.06, 48, 8, 1, center=(0, 0, 0.87))
    mb.add_torus(5.40, 0.08, 0.06, 48, 8, 1, center=(0, 0, 1.25))
    # Recessed central circular orbital seal socket (R = 3.2m)
    mb.add_torus(3.20, 0.14, 0.08, 48, 10, 1, center=(0, 0, 1.26))
    mb.add_torus(2.88, 0.10, 0.06, 48, 10, 3, center=(0, 0, 1.26))
    mb.add_prism(24, 2.72, 2.72, 0.06, (0, 0, 1.24), 0)
    mb.add_torus(1.65, 0.08, 0.05, 40, 8, 2, center=(0, 0, 1.27))
    # 4 cardinal ceremonial stair flights (+-X, +-Y in Blender)
    for k in range(4):
        a = k * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        for st in range(5):
            dist = 7.75 - st * 0.55
            sh = 0.24 + st * 0.24
            mb.add_box((ca * dist, sa * dist, sh * 0.5), (0.68, 2.50, sh), 0, bevel=0.03, rot_euler=(0, 0, a))
            mb.add_box((ca * (dist - 0.24), sa * (dist - 0.24), sh), (0.08, 2.40, 0.04), 1, bevel=0.01, rot_euler=(0, 0, a))
    # 8 radial incandescent plasma-fissure channels + 8 carved perimeter monolith plinth blocks (up to Z=1.80m)
    for k in range(8):
        a = k * math.pi / 4.0 + math.pi / 8.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_box((ca * 4.15, sa * 4.15, 1.26), (2.20, 0.20, 0.06), 2, bevel=0.015, rot_euler=(0, 0, a))
        # Perimeter carved monolith plinth block reaching Z = 1.80m
        mb.add_box((ca * 6.55, sa * 6.55, 1.05), (1.05, 1.15, 1.50), 0, bevel=0.06, rot_euler=(0, 0, a))
        mb.add_box((ca * 6.55, sa * 6.55, 1.74), (0.86, 0.96, 0.12), 1, bevel=0.02, rot_euler=(0, 0, a))
        mb.add_box((ca * 6.08, sa * 6.08, 1.30), (0.14, 0.36, 0.72), 2, bevel=0.02, rot_euler=(0, 0, a))
    return mb.finalize_object((16.00, 1.80, 16.00), grounded=True)


def build_space_sanctum_altar():
    # Heroic Archon of Aether Sanctum Altar [F] centerpiece (2.60 x 3.20 x 2.60m, flush at Y=0)
    mats = [
        make_pbr_mat("Mat_Sanctum_CrustObsidian", (0.11, 0.09, 0.16), metallic=0.52, roughness=0.46),
        make_pbr_mat("Mat_Sanctum_AetherGold", (0.90, 0.70, 0.26), metallic=0.94, roughness=0.22),
        make_pbr_mat("Mat_Sanctum_PlasmaCore", (0.84, 0.26, 1.00), metallic=0.10, roughness=0.14,
                     emission_srgb=(0.88, 0.30, 1.00), emission_strength=4.8),
        make_pbr_mat("Mat_Sanctum_OrbitalSeal", (1.00, 0.76, 0.28), metallic=0.25, roughness=0.18,
                     emission_srgb=(1.00, 0.78, 0.32), emission_strength=4.2),
    ]
    mb = MeshBuilder("SpaceSanctumAltar", mats)
    # Stepped octagonal fractured-obsidian plinth (Z = 0..0.55m)
    mb.add_prism(8, 1.30, 1.16, 0.28, (0, 0, 0.14), 0, bevel=0.04)
    mb.add_prism(8, 1.02, 0.88, 0.27, (0, 0, 0.415), 0, bevel=0.035)
    mb.add_torus(1.04, 0.045, 0.038, 36, 10, 1, center=(0, 0, 0.30))
    # Carved monolithic altar pedestal with golden rune trim (Z = 0.55..1.55m)
    mb.add_prism(8, 0.64, 0.52, 1.00, (0, 0, 1.05), 0, bevel=0.04)
    mb.add_prism(8, 0.72, 0.76, 0.16, (0, 0, 1.55), 1, bevel=0.03)
    mb.add_torus(0.60, 0.045, 0.045, 32, 10, 3, center=(0, 0, 1.60))
    for k in range(8):
        a = k * math.pi / 4.0
        mb.add_box((math.cos(a) * 0.58, math.sin(a) * 0.58, 1.05), (0.06, 0.10, 0.78), 2 if k % 2 == 0 else 1,
                   bevel=0.01, rot_euler=(0, 0, a))
    # 4 curved sweeping gilded obsidian wing-pylons cradling the hovering crystal
    for k in range(4):
        a = k * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        mb.add_tube_between((ca * 0.78, sa * 0.78, 0.45), (ca * 1.16, sa * 1.16, 1.65), 0.14, 0.11, 10, 0)
        mb.add_tube_between((ca * 1.16, sa * 1.16, 1.65), (ca * 0.76, sa * 0.76, 2.75), 0.11, 0.045, 10, 1)
        mb.add_box((ca * 1.08, sa * 1.08, 1.70), (0.09, 0.22, 0.64), 2, bevel=0.015, rot_euler=(0, 0, a))
    # Levitating multifaceted violet-gold Aether Core Crystal (Z = 1.85..2.65m)
    mb.add_prism(6, 0.34, 0.02, 0.44, (0, 0, 2.47), 2)
    mb.add_prism(6, 0.02, 0.34, 0.44, (0, 0, 2.03), 2)
    mb.add_torus(0.38, 0.032, 0.032, 28, 8, 3, center=(0, 0, 2.25))
    # 2 canted golden astrolabe rings crowning altar (reaching Z = 3.20m)
    mb.add_torus(0.74, 0.042, 0.036, 44, 10, 1, center=(0, 0, 2.44), rot_euler=(0.95, 0.28, 0.0))
    mb.add_torus(0.68, 0.036, 0.030, 44, 10, 3, center=(0, 0, 2.44), rot_euler=(-0.92, -0.35, 0.6))
    return mb.finalize_object((2.60, 3.20, 2.60), grounded=True)


def build_space_sanctum_crystal_pillar():
    # Fractured floating Aether obelisk pillar (< 12m: 2.40 x 9.60 x 2.40m, flush at Y=0)
    mats = [
        make_pbr_mat("Mat_Sanctum_CrustObsidian", (0.11, 0.09, 0.16), metallic=0.50, roughness=0.48),
        make_pbr_mat("Mat_Sanctum_AetherGold", (0.88, 0.68, 0.26), metallic=0.92, roughness=0.22),
        make_pbr_mat("Mat_Sanctum_PlasmaCore", (0.84, 0.28, 1.00), metallic=0.10, roughness=0.14,
                     emission_srgb=(0.88, 0.32, 1.00), emission_strength=4.8),
    ]
    mb = MeshBuilder("SpaceSanctumCrystalPillar", mats)
    # Heavy stepped octagonal basalt-obsidian base (Z = 0..1.6m)
    mb.add_prism(8, 1.20, 1.05, 0.85, (0, 0, 0.425), 0, bevel=0.06)
    mb.add_prism(8, 0.96, 0.82, 0.75, (0, 0, 1.225), 0, bevel=0.05)
    mb.add_torus(0.98, 0.075, 0.065, 32, 10, 1, center=(0, 0, 0.88))
    # Tapered split lower shaft with gilded vertical rune ribs (Z = 1.6..5.3m)
    mb.add_prism(6, 0.76, 0.62, 3.70, (0, 0, 3.45), 0, bevel=0.04)
    for k in range(6):
        a = k * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_box((ca * 0.68, sa * 0.68, 3.45), (0.10, 0.16, 3.55), 1, bevel=0.02, rot_euler=(0, 0, a))
        mb.add_box((ca * 0.64, sa * 0.64, 3.45), (0.04, 0.08, 3.30), 2, bevel=0.01, rot_euler=(0, 0, a))
    # Plasma-bridged hover fracture core (Z = 5.3..6.1m)
    mb.add_prism(6, 0.42, 0.05, 0.65, (0, 0, 6.02), 2)
    mb.add_prism(6, 0.05, 0.42, 0.65, (0, 0, 5.38), 2)
    mb.add_torus(0.76, 0.055, 0.045, 32, 8, 1, center=(0, 0, 5.70), rot_euler=(0.24, -0.18, 0.0))
    # Floating tapered upper obelisk crown (Z = 6.1..9.6m)
    mb.add_prism(6, 0.58, 0.36, 2.30, (0, 0, 7.25), 0, bevel=0.04)
    mb.add_prism(6, 0.36, 0.03, 1.20, (0, 0, 9.00), 1, bevel=0.02)
    for k in range(6):
        a = k * math.pi / 3.0
        mb.add_box((math.cos(a) * 0.46, math.sin(a) * 0.46, 7.25), (0.08, 0.12, 2.15), 2 if k % 2 == 0 else 1,
                   bevel=0.015, rot_euler=(0, 0, a))
    # 3 levitating angled crystal splinters orbiting the fracture gap
    for k in range(3):
        a = k * 2.0 * math.pi / 3.0 + 0.4
        mb.add_prism(5, 0.16, 0.02, 1.45, (math.cos(a) * 1.05, math.sin(a) * 1.05, 5.85 + k * 0.35), 2,
                     rot_euler=(0.22 * math.sin(a), -0.22 * math.cos(a), a))
    return mb.finalize_object((2.40, 9.60, 2.40), grounded=True)


def build_space_sanctum_guardian():
    # Ethereal Aether Guardian Sentinel Construct (< 6m: 3.20 x 4.80 x 2.60m, front Unity +Z = Blender -Y, flush Y=0)
    mats = [
        make_pbr_mat("Mat_Sanctum_CrustObsidian", (0.11, 0.09, 0.16), metallic=0.68, roughness=0.38),
        make_pbr_mat("Mat_Sanctum_AetherGold", (0.90, 0.70, 0.26), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_Sanctum_PlasmaCore", (0.86, 0.26, 1.00), metallic=0.10, roughness=0.14,
                     emission_srgb=(0.90, 0.30, 1.00), emission_strength=4.8),
        make_pbr_mat("Mat_Sanctum_OrbitalSeal", (1.00, 0.78, 0.28), metallic=0.22, roughness=0.16,
                     emission_srgb=(1.00, 0.80, 0.32), emission_strength=4.4),
    ]
    mb = MeshBuilder("SpaceSanctumGuardian", mats)
    # Grounded gilded resonance ring flush at Z = 0.00..0.14m
    mb.add_torus(0.92, 0.07, 0.07, 36, 10, 1, center=(0, 0, 0.07))
    mb.add_torus(0.76, 0.035, 0.035, 36, 8, 3, center=(0, 0, 0.07))
    # Tapered levitating obsidian-gold lower spine / armored robes (Z = 0.55..2.05m)
    mb.add_prism(6, 0.14, 0.44, 1.50, (0, 0, 1.30), 0, bevel=0.03)
    for kz in (0.90, 1.35, 1.80):
        r = 0.22 + (kz - 0.55) * 0.18
        mb.add_torus(r, 0.04, 0.035, 24, 8, 1, center=(0, 0, kz))
    # Armored archon chest torso + faceted violet-gold singularity heart (Z = 2.05..3.30m)
    mb.add_box((0, 0.02, 2.68), (1.08, 0.68, 1.24), 0, bevel=0.10)
    mb.add_box((0, -0.26, 2.75), (0.86, 0.26, 0.96), 1, bevel=0.06)
    mb.add_icosphere((0, -0.38, 2.78), 0.22, 2, 2)
    mb.add_torus(0.28, 0.035, 0.035, 24, 8, 3, center=(0, -0.38, 2.78), rot_euler=(math.pi * 0.5, 0, 0))
    # Broad sculpted floating pauldrons (L & R)
    mb.add_sym_box((0.88, 0.0, 3.16), (0.58, 0.66, 0.48), 0, bevel=0.08, rot_euler=(0, 0.25, 0))
    mb.add_sym_box((0.98, 0.0, 3.36), (0.48, 0.52, 0.16), 1, bevel=0.04, rot_euler=(0, 0.35, 0))
    # Crested horned Anunnaki helm with glowing tri-optic visor (Z = 3.35..4.45m)
    mb.add_prism(8, 0.30, 0.24, 0.64, (0, -0.02, 3.68), 0, bevel=0.04)
    mb.add_box((0, -0.26, 3.68), (0.36, 0.12, 0.10), 3, bevel=0.015)  # Tri-optic visor
    mb.add_prism(4, 0.14, 0.02, 0.62, (0, 0.02, 4.28), 1)  # Central crown crest
    for side in (-1.0, 1.0):
        mb.add_tube_between((side * 0.22, -0.02, 3.84), (side * 0.44, 0.14, 4.55), 0.065, 0.020, 8, 1)
    # Floating golden halo behind helm
    mb.add_torus(0.56, 0.032, 0.032, 36, 8, 3, center=(0, 0.34, 3.82), rot_euler=(math.pi * 0.5, 0, 0))
    # 4 geometric faceted crystal blade-wings fanned behind back (+Y)
    wing_specs = [
        (0.75, 0.48, 3.25, 0.55, 1.55, 0.18),
        (1.05, 0.56, 2.55, 0.85, 1.35, 0.15),
    ]
    for wx, wy, wz, tilt, length, w_rad in wing_specs:
        for side in (-1.0, 1.0):
            p0 = (side * 0.34, 0.34, wz)
            p1 = (side * (0.34 + wx), wy, wz + math.cos(tilt) * length * 0.45)
            p2 = (side * (0.34 + wx * 1.45), wy + 0.18, wz + math.cos(tilt) * length * 0.85)
            mb.add_tube_between(p0, p1, 0.09, 0.07, 6, 1)
            mb.add_tube_between(p1, p2, w_rad, 0.02, 4, 2)
    # Twin gauntleted arms: Right arm (-X in Blender = Unity +X) holds glowing aether halberd-spear;
    # Left arm (+X in Blender = Unity -X) holds hexagonal rune ward-shield!
    mb.add_tube_between((-0.88, -0.05, 2.95), (-1.12, -0.42, 2.22), 0.14, 0.11, 10, 0)
    mb.add_tube_between((-1.12, -0.42, 2.22), (-1.02, -0.78, 2.48), 0.11, 0.09, 10, 1)
    # Aether Halberd-Spear (diagonal forward-upward, strictly under 4.80m!)
    mb.add_tube_between((-1.04, -0.62, 0.42), (-1.04, -0.96, 4.22), 0.042, 0.042, 12, 1)
    mb.add_prism(4, 0.18, 0.015, 0.72, (-1.04, -1.02, 4.44), 2)
    mb.add_box((-1.04, -0.96, 3.92), (0.06, 0.42, 0.34), 3, bevel=0.015)
    # Left arm + Hexagonal Rune Ward-Shield
    mb.add_tube_between((0.88, -0.05, 2.95), (1.08, -0.38, 2.30), 0.14, 0.11, 10, 0)
    mb.add_tube_between((1.08, -0.38, 2.30), (0.94, -0.74, 2.46), 0.11, 0.09, 10, 1)
    mb.add_prism(6, 0.62, 0.56, 0.10, (0.98, -0.88, 2.46), 0, bevel=0.025, rot_euler=(math.pi * 0.5, 0, -0.25))
    mb.add_torus(0.54, 0.045, 0.045, 24, 8, 1, center=(0.98, -0.92, 2.46), rot_euler=(math.pi * 0.5, 0, -0.25))
    mb.add_prism(6, 0.36, 0.36, 0.06, (0.98, -0.94, 2.46), 3, rot_euler=(math.pi * 0.5, 0, -0.25))
    return mb.finalize_object((3.20, 4.80, 2.60), grounded=True)


def build_space_colony_beacon():
    # Heroic ANU Planetary Colonization Drop-Beacon (< 8m: 3.40 x 6.80 x 3.40m, flush at Y=0)
    mats = [
        make_pbr_mat("Mat_CB_AnunnakiHull", (0.76, 0.80, 0.86), metallic=0.72, roughness=0.26),
        make_pbr_mat("Mat_CB_DarkSteel", (0.16, 0.19, 0.25), metallic=0.86, roughness=0.32),
        make_pbr_mat("Mat_CB_BrushedGold", (0.90, 0.72, 0.26), metallic=0.94, roughness=0.20),
        make_pbr_mat("Mat_CB_CyanBeacon", (0.20, 0.94, 1.00), metallic=0.10, roughness=0.14,
                     emission_srgb=(0.24, 0.96, 1.00), emission_strength=4.8),
        make_pbr_mat("Mat_CB_AmberLight", (1.00, 0.70, 0.18), metallic=0.10, roughness=0.16,
                     emission_srgb=(1.00, 0.74, 0.22), emission_strength=4.2),
    ]
    mb = MeshBuilder("SpaceColonyBeacon", mats)
    # 4 wide splayed hydraulic landing legs with articulated footpads flush at Z = 0.000m
    for k in range(4):
        a = k * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        # Articulated footpad flush at Z = 0.00..0.16m
        mb.add_prism(6, 0.36, 0.28, 0.16, (ca * 1.48, sa * 1.48, 0.08), 1, bevel=0.02)
        mb.add_box((ca * 1.48, sa * 1.48, 0.17), (0.18, 0.18, 0.06), 4, bevel=0.01, rot_euler=(0, 0, a))
        # Main splayed leg strut & hydraulic shock piston
        mb.add_tube_between((ca * 1.44, sa * 1.44, 0.16), (ca * 0.76, sa * 0.76, 1.65), 0.14, 0.12, 10, 1)
        mb.add_tube_between((ca * 1.18, sa * 1.18, 0.58), (ca * 0.88, sa * 0.88, 1.05), 0.075, 0.075, 10, 2)
        mb.add_tube_between((ca * 1.12, sa * 1.12, 0.42), (ca * 0.62, sa * 0.62, 0.92), 0.065, 0.065, 8, 0)
    # Armored hexagonal telemetry core bunker (Z = 0.80..2.40m) with brushed-gold ANU crest panels
    mb.add_prism(6, 0.98, 0.88, 1.60, (0, 0, 1.60), 0, bevel=0.06)
    mb.add_torus(0.96, 0.08, 0.08, 32, 10, 2, center=(0, 0, 1.05))
    mb.add_torus(0.90, 0.07, 0.07, 32, 10, 2, center=(0, 0, 2.30))
    for k in range(6):
        a = k * math.pi / 3.0
        ca, sa = math.cos(a), math.sin(a)
        mb.add_box((ca * 0.92, sa * 0.92, 1.65), (0.10, 0.46, 0.92), 1, bevel=0.02, rot_euler=(0, 0, a))
        mb.add_box((ca * 0.96, sa * 0.96, 1.65), (0.04, 0.24, 0.54), 2, bevel=0.01, rot_euler=(0, 0, a))
    # Illuminated cyan quantum-transponder power column (Z = 2.40..4.95m)
    mb.add_prism(12, 0.36, 0.30, 2.55, (0, 0, 3.68), 3)
    for kz in (2.85, 3.65, 4.45):
        mb.add_torus(0.42, 0.065, 0.055, 28, 10, 1, center=(0, 0, kz))
        mb.add_torus(0.44, 0.025, 0.025, 28, 8, 2, center=(0, 0, kz))
    # 4 deployable angled solar-comms stabilizer fins around column
    for k in range(4):
        a = k * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        mb.add_box((ca * 0.92, sa * 0.92, 3.65), (0.86, 0.08, 1.75), 0, bevel=0.02,
                   rot_euler=(sa * 0.16, -ca * 0.16, a))
        mb.add_box((ca * 1.18, sa * 1.18, 3.65), (0.36, 0.11, 1.48), 2, bevel=0.015,
                   rot_euler=(sa * 0.16, -ca * 0.16, a))
        mb.add_box((ca * 1.36, sa * 1.36, 3.65), (0.06, 0.06, 1.30), 3, bevel=0.01,
                   rot_euler=(sa * 0.16, -ca * 0.16, a))
    # Twin-ring orbital subspace dish mast crowning at Z = 6.80m
    mb.add_prism(8, 0.44, 0.18, 0.95, (0, 0, 5.42), 1, bevel=0.03)
    mb.add_tube_between((0, 0, 5.80), (0, 0, 6.76), 0.10, 0.03, 12, 2)
    mb.add_torus(0.76, 0.055, 0.048, 36, 10, 2, center=(0, 0, 5.95), rot_euler=(0.35, 0.20, 0.0))
    mb.add_torus(0.56, 0.045, 0.038, 32, 8, 3, center=(0, 0, 6.18), rot_euler=(-0.42, 0.25, 0.4))
    mb.add_icosphere((0, 0, 6.68), 0.14, 2, 3)
    return mb.finalize_object((3.40, 6.80, 3.40), grounded=True)


# ==============================================================================
# ASSET MANIFEST
# ==============================================================================

ENEMY_SHIPS = [
    ("enemy_void_interceptor", build_enemy_void_interceptor, (4.60, 1.35, 3.80), False, 3500),
    ("enemy_archon_cruiser", build_enemy_archon_cruiser, (3.80, 3.40, 5.00), False, 5000),
    ("enemy_leviathan_dreadnought", build_enemy_leviathan_dreadnought, (4.60, 3.00, 9.20), False, 7000),
]

SPACE_PROPS_SHEET2 = [
    ("space_phase_mirror_wall", build_space_phase_mirror_wall, (1.00, 1.00, 1.00), False, 1000),
    ("space_gravity_well_core", build_space_gravity_well_core, (1.00, 1.00, 1.00), False, 1000),
    ("space_crystal_mist_emitter", build_space_crystal_mist_emitter, (1.00, 0.85, 1.00), False, 1000),
    ("space_solar_eruption_core", build_space_solar_eruption_core, (1.00, 0.85, 1.00), False, 1000),
    ("space_orbital_turret", build_space_orbital_turret, (1.00, 0.72, 1.00), False, 1000),
    ("space_orbital_bomb", build_space_orbital_bomb, (0.72, 0.72, 1.00), False, 1000),
    ("space_quantum_siphon", build_space_quantum_siphon, (0.88, 1.00, 0.88), False, 1000),
    ("space_target_planet_beacon", build_space_target_planet_beacon, (1.00, 1.00, 1.00), False, 1000),
    ("space_starmap_node", build_space_starmap_node, (1.00, 1.00, 1.00), False, 350),
    ("space_starmap_warp_ring", build_space_starmap_warp_ring, (1.00, 0.16, 1.00), False, 1000),
    ("space_starmap_route_pylon", build_space_starmap_route_pylon, (0.36, 0.36, 1.00), False, 900),
    ("space_skill_aegis_dome", build_space_skill_aegis_dome, (1.00, 1.00, 1.00), False, 1000),
    ("space_skill_mine_pod", build_space_skill_mine_pod, (1.00, 1.00, 1.00), False, 1000),
    ("space_skill_torpedo", build_space_skill_torpedo, (0.34, 0.34, 1.00), False, 1000),
    ("space_skill_field_emitter", build_space_skill_field_emitter, (0.88, 1.00, 0.88), False, 1000),
]

SPACE_PROPS_SHEET3 = [
    ("space_hangar_thruster_nozzle", build_space_hangar_thruster_nozzle, (1.00, 1.00, 1.00), False, 1000),
    ("space_hangar_holo_plinth", build_space_hangar_holo_plinth, (0.78, 0.34, 0.78), True, 1000),
    ("space_mothership_checkpoint_pedestal", build_space_mothership_checkpoint_pedestal, (1.12, 1.85, 1.12), True, 1500),
    ("space_sanctum_platform", build_space_sanctum_platform, (16.00, 1.80, 16.00), True, 2000),
    ("space_sanctum_altar", build_space_sanctum_altar, (2.60, 3.20, 2.60), True, 2000),
    ("space_sanctum_crystal_pillar", build_space_sanctum_crystal_pillar, (2.40, 9.60, 2.40), True, 1500),
    ("space_sanctum_guardian", build_space_sanctum_guardian, (3.20, 4.80, 2.60), True, 2500),
    ("space_colony_beacon", build_space_colony_beacon, (3.40, 6.80, 3.40), True, 2000),
]


# ==============================================================================
# GUID / META MANAGEMENT & AUTOMATED FBX + GEOMETRY VERIFICATION
# ==============================================================================

def collect_existing_guids():
    guids = set()
    rx = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
    for root, _, files in os.walk(ASSETS_ROOT):
        for fn in files:
            if fn.endswith(".meta"):
                try:
                    with open(os.path.join(root, fn), "r", encoding="utf-8", errors="ignore") as f:
                        m = rx.search(f.read(512))
                    if m:
                        guids.add(m.group(1).lower())
                except OSError:
                    pass
    return guids


def alloc_guid(key, existing_guids, meta_path):
    if meta_path.exists():
        m = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", meta_path.read_text(encoding="utf-8"), re.MULTILINE)
        if m:
            return m.group(1).lower()
    salt = 0
    while True:
        g = hashlib.md5(f"pd_m4a_spaceprops_v1:{key}:{salt}".encode("utf-8")).hexdigest().lower()
        if g not in existing_guids:
            existing_guids.add(g)
            return g
        salt += 1


def verify_exported_fbx(fbx_path, expected_unity_dims, grounded, min_tris):
    """Re-import exported FBX cleanly into Blender 4.0.2 and validate every geometry + binary invariant."""
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    objs = list(bpy.context.scene.objects)
    meshes = [o for o in objs if o.type == "MESH"]
    cams = [o for o in objs if o.type == "CAMERA"]
    lights = [o for o in objs if o.type == "LIGHT"]

    assert len(meshes) == 1, f"{fbx_path.name}: expected 1 mesh, got {len(meshes)}"
    assert len(cams) == 0, f"{fbx_path.name}: cameras={len(cams)}"
    assert len(lights) == 0, f"{fbx_path.name}: lights={len(lights)}"

    obj = meshes[0]
    mname_low = obj.name.lower()
    for tok in GROUND_TOKENS:
        assert tok not in mname_low, f"{fbx_path.name}: mesh name '{obj.name}' contains banned GroundToken '{tok}'"

    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    nan_verts = sum(1 for v in bm.verts if any(math.isnan(c) or math.isinf(c) for c in v.co))
    non_manifold = sum(1 for e in bm.edges if not e.is_manifold)
    degen_faces = sum(1 for f in bm.faces if f.calc_area() < 1e-8)
    tris = sum(max(1, len(f.verts) - 2) for f in bm.faces)
    uv_count = len(me.uv_layers)
    mat_count = len(me.materials)

    # World-space bounding box in Blender after re-import
    mat_w = obj.matrix_world
    wverts = [mat_w @ v.co for v in bm.verts]
    xs = [v.x for v in wverts]
    ys = [v.y for v in wverts]
    zs = [v.z for v in wverts]
    dx, dy, dz = max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)
    min_z = min(zs)
    bm.free()

    assert nan_verts == 0, f"{fbx_path.name}: nan_verts={nan_verts}"
    assert non_manifold == 0, f"{fbx_path.name}: non_manifold_edges={non_manifold}"
    assert degen_faces == 0, f"{fbx_path.name}: degen_faces={degen_faces}"
    assert uv_count >= 1, f"{fbx_path.name}: uv_layers={uv_count}"
    assert mat_count >= 3, f"{fbx_path.name}: materials={mat_count}"
    assert tris >= min_tris, f"{fbx_path.name}: tris={tris} < min_tris={min_tris}"
    # Blender (dx, dy, dz) maps to Unity (X=dx, Y=dz, Z=dy)
    unity_dims = (dx, dz, dy)
    assert max(unity_dims) < 24.0, f"{fbx_path.name}: exceeds 24m bound: {unity_dims}"
    for got, exp, axis in zip(unity_dims, expected_unity_dims, ("X", "Y", "Z")):
        assert abs(got - exp) < 0.08, f"{fbx_path.name}: Unity {axis}={got:.3f} vs expected {exp:.3f}"
    if grounded:
        assert abs(min_z) < 0.015, f"{fbx_path.name}: grounded min_y_unity={min_z:.4f} != 0"

    # Binary FBX header check
    elem, ver = parse_fbx.parse(str(fbx_path))
    assert ver >= 7400, f"{fbx_path.name}: unexpected FBX version {ver}"

    return {
        "name": fbx_path.stem,
        "mesh": obj.name,
        "size_kb": fbx_path.stat().st_size / 1024.0,
        "tris": tris,
        "mats": mat_count,
        "uvs": uv_count,
        "unity_dims": unity_dims,
        "min_y": min_z,
    }


# ==============================================================================
# CYCLES CPU STUDIO QA RENDERER (samples=14, use_denoising=False, scratch only!)
# ==============================================================================

def configure_cycles_studio(scene, res_x=384, res_y=384):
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

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.012, 0.016, 0.032, 1.0)
        bg.inputs["Strength"].default_value = 0.55

    # 3-point sci-fi studio lighting
    def add_light(name, ltype, energy, color, loc, rot, size=2.0):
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

    add_light("KeyLight", "AREA", 450.0, (1.0, 0.96, 0.88), (4.5, -5.0, 5.2), (0.85, 0.0, 0.65), size=3.2)
    add_light("FillLight", "AREA", 220.0, (0.62, 0.84, 1.0), (-5.2, -3.5, 2.6), (1.15, 0.0, -0.95), size=4.0)
    add_light("RimLight", "AREA", 320.0, (0.95, 0.72, 1.0), (0.0, 5.8, 3.8), (-1.05, 0.0, 3.14), size=3.5)

    cam_data = bpy.data.cameras.new("StudioCam")
    cam_data.lens = 45.0
    cam_data.clip_start = 0.05
    cam_data.clip_end = 500.0
    cam_obj = bpy.data.objects.new("StudioCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def frame_camera(cam_obj, obj, view_dir):
    # Compute bounding sphere of object
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    bmin = Vector((min(v.x for v in corners), min(v.y for v in corners), min(v.z for v in corners)))
    bmax = Vector((max(v.x for v in corners), max(v.y for v in corners), max(v.z for v in corners)))
    center = (bmin + bmax) * 0.5
    radius = max(0.25, (bmax - bmin).length * 0.52)
    # Distance for comfortable framing (~1.95x radius for 45mm lens)
    dist = radius * 2.55
    vd = Vector(view_dir).normalized()
    cam_obj.location = center + vd * dist
    direction = center - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def render_fbx_tile(fbx_path, view_dir, tmp_png, res=320):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    obj = meshes[0]
    cam = configure_cycles_studio(bpy.context.scene, res, res)
    # Scale area lights gently to object size so large (16m) & small (0.78m) props are all crisply lit!
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    bmin = Vector((min(v.x for v in corners), min(v.y for v in corners), min(v.z for v in corners)))
    bmax = Vector((max(v.x for v in corners), max(v.y for v in corners), max(v.z for v in corners)))
    rad = max(0.35, (bmax - bmin).length * 0.5)
    center = (bmin + bmax) * 0.5
    scale_f = rad / 2.2
    for o in bpy.context.scene.objects:
        if o.type == "LIGHT":
            o.location = center + Vector(o.location) * scale_f
            o.data.energy *= (scale_f ** 2)
            if o.data.type == "AREA":
                o.data.size *= scale_f
    frame_camera(cam, obj, view_dir)
    bpy.context.scene.render.filepath = str(tmp_png)
    bpy.ops.render.render(write_still=True)
    return Image.open(tmp_png).convert("RGB")


def save_contact_sheet(tiles, cols, title, out_png, tile_size=320):
    rows = math.ceil(len(tiles) / cols)
    pad = 12
    lbl_h = 38
    hdr_h = 52
    w = pad + cols * (tile_size + pad)
    h = hdr_h + pad + rows * (tile_size + lbl_h + pad)
    sheet = Image.new("RGB", (w, h), (10, 14, 24))
    dr = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 19)
    except Exception:
        font = font_sm = font_hdr = ImageFont.load_default()

    dr.text((16, 14), title, fill=(246, 212, 120), font=font_hdr)
    for idx, (img, line1, line2) in enumerate(tiles):
        r, c = idx // cols, idx % cols
        x = pad + c * (tile_size + pad)
        y = hdr_h + pad + r * (tile_size + lbl_h + pad)
        sheet.paste(img.resize((tile_size, tile_size), Image.Resampling.LANCZOS), (x, y))
        dr.rectangle((x - 1, y - 1, x + tile_size, y + tile_size), outline=(88, 118, 158), width=1)
        dr.text((x + 4, y + tile_size + 4), line1, fill=(235, 242, 255), font=font)
        dr.text((x + 4, y + tile_size + 21), line2, fill=(145, 198, 232), font=font_sm)

    sheet.save(out_png, format="PNG")
    print(f"[QA] Saved contact sheet: {out_png}")


def main():
    argv = sys.argv
    extra = argv[argv.index("--") + 1:] if "--" in argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--step", default="all", choices=("all", "ships", "props", "qa"))
    parser.add_argument("--qa-out", required=True)
    args = parser.parse_args(extra)

    qa_out = Path(args.qa_out).resolve()
    try:
        qa_out.relative_to(REPO_ROOT.resolve())
        raise SystemExit(f"ERROR: --qa-out ({qa_out}) MUST NOT be inside repository root ({REPO_ROOT})!")
    except ValueError:
        pass
    qa_out.mkdir(parents=True, exist_ok=True)

    # Snapshot pre-run SHA-256 of the 3 preserved enemy .fbx.meta files
    preserved_metas = [
        ENEMIES_DIR / "enemy_void_interceptor.fbx.meta",
        ENEMIES_DIR / "enemy_archon_cruiser.fbx.meta",
        ENEMIES_DIR / "enemy_leviathan_dreadnought.fbx.meta",
    ]
    pre_hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in preserved_metas}

    existing_guids = collect_existing_guids()
    stats = {}

    if args.step in ("all", "ships"):
        print("=== Building & Verifying 3 Upgraded Enemy Ships ===")
        for name, fn, dims, grounded, min_tris in ENEMY_SHIPS:
            clear_scene()
            obj = fn()
            out_fbx = ENEMIES_DIR / f"{name}.fbx"
            export_unity_fbx(obj, out_fbx)
            st = verify_exported_fbx(out_fbx, dims, grounded, min_tris)
            stats[name] = st
            print(f"  [OK] {name}.fbx | {st['size_kb']:.1f} KB | {st['tris']} tris | {st['mats']} mats | Unity {tuple(round(v, 2) for v in st['unity_dims'])}")

        # Assert byte-for-byte preservation of all 3 enemy .fbx.meta files
        for p in preserved_metas:
            post = hashlib.sha256(p.read_bytes()).hexdigest()
            assert post == pre_hashes[p.name], f"FATAL: {p.name} was modified!"
        print("  [OK] All 3 existing enemy .fbx.meta files preserved byte-for-byte!")

    if args.step in ("all", "props"):
        print("=== Building & Verifying 23 SpaceProps FBXs + Unity 6 .meta ===")
        SPACE_PROPS_DIR.mkdir(parents=True, exist_ok=True)
        folder_meta = ASSETS_ROOT / "Resources" / "Models" / "SpaceProps.meta"
        f_guid = alloc_guid("SpaceProps_folder", existing_guids, folder_meta)
        folder_meta.write_text(FOLDER_META_TEMPLATE.format(guid=f_guid), encoding="utf-8", newline="\n")

        for name, fn, dims, grounded, min_tris in SPACE_PROPS_SHEET2 + SPACE_PROPS_SHEET3:
            clear_scene()
            obj = fn()
            out_fbx = SPACE_PROPS_DIR / f"{name}.fbx"
            export_unity_fbx(obj, out_fbx)
            meta_p = SPACE_PROPS_DIR / f"{name}.fbx.meta"
            g = alloc_guid(f"SpaceProps/{name}.fbx", existing_guids, meta_p)
            meta_p.write_text(PROP_FBX_META_TEMPLATE.format(guid=g), encoding="utf-8", newline="\n")
            st = verify_exported_fbx(out_fbx, dims, grounded, min_tris)
            stats[name] = st
            print(f"  [OK] {name}.fbx | {st['size_kb']:.1f} KB | {st['tris']} tris | {st['mats']} mats | Unity {tuple(round(v, 2) for v in st['unity_dims'])} | minY={st['min_y']:.3f}")

    if args.step in ("all", "qa"):
        print("=== Rendering Cycles CPU QA Contact Sheets (samples=14, use_denoising=False) ===")
        tmp_png = qa_out / "_tile_tmp.png"

        # Sheet 01: Multi-angle (3/4 front, top-down, rear 3/4) for all 3 upgraded enemy ships
        ship_tiles = []
        angles = [
            ("3/4 Front", (-1.15, -1.65, 0.78)),
            ("Top Dorsal", (0.0, -0.25, 2.25)),
            ("3/4 Rear", (1.20, 1.65, 0.72)),
        ]
        for name, _, dims, grounded, min_tris in ENEMY_SHIPS:
            fbx_p = ENEMIES_DIR / f"{name}.fbx"
            st = stats.get(name) or verify_exported_fbx(fbx_p, dims, grounded, min_tris)
            for lbl, vdir in angles:
                img = render_fbx_tile(fbx_p, vdir, tmp_png, res=340)
                ship_tiles.append((
                    img,
                    f"{name} ({lbl})",
                    f"{st['tris']} tris | {st['size_kb']:.0f}KB | {st['unity_dims'][0]:.1f}x{st['unity_dims'][1]:.1f}x{st['unity_dims'][2]:.1f}m",
                ))
        save_contact_sheet(ship_tiles, 3, "M4a Cycles CPU QA — Sheet 01: 3 Upgraded Enemy Ships (Front / Top / Rear)", qa_out / "sheet_01_enemy_ships.png", tile_size=340)

        # Sheet 02: 15 Orbital + StarMap + ShipSkill SpaceProps
        s2_tiles = []
        for name, _, dims, grounded, min_tris in SPACE_PROPS_SHEET2:
            fbx_p = SPACE_PROPS_DIR / f"{name}.fbx"
            st = stats.get(name) or verify_exported_fbx(fbx_p, dims, grounded, min_tris)
            vdir = (-1.10, -1.55, 0.85) if "warp_ring" not in name else (-0.85, -1.15, 1.35)
            img = render_fbx_tile(fbx_p, vdir, tmp_png, res=280)
            s2_tiles.append((
                img,
                name,
                f"{st['tris']} tris | {st['mats']} mats | {st['unity_dims'][0]:.2f}x{st['unity_dims'][1]:.2f}x{st['unity_dims'][2]:.2f}m",
            ))
        save_contact_sheet(s2_tiles, 5, "M4a Cycles CPU QA — Sheet 02: 15 Orbital / StarMap / ShipSkill SpaceProps", qa_out / "sheet_02_orbital_starmap_skills.png", tile_size=280)

        # Sheet 03: 8 Hangar + MotherShip + Sanctum + Colony Beacon SpaceProps
        s3_tiles = []
        for name, _, dims, grounded, min_tris in SPACE_PROPS_SHEET3:
            fbx_p = SPACE_PROPS_DIR / f"{name}.fbx"
            st = stats.get(name) or verify_exported_fbx(fbx_p, dims, grounded, min_tris)
            vdir = (-1.05, -1.45, 0.95) if "platform" in name else (-1.05, -1.55, 0.65)
            img = render_fbx_tile(fbx_p, vdir, tmp_png, res=320)
            s3_tiles.append((
                img,
                name,
                f"{st['tris']} tris | {st['unity_dims'][0]:.2f}x{st['unity_dims'][1]:.2f}x{st['unity_dims'][2]:.2f}m | minY={st['min_y']:.2f}",
            ))
        save_contact_sheet(s3_tiles, 4, "M4a Cycles CPU QA — Sheet 03: 8 Hangar / MotherShip / Sanctum / Colony SpaceProps", qa_out / "sheet_03_hangar_mothership_sanctum.png", tile_size=320)

        if tmp_png.exists():
            tmp_png.unlink()

    print("=== M4a Blender Build & QA COMPLETE (26/26 FBXs PASS) ===")


if __name__ == "__main__":
    main()
