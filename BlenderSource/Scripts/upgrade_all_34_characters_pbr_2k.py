# -*- coding: utf-8 -*-
"""
Upgrade PBR AAA 2K para TODOS os 34 personagens jogáveis do Planet Discover:
  - 22 Classes Arcanas (Classes/Textures + Classes/Materials)
  - 10 Heróis Lendários (Legendaries/Textures + Legendaries/Materials)
  - 2 Protagonistas Principais V2 (Textures/HeroPBR_V2 + Characters/Materials)

Para cada personagem:
  1. Extrai diretamente dos chunks binários do GLB/ZIP fonte (sem importar malha de 1.5M):
       - BaseColor   -> {id}_albedo.png              (2048x2048, sRGB, aniso 8)
       - Normal      -> {id}_normal.png              (1024x1024, NormalMap renormalizado, aniso 4)
       - ORM (MR)    -> {id}_metallic_smoothness.png (1024x1024, Linear RGBA: RGB=Metallic, A=1-Roughness)
       - AO / Cavity -> {id}_occlusion.png           (1024x1024, Linear RGB: glTF AO + Cavity AO das normais)
       - Emissive    -> {id}_emissive.png            (1024x1024, quando presente na fonte)
  2. Preserva 100% dos GUIDs dos arquivos .meta já existentes e atualiza maxTextureSize (2048/1024).
  3. Gera .meta Unity 6 válido para novos mapas (_metallic_smoothness, _occlusion, _emissive).
  4. Atualiza os .mat URP Lit (Mat_Class_*, Mat_Legendary_*, Mat_Hero_Male_V2, Mat_Hero_Female_V2)
     vinculando _MetallicGlossMap, _OcclusionMap, _METALLICSPECGLOSSMAP, _BumpScale=1.15 e _OcclusionStrength=0.78.
"""

import json
import os
import re
import struct
import tempfile
import uuid
import zipfile
import bpy
import numpy as np

ROOT = r"D:\Planet Discover"
CHAR_SRC = os.path.join(ROOT, "BlenderSource", "Characters")
GAME_ASSETS = os.path.join(ROOT, "Game", "Assets")

CLASSES_TEX_DIR = os.path.join(GAME_ASSETS, "Resources", "Models", "Characters", "Classes", "Textures")
CLASSES_MAT_DIR = os.path.join(GAME_ASSETS, "Resources", "Models", "Characters", "Classes", "Materials")
LEGEND_TEX_DIR = os.path.join(GAME_ASSETS, "Resources", "Models", "Characters", "Legendaries", "Textures")
LEGEND_MAT_DIR = os.path.join(GAME_ASSETS, "Resources", "Models", "Characters", "Legendaries", "Materials")
HERO_V2_TEX_DIR = os.path.join(GAME_ASSETS, "Resources", "Textures", "HeroPBR_V2")
HERO_MAT_DIR = os.path.join(GAME_ASSETS, "Resources", "Models", "Characters", "Materials")

