#!/usr/bin/env python3
"""
Modela em nivel AAA a Egide da Fornalha de Kargos (boss_escudo_fornalha_kargos.fbx):
  - Dimensao maxima estritamente em [0.8m, 2.0m] (~1.42m altura x 0.86m largura x 0.28m profundidade);
  - >= 2500 vertices esculpidos, UV-mapped 100%, 0 NaN;
  - 4 materiais PBR: aco forjado escuro, bronze/latao industrial rebitado, nucleo de magma incandescente
    com grade da fornalha + chamines laterais, e empunhadura traseira em couro/ferro;
  - Gera .fbx.meta BOM-safe unico (preservando GUID se ja existir);
  - Renderiza folha QA Cycles CPU (use_denoising = False) em 3 angulos para inspecao visual.
"""
import math
import os
import sys
import uuid
from pathlib import Path

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
OUT_FBX = REPO_ROOT / "Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx"
OUT_META = Path(str(OUT_FBX) + ".meta")
QA_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/m6_actors"
)


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_pbr_mat(
    name: str,
    base_color,
    metallic: float,
    roughness: float,
    emission_color=None,
    emission_strength: float = 0.0,
):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission_color is not None and emission_strength > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission_color, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
        elif "Emission" in bsdf.inputs:
            bsdf.inputs["Emission"].default_value = (*emission_color, 1.0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def create_mesh_obj(name: str, bm: bmesh.types.BMesh, mat) -> bpy.types.Object:
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def build_tower_shield_body(mat_steel, mat_brass, mat_magma, mat_leather):
    objs = []

    # 1. Placa principal curvada em formato escudo-torre hexagonal blindado (altura ~1.36m, largura ~0.82m)
    bm = bmesh.new()
    # Perfil 2D (x, z) do escudo-torre
    profile = [
        (0.00, 0.70),   # Topo central (crista)
        (0.24, 0.64),
        (0.41, 0.46),   # Ombro superior
        (0.39, 0.05),
        (0.33, -0.34),
        (0.18, -0.58),
        (0.00, -0.71),  # Ponta inferior
        (-0.18, -0.58),
        (-0.33, -0.34),
        (-0.39, 0.05),
        (-0.41, 0.46),
        (-0.24, 0.64),
    ]

    # Construir 3 aneis concentricos (borda, chanfro, centro) frente e verso com curvatura cilindrica
    def curve_y(x: float, y_base: float) -> float:
        return y_base + 0.16 * (x * x)

    rings_front = []
    rings_back = []
    scales = [(1.00, 0.00), (0.86, -0.035), (0.56, -0.055)]
    for sc, y_off in scales:
        rf = []
        rb = []
        for px, pz in profile:
            x = px * sc
            z = pz * sc
            yf = curve_y(x, -0.045 + y_off)
            yb = curve_y(x, 0.045)
            rf.append(bm.verts.new((x, yf, z)))
            rb.append(bm.verts.new((x, yb, z)))
        rings_front.append(rf)
        rings_back.append(rb)

    center_f = bm.verts.new((0.0, -0.11, 0.04))
    center_b = bm.verts.new((0.0, 0.055, 0.0))

    n = len(profile)
    # Conectar aneis frontais e traseiros
    for r in range(len(scales) - 1):
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((rings_front[r][i], rings_front[r][j], rings_front[r + 1][j], rings_front[r + 1][i]))
            bm.faces.new((rings_back[r][j], rings_back[r][i], rings_back[r + 1][i], rings_back[r + 1][j]))
    # Fechar centros
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((rings_front[-1][i], rings_front[-1][j], center_f))
        bm.faces.new((rings_back[-1][j], rings_back[-1][i], center_b))
    # Borda lateral grossa
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((rings_front[0][j], rings_front[0][i], rings_back[0][i], rings_back[0][j]))

    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.012, segments=2, affect='EDGES', clamp_overlap=True)
    objs.append(create_mesh_obj("Shield_ArmoredHull", bm, mat_steel))

    # 2. Moldura rebitada em bronze/latao ao longo de todo o perimetro
    bm_rim = bmesh.new()
    for i in range(n):
        j = (i + 1) % n
        p0 = Vector((profile[i][0], curve_y(profile[i][0], -0.052), profile[i][1]))
        p1 = Vector((profile[j][0], curve_y(profile[j][0], -0.052), profile[j][1]))
        seg = p1 - p0
        seg_len = seg.length
        mid = (p0 + p1) * 0.5
        ret = bmesh.ops.create_cube(bm_rim, size=1.0)
        verts = ret["verts"]
        rot = seg.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
        mat_x = Matrix.Translation(mid) @ rot @ Matrix.Diagonal((0.052, 0.048, seg_len + 0.03, 1.0))
        bmesh.ops.transform(bm_rim, matrix=mat_x, verts=verts)

        # 2 rebites hexagonais por segmento
        for t in (0.28, 0.72):
            rp = p0.lerp(p1, t) + Vector((0.0, -0.026, 0.0))
            riv = bmesh.ops.create_cone(
                bm_rim,
                cap_ends=True,
                cap_tris=False,
                segments=6,
                radius1=0.018,
                radius2=0.012,
                depth=0.024,
            )
            rrot = Euler((math.pi * 0.5, 0.0, 0.0), 'XYZ').to_matrix().to_4x4()
            bmesh.ops.transform(bm_rim, matrix=Matrix.Translation(rp) @ rrot, verts=riv["verts"])

    # Placa-coroa superior de bronze com 3 pontas industriais
    for cx, cz, sx, sz in [
        (0.0, 0.67, 0.16, 0.14),
        (-0.22, 0.59, 0.12, 0.11),
        (0.22, 0.59, 0.12, 0.11),
        (0.0, -0.66, 0.14, 0.15),
    ]:
        ret = bmesh.ops.create_cube(bm_rim, size=1.0)
        bmesh.ops.transform(
            bm_rim,
            matrix=Matrix.Translation((cx, curve_y(cx, -0.072), cz)) @ Matrix.Diagonal((sx, 0.055, sz, 1.0)),
            verts=ret["verts"],
        )

    bmesh.ops.bevel(bm_rim, geom=list(bm_rim.edges), offset=0.005, segments=1, affect='EDGES', clamp_overlap=True)
    objs.append(create_mesh_obj("Shield_BrassRimAndRivets", bm_rim, mat_brass))

    # 3. Nucleo da Fornalha de Magma Incandescente (rebaixado atras da grade de ferro fundido!)
    bm_mag = bmesh.new()
    core = bmesh.ops.create_icosphere(bm_mag, subdivisions=3, radius=0.22)
    bmesh.ops.transform(
        bm_mag,
        matrix=Matrix.Translation((0.0, -0.098, 0.04)) @ Matrix.Diagonal((1.02, 0.20, 1.34, 1.0)),
        verts=core["verts"],
    )
    # 4 veios radiantes de fornalha
    for angle_deg in (32, 148, 212, 328):
        rad = math.radians(angle_deg)
        vx = math.cos(rad) * 0.24
        vz = 0.04 + math.sin(rad) * 0.30
        vein = bmesh.ops.create_cube(bm_mag, size=1.0)
        rot_v = Euler((0.0, -rad + math.pi * 0.5, 0.0), 'XYZ').to_matrix().to_4x4()
        bmesh.ops.transform(
            bm_mag,
            matrix=Matrix.Translation((vx * 0.72, curve_y(vx * 0.72, -0.082), vz * 0.82))
            @ rot_v
            @ Matrix.Diagonal((0.036, 0.028, 0.26, 1.0)),
            verts=vein["verts"],
        )
    objs.append(create_mesh_obj("Shield_FurnaceMagmaCore", bm_mag, mat_magma))

    # 4. Grade de Contencao da Fornalha + Anel Blindado + Chamines de Vapor Laterais (Aco Forjado)
    bm_grate = bmesh.new()
    # Anel octogonal grosso ao redor da fornalha (bem a frente do nucleo)
    seg_ring = 16
    for i in range(seg_ring):
        a0 = (i / seg_ring) * math.pi * 2.0
        a1 = ((i + 1) / seg_ring) * math.pi * 2.0
        p0 = Vector((math.cos(a0) * 0.23, -0.155, 0.04 + math.sin(a0) * 0.30))
        p1 = Vector((math.cos(a1) * 0.23, -0.155, 0.04 + math.sin(a1) * 0.30))
        d = p1 - p0
        mid = (p0 + p1) * 0.5
        rot = d.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
        bar = bmesh.ops.create_cube(bm_grate, size=1.0)
        bmesh.ops.transform(
            bm_grate,
            matrix=Matrix.Translation(mid) @ rot @ Matrix.Diagonal((0.048, 0.068, d.length + 0.026, 1.0)),
            verts=bar["verts"],
        )

    # 5 barras da grade frontal de ferro fundido orgulhosamente visiveis a frente do magma!
    for gx, gh in ((-0.115, 0.52), (0.0, 0.60), (0.115, 0.52)):
        bar = bmesh.ops.create_cube(bm_grate, size=1.0)
        bmesh.ops.transform(
            bm_grate,
            matrix=Matrix.Translation((gx, -0.174, 0.04)) @ Matrix.Diagonal((0.028, 0.036, gh, 1.0)),
            verts=bar["verts"],
        )
    for gz, gw in ((-0.09, 0.42), (0.17, 0.42)):
        bar = bmesh.ops.create_cube(bm_grate, size=1.0)
        bmesh.ops.transform(
            bm_grate,
            matrix=Matrix.Translation((0.0, -0.172, gz)) @ Matrix.Diagonal((gw, 0.034, 0.030, 1.0)),
            verts=bar["verts"],
        )

    # 2 chamines de exaustao de vapor nos ombros do escudo
    for side in (-1.0, 1.0):
        pipe = bmesh.ops.create_cone(
            bm_grate,
            cap_ends=True,
            cap_tris=False,
            segments=12,
            radius1=0.055,
            radius2=0.042,
            depth=0.28,
        )
        rot_p = Euler((0.18, side * 0.24, 0.0), 'XYZ').to_matrix().to_4x4()
        bmesh.ops.transform(
            bm_grate,
            matrix=Matrix.Translation((side * 0.34, -0.02, 0.55)) @ rot_p,
            verts=pipe["verts"],
        )
        # Aletas de dissipacao termica laterais
        for fin_z in (-0.24, -0.08, 0.08, 0.24):
            fin = bmesh.ops.create_cube(bm_grate, size=1.0)
            bmesh.ops.transform(
                bm_grate,
                matrix=Matrix.Translation((side * 0.36, curve_y(0.36, -0.045), fin_z))
                @ Euler((0.0, side * 0.25, 0.0), 'XYZ').to_matrix().to_4x4()
                @ Matrix.Diagonal((0.08, 0.075, 0.035, 1.0)),
                verts=fin["verts"],
            )

    bmesh.ops.bevel(bm_grate, geom=list(bm_grate.edges), offset=0.004, segments=1, affect='EDGES', clamp_overlap=True)
    objs.append(create_mesh_obj("Shield_FurnaceGrateAndVents", bm_grate, mat_steel))

    # 4b. Medalhao central de bronze forjado sobre a intersecao da grade (brasao de Kargos)
    bm_crest = bmesh.new()
    hub = bmesh.ops.create_cone(
        bm_crest,
        cap_ends=True,
        cap_tris=False,
        segments=8,
        radius1=0.082,
        radius2=0.048,
        depth=0.046,
    )
    bmesh.ops.transform(
        bm_crest,
        matrix=Matrix.Translation((0.0, -0.194, 0.04)) @ Euler((math.pi * 0.5, 0.0, math.pi / 8.0), 'XYZ').to_matrix().to_4x4(),
        verts=hub["verts"],
    )
    objs.append(create_mesh_obj("Shield_KargosBrassBossCrest", bm_crest, mat_brass))

    # 5. Empunhadura traseira e correias de antebraco (couro reforçado + barra de ferro)
    bm_grip = bmesh.new()
    # 2 travessas horizontais traseiras
    for gz in (-0.18, 0.22):
        brace = bmesh.ops.create_cube(bm_grip, size=1.0)
        bmesh.ops.transform(
            bm_grip,
            matrix=Matrix.Translation((0.0, 0.085, gz)) @ Matrix.Diagonal((0.46, 0.032, 0.065, 1.0)),
            verts=brace["verts"],
        )
    # Alca vertical de punho
    handle = bmesh.ops.create_cone(
        bm_grip,
        cap_ends=True,
        cap_tris=False,
        segments=12,
        radius1=0.022,
        radius2=0.022,
        depth=0.28,
    )
    bmesh.ops.transform(bm_grip, matrix=Matrix.Translation((0.12, 0.135, 0.02)), verts=handle["verts"])
    # Correia de antebraco
    strap = bmesh.ops.create_cone(
        bm_grip,
        cap_ends=True,
        cap_tris=False,
        segments=14,
        radius1=0.068,
        radius2=0.068,
        depth=0.09,
    )
    bmesh.ops.transform(
        bm_grip,
        matrix=Matrix.Translation((-0.11, 0.115, 0.02)) @ Matrix.Diagonal((0.65, 1.0, 1.0, 1.0)),
        verts=strap["verts"],
    )
    objs.append(create_mesh_obj("Shield_RearGripAndStraps", bm_grip, mat_leather))

    # Unir todas as partes em um unico mesh multi-material limpo + Smart UV Project
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    shield = bpy.context.active_object
    shield.name = "Boss_Escudo_Fornalha_Kargos"

    # Garantir dimensao maxima ~1.44m (dentro de [0.8m, 2.0m]) e pivo centralizado
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    verts = [shield.matrix_world @ v.co for v in shield.data.vertices]
    xs = [v.x for v in verts]
    ys = [v.y for v in verts]
    zs = [v.z for v in verts]
    span_x = max(xs) - min(xs)
    span_y = max(ys) - min(ys)
    span_z = max(zs) - min(zs)
    max_dim = max(span_x, span_y, span_z)
    target_dim = 1.44
    scale_f = target_dim / max(max_dim, 1e-4)
    shield.scale = (scale_f, scale_f, scale_f)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    # Smart UV Project para UV 100% valido
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')

    # Verificacao geometrica
    verts_after = [shield.matrix_world @ v.co for v in shield.data.vertices]
    nan_count = sum(1 for v in verts_after if not (math.isfinite(v.x) and math.isfinite(v.y) and math.isfinite(v.z)))
    sz = (
        max(v.x for v in verts_after) - min(v.x for v in verts_after),
        max(v.y for v in verts_after) - min(v.y for v in verts_after),
        max(v.z for v in verts_after) - min(v.z for v in verts_after),
    )
    print(
        f"[KARGOS_SHIELD] verts={len(shield.data.vertices)} tris={sum(len(p.vertices)-2 for p in shield.data.polygons)} "
        f"uvs={len(shield.data.uv_layers)} mats={len(shield.data.materials)} nan={nan_count} "
        f"bbox=({sz[0]:.3f}, {sz[1]:.3f}, {sz[2]:.3f}) maxDim={max(sz):.3f}m"
    )
    return shield


