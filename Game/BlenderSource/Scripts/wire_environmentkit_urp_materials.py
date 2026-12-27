#!/usr/bin/env python3
"""
Deterministic URP/Lit material + .fbx.meta externalObjects wirer for ALL 230
EnvironmentKit (Phase1..Phase10) FBXs and the 3 unmapped KharDun camp/wreckage FBXs.

Run via:
  blender --background --python Game/BlenderSource/Scripts/wire_environmentkit_urp_materials.py

Actions:
1. Scans all existing *.meta GUIDs under Game/Assets/ to guarantee 0 collisions.
2. Fixes erroneous R=255 dielectric *_metallic.png maps in-place (RGB -> 0, preserving A smoothness
   and preserving .png.meta GUIDs untouched). Leaves genuine metallic sci-fi rack parts untouched.
3. For every FBX in Game/Assets/Resources/Models/EnvironmentKit/Phase1..Phase10/:
   - Imports cleanly in an empty Blender scene and reads every mesh material slot.
   - Resolves exact texture GUIDs from Game/Assets/Resources/Textures/EnvironmentKit/<Phase>/.
   - Emits native Unity 6.7 URP/Lit .mat + .mat.meta files under
     Game/Assets/Resources/Materials/EnvironmentKit/<Phase>/<fbx_stem>__<sanitized_mat>.mat
   - Rewrites ONLY the externalObjects: block in <fbx>.fbx.meta (preserving guid and all other fields).
4. Remaps the 3 unmapped KharDun camp/wreckage FBX .meta files to their existing Prop_*.mat files.
5. Writes a JSON summary report to /tmp/envkit_wire_report.json.
"""

import glob
import hashlib
import json
import os
import re
import sys

import bpy
import numpy as np
from PIL import Image

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ASSETS_DIR = os.path.join(REPO_ROOT, "Game", "Assets")
MODELS_ENVKIT_DIR = os.path.join(ASSETS_DIR, "Resources", "Models", "EnvironmentKit")
TEXTURES_ENVKIT_DIR = os.path.join(ASSETS_DIR, "Resources", "Textures", "EnvironmentKit")
MATERIALS_ENVKIT_DIR = os.path.join(ASSETS_DIR, "Resources", "Materials", "EnvironmentKit")
MODELS_KHARDUN_DIR = os.path.join(ASSETS_DIR, "Resources", "Models", "KharDun")
MATERIALS_KHARDUN_DIR = os.path.join(ASSETS_DIR, "Resources", "Materials", "KharDun")

URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
URP_ASSET_VERSION_GUID = "d0353a89b1f911e48b9e16bdc9f2e058"

DIELECTRIC_KEYWORDS = (
    "boulder", "rock", "stone", "tree", "trunk", "stump", "wood", "pier", "plank",
    "flower", "fern", "grass", "moss", "mushroom", "leaf", "leaves", "branch",
    "bark", "vine", "bush", "shrub", "ground", "plastic", "cloth", "tent", "canvas",
    "bone", "sand", "dirt", "mud", "quiver", "palm", "monstera", "tropical",
)

DOUBLE_SIDED_FLORA_KEYWORDS = (
    "flower", "grass", "shrub", "fern", "leaf", "leaves", "vine", "kelp",
    "moss", "plant", "reed", "bush", "lupinus", "monstera", "banana", "palm",
    "branch", "foliage", "canopy", "treetop",
)

KHARDUN_REMAPS = [
    ("camp_supplies_khardun", "Material_0.002", "Prop_camp_supplies_khardun.mat"),
    ("wreckage_debris_03", "Material_0", "Prop_wreckage_debris_03.mat"),
    ("wreckage_debris_04", "Material_0.003", "Prop_wreckage_debris_04.mat"),
]

VM_WILLOW_COLORS = {
    "leaf": (0.28, 0.50, 0.22, 1.0, 0.28, 0.0, 0),
    "wood": (0.30, 0.21, 0.14, 1.0, 0.18, 0.0, 2),
}

IMG_EXTS = (".png", ".jpg", ".jpeg", ".tga")
RE_GUID = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)


def sanitize_name(name: str) -> str:
    s = re.sub(r"[^A-Za-z0-9._-]+", "_", name.strip())
    s = s.strip("._")
    return s or "mat"