# (char_id, source_filename_or_relpath, is_legendary)
ROSTER_32 = [
    ("Class_00_Sucateiro", "1. Sucateiro — Arcano.glb", False),
    ("Class_01_BioAlquimista", "2. Bio-Alquimista — Arcano I.glb", False),
    ("Class_02_Luminar", "3. Luminar — Arcano II.glb", False),
    ("Class_03_Terraformador", "4. Terraformador — Arcano III.glb", False),
    ("Class_04_Vanguarda", "5. Vanguarda — Arcano IV.glb", False),
    ("Class_05_Emissario", "6. Emissário — Arcano V.glb", False),
    ("Class_06_Sintetizador", "7. Sintetizador — Arcano VI.glb", False),
    ("Class_07_LancadorOrbital", "8. Lançador Orbital — Arcano VII.glb", False),
    ("Class_08_Cibermonge", "9. Cibermonge — Arcano VIII.glb", False),
    ("Class_09_Psionico", "10. Psiônico — Arcano IX.glb", False),
    ("Class_10_CronomanteEstelar", "11. Cronomante Estelar.glb", False),
    ("Class_11_RoninCristal", "samurai warrior 3d model.glb", False),
    ("Class_12_Saqueador", "12. SAQUEADOR — Arcano XIV.glb", False),
    ("Class_13_CavaleiroVazio", "void KINGH.zip", False),
    ("Class_14_OraculoQuantico", "13. Oráculo Quântico2 — Arcano XIV.glb", False),
    ("Class_15_ArcanistaPlasma", "14. Arcanista de Plasma — Arcano XV.zip", False),
    ("Class_16_AtiradorFotons", "15. Atirador de Fótons — Arcano XVI.zip", False),
    ("Class_17_TecelaNeon", "16 -.zip", False),
    ("Class_18_EspectroFase", "17. Espectro de Fase — Arcano XVIII.zip", False),
    ("Class_19_InvocadorCosmico", "18. Invocador Cósmico — Arcano XIX.zip", False),
    ("Class_20_Holografico", "19. Holográfico — Arcano.zip", False),
    ("Class_21_NucleoPrimordial", "20. Núcleo Primordial — Arcano XXI.zip", False),
    ("Legendary_01_AngelicaSolis", "21 - L1. Paladina Solar.zip", True),
    ("Legendary_02_ValeriusKorr", "L2. Grão-Arconte da Lâmina.zip", True),
    ("Legendary_03_DanteFerros", "L3. Engenheiro Balístico.zip", True),
    ("Legendary_04_LucienVey", "L4. Inquisidor Psiônico ·.zip", True),
    ("Legendary_05_NyraAstria", "L5. Híbrida Dracônica.zip", True),
    ("Legendary_06_RheaVoss", "L6. QUEBRADORA DE SISTEMAS.zip", True),
    ("Legendary_07_KieranAshvale", "L7. Mercenário Dimensional ·.zip", True),
    ("Legendary_08A_SeleneVaelor", "L8A. Gêmea Celeste (Skyseer).zip", True),
    ("Legendary_08B_NoxianVaelor", "L8B. Gêmeo Abissal (Netherseer.zip", True),
    ("Legendary_09_DarianLocke", "L9. Corsário Estelar.zip", True),
]


def deterministic_guid(key_str: str) -> str:
    return uuid.uuid5(uuid.NAMESPACE_URL, "planetdiscover://pbr2k/" + key_str).hex.lower()


def parse_glb_images(glb_bytes: bytes):
    """Retorna dict {'baseColor': bytes, 'normal': bytes, 'mr': bytes, 'occlusion': bytes, 'emissive': bytes}."""
    if len(glb_bytes) < 20 or glb_bytes[:4] != b"glTF":
        return {}
    buf = bytearray(glb_bytes)
    declared_len = struct.unpack_from("<I", buf, 8)[0]
    if declared_len != len(buf):
        struct.pack_into("<I", buf, 8, len(buf))

    offset = 12
    gltf_json = None
    bin_chunk = b""
    while offset + 8 <= len(buf):
        chunk_len, chunk_type = struct.unpack_from("<II", buf, offset)
        offset += 8
        chunk_data = bytes(buf[offset : offset + chunk_len])
        offset += chunk_len
        if chunk_type == 0x4E4F534A:  # JSON
            gltf_json = json.loads(chunk_data.decode("utf-8").rstrip("\x00 "))
        elif chunk_type == 0x004E4942:  # BIN
            bin_chunk = chunk_data

    if not gltf_json:
        return {}

    images = gltf_json.get("images", [])
    textures = gltf_json.get("textures", [])
    buffer_views = gltf_json.get("bufferViews", [])
    materials = gltf_json.get("materials", [])

    def extract_image_bytes(img_idx):
        if img_idx is None or img_idx < 0 or img_idx >= len(images):
            return None
        img = images[img_idx]
        if "bufferView" in img:
            bv = buffer_views[img["bufferView"]]
            start = bv.get("byteOffset", 0)
            length = bv.get("byteLength", 0)
            if start + length <= len(bin_chunk):
                return bin_chunk[start : start + length]
        return None

    def tex_to_img_bytes(tex_info):
        if not tex_info or "index" not in tex_info:
            return None
        ti = tex_info["index"]
        if ti < 0 or ti >= len(textures):
            return None
        src = textures[ti].get("source")
        return extract_image_bytes(src)

    out = {}
    # Primeiro: inspeciona materials
    for mat in materials:
        pbr = mat.get("pbrMetallicRoughness", {})
        if "baseColor" not in out:
            b = tex_to_img_bytes(pbr.get("baseColorTexture"))
            if b:
                out["baseColor"] = b
        if "mr" not in out:
            b = tex_to_img_bytes(pbr.get("metallicRoughnessTexture"))
            if b:
                out["mr"] = b
        if "normal" not in out:
            b = tex_to_img_bytes(mat.get("normalTexture"))
            if b:
                out["normal"] = b
        if "occlusion" not in out:
            b = tex_to_img_bytes(mat.get("occlusionTexture"))
            if b:
                out["occlusion"] = b
        if "emissive" not in out:
            b = tex_to_img_bytes(mat.get("emissiveTexture"))
            if b:
                out["emissive"] = b

    # Fallback por nome das imagens se alguma faltou
    for idx, img in enumerate(images):
        nm = (img.get("name") or "").lower()
        b = extract_image_bytes(idx)
        if not b:
            continue
        if "baseColor" not in out and ("base" in nm or "albedo" in nm or "diffuse" in nm or nm == "bc"):
            out["baseColor"] = b
        elif "mr" not in out and ("metal" in nm or "rough" in nm or nm == "mr" or "orm" in nm):
            out["mr"] = b
        elif "normal" not in out and ("norm" in nm or nm == "nm" or "bump" in nm):
            out["normal"] = b
        elif "emissive" not in out and ("emiss" in nm or nm == "em"):
            out["emissive"] = b
        elif "occlusion" not in out and ("occl" in nm or nm == "ao"):
            out["occlusion"] = b

    return out


