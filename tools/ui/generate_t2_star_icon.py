#!/usr/bin/env python3
"""Generate crisp 128x128 RGBA champagne-gold 4-point celestial star ornament icon + Unity .meta files."""
from __future__ import annotations

import math
import pathlib
import re
import secrets
from typing import Iterable

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

REPO_ROOT = pathlib.Path(__file__).resolve().parents[2]
UI_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Textures" / "UI"
COMMON_DIR = UI_DIR / "Common"
COMMON_META = UI_DIR / "Common.meta"
OUT_PNG = COMMON_DIR / "icon_ui_star_ornament.png"
OUT_META = COMMON_DIR / "icon_ui_star_ornament.png.meta"

FINAL_SIZE = 128
SS = 4  # 4x supersampling (512x512 -> 128x128 Lanczos)
CANVAS = FINAL_SIZE * SS

FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

SPRITE_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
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
  isReadable: 1
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 128
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 100
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePlatformSupport: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 128
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 100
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
    customData: []
    nameFileIdTable: []
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def collect_existing_guids(assets_root: pathlib.Path) -> set[str]:
    guids: set[str] = set()
    rx = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
    for meta in assets_root.rglob("*.meta"):
        try:
            text = meta.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = rx.search(text)
        if m:
            guids.add(m.group(1))
    return guids


def unique_guid(used: set[str]) -> str:
    while True:
        g = secrets.token_hex(16)
        if g not in used:
            used.add(g)
            return g


def read_existing_guid(meta_path: pathlib.Path) -> str | None:
    if not meta_path.exists():
        return None
    m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", meta_path.read_text(encoding="utf-8"), re.MULTILINE)
    return m.group(1) if m else None


def concave_star_points(cx: float, cy: float, outer_r: float, inner_r: float, rot_deg: float = 0.0) -> list[tuple[float, float]]:
    pts: list[tuple[float, float]] = []
    # Smooth 4-point celestial diamond with slightly bowed concave flanks for crisp carved silhouette.
    samples_per_quad = 12
    for q in range(4):
        a0 = math.radians(rot_deg + q * 90.0 - 90.0)
        a_mid = math.radians(rot_deg + q * 90.0 - 45.0)
        a1 = math.radians(rot_deg + (q + 1) * 90.0 - 90.0)
        p0 = (cx + math.cos(a0) * outer_r, cy + math.sin(a0) * outer_r)
        pc = (cx + math.cos(a_mid) * inner_r, cy + math.sin(a_mid) * inner_r)
        p1 = (cx + math.cos(a1) * outer_r, cy + math.sin(a1) * outer_r)
        for i in range(samples_per_quad):
            t = i / float(samples_per_quad)
            u = 1.0 - t
            x = u * u * p0[0] + 2.0 * u * t * pc[0] + t * t * p1[0]
            y = u * u * p0[1] + 2.0 * u * t * pc[1] + t * t * p1[1]
            pts.append((x, y))
    return pts


def draw_beveled_4pt_star(
    base: Image.Image,
    cx: float,
    cy: float,
    outer_r: float,
    waist_r: float,
    rot_deg: float,
    colors: Iterable[tuple[int, int, int, int]],
) -> None:
    color_list = list(colors)
    draw = ImageDraw.Draw(base, "RGBA")
    for q in range(4):
        tip_ang = math.radians(rot_deg + q * 90.0 - 90.0)
        left_ang = math.radians(rot_deg + q * 90.0 - 135.0)
        right_ang = math.radians(rot_deg + q * 90.0 - 45.0)
        tip = (cx + math.cos(tip_ang) * outer_r, cy + math.sin(tip_ang) * outer_r)
        left_w = (cx + math.cos(left_ang) * waist_r, cy + math.sin(left_ang) * waist_r)
        right_w = (cx + math.cos(right_ang) * waist_r, cy + math.sin(right_ang) * waist_r)
        center = (cx, cy)

        c_lit = color_list[q * 2]
        c_shd = color_list[q * 2 + 1]
        draw.polygon([center, tip, left_w], fill=c_lit)
        draw.polygon([center, right_w, tip], fill=c_shd)