def scan_all_guids():
    guid_to_path = {}
    used = set()
    for root, _dirs, files in os.walk(ASSETS_DIR):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            mp = os.path.join(root, fn)
            try:
                with open(mp, "r", encoding="utf-8", errors="replace") as f:
                    txt = f.read(512)
            except OSError:
                continue
            m = RE_GUID.search(txt)
            if m:
                g = m.group(1)
                used.add(g)
                guid_to_path[g] = mp[:-5]
    return used, guid_to_path


def get_or_alloc_guid(meta_path: str, used_guids: set) -> str:
    if os.path.exists(meta_path):
        with open(meta_path, "r", encoding="utf-8", errors="replace") as f:
            txt = f.read(512)
        m = RE_GUID.search(txt)
        if m:
            return m.group(1)
    rel = os.path.relpath(meta_path[:-5], REPO_ROOT).replace("\\", "/")
    salt = 0
    while True:
        key = rel if salt == 0 else f"{rel}#{salt}"
        g = hashlib.md5(key.encode("utf-8")).hexdigest()
        if g not in used_guids:
            used_guids.add(g)
            return g
        salt += 1


def ensure_folder_meta(folder_path: str, used_guids: set):
    os.makedirs(folder_path, exist_ok=True)
    mp = folder_path + ".meta"
    if os.path.exists(mp):
        return get_or_alloc_guid(mp, used_guids)
    g = get_or_alloc_guid(mp, used_guids)
    content = (
        "fileFormatVersion: 2\n"
        f"guid: {g}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    with open(mp, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    return g


def write_mat_meta(mat_path: str, used_guids: set) -> str:
    mp = mat_path + ".meta"
    g = get_or_alloc_guid(mp, used_guids)
    if not os.path.exists(mp):
        content = (
            "fileFormatVersion: 2\n"
            f"guid: {g}\n"
            "NativeFormatImporter:\n"
            "  externalObjects: {}\n"
            "  mainObjectFileID: 2100000\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )
        with open(mp, "w", encoding="utf-8", newline="\n") as f:
            f.write(content)
    return g


def fix_dielectric_metallic_maps():
    fixed = []
    skipped_metals = []
    pattern = os.path.join(TEXTURES_ENVKIT_DIR, "Phase*", "*_metallic.png")
    for p in sorted(glob.glob(pattern)):
        bn = os.path.basename(p).lower()
        im = Image.open(p)
        ext = im.getextrema()
        r_lo = ext[0][0] if isinstance(ext[0], tuple) else ext[0]
        if r_lo < 250:
            continue
        is_diel = any(k in bn for k in DIELECTRIC_KEYWORDS)
        # Safety check: explicit sci-fi metallic server rack parts stay metallic
        if "nz_scifi_server_rack_" in bn:
            is_diel = False
        if not is_diel:
            skipped_metals.append(os.path.relpath(p, TEXTURES_ENVKIT_DIR))
            continue
        arr = np.array(im.convert("RGBA"), dtype=np.uint8)
        arr[..., 0] = 0
        arr[..., 1] = 0
        arr[..., 2] = 0
        Image.fromarray(arr, mode="RGBA").save(p, format="PNG")
        fixed.append(os.path.relpath(p, TEXTURES_ENVKIT_DIR))
    return fixed, skipped_metals


def build_phase_texture_index(phase_name: str):
    tdir = os.path.join(TEXTURES_ENVKIT_DIR, phase_name)
    idx = {}
    if not os.path.isdir(tdir):
        return idx
    for fn in os.listdir(tdir):
        if fn.endswith(".meta"):
            continue
        low = fn.lower()
        if not low.endswith(IMG_EXTS):
            continue
        full = os.path.join(tdir, fn)
        mp = full + ".meta"
        if not os.path.exists(mp):
            continue
        with open(mp, "r", encoding="utf-8", errors="replace") as f:
            txt = f.read(512)
        m = RE_GUID.search(txt)
        if m:
            idx[low] = (full, m.group(1), fn)
    return idx


def stem_from_albedo_name(fn_low: str):
    for suf in ("_albedo.png", "_albedo.jpg", "_albedo.jpeg", "_albedo.tga"):
        if fn_low.endswith(suf):
            return fn_low[:-len(suf)]
    return None


def get_linked_image_basename(inp):
    if inp is None or not inp.is_linked:
        return None
    node = inp.links[0].from_node
    if node.type == "TEX_IMAGE" and node.image is not None:
        raw = node.image.filepath or node.image.name or ""
        bn = os.path.basename(raw.replace("\\", "/"))
        if bn.lower().endswith(IMG_EXTS):
            return bn.lower()
    if node.type == "NORMAL_MAP" and "Color" in node.inputs:
        return get_linked_image_basename(node.inputs["Color"])
    return None


def linear_to_srgb_ch(c: float) -> float:
    c = max(0.0, min(1.0, float(c)))
    if c <= 0.0031308:
        return 12.92 * c
    return 1.055 * (c ** (1.0 / 2.4)) - 0.055


def inspect_alpha_mode(albedo_path: str):
    """Returns ('opaque' | 'cutout' | 'transparent')."""
    if not albedo_path or not os.path.exists(albedo_path):
        return "opaque"
    if not albedo_path.lower().endswith((".png", ".tga")):
        return "opaque"
    im = Image.open(albedo_path)
    if "A" not in im.mode:
        return "opaque"
    a_lo, a_hi = im.getextrema()[-1]
    if a_lo >= 245:
        return "opaque"
    if a_lo <= 10 and a_hi >= 245:
        return "cutout"
    return "transparent"


def has_visible_emission(em_path: str) -> bool:
    if not em_path or not os.path.exists(em_path):
        return False
    im = Image.open(em_path).convert("RGB")
    arr = np.asarray(im, dtype=np.uint8)
    return int(arr.max()) > 2


def compute_smoothness_from_roughness(rough_path: str, fallback_rough: float) -> float:
    if rough_path and os.path.exists(rough_path):
        im = Image.open(rough_path).convert("L")
        mean_r = float(np.asarray(im, dtype=np.float32).mean()) / 255.0
        return max(0.12, min(0.88, 1.0 - mean_r))
    return max(0.12, min(0.88, 1.0 - float(fallback_rough)))


def fmt_float(v: float) -> str:
    s = f"{v:.4f}".rstrip("0").rstrip(".")
    return s if s else "0"


def fmt_tex_env(prop_name: str, guid):
    if guid:
        return (
            f"    - {prop_name}:\n"
            f"        m_Texture: {{fileID: 2800000, guid: {guid}, type: 3}}\n"
            "        m_Scale: {x: 1, y: 1}\n"
            "        m_Offset: {x: 0, y: 0}\n"
        )
    return (
        f"    - {prop_name}:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
    )


def render_urp_lit_mat(
    mat_name: str,
    albedo_guid=None,
    normal_guid=None,
    metallic_guid=None,
    emission_guid=None,
    base_color=(1.0, 1.0, 1.0, 1.0),
    metallic=0.0,
    smoothness=0.25,
    emission_color=(0.0, 0.0, 0.0, 1.0),
    alpha_mode="opaque",
    cull=2,
):
    keywords = []
    surface = 0
    alpha_clip = 0
    src_blend = 1
    dst_blend = 0
    src_blend_a = 1
    dst_blend_a = 0
    zwrite = 1
    render_type = "Opaque"
    custom_rq = -1
    lightmap_flags = 4

    if alpha_mode == "cutout":
        alpha_clip = 1
        cull = 0
        keywords.append("_ALPHATEST_ON")
        render_type = "TransparentCutout"
        custom_rq = 2450
    elif alpha_mode == "transparent":
        surface = 1
        src_blend = 5
        dst_blend = 10
        src_blend_a = 1
        dst_blend_a = 10
        zwrite = 0
        cull = 0
        keywords.append("_SURFACE_TYPE_TRANSPARENT")
        render_type = "Transparent"
        custom_rq = 3000

    if emission_guid or max(emission_color[0], emission_color[1], emission_color[2]) > 0.01:
        keywords.append("_EMISSION")
        lightmap_flags = 1
    if metallic_guid:
        keywords.append("_METALLICSPECGLOSSMAP")
    if normal_guid:
        keywords.append("_NORMALMAP")

    keywords = sorted(set(keywords))
    kw_block = "  m_ValidKeywords: []\n" if not keywords else (
        "  m_ValidKeywords:\n" + "".join(f"  - {k}\n" for k in keywords)
    )

    tex_envs = "".join([
        fmt_tex_env("_BaseMap", albedo_guid),
        fmt_tex_env("_BumpMap", normal_guid),
        fmt_tex_env("_DetailAlbedoMap", None),
        fmt_tex_env("_DetailMask", None),
        fmt_tex_env("_DetailNormalMap", None),
        fmt_tex_env("_EmissionMap", emission_guid),
        fmt_tex_env("_MainTex", albedo_guid),
        fmt_tex_env("_MetallicGlossMap", metallic_guid),
        fmt_tex_env("_OcclusionMap", None),
        fmt_tex_env("_ParallaxMap", None),
        fmt_tex_env("_SpecGlossMap", None),
        fmt_tex_env("unity_Lightmaps", None),
        fmt_tex_env("unity_LightmapsInd", None),
        fmt_tex_env("unity_ShadowMasks", None),
    ])

    r, g, b, a = base_color
    er, eg, eb, ea = emission_color
    # Keep Unity 6.7 AssetVersion MonoBehaviour + Material block exact structure
    return (
        "%YAML 1.1\n"
        "%TAG !u! tag:unity3d.com,2011:\n"
        "--- !u!114 &-844278884998357839\n"
        "MonoBehaviour:\n"
        "  m_ObjectHideFlags: 11\n"
        "  m_CorrespondingSourceObject: {fileID: 0}\n"
        "  m_PrefabInstance: {fileID: 0}\n"
        "  m_PrefabAsset: {fileID: 0}\n"
        "  m_GameObject: {fileID: 0}\n"
        "  m_Enabled: 1\n"
        "  m_EditorHideFlags: 0\n"
        f"  m_Script: {{fileID: 11500000, guid: {URP_ASSET_VERSION_GUID}, type: 3}}\n"
        "  m_Name: \n"
        "  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Editor::UnityEditor.Rendering.Universal.AssetVersion\n"
        "  version: 10\n"
        "--- !u!21 &2100000\n"
        "Material:\n"
        "  serializedVersion: 8\n"
        "  m_ObjectHideFlags: 0\n"
        "  m_CorrespondingSourceObject: {fileID: 0}\n"
        "  m_PrefabInstance: {fileID: 0}\n"
        "  m_PrefabAsset: {fileID: 0}\n"
        f"  m_Name: {mat_name}\n"
        f"  m_Shader: {{fileID: 4800000, guid: {URP_LIT_SHADER_GUID}, type: 3}}\n"
        "  m_Parent: {fileID: 0}\n"
        "  m_ModifiedSerializedProperties: 0\n"
        f"{kw_block}"
        "  m_InvalidKeywords: []\n"
        f"  m_LightmapFlags: {lightmap_flags}\n"
        "  m_EnableInstancingVariants: 1\n"
        "  m_DoubleSidedGI: 0\n"
        f"  m_CustomRenderQueue: {custom_rq}\n"
        "  stringTagMap:\n"
        f"    RenderType: {render_type}\n"
        "  disabledShaderPasses:\n"
        "  - MOTIONVECTORS\n"
        "  m_LockedProperties: \n"
        "  m_SavedProperties:\n"
        "    serializedVersion: 3\n"
        "    m_TexEnvs:\n"
        f"{tex_envs}"
        "    m_Ints: []\n"
        "    m_Floats:\n"
        "    - _AddPrecomputedVelocity: 0\n"
        f"    - _AlphaClip: {alpha_clip}\n"
        "    - _AlphaToMask: 0\n"
        "    - _Blend: 0\n"
        "    - _BlendModePreserveSpecular: 1\n"
        "    - _BumpScale: 1\n"
        "    - _ClearCoatMask: 0\n"
        "    - _ClearCoatSmoothness: 0\n"
        f"    - _Cull: {cull}\n"
        "    - _Cutoff: 0.4\n"
        "    - _DetailAlbedoMapScale: 1\n"
        "    - _DetailNormalMapScale: 1\n"
        f"    - _DstBlend: {dst_blend}\n"
        f"    - _DstBlendAlpha: {dst_blend_a}\n"
        "    - _EnvironmentReflections: 1\n"
        "    - _GlossMapScale: 0\n"
        "    - _Glossiness: 0\n"
        "    - _GlossyReflections: 0\n"
        f"    - _Metallic: {fmt_float(metallic)}\n"
        "    - _OcclusionStrength: 1\n"
        "    - _Parallax: 0.005\n"
        "    - _QueueOffset: 0\n"
        "    - _ReceiveShadows: 1\n"
        f"    - _Smoothness: {fmt_float(smoothness)}\n"
        "    - _SmoothnessTextureChannel: 0\n"
        "    - _SpecularHighlights: 1\n"
        f"    - _SrcBlend: {src_blend}\n"
        f"    - _SrcBlendAlpha: {src_blend_a}\n"
        f"    - _Surface: {surface}\n"
        "    - _WorkflowMode: 1\n"
        "    - _XRMotionVectorsPass: 1\n"
        f"    - _ZWrite: {zwrite}\n"
        "    m_Colors:\n"
        f"    - _BaseColor: {{r: {fmt_float(r)}, g: {fmt_float(g)}, b: {fmt_float(b)}, a: {fmt_float(a)}}}\n"
        f"    - _Color: {{r: {fmt_float(r)}, g: {fmt_float(g)}, b: {fmt_float(b)}, a: {fmt_float(a)}}}\n"
        f"    - _EmissionColor: {{r: {fmt_float(er)}, g: {fmt_float(eg)}, b: {fmt_float(eb)}, a: {fmt_float(ea)}}}\n"
        "    - _SpecColor: {r: 0.19999996, g: 0.19999996, b: 0.19999996, a: 1}\n"
        "  m_BuildTextureStacks: []\n"
        "  m_AllowLocking: 1\n"
    )


def update_fbx_meta_external_objects(meta_path: str, remaps: list):
    """Replaces ONLY the externalObjects: block inside <fbx>.fbx.meta."""
    with open(meta_path, "r", encoding="utf-8", errors="replace") as f:
        lines = f.readlines()

    out = []
    i = 0
    replaced = False
    while i < len(lines):
        ln = lines[i]
        if not replaced and re.match(r"^  externalObjects:\s*(\{\})?\s*$", ln):
            replaced = True
            if not remaps:
                out.append("  externalObjects: {}\n")
            else:
                out.append("  externalObjects:\n")
                for mat_name, mat_guid in remaps:
                    # Quote YAML name if it contains special chars
                    safe_yaml_name = mat_name
                    if any(c in mat_name for c in ":#{}[],&*?|-<>=!%@`"):
                        safe_yaml_name = '"' + mat_name.replace('"', '\\"') + '"'
                    out.append("  - first:\n")
                    out.append("      type: UnityEngine:Material\n")
                    out.append("      assembly: UnityEngine.CoreModule\n")
                    out.append(f"      name: {safe_yaml_name}\n")
                    out.append(f"    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}\n")
            i += 1
            # Skip any previous externalObjects list items
            while i < len(lines) and (lines[i].startswith("  - ") or lines[i].startswith("    ")):
                i += 1
            continue
        out.append(ln)
        i += 1

    if not replaced:
        raise RuntimeError(f"Could not find externalObjects: block in {meta_path}")

    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.writelines(out)


def extract_raw_fbx_material_names(fbx_path: str):
    """Extract raw Material:: names from binary FBX to double-check for duplicates."""
    data = open(fbx_path, "rb").read()
    # In binary FBX, Material object names appear as b"Material::" or b"\x00\x01Material"
    # Reliable pattern: b"S" + 4-byte len + name + b"\x00\x01Material"
    names = []
    pos = 0
    marker = b"\x00\x01Material"
    while True:
        idx = data.find(marker, pos)
        if idx < 0:
            break
        # Walk backwards up to 128 bytes to find 'S' + uint32 len matching idx - (start + 5)
        found = None
        for back in range(6, 133):
            s_idx = idx - back
            if s_idx < 0:
                break
            if data[s_idx:s_idx + 1] == b"S":
                ln = int.from_bytes(data[s_idx + 1:s_idx + 5], "little")
                if ln == (idx - (s_idx + 5)) + len(marker):
                    raw_name = data[s_idx + 5:idx].decode("utf-8", errors="replace")
                    found = raw_name
                    break
        if found is not None:
            names.append(found)
        pos = idx + len(marker)
    return names


def main():
    print("[wire_envkit] Scanning existing GUIDs...")
    used_guids, _guid_to_path = scan_all_guids()
    print(f"[wire_envkit] Found {len(used_guids)} existing GUIDs.")

    fixed_met, skipped_met = fix_dielectric_metallic_maps()
    print(f"[wire_envkit] Fixed {len(fixed_met)} dielectric metallic maps (skipped {len(skipped_met)} metallic).")

    ensure_folder_meta(MATERIALS_ENVKIT_DIR, used_guids)

    phase_dirs = sorted(
        d for d in glob.glob(os.path.join(MODELS_ENVKIT_DIR, "Phase*"))
        if os.path.isdir(d)
    )

    report = {
        "total_fbxs": 0,
        "total_mats_written": 0,
        "fixed_dielectric_metallics": fixed_met,
        "skipped_r255_metallics": skipped_met,
        "dup_raw_material_names": [],
        "unmapped_mats": [],
        "emissive_mats": [],
        "cutout_mats": [],
        "transparent_mats": [],
        "metallic_mapped_mats": [],
        "khardun_remaps": [],
    }

    for pdir in phase_dirs:
        pname = os.path.basename(pdir)
        tex_idx = build_phase_texture_index(pname)
        out_mat_dir = os.path.join(MATERIALS_ENVKIT_DIR, pname)
        ensure_folder_meta(out_mat_dir, used_guids)

        fbxs = sorted(glob.glob(os.path.join(pdir, "*.fbx")))
        print(f"[wire_envkit] Processing {pname}: {len(fbxs)} FBXs ({len(tex_idx)} indexed textures)...")

        for fbx_path in fbxs:
            report["total_fbxs"] += 1
            fbx_stem = os.path.splitext(os.path.basename(fbx_path))[0]
            fbx_meta = fbx_path + ".meta"
            if not os.path.exists(fbx_meta):
                raise RuntimeError(f"Missing .fbx.meta for {fbx_path}")

            raw_names = extract_raw_fbx_material_names(fbx_path)
            if len(raw_names) != len(set(raw_names)):
                report["dup_raw_material_names"].append((f"{pname}/{fbx_stem}", raw_names))

            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=fbx_path)

            # Collect unique materials actually assigned to mesh objects, preserving order
            mesh_mats = []
            seen_mat_names = set()
            for obj in bpy.data.objects:
                if obj.type != "MESH" or not obj.data:
                    continue
                for slot in obj.material_slots:
                    m = slot.material
                    if m is None:
                        continue
                    if m.name not in seen_mat_names:
                        seen_mat_names.add(m.name)
                        mesh_mats.append(m)

            remaps = []
            for m in mesh_mats:
                mname = m.name
                mlow = mname.lower()

                albedo_entry = None
                normal_entry = None
                metallic_entry = None
                rough_entry = None
                emissive_entry = None
                base_col = (1.0, 1.0, 1.0, 1.0)
                met_val = 0.0
                rough_val = 0.72
                em_strength = 0.0
                em_def = (0.0, 0.0, 0.0, 1.0)

                if m.use_nodes and m.node_tree:
                    bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                    if bsdf:
                        bc = bsdf.inputs["Base Color"].default_value
                        base_col = (linear_to_srgb_ch(bc[0]), linear_to_srgb_ch(bc[1]), linear_to_srgb_ch(bc[2]), 1.0)
                        met_val = float(bsdf.inputs["Metallic"].default_value)
                        rough_val = float(bsdf.inputs["Roughness"].default_value)
                        if "Emission Strength" in bsdf.inputs:
                            em_strength = float(bsdf.inputs["Emission Strength"].default_value)
                        em_def = (0.0, 0.0, 0.0, 1.0)
                        if "Emission Color" in bsdf.inputs:
                            ec_v = bsdf.inputs["Emission Color"].default_value
                            em_def = (linear_to_srgb_ch(ec_v[0]), linear_to_srgb_ch(ec_v[1]), linear_to_srgb_ch(ec_v[2]), 1.0)

                        alb_bn = get_linked_image_basename(bsdf.inputs["Base Color"])
                        nor_bn = get_linked_image_basename(bsdf.inputs.get("Normal"))
                        met_bn = get_linked_image_basename(bsdf.inputs.get("Metallic"))
                        rgh_bn = get_linked_image_basename(bsdf.inputs.get("Roughness"))
                        emi_bn = get_linked_image_basename(bsdf.inputs.get("Emission Color"))

                        if alb_bn and alb_bn in tex_idx:
                            albedo_entry = tex_idx[alb_bn]
                        if nor_bn and nor_bn in tex_idx:
                            normal_entry = tex_idx[nor_bn]
                        if met_bn and met_bn in tex_idx:
                            metallic_entry = tex_idx[met_bn]
                        if rgh_bn and rgh_bn in tex_idx:
                            rough_entry = tex_idx[rgh_bn]
                        if emi_bn and emi_bn in tex_idx:
                            emissive_entry = tex_idx[emi_bn]

                # Stem-based companion texture resolution (Blender FBX importer drops *_metallic.png etc.)
                if albedo_entry is not None:
                    stem = stem_from_albedo_name(albedo_entry[2].lower())
                    if stem:
                        if normal_entry is None:
                            for ext in IMG_EXTS:
                                k = stem + "_normal" + ext
                                if k in tex_idx:
                                    normal_entry = tex_idx[k]
                                    break
                        if metallic_entry is None:
                            k = stem + "_metallic.png"
                            if k in tex_idx:
                                metallic_entry = tex_idx[k]
                        if rough_entry is None:
                            for ext in IMG_EXTS:
                                k = stem + "_roughness" + ext
                                if k in tex_idx:
                                    rough_entry = tex_idx[k]
                                    break
                        if emissive_entry is None:
                            for ext in IMG_EXTS:
                                k = stem + "_emissive" + ext
                                if k in tex_idx:
                                    emissive_entry = tex_idx[k]
                                    break

                # Fallback for single-texture FBXs whose BSDF had no linked albedo
                if albedo_entry is None and fbx_stem != "vm_willow_tree":
                    for ext in IMG_EXTS:
                        k = fbx_stem.lower() + "_albedo" + ext
                        if k in tex_idx:
                            albedo_entry = tex_idx[k]
                            break
                    if albedo_entry is not None:
                        stem = fbx_stem.lower()
                        if normal_entry is None and (stem + "_normal.png") in tex_idx:
                            normal_entry = tex_idx[stem + "_normal.png"]
                        if metallic_entry is None and (stem + "_metallic.png") in tex_idx:
                            metallic_entry = tex_idx[stem + "_metallic.png"]
                        if rough_entry is None and (stem + "_roughness.png") in tex_idx:
                            rough_entry = tex_idx[stem + "_roughness.png"]
                        if emissive_entry is None and (stem + "_emissive.png") in tex_idx:
                            emissive_entry = tex_idx[stem + "_emissive.png"]

                alpha_mode = "opaque"
                cull = 2
                em_guid = None
                em_color = (0.0, 0.0, 0.0, 1.0)
                met_guid = None
                final_met = met_val
                final_smooth = compute_smoothness_from_roughness(
                    rough_entry[0] if rough_entry else None,
                    rough_val,
                )

                if fbx_stem == "vm_willow_tree" and mlow in VM_WILLOW_COLORS:
                    r, g, b, a, sm, mt, cl = VM_WILLOW_COLORS[mlow]
                    base_col = (r, g, b, a)
                    final_smooth = sm
                    final_met = mt
                    cull = cl
                elif albedo_entry is not None:
                    base_col = (1.0, 1.0, 1.0, 1.0)
                    alpha_mode = inspect_alpha_mode(albedo_entry[0])
                    if alpha_mode == "opaque":
                        name_blob = (fbx_stem + " " + mname + " " + albedo_entry[2]).lower()
                        if any(k in name_blob for k in DOUBLE_SIDED_FLORA_KEYWORDS):
                            cull = 0
                    if alpha_mode == "cutout":
                        report["cutout_mats"].append(f"{pname}/{fbx_stem}__{mname}")
                    elif alpha_mode == "transparent":
                        report["transparent_mats"].append(f"{pname}/{fbx_stem}__{mname}")
                else:
                    if mlow == "lambert1" and base_col[0] > 0.80 and base_col[1] > 0.80 and base_col[2] > 0.80:
                        base_col = (0.48, 0.43, 0.38, 1.0)
                    report["unmapped_mats"].append(f"{pname}/{fbx_stem}::{mname}")

                if metallic_entry is not None:
                    met_guid = metallic_entry[1]
                    final_met = 1.0
                    final_smooth = 1.0
                    report["metallic_mapped_mats"].append(f"{pname}/{fbx_stem}__{mname}")

                if emissive_entry is not None and has_visible_emission(emissive_entry[0]):
                    em_guid = emissive_entry[1]
                    if fbx_stem == "kd_crashed_scout_pod":
                        mult = 1.4
                    else:
                        mult = em_strength if em_strength > 0.1 else 1.5
                        mult = max(1.0, min(2.2, mult))
                    em_color = (mult, mult, mult, 1.0)
                    report["emissive_mats"].append(f"{pname}/{fbx_stem}__{mname}")
                elif albedo_entry is None and em_strength > 0.1 and max(em_def[0], em_def[1], em_def[2]) > 0.05:
                    mult = max(0.8, min(2.2, em_strength))
                    em_color = (em_def[0] * mult, em_def[1] * mult, em_def[2] * mult, 1.0)
                    report["emissive_mats"].append(f"{pname}/{fbx_stem}__{mname}")

                mat_file_stem = f"{fbx_stem}__{sanitize_name(mname)}"
                mat_path = os.path.join(out_mat_dir, mat_file_stem + ".mat")
                mat_yaml = render_urp_lit_mat(
                    mat_name=mat_file_stem,
                    albedo_guid=albedo_entry[1] if albedo_entry else None,
                    normal_guid=normal_entry[1] if normal_entry else None,
                    metallic_guid=met_guid,
                    emission_guid=em_guid,
                    base_color=base_col,
                    metallic=final_met,
                    smoothness=final_smooth,
                    emission_color=em_color,
                    alpha_mode=alpha_mode,
                    cull=cull,
                )
                with open(mat_path, "w", encoding="utf-8", newline="\n") as f:
                    f.write(mat_yaml)
                mat_guid = write_mat_meta(mat_path, used_guids)
                remaps.append((mname, mat_guid))
                report["total_mats_written"] += 1

            update_fbx_meta_external_objects(fbx_meta, remaps)

    # Wire the 3 unmapped KharDun camp/wreckage FBXs to their existing Prop_*.mat assets
    for fbx_stem, mat_slot_name, mat_filename in KHARDUN_REMAPS:
        fbx_meta = os.path.join(MODELS_KHARDUN_DIR, fbx_stem + ".fbx.meta")
        mat_meta = os.path.join(MATERIALS_KHARDUN_DIR, mat_filename + ".meta")
        if not os.path.exists(fbx_meta) or not os.path.exists(mat_meta):
            raise RuntimeError(f"Missing KharDun file: {fbx_meta} or {mat_meta}")
        with open(mat_meta, "r", encoding="utf-8") as f:
            mg = RE_GUID.search(f.read()).group(1)
        update_fbx_meta_external_objects(fbx_meta, [(mat_slot_name, mg)])
        report["khardun_remaps"].append((fbx_stem, mat_slot_name, mat_filename, mg))
        print(f"[wire_envkit] KharDun remap: {fbx_stem} [{mat_slot_name}] -> {mat_filename} ({mg})")

    report_path = "/tmp/envkit_wire_report.json"
    with open(report_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2)

    print("\n=== SUMMARY ===")
    print(f"Total FBXs wired       : {report['total_fbxs']}")
    print(f"Total .mat written     : {report['total_mats_written']}")
    print(f"Fixed dielectric R=255 : {len(report['fixed_dielectric_metallics'])}")
    print(f"Skipped R=255 metals   : {len(report['skipped_r255_metallics'])} -> {report['skipped_r255_metallics']}")
    print(f"Dup raw mat names      : {len(report['dup_raw_material_names'])} -> {report['dup_raw_material_names']}")
    print(f"Unmapped mats          : {len(report['unmapped_mats'])} -> {report['unmapped_mats'][:15]}")
    print(f"Metallic-mapped mats   : {len(report['metallic_mapped_mats'])}")
    print(f"Emissive mats          : {len(report['emissive_mats'])}")
    print(f"Cutout mats            : {len(report['cutout_mats'])}")
    print(f"Transparent mats       : {len(report['transparent_mats'])}")
    print(f"KharDun remaps         : {len(report['khardun_remaps'])}")
    print(f"Report saved to        : {report_path}")


if __name__ == "__main__":
    main()