def extract_source_maps(src_path: str):
    """Lê mapas brutos (bytes PNG/JPG) do arquivo .glb ou .zip (ou pasta já extraída)."""
    maps = {}
    standalone_emissive = None

    if zipfile.is_zipfile(src_path):
        with zipfile.ZipFile(src_path, "r") as zf:
            names = zf.namelist()
            # Prioriza base_basic_pbr.glb > base_basic_shaded.glb > qualquer .glb
            glb_candidates = [n for n in names if n.lower().endswith(".glb")]
            glb_candidates.sort(key=lambda n: (
                0 if "pbr" in n.lower() else (1 if "shaded" in n.lower() else 2),
                len(n),
            ))
            for cand in glb_candidates:
                parsed = parse_glb_images(zf.read(cand))
                for k, v in parsed.items():
                    if k not in maps:
                        maps[k] = v
                if "baseColor" in maps and "mr" in maps and "normal" in maps:
                    break
            # Emissive standalone dentro do ZIP
            for n in names:
                nl = n.lower()
                if "emiss" in nl and (nl.endswith(".png") or nl.endswith(".jpg") or nl.endswith(".jpeg")):
                    standalone_emissive = zf.read(n)
                    break
    else:
        with open(src_path, "rb") as f:
            maps = parse_glb_images(f.read())

    # Verifica também pasta irmã já extraída (se houver)
    stem_dir = os.path.splitext(src_path)[0]
    if os.path.isdir(stem_dir):
        for fname in ("base_basic_pbr.glb", "base_basic_shaded.glb", "base.glb"):
            fp = os.path.join(stem_dir, fname)
            if os.path.isfile(fp) and ("mr" not in maps or "baseColor" not in maps or "normal" not in maps):
                with open(fp, "rb") as f:
                    parsed = parse_glb_images(f.read())
                for k, v in parsed.items():
                    if k not in maps:
                        maps[k] = v
        if standalone_emissive is None and "emissive" not in maps:
            for fn in os.listdir(stem_dir):
                fl = fn.lower()
                if "emiss" in fl and (fl.endswith(".png") or fl.endswith(".jpg")):
                    with open(os.path.join(stem_dir, fn), "rb") as f:
                        standalone_emissive = f.read()
                    break

    if "emissive" not in maps and standalone_emissive is not None:
        maps["emissive"] = standalone_emissive

    return maps