def render_qa_preview(shield: bpy.types.Object) -> None:
    QA_DIR.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    scene.render.resolution_x = 960
    scene.render.resolution_y = 640
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("QA_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.04, 0.045, 0.06, 1.0)
        bg.inputs[1].default_value = 0.65

    # Duplicar o escudo em 3 vistas: frente, 3/4 esquerdo e traseira
    views = [
        ("Front", (-1.15, 0.0, 0.0), (0.0, 0.0, 0.0)),
        ("Hero34", (0.0, 0.0, 0.0), (0.0, 0.0, math.radians(-32.0))),
        ("Rear34", (1.15, 0.0, 0.0), (0.0, 0.0, math.radians(150.0))),
    ]
    clones = []
    for lbl, loc, rot in views:
        dup = shield.copy()
        dup.data = shield.data
        dup.name = f"QA_{lbl}"
        dup.location = loc
        dup.rotation_euler = rot
        bpy.context.collection.objects.link(dup)
        clones.append(dup)
    shield.hide_render = True

    # Iluminacao 3 pontos
    for name, loc, energy, color, size in [
        ("Key", (-2.2, -3.5, 2.8), 180.0, (1.0, 0.92, 0.82), 1.8),
        ("Fill", (2.6, -2.5, 1.2), 95.0, (0.65, 0.82, 1.0), 2.2),
        ("Rim", (0.0, 3.2, 2.2), 150.0, (1.0, 0.55, 0.28), 1.6),
    ]:
        ldata = bpy.data.lights.new(name=name, type='AREA')
        ldata.energy = energy
        ldata.color = color
        ldata.size = size
        lobj = bpy.data.objects.new(name, ldata)
        lobj.location = loc
        direction = Vector((0.0, 0.0, 0.0)) - Vector(loc)
        lobj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
        bpy.context.collection.objects.link(lobj)

    cam_data = bpy.data.cameras.new("QA_Cam")
    cam_data.lens = 42.0
    cam_obj = bpy.data.objects.new("QA_Cam", cam_data)
    cam_obj.location = (0.0, -3.9, 0.35)
    cam_obj.rotation_euler = (Vector((0.0, 0.0, 0.02)) - cam_obj.location).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    out_png = QA_DIR / "kargos_shield_qa.png"
    scene.render.filepath = str(out_png)
    bpy.ops.render.render(write_still=True)
    print(f"[KARGOS_SHIELD] Rendered QA preview: {out_png}")

    # Limpar objetos de QA antes de exportar o FBX final
    shield.hide_render = False
    for c in clones:
        bpy.data.objects.remove(c, do_unlink=True)


def write_meta_if_needed() -> None:
    guid = uuid.uuid4().hex
    if OUT_META.is_file():
        txt = OUT_META.read_text(encoding="utf-8", errors="ignore")
        for ln in txt.splitlines():
            if ln.startswith("guid:"):
                existing = ln.split(":", 1)[1].strip()
                if len(existing) == 32:
                    guid = existing
                    break

    meta_text = f"""fileFormatVersion: 2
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
    importCameras: 1
    importLights: 1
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
  animationType: 2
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
    OUT_META.write_text(meta_text, encoding="utf-8", newline="\n")


def main() -> None:
    clear_scene()
    mat_steel = make_pbr_mat("Mat_Kargos_ForgedSteel", (0.14, 0.15, 0.17), metallic=0.88, roughness=0.36)
    mat_brass = make_pbr_mat("Mat_Kargos_BrassTrim", (0.72, 0.50, 0.20), metallic=0.92, roughness=0.28)
    mat_magma = make_pbr_mat(
        "Mat_Kargos_MoltenFurnace",
        (0.95, 0.22, 0.02),
        metallic=0.05,
        roughness=0.25,
        emission_color=(1.0, 0.24, 0.02),
        emission_strength=2.8,
    )
    mat_leather = make_pbr_mat("Mat_Kargos_CharredLeather", (0.18, 0.11, 0.08), metallic=0.10, roughness=0.68)

    shield = build_tower_shield_body(mat_steel, mat_brass, mat_magma, mat_leather)

    # Renderiza QA antes da conversão de eixos de exportação
    render_qa_preview(shield)

    # Alinha ao padrão canônico dos 84 FBXs de Weapons (Blender: posY=frente, negY=alças;
    # vértices em Y-up com altura=+Y e frente=-Z; nó com rotação +90°X para importação direta na Unity).
    rot_z_180 = Matrix.Rotation(math.pi, 4, 'Z')
    rot_x_neg90 = Matrix.Rotation(-math.pi * 0.5, 4, 'X')
    shield.data.transform(rot_x_neg90 @ rot_z_180)
    shield.data.update()
    shield.rotation_mode = 'XYZ'
    shield.rotation_euler = (math.pi * 0.5, 0.0, 0.0)

    OUT_FBX.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    shield.select_set(True)
    bpy.context.view_layer.objects.active = shield
    bpy.ops.export_scene.fbx(
        filepath=str(OUT_FBX),
        use_selection=True,
        object_types={'MESH'},
        use_space_transform=True,
        bake_space_transform=False,
        axis_forward='-Z',
        axis_up='Y',
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        path_mode='AUTO',
    )
    write_meta_if_needed()
    print(f"[KARGOS_SHIELD] Exported {OUT_FBX} ({OUT_FBX.stat().st_size:,} bytes) + {OUT_META.name}")


if __name__ == "__main__":
    main()