def build_star_icon() -> Image.Image:
    cx = cy = CANVAS * 0.5
    yy, xx = np.mgrid[0:CANVAS, 0:CANVAS].astype(np.float32)
    dx = (xx - cx) / (CANVAS * 0.5)
    dy = (yy - cy) / (CANVAS * 0.5)
    dist = np.sqrt(dx * dx + dy * dy)

    # 1) Soft champagne-gold radial halo (#D8B46C -> #F0CF86), strictly zero at border.
    arr = np.zeros((CANVAS, CANVAS, 4), dtype=np.float32)
    halo_falloff = np.clip(1.0 - dist / 0.88, 0.0, 1.0) ** 2.6
    inner_falloff = np.clip(1.0 - dist / 0.46, 0.0, 1.0) ** 2.0
    halo_a = halo_falloff * 0.34 + inner_falloff * 0.30
    arr[..., 0] = 216.0 + (240.0 - 216.0) * inner_falloff
    arr[..., 1] = 180.0 + (207.0 - 180.0) * inner_falloff
    arr[..., 2] = 108.0 + (134.0 - 108.0) * inner_falloff
    arr[..., 3] = np.clip(halo_a * 255.0, 0.0, 255.0)
    canvas = Image.fromarray(arr.astype(np.uint8), "RGBA")

    # 2) Subtle diagonal 4-ray micro-sparkle behind the primary ornament.
    diag_layer = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    draw_beveled_4pt_star(
        diag_layer,
        cx,
        cy,
        outer_r=CANVAS * 0.255,
        waist_r=CANVAS * 0.055,
        rot_deg=45.0,
        colors=[
            (240, 207, 134, 210), (186, 146, 74, 185),
            (248, 224, 166, 210), (172, 134, 66, 185),
            (228, 192, 114, 200), (154, 116, 54, 180),
            (244, 214, 146, 210), (180, 142, 72, 185),
        ],
    )
    diag_glow = diag_layer.filter(ImageFilter.GaussianBlur(radius=4.5))
    canvas = Image.alpha_composite(canvas, diag_glow)
    canvas = Image.alpha_composite(canvas, diag_layer)

    # 4) Main sculpted concave 4-point celestial star (#FFF4D2 / #F0CF86 / #D8B46C / #9C7530).
    outer_r = CANVAS * 0.435
    waist_r = CANVAS * 0.125
    outer_pts = concave_star_points(cx, cy, outer_r=outer_r, inner_r=waist_r)
    silhouette = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    s_draw = ImageDraw.Draw(silhouette, "RGBA")
    s_draw.polygon(outer_pts, fill=(240, 207, 134, 185))
    canvas = Image.alpha_composite(canvas, silhouette.filter(ImageFilter.GaussianBlur(radius=12.0)))

    # Slightly darker antique-gold hairline bezel rim hugging the star edge.
    rim = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    r_draw = ImageDraw.Draw(rim, "RGBA")
    r_draw.polygon(outer_pts, fill=(172, 132, 60, 255))
    canvas = Image.alpha_composite(canvas, rim)

    # Exact quadratic curve mid-waist point so every internal bevel seam lands cleanly on the notch.
    facet_mask = Image.new("L", (CANVAS, CANVAS), 0)
    m_draw = ImageDraw.Draw(facet_mask)
    inset_outer = CANVAS * 0.422
    inset_waist = CANVAS * 0.118
    inset_pts = concave_star_points(cx, cy, outer_r=inset_outer, inner_r=inset_waist)
    m_draw.polygon(inset_pts, fill=255)

    # Midpoint of quadratic bezier at t=0.5 is 0.25*p0 + 0.5*pc + 0.25*p1.
    def bezier_notch(q_idx: int) -> tuple[float, float]:
        a0 = math.radians(q_idx * 90.0 - 90.0)
        am = math.radians(q_idx * 90.0 - 45.0)
        a1 = math.radians((q_idx + 1) * 90.0 - 90.0)
        p0x, p0y = cx + math.cos(a0) * inset_outer, cy + math.sin(a0) * inset_outer
        pcx, pcy = cx + math.cos(am) * inset_waist, cy + math.sin(am) * inset_waist
        p1x, p1y = cx + math.cos(a1) * inset_outer, cy + math.sin(a1) * inset_outer
        return (0.25 * p0x + 0.5 * pcx + 0.25 * p1x, 0.25 * p0y + 0.5 * pcy + 0.25 * p1y)

    facets = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    f_draw = ImageDraw.Draw(facets, "RGBA")
    facet_palette = [
        ((255, 246, 218, 255), (218, 182, 108, 255)),  # North ray (top-left lit)
        ((244, 212, 140, 255), (178, 138, 64, 255)),   # East ray
        ((222, 185, 112, 255), (158, 120, 52, 255)),   # South ray
        ((252, 232, 178, 255), (198, 160, 86, 255)),   # West ray
    ]
    notches = [bezier_notch(q) for q in range(4)]
    for q in range(4):
        ang = math.radians(q * 90.0 - 90.0)
        tip = (cx + math.cos(ang) * (inset_outer + 8.0), cy + math.sin(ang) * (inset_outer + 8.0))
        left_n = notches[(q - 1) % 4]
        right_n = notches[q]
        # Extend notch outward slightly so mask handles crisp outer contour with zero gaps.
        lnx, lny = left_n[0] - cx, left_n[1] - cy
        rnx, rny = right_n[0] - cx, right_n[1] - cy
        left_out = (cx + lnx * 1.18, cy + lny * 1.18)
        right_out = (cx + rnx * 1.18, cy + rny * 1.18)
        c_lit, c_shd = facet_palette[q]
        f_draw.polygon([(cx, cy), tip, left_out], fill=c_lit)
        f_draw.polygon([(cx, cy), right_out, tip], fill=c_shd)

    facets_clipped = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    facets_clipped.paste(facets, (0, 0), facet_mask)
    canvas = Image.alpha_composite(canvas, facets_clipped)

    # Tapered diamond specular ridges along the 4 primary axes.
    spine = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    sp_draw = ImageDraw.Draw(spine, "RGBA")
    for q in range(4):
        ang = math.radians(q * 90.0 - 90.0)
        nx, ny = -math.sin(ang), math.cos(ang)
        tx, ty = cx + math.cos(ang) * (CANVAS * 0.40), cy + math.sin(ang) * (CANVAS * 0.40)
        bx, by = cx + math.cos(ang) * (CANVAS * 0.045), cy + math.sin(ang) * (CANVAS * 0.045)
        w = 4.5
        sp_draw.polygon([(bx + nx * w, by + ny * w), (tx, ty), (bx - nx * w, by - ny * w)], fill=(255, 250, 232, 165))
    spine_clipped = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    spine_clipped.paste(spine, (0, 0), facet_mask)
    canvas = Image.alpha_composite(canvas, spine_clipped)

    # 5) Bright champagne-ivory central star core gleam.
    core_arr = np.zeros((CANVAS, CANVAS, 4), dtype=np.float32)
    core_r = np.clip(1.0 - dist / 0.19, 0.0, 1.0)
    core_a = core_r ** 2.1
    core_arr[..., 0] = 255.0 * core_r + 240.0 * (1.0 - core_r)
    core_arr[..., 1] = 250.0 * core_r + 207.0 * (1.0 - core_r)
    core_arr[..., 2] = 232.0 * core_r + 134.0 * (1.0 - core_r)
    core_arr[..., 3] = np.clip(core_a * 255.0, 0.0, 255.0)
    canvas = Image.alpha_composite(canvas, Image.fromarray(core_arr.astype(np.uint8), "RGBA"))

    # Downsample 4x with Lanczos and keep alpha clean.
    out = canvas.resize((FINAL_SIZE, FINAL_SIZE), Image.Resampling.LANCZOS)
    return out