def decode_bytes_to_numpy(img_bytes: bytes, target_size: int, is_non_color: bool = False):
    """Decodifica PNG/JPEG via bpy.data.images, redimensiona para target_size x target_size e retorna float32 (H,W,4)."""
    ext = ".png"
    if img_bytes[:2] == b"\xff\xd8":
        ext = ".jpg"
    elif img_bytes[:4] == b"RIFF" and img_bytes[8:12] == b"WEBP":
        ext = ".webp"
    fd, tmp_path = tempfile.mkstemp(suffix=ext)
    try:
        with os.fdopen(fd, "wb") as f:
            f.write(img_bytes)
        img = bpy.data.images.load(tmp_path, check_existing=False)
        if is_non_color:
            img.colorspace_settings.name = "Non-Color"
        orig_size = (img.size[0], img.size[1])
        if orig_size[0] != target_size or orig_size[1] != target_size:
            img.scale(target_size, target_size)
        arr = np.empty(target_size * target_size * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        bpy.data.images.remove(img)
        return arr.reshape((target_size, target_size, 4)), orig_size
    finally:
        if os.path.exists(tmp_path):
            os.remove(tmp_path)


def load_file_to_numpy(path: str, target_size: int, is_non_color: bool = False):
    img = bpy.data.images.load(path, check_existing=False)
    if is_non_color:
        img.colorspace_settings.name = "Non-Color"
    orig_size = (img.size[0], img.size[1])
    if orig_size[0] != target_size or orig_size[1] != target_size:
        img.scale(target_size, target_size)
    arr = np.empty(target_size * target_size * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((target_size, target_size, 4)), orig_size


def save_numpy_png(arr: np.ndarray, out_path: str, is_non_color: bool = False, has_alpha: bool = False):
    h, w, c = arr.shape
    if c == 3:
        rgba = np.ones((h, w, 4), dtype=np.float32)
        rgba[..., :3] = arr
    else:
        rgba = arr.astype(np.float32, copy=False)
    rgba = np.clip(rgba, 0.0, 1.0)
    img = bpy.data.images.new(name="_tmp_save", width=w, height=h, alpha=has_alpha, float_buffer=False)
    if is_non_color:
        img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = out_path
    img.file_format = "PNG"
    scene = bpy.context.scene
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA" if has_alpha else "RGB"
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.compression = 15
    img.save_render(out_path, scene=scene) if False else img.save()
    bpy.data.images.remove(img)


def save_numpy_png_exact(arr: np.ndarray, out_path: str, is_non_color: bool = False, has_alpha: bool = False):
    """Salva PNG 8-bit preservando valores exatos sem color management/view transform."""
    h, w, c = arr.shape
    if c == 3:
        rgba = np.ones((h, w, 4), dtype=np.float32)
        rgba[..., :3] = arr
    else:
        rgba = arr.astype(np.float32, copy=False)
    rgba = np.clip(rgba, 0.0, 1.0)
    img = bpy.data.images.new(name="_tmp_exact", width=w, height=h, alpha=has_alpha, float_buffer=False)
    img.colorspace_settings.name = "Non-Color" if is_non_color else "sRGB"
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def box_blur_2d(a: np.ndarray, radius: int) -> np.ndarray:
    """Box blur rápido separável via soma cumulativa com padding edge."""
    if radius <= 0:
        return a
    k = 2 * radius + 1
    p = np.pad(a, ((radius, radius), (radius, radius)), mode="edge")
    # Horizontal
    cs = np.cumsum(np.pad(p, ((0, 0), (1, 0)), mode="constant"), axis=1)
    h_blur = (cs[:, k:] - cs[:, :-k]) / float(k)
    # Vertical
    cs2 = np.cumsum(np.pad(h_blur, ((1, 0), (0, 0)), mode="constant"), axis=0)
    v_blur = (cs2[k:, :] - cs2[:-k, :]) / float(k)
    return v_blur


def renormalize_normal_map(nrm_rgba: np.ndarray) -> np.ndarray:
    """Renormaliza mapa de normais tangent-space após redimensionamento para manter nitidez de relevo."""
    nx = nrm_rgba[..., 0] * 2.0 - 1.0
    ny = nrm_rgba[..., 1] * 2.0 - 1.0
    nz = np.maximum(nrm_rgba[..., 2] * 2.0 - 1.0, 0.05)
    # Leve reforço de micro-relevo (1.12x em XY) mantendo vetor unitário
    nx *= 1.12
    ny *= 1.12
    length = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    out = np.ones_like(nrm_rgba)
    out[..., 0] = np.clip((nx / length) * 0.5 + 0.5, 0.0, 1.0)
    out[..., 1] = np.clip((ny / length) * 0.5 + 0.5, 0.0, 1.0)
    out[..., 2] = np.clip((nz / length) * 0.5 + 0.5, 0.0, 1.0)
    return out


def synthesize_cavity_ao(nrm_rgba: np.ndarray, orm_red: np.ndarray = None) -> np.ndarray:
    """
    Sintetiza mapa de Ambient Occlusion / Cavity 1024x1024 a partir da divergência multi-escala das normais:
      - Fendas côncavas (div > 0) recebem escurecimento suave (0.48..1.0) realçando costuras, placas e dobras.
      - Se o glTF trouxer canal R (occlusion) com variação real, combina 65% glTF AO + 35% Cavity AO.
    """
    nx = nrm_rgba[..., 0] * 2.0 - 1.0
    ny = nrm_rgba[..., 1] * 2.0 - 1.0

    # Derivadas espaciais (em numpy, eixo 0 = Y de baixo p/ cima em bpy.data.images!)
    dnx_dx = np.roll(nx, -1, axis=1) - np.roll(nx, 1, axis=1)
    dny_dy = np.roll(ny, -1, axis=0) - np.roll(ny, 1, axis=0)
    # Divergência negativa = superfície côncava (crevice/fenda)
    concavity = np.maximum(0.0, -(dnx_dx + dny_dy))

    # Multi-escala: micro-costuras (r=2) + dobras médias (r=7) + sombras de placas (r=16)
    c_fine = box_blur_2d(concavity, 2)
    c_med = box_blur_2d(concavity, 7)
    c_broad = box_blur_2d(concavity, 16)
    cavity_raw = 0.45 * c_fine + 0.35 * c_med + 0.20 * c_broad

    # Normaliza de forma estável para não escurecer demais
    ao = 1.0 - np.clip(cavity_raw * 2.4, 0.0, 0.54)
    ao = np.clip(ao, 0.46, 1.0)

    if orm_red is not None and float(np.std(orm_red)) > 0.03:
        ao = np.clip(0.65 * np.clip(orm_red, 0.35, 1.0) + 0.35 * ao, 0.40, 1.0)

    out = np.ones((ao.shape[0], ao.shape[1], 4), dtype=np.float32)
    out[..., 0] = ao
    out[..., 1] = ao
    out[..., 2] = ao
    return out


def synthesize_fallback_metallic_smoothness(albedo_rgba: np.ndarray, nrm_rgba: np.ndarray) -> np.ndarray:
    """Fallback fisicamente plausível caso algum GLB antigo não tenha canal ORM (ex.: shaded-only)."""
    r, g, b = albedo_rgba[..., 0], albedo_rgba[..., 1], albedo_rgba[..., 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = (mx - mn) / (mx + 1e-5)
    # Partes claras/douradas/prateadas tendem a ser metálicas; tecidos escuros/foscos não
    gold_hint = np.clip((r - b) * 2.0, 0.0, 1.0) * np.clip(lum * 1.4, 0.0, 1.0)
    silver_hint = (1.0 - sat) * np.clip((lum - 0.35) * 1.8, 0.0, 1.0)
    metallic = np.clip(np.maximum(gold_hint * 0.85, silver_hint * 0.78), 0.05, 0.90)
    smoothness = np.clip(0.32 + metallic * 0.44 + lum * 0.12, 0.22, 0.86)
    out = np.ones((albedo_rgba.shape[0], albedo_rgba.shape[1], 4), dtype=np.float32)
    out[..., 0] = metallic
    out[..., 1] = metallic
    out[..., 2] = metallic
    out[..., 3] = smoothness
    return out


def write_or_update_texture_meta(png_path: str, kind: str) -> str:
    """
    Cria ou atualiza o arquivo .meta de uma textura PNG.
    Preserva SEMPRE o GUID existente! Retorna o GUID final.
    kind: 'albedo' | 'normal' | 'metallic_smoothness' | 'occlusion' | 'emissive'
    """
    meta_path = png_path + ".meta"
    is_normal = (kind == "normal")
    is_srgb = kind in ("albedo", "emissive")
    max_sz = 2048 if kind == "albedo" else 1024
    aniso = 8 if kind == "albedo" else 4
    filter_mode = 2 if kind == "albedo" else 1  # 2=Trilinear, 1=Bilinear
    tex_type = 1 if is_normal else 0
    alpha_usage = 1 if kind == "metallic_smoothness" else 0
    alpha_is_transp = 0

    if os.path.isfile(meta_path):
        with open(meta_path, "r", encoding="utf-8") as f:
            txt = f.read()
        m = re.search(r"^guid:\s*([0-9a-fA-F]{32})", txt, re.MULTILINE)
        guid = m.group(1).lower() if m else deterministic_guid(png_path)
        # Atualiza parâmetros-chave mantendo 100% da estrutura e GUID
        txt = re.sub(r"(^\s*sRGBTexture:\s*)\d+", rf"\g<1>{1 if is_srgb else 0}", txt, flags=re.MULTILINE)
        txt = re.sub(r"(^\s*maxTextureSize:\s*)\d+", rf"\g<1>{max_sz}", txt, flags=re.MULTILINE)
        txt = re.sub(r"(^\s*aniso:\s*)-?\d+", rf"\g<1>{aniso}", txt, flags=re.MULTILINE)
        txt = re.sub(r"(^\s*filterMode:\s*)-?\d+", rf"\g<1>{filter_mode}", txt, flags=re.MULTILINE)
        txt = re.sub(r"(^\s*textureType:\s*)\d+", rf"\g<1>{tex_type}", txt, flags=re.MULTILINE)
        if kind == "metallic_smoothness":
            txt = re.sub(r"(^\s*alphaUsage:\s*)\d+", r"\g<1>1", txt, flags=re.MULTILINE)
            txt = re.sub(r"(^\s*alphaIsTransparency:\s*)\d+", r"\g<1>0", txt, flags=re.MULTILINE)
        with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
            f.write(txt)
        return guid

    guid = deterministic_guid(os.path.relpath(png_path, GAME_ASSETS).replace("\\", "/"))
    meta_yaml = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {1 if is_srgb else 0}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {max_sz}
  textureSettings:
    serializedVersion: 2
    filterMode: {filter_mode}
    aniso: {aniso}
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: {alpha_usage}
  alphaIsTransparency: {alpha_is_transp}
  spriteTessellationDetail: -1
  textureType: {tex_type}
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_sz}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: {max_sz}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: {min(max_sz, 1024)}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(meta_yaml)
    return guid


def update_urp_material_yaml(
    mat_path: str,
    albedo_guid: str = None,
    normal_guid: str = None,
    ms_guid: str = None,
    ao_guid: str = None,
    emissive_guid: str = None,
):
    """Atualiza o .mat URP Lit diretamente em YAML ligando todos os 5 mapas PBR AAA."""
    if not os.path.isfile(mat_path):
        return False
    with open(mat_path, "r", encoding="utf-8") as f:
        txt = f.read()

    def set_tex(prop_name: str, guid: str):
        nonlocal txt
        if not guid:
            return
        repl = f"    - {prop_name}:\n        m_Texture: {{fileID: 2800000, guid: {guid}, type: 3}}"
        pattern = rf"    - {re.escape(prop_name)}:\n        m_Texture: \{{[^\n]+\}}"
        txt = re.sub(pattern, repl, txt, count=1)

    def set_float(prop_name: str, val: str):
        nonlocal txt
        pattern = rf"(^\s*- {re.escape(prop_name)}:\s*)[-0-9\.eE]+"
        txt = re.sub(pattern, rf"\g<1>{val}", txt, flags=re.MULTILINE)

    set_tex("_BaseMap", albedo_guid)
    set_tex("_MainTex", albedo_guid)
    set_tex("_BumpMap", normal_guid)
    set_tex("_MetallicGlossMap", ms_guid)
    set_tex("_OcclusionMap", ao_guid)
    if emissive_guid:
        set_tex("_EmissionMap", emissive_guid)

    # Keywords
    kws = []
    if emissive_guid:
        kws.append("_EMISSION")
    if ms_guid:
        kws.append("_METALLICSPECGLOSSMAP")
    if normal_guid:
        kws.append("_NORMALMAP")
    kws = sorted(set(kws))
    kw_block = "  m_ValidKeywords:\n" + "".join(f"  - {k}\n" for k in kws) if kws else "  m_ValidKeywords: []\n"
    txt = re.sub(
        r"  m_ValidKeywords:(?: \[\]\n|\n(?:  - [^\n]+\n)*)",
        kw_block,
        txt,
        count=1,
    )

    if ms_guid:
        set_float("_Metallic", "1")
        set_float("_Smoothness", "0.94")
        set_float("_SmoothnessTextureChannel", "0")
    if normal_guid:
        set_float("_BumpScale", "1.15")
    if ao_guid:
        set_float("_OcclusionStrength", "0.78")
    set_float("_EnvironmentReflections", "1")
    set_float("_SpecularHighlights", "1")

    if emissive_guid:
        txt = re.sub(
            r"(^\s*- _EmissionColor:\s*)\{[^\n]+\}",
            r"\g<1>{r: 1.75, g: 1.75, b: 1.75, a: 1}",
            txt,
            flags=re.MULTILINE,
        )

    with open(mat_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)
    return True


def process_roster_32():
    summary = []
    for char_id, src_name, is_leg in ROSTER_32:
        tex_dir = LEGEND_TEX_DIR if is_leg else CLASSES_TEX_DIR
        mat_dir = LEGEND_MAT_DIR if is_leg else CLASSES_MAT_DIR
        src_path = os.path.join(CHAR_SRC, src_name)
        if not os.path.isfile(src_path):
            print(f"[MISSING SRC] {char_id}: {src_path}")
            continue

        raw_maps = extract_source_maps(src_path)

        albedo_path = os.path.join(tex_dir, f"{char_id}_albedo.png")
        normal_path = os.path.join(tex_dir, f"{char_id}_normal.png")
        ms_path = os.path.join(tex_dir, f"{char_id}_metallic_smoothness.png")
        ao_path = os.path.join(tex_dir, f"{char_id}_occlusion.png")
        emiss_path = os.path.join(tex_dir, f"{char_id}_emissive.png")

        # 1) ALBEDO 2048x2048
        if "baseColor" in raw_maps:
            alb_arr, orig_alb = decode_bytes_to_numpy(raw_maps["baseColor"], 2048, is_non_color=False)
            save_numpy_png_exact(alb_arr, albedo_path, is_non_color=False, has_alpha=False)
        else:
            alb_arr, orig_alb = load_file_to_numpy(albedo_path, 2048, is_non_color=False)
            save_numpy_png_exact(alb_arr, albedo_path, is_non_color=False, has_alpha=False)
        alb_guid = write_or_update_texture_meta(albedo_path, "albedo")

        # 2) NORMAL 1024x1024 (renormalizado)
        if "normal" in raw_maps:
            nrm_arr, orig_nrm = decode_bytes_to_numpy(raw_maps["normal"], 1024, is_non_color=True)
        elif os.path.isfile(normal_path):
            nrm_arr, orig_nrm = load_file_to_numpy(normal_path, 1024, is_non_color=True)
        else:
            nrm_arr = np.zeros((1024, 1024, 4), dtype=np.float32)
            nrm_arr[..., 0] = 0.5
            nrm_arr[..., 1] = 0.5
            nrm_arr[..., 2] = 1.0
            nrm_arr[..., 3] = 1.0
            orig_nrm = (0, 0)
        nrm_arr = renormalize_normal_map(nrm_arr)
        save_numpy_png_exact(nrm_arr, normal_path, is_non_color=True, has_alpha=False)
        nrm_guid = write_or_update_texture_meta(normal_path, "normal")

        # 3) METALLIC + SMOOTHNESS (URP RGBA: RGB=Metallic, A=1-Roughness) 1024x1024
        orm_red = None
        if "mr" in raw_maps:
            mr_arr, orig_mr = decode_bytes_to_numpy(raw_maps["mr"], 1024, is_non_color=True)
            orm_red = mr_arr[..., 0]
            roughness = mr_arr[..., 1]
            metallic = mr_arr[..., 2]
            smoothness = np.clip(1.0 - roughness, 0.06, 0.96)
            ms_arr = np.ones((1024, 1024, 4), dtype=np.float32)
            ms_arr[..., 0] = metallic
            ms_arr[..., 1] = metallic
            ms_arr[..., 2] = metallic
            ms_arr[..., 3] = smoothness
            mr_src_tag = f"GLB_ORM({orig_mr[0]}x{orig_mr[1]})"
        else:
            # Downsample albedo 2048 -> 1024 via stride 2 para síntese fallback
            alb_1k = alb_arr[::2, ::2, :]
            ms_arr = synthesize_fallback_metallic_smoothness(alb_1k, nrm_arr)
            mr_src_tag = "SYNTH_FALLBACK"
        save_numpy_png_exact(ms_arr, ms_path, is_non_color=True, has_alpha=True)
        ms_guid = write_or_update_texture_meta(ms_path, "metallic_smoothness")

        # 4) OCCLUSION (Cavity AO + glTF AO se disponível) 1024x1024
        if "occlusion" in raw_maps:
            occ_raw, _ = decode_bytes_to_numpy(raw_maps["occlusion"], 1024, is_non_color=True)
            orm_red = occ_raw[..., 0]
        ao_arr = synthesize_cavity_ao(nrm_arr, orm_red=orm_red)
        save_numpy_png_exact(ao_arr, ao_path, is_non_color=True, has_alpha=False)
        ao_guid = write_or_update_texture_meta(ao_path, "occlusion")

        # 5) EMISSIVE 1024x1024 (se presente na fonte ou já existente)
        em_guid = None
        if "emissive" in raw_maps:
            em_arr, _ = decode_bytes_to_numpy(raw_maps["emissive"], 1024, is_non_color=False)
            if float(np.max(em_arr[..., :3])) > 0.04:
                save_numpy_png_exact(em_arr, emiss_path, is_non_color=False, has_alpha=False)
                em_guid = write_or_update_texture_meta(emiss_path, "emissive")
        elif os.path.isfile(emiss_path):
            em_arr, _ = load_file_to_numpy(emiss_path, 1024, is_non_color=False)
            if float(np.max(em_arr[..., :3])) > 0.04:
                save_numpy_png_exact(em_arr, emiss_path, is_non_color=False, has_alpha=False)
                em_guid = write_or_update_texture_meta(emiss_path, "emissive")

        # 6) Atualiza .mat URP Lit
        mat_path = os.path.join(mat_dir, f"Mat_{char_id}.mat")
        mat_ok = update_urp_material_yaml(
            mat_path,
            albedo_guid=alb_guid,
            normal_guid=nrm_guid,
            ms_guid=ms_guid,
            ao_guid=ao_guid,
            emissive_guid=em_guid,
        )

        m_mean = float(np.mean(ms_arr[..., 0]))
        s_mean = float(np.mean(ms_arr[..., 3]))
        ao_min = float(np.min(ao_arr[..., 0]))
        print(
            f"[OK] {char_id:28s} | AlbSrc={orig_alb[0]}x{orig_alb[1]}->2048 | "
            f"MR={mr_src_tag:18s} (M={m_mean:.2f}, S={s_mean:.2f}) | "
            f"AOmin={ao_min:.2f} | Em={'YES' if em_guid else 'NO ':3s} | Mat={'OK' if mat_ok else 'MISS'}"
        )
        summary.append((char_id, mr_src_tag, em_guid is not None, mat_ok))
    return summary


def process_principal_heroes_v2():
    """Adiciona mapa de Cavity AO 1024x1024 e atualiza Mat_Hero_Male_V2 / Mat_Hero_Female_V2."""
    specs = [
        ("hero_male_v2", os.path.join(HERO_MAT_DIR, "Mat_Hero_Male_V2.mat")),
        ("hero_female_v2", os.path.join(HERO_MAT_DIR, "Mat_Hero_Female_V2.mat")),
    ]
    for stem, mat_path in specs:
        albedo_path = os.path.join(HERO_V2_TEX_DIR, f"{stem}_albedo.png")
        normal_path = os.path.join(HERO_V2_TEX_DIR, f"{stem}_normal.png")
        ms_path = os.path.join(HERO_V2_TEX_DIR, f"{stem}_metallic_smoothness.png")
        ao_path = os.path.join(HERO_V2_TEX_DIR, f"{stem}_occlusion.png")

        if not os.path.isfile(normal_path):
            print(f"[SKIP HERO V2] Normal missing: {normal_path}")
            continue

        alb_guid = write_or_update_texture_meta(albedo_path, "albedo")
        nrm_guid = write_or_update_texture_meta(normal_path, "normal")
        ms_guid = write_or_update_texture_meta(ms_path, "metallic_smoothness")

        nrm_arr, _ = load_file_to_numpy(normal_path, 1024, is_non_color=True)
        ao_arr = synthesize_cavity_ao(nrm_arr)
        save_numpy_png_exact(ao_arr, ao_path, is_non_color=True, has_alpha=False)
        ao_guid = write_or_update_texture_meta(ao_path, "occlusion")

        mat_ok = update_urp_material_yaml(
            mat_path,
            albedo_guid=alb_guid,
            normal_guid=nrm_guid,
            ms_guid=ms_guid,
            ao_guid=ao_guid,
            emissive_guid=None,
        )
        print(f"[OK HERO V2] {stem:20s} | AOmin={float(np.min(ao_arr[...,0])):.2f} | Mat={'OK' if mat_ok else 'MISS'}")


def main():
    print("=== UPGRADE PBR AAA 2K (34 PERSONAGENS JOGAVEIS) ===")
    process_principal_heroes_v2()
    summary = process_roster_32()
    real_orm = sum(1 for _, tag, _, _ in summary if tag.startswith("GLB_ORM"))
    em_cnt = sum(1 for _, _, has_em, _ in summary if has_em)
    mat_cnt = sum(1 for _, _, _, ok in summary if ok)
    print(f"=== CONCLUIDO: 2 Protagonistas V2 + {len(summary)}/32 Classes&Lendarios | RealORM={real_orm}/32 | Emissive={em_cnt} | MatsUpdated={mat_cnt}/32 ===")


if __name__ == "__main__":
    main()