def main() -> None:
    assets_root = REPO_ROOT / "Game" / "Assets"
    used_guids = collect_existing_guids(assets_root)

    COMMON_DIR.mkdir(parents=True, exist_ok=True)
    img = build_star_icon()
    img.save(OUT_PNG, "PNG", optimize=True)

    folder_guid = read_existing_guid(COMMON_META) or unique_guid(used_guids)
    sprite_guid = read_existing_guid(OUT_META) or unique_guid(used_guids)

    COMMON_META.write_bytes(FOLDER_META_TEMPLATE.format(guid=folder_guid).encode("utf-8"))
    OUT_META.write_bytes(SPRITE_META_TEMPLATE.format(guid=sprite_guid).encode("utf-8"))

    arr = np.array(img)
    print(f"wrote {OUT_PNG.relative_to(REPO_ROOT)} size={img.size} mode={img.mode} bytes={OUT_PNG.stat().st_size}")
    print(f"alpha border max={max(arr[0,:,3].max(), arr[-1,:,3].max(), arr[:,0,3].max(), arr[:,-1,3].max())} center_alpha={arr[64,64,3]}")
    print(f"COMMON_META_GUID={folder_guid}")
    print(f"STAR_ICON_GUID={sprite_guid}")


if __name__ == "__main__":
    main()
