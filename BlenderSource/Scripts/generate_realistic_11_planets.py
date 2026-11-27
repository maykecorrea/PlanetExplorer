"""
Planet Discover — Photorealistic 2K PBR Texture Pack Generator (TEXTURES ONLY!).

CRITICAL RULE:
  - DOES NOT modify or recreate any planet_1..11.fbx meshes!
  - Keeps 100% of the user's original 3D planet meshes intact so shapes can be reused
    across infinite planets just by swapping textures, colors, gloss/specular, clouds,
    emissive, and atmospheric rim lighting!

Generates seamless 2048x1024 PBR texture sets in:
  d:\Planet Discover\Game\Assets\Resources\Textures\Planets\
    - planet_1..11_albedo.png   (RGB = photorealistic surface, Alpha = specular/smoothness mask)
    - planet_1..11_tex.png      (alias of albedo for backwards compatibility)
    - planet_1..11_normal.png   (crisp tangent-space relief normal map)
    - planet_1..11_emissive.png (night-side city lights / bioluminescent reefs / magma / rift veins)
    - planet_clouds_realistic.png (2048x1024 RGBA meteorological swirling clouds)

Then renders a Blender Eevee preview directly onto the USER'S ORIGINAL planet_1..11.fbx
meshes (using Object-Space Spherical / Box Triplanar projection — matching our Unity URP shader!)
plus a Before vs After comparison so the user can see their exact meshes transformed!
"""

import os
import math
import time
import numpy as np
import bpy
from mathutils import Euler

OUT_TEX_DIR = r"d:\Planet Discover\Game\Assets\Resources\Textures\Planets"
ORIG_FBX_DIR = r"d:\Planet Discover\Game\Assets\Resources\Models\Planets"
BACKUP_TEX_DIR = r"d:\Planet Discover\BlenderSource\Backups\OldClayPlanets\Textures"
ARTIFACT_DIR = r"C:\Users\mayke\.gemini\antigravity\brain\4b18585c-b635-413a-8481-4ce0a3115569"

W, H = 2048, 1024

os.makedirs(OUT_TEX_DIR, exist_ok=True)
os.makedirs(ARTIFACT_DIR, exist_ok=True)


# ==============================================================================
# 1. FAST VECTORIZED 3D SPHERICAL NOISE ENGINE (Float32, Zero Seams)
# ==============================================================================

def make_perm(seed):
    rng = np.random.RandomState(seed)
    p = np.arange(256, dtype=np.int32)
    rng.shuffle(p)
    return np.concatenate([p, p])


def value_noise_3d(x, y, z, perm):
    xi = np.floor(x).astype(np.int32)
    yi = np.floor(y).astype(np.int32)
    zi = np.floor(z).astype(np.int32)

    xf = (x - xi).astype(np.float32)
    yf = (y - yi).astype(np.float32)
    zf = (z - zi).astype(np.float32)

    u = xf * xf * xf * (xf * (xf * 6.0 - 15.0) + 10.0)
    v = yf * yf * yf * (yf * (yf * 6.0 - 15.0) + 10.0)
    w = zf * zf * zf * (zf * (zf * 6.0 - 15.0) + 10.0)

    X = xi & 255
    Y = yi & 255
    Z = zi & 255
    X1 = (X + 1) & 255
    Y1 = (Y + 1) & 255
    Z1 = (Z + 1) & 255

    pX = perm[X]
    pX1 = perm[X1]
    pXY = perm[pX + Y]
    pXY1 = perm[pX + Y1]
    pX1Y = perm[pX1 + Y]
    pX1Y1 = perm[pX1 + Y1]

    inv255 = np.float32(1.0 / 255.0)
    c000 = perm[pXY + Z].astype(np.float32) * inv255
    c100 = perm[pX1Y + Z].astype(np.float32) * inv255
    c010 = perm[pXY1 + Z].astype(np.float32) * inv255
    c110 = perm[pX1Y1 + Z].astype(np.float32) * inv255
    c001 = perm[pXY + Z1].astype(np.float32) * inv255
    c101 = perm[pX1Y + Z1].astype(np.float32) * inv255
    c011 = perm[pXY1 + Z1].astype(np.float32) * inv255
    c111 = perm[pX1Y1 + Z1].astype(np.float32) * inv255

    x00 = c000 + u * (c100 - c000)
    x10 = c010 + u * (c110 - c010)
    x01 = c001 + u * (c101 - c001)
    x11 = c011 + u * (c111 - c011)

    y0 = x00 + v * (x10 - x00)
    y1 = x01 + v * (x11 - x01)
    return y0 + w * (y1 - y0)


def fbm_3d(x, y, z, perm, octaves=6, base_freq=2.0, lacunarity=2.05, gain=0.52):
    val = np.zeros_like(x, dtype=np.float32)
    amp = np.float32(1.0)
    freq = np.float32(base_freq)
    norm = np.float32(0.0)
    for o in range(octaves):
        off = np.float32(o * 17.31)
        val += amp * value_noise_3d(x * freq + off, y * freq - off * 0.7, z * freq + off * 1.13, perm)
        norm += amp
        amp *= np.float32(gain)
        freq *= np.float32(lacunarity)
    return val / norm


def ridged_3d(x, y, z, perm, octaves=5, base_freq=3.0, lacunarity=2.12, gain=0.52):
    val = np.zeros_like(x, dtype=np.float32)
    amp = np.float32(1.0)
    freq = np.float32(base_freq)
    norm = np.float32(0.0)
    for o in range(octaves):
        off = np.float32(o * 23.7 + 5.1)
        n = value_noise_3d(x * freq + off, y * freq + off * 0.6, z * freq - off * 0.9, perm)
        r = 1.0 - np.abs(n * 2.0 - 1.0)
        r = r * r
        val += amp * r
        norm += amp
        amp *= np.float32(gain)
        freq *= np.float32(lacunarity)
    return val / norm


def crater_field_3d(sx, sy, sz, seed, count=42, min_r=0.04, max_r=0.22):
    rng = np.random.RandomState(seed)
    height = np.zeros_like(sx, dtype=np.float32)
    for _ in range(count):
        u = rng.uniform(-1.0, 1.0)
        theta = rng.uniform(0.0, 2.0 * math.pi)
        s = math.sqrt(max(0.0, 1.0 - u * u))
        cx, cy, cz = np.float32(s * math.cos(theta)), np.float32(u), np.float32(s * math.sin(theta))
        rad = np.float32(rng.uniform(min_r, max_r))
        dot = sx * cx + sy * cy + sz * cz
        d2 = np.maximum(np.float32(0.0), np.float32(2.0) - np.float32(2.0) * dot)
        r_outer = rad * np.float32(1.45)
        mask = d2 < (r_outer * r_outer)
        if not np.any(mask):
            continue
        d = np.sqrt(d2[mask]) / rad
        bowl = np.where(d < 0.88, -0.55 * (1.0 - (d / 0.88) ** 2), 0.0)
        rim = np.exp(-((d - 1.0) / 0.18) ** 2) * 0.32
        ejecta = np.where(d < 1.45, np.maximum(0.0, 1.0 - d / 1.45) * 0.06, 0.0)
        height[mask] += (bowl + rim + ejecta) * (rad / max_r)
    return height


def smoothstep(edge0, edge1, x):
    t = np.clip((x - edge0) / max(1e-6, (edge1 - edge0)), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix_rgb(c0, c1, t):
    t3 = t[..., None]
    return c0 * (1.0 - t3) + c1 * t3


def rgb(r, g, b):
    return np.array([r, g, b], dtype=np.float32)


def make_sphere_grid(w, h):
    u = (np.arange(w, dtype=np.float32) + 0.5) / w
    v = (np.arange(h, dtype=np.float32) + 0.5) / h
    lon = u * np.float32(2.0 * math.pi)
    lat = (v - 0.5) * np.float32(math.pi)

    cos_lat = np.cos(lat)[:, None]
    sin_lat = np.sin(lat)[:, None]
    cos_lon = np.cos(lon)[None, :]
    sin_lon = np.sin(lon)[None, :]

    sx = (cos_lat * cos_lon).astype(np.float32)
    sy = np.broadcast_to(sin_lat, (h, w)).astype(np.float32)
    sz = (cos_lat * sin_lon).astype(np.float32)
    abs_lat = np.abs(sy)
    return sx, sy, sz, abs_lat


def height_to_normal_map(height, strength=9.0):
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * np.float32(0.5 * strength)
    dy = np.zeros_like(height, dtype=np.float32)
    dy[1:-1, :] = (height[2:, :] - height[:-2, :]) * np.float32(0.5 * strength)
    dy[0, :] = (height[1, :] - height[0, :]) * np.float32(strength)
    dy[-1, :] = (height[-1, :] - height[-2, :]) * np.float32(strength)

    v = (np.arange(height.shape[0], dtype=np.float32) + 0.5) / height.shape[0]
    lat = (v - 0.5) * np.float32(math.pi)
    pole_fade = np.clip(np.cos(lat), 0.12, 1.0)[:, None]
    dx = dx * pole_fade

    nx = -dx
    ny = -dy
    nz = np.ones_like(height, dtype=np.float32)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)

    out = np.empty((height.shape[0], height.shape[1], 3), dtype=np.float32)
    out[..., 0] = nx * inv_len * 0.5 + 0.5
    out[..., 1] = ny * inv_len * 0.5 + 0.5
    out[..., 2] = nz * inv_len * 0.5 + 0.5
    return np.clip(out, 0.0, 1.0)


def save_png(filepath, arr, is_srgb=True):
    h, w, c = arr.shape
    if c == 3:
        rgba = np.empty((h, w, 4), dtype=np.float32)
        rgba[..., :3] = np.clip(arr, 0.0, 1.0)
        rgba[..., 3] = 1.0
    else:
        rgba = np.clip(arr, 0.0, 1.0).astype(np.float32)

    img = bpy.data.images.new(name="__tmp_save", width=w, height=h, alpha=(c == 4), float_buffer=False)
    img.colorspace_settings.name = 'sRGB' if is_srgb else 'Non-Color'
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = filepath
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


# ==============================================================================
# 2. 11 PHOTOREALISTIC BIOME TEXTURE PROFILES (REUSABLE ACROSS ANY MESH SHAPE!)
# ==============================================================================

PLANET_SPECS = [
    # idx, Name, Style, AtmoRGB, CloudOpacity
    (1,  "Terra Nova",             "temperate_earth",     (0.30, 0.66, 1.00), 0.52),
    (2,  "Oceania Prime",          "oceanic_coral",       (0.16, 0.88, 1.00), 0.58),
    (3,  "Aetherion",              "crystalline_nexus",   (0.36, 0.82, 1.00), 0.24),
    (4,  "Pyros IV",               "volcanic_inferno",    (1.00, 0.36, 0.10), 0.26),
    (5,  "Kharak Duna / Miragem",  "vitreous_desert",     (1.00, 0.72, 0.36), 0.16),
    (6,  "Khar-Dun (Cap. I)",      "khardun_rust_canyon", (0.92, 0.54, 0.28), 0.20),
    (7,  "Ferrum-IX (Cap. III)",   "forge_industrial",    (1.00, 0.52, 0.20), 0.28),
    (8,  "Selva de Vyr (Cap. VI)", "biolum_jungle",       (0.24, 0.92, 0.58), 0.60),
    (9,  "Fenda dos Destrocos",    "shattered_rift",      (0.58, 0.36, 1.00), 0.15),
    (10, "Santuario do Eclipse",   "umbral_eclipse",      (0.76, 0.54, 1.00), 0.12),
    (11, "Coracao de ANU",         "celestial_anu_core",  (1.00, 0.86, 0.48), 0.20),
]


def generate_planet_maps(index, style, sx, sy, sz, abs_lat):
    p1 = make_perm(1000 + index * 137)
    p2 = make_perm(5000 + index * 251)

    wx = sx + (fbm_3d(sx, sy, sz, p2, octaves=3, base_freq=2.2) - 0.5) * 0.42
    wy = sy + (fbm_3d(sx + 4.1, sy - 2.3, sz + 1.7, p2, octaves=3, base_freq=2.2) - 0.5) * 0.42
    wz = sz + (fbm_3d(sx - 3.2, sy + 5.4, sz - 1.9, p2, octaves=3, base_freq=2.2) - 0.5) * 0.42

    base = fbm_3d(wx, wy, wz, p1, octaves=6, base_freq=2.1, lacunarity=2.1, gain=0.52)
    ridges = ridged_3d(wx, wy, wz, p2, octaves=5, base_freq=3.4, lacunarity=2.15, gain=0.52)
    micro = fbm_3d(sx, sy, sz, p1, octaves=4, base_freq=18.0, lacunarity=2.1, gain=0.5)

    emissive = np.zeros((H, W, 3), dtype=np.float32)
    smoothness = np.full((H, W), 0.22, dtype=np.float32)
    normal_strength = 10.0

    if style == "temperate_earth":
        sea_level = 0.51
        elev = base * 0.78 + ridges * 0.22
        is_land = smoothstep(sea_level - 0.008, sea_level + 0.008, elev)
        depth = np.clip((sea_level - elev) / 0.28, 0.0, 1.0)
        alt = np.clip((elev - sea_level) / 0.34, 0.0, 1.0)

        ocean_col = mix_rgb(rgb(0.05, 0.36, 0.52), rgb(0.015, 0.10, 0.26), smoothstep(0.0, 0.45, depth))
        ocean_col = mix_rgb(ocean_col, rgb(0.008, 0.04, 0.14), smoothstep(0.45, 1.0, depth))

        moisture = fbm_3d(sx + 9.2, sy - 4.1, sz + 3.5, p2, octaves=4, base_freq=3.0)
        arid = smoothstep(0.45, 0.72, 1.0 - moisture) * (1.0 - smoothstep(0.32, 0.62, abs_lat))

        forest = mix_rgb(rgb(0.08, 0.24, 0.10), rgb(0.20, 0.38, 0.14), micro)
        desert = mix_rgb(rgb(0.64, 0.52, 0.33), rgb(0.78, 0.64, 0.42), micro)
        land_col = mix_rgb(forest, desert, arid)
        beach = smoothstep(0.06, 0.0, alt)
        land_col = mix_rgb(land_col, rgb(0.70, 0.64, 0.48), beach * 0.65)
        rock = mix_rgb(rgb(0.28, 0.25, 0.22), rgb(0.46, 0.43, 0.40), ridges)
        land_col = mix_rgb(land_col, rock, smoothstep(0.42, 0.72, alt))
        snow_peak = smoothstep(0.70, 0.88, alt + ridges * 0.18)
        land_col = mix_rgb(land_col, rgb(0.92, 0.95, 0.98), snow_peak)

        col = mix_rgb(ocean_col, land_col, is_land)
        ice = smoothstep(0.76, 0.87, abs_lat + (base - 0.5) * 0.16)
        col = mix_rgb(col, rgb(0.90, 0.94, 0.98), ice)

        smoothness = np.clip((1.0 - is_land) * 0.88 + is_land * 0.16 + ice * 0.40, 0.12, 0.92)
        height = is_land * (0.10 + alt * 0.65 + ridges * 0.28 + micro * 0.08)
        normal_strength = 11.5

        city_noise = ridged_3d(sx, sy, sz, p1, octaves=4, base_freq=22.0)
        city_mask = (
            smoothstep(0.01, 0.08, alt) * smoothstep(0.32, 0.10, alt)
            * (1.0 - ice) * (1.0 - arid * 0.7)
            * smoothstep(0.74, 0.92, city_noise)
        )
        emissive = mix_rgb(rgb(0.0, 0.0, 0.0), rgb(1.0, 0.78, 0.38), city_mask * 1.2)

    elif style == "oceanic_coral":
        sea_level = 0.66
        elev = base * 0.74 + ridges * 0.26
        is_island = smoothstep(sea_level - 0.012, sea_level + 0.012, elev)
        depth = np.clip((sea_level - elev) / 0.38, 0.0, 1.0)
        alt = np.clip((elev - sea_level) / 0.25, 0.0, 1.0)

        ocean_col = mix_rgb(rgb(0.06, 0.64, 0.70), rgb(0.02, 0.26, 0.48), smoothstep(0.0, 0.38, depth))
        ocean_col = mix_rgb(ocean_col, rgb(0.008, 0.07, 0.22), smoothstep(0.38, 0.95, depth))
        currents = smoothstep(0.55, 0.85, ridged_3d(wx, wy, wz, p1, octaves=3, base_freq=5.5))
        ocean_col = mix_rgb(ocean_col, rgb(0.10, 0.58, 0.70), currents * 0.24)

        island_col = mix_rgb(rgb(0.76, 0.72, 0.56), rgb(0.10, 0.36, 0.25), smoothstep(0.04, 0.28, alt))
        island_col = mix_rgb(island_col, rgb(0.24, 0.28, 0.32), smoothstep(0.55, 0.88, alt))
        col = mix_rgb(ocean_col, island_col, is_island)

        polar_ice = smoothstep(0.80, 0.91, abs_lat + (base - 0.5) * 0.14)
        col = mix_rgb(col, rgb(0.84, 0.95, 0.99), polar_ice)

        smoothness = np.clip((1.0 - is_island) * 0.92 + is_island * 0.20 + polar_ice * 0.35, 0.15, 0.96)
        height = is_island * (0.12 + alt * 0.72 + micro * 0.10) + (1.0 - is_island) * (currents * 0.025)
        normal_strength = 10.0

        reef_band = smoothstep(0.20, 0.03, depth) * (1.0 - is_island) * smoothstep(0.45, 0.80, micro)
        emissive = mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.08, 0.92, 1.00), reef_band * 1.2)

    elif style == "crystalline_nexus":
        facets = ridged_3d(sx, sy, sz, p1, octaves=5, base_freq=4.2, lacunarity=2.1, gain=0.54)
        plateaus = smoothstep(0.35, 0.68, base)
        col = mix_rgb(rgb(0.06, 0.16, 0.34), rgb(0.20, 0.50, 0.78), smoothstep(0.25, 0.65, facets))
        col = mix_rgb(col, rgb(0.76, 0.90, 0.98), smoothstep(0.58, 0.86, plateaus * 0.6 + facets * 0.4))
        col = mix_rgb(col, rgb(0.88, 0.96, 1.00), smoothstep(0.75, 0.92, abs_lat))

        vein_a = smoothstep(0.84, 0.96, ridged_3d(wx, wy, wz, p2, octaves=4, base_freq=6.5))
        vein_b = smoothstep(0.88, 0.98, ridged_3d(sx * 1.3, sy * 1.3, sz * 1.3, p1, octaves=3, base_freq=10.0))
        col = mix_rgb(col, rgb(0.35, 0.92, 1.00), vein_a * 0.55)

        smoothness = np.clip(0.58 + facets * 0.34, 0.35, 0.94)
        height = facets * 0.62 + plateaus * 0.25 + micro * 0.14
        normal_strength = 13.5

        emissive = (
            mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.18, 0.88, 1.00), vein_a * 1.35)
            + mix_rgb(rgb(0.0, 0.0, 0.0), rgb(1.00, 0.82, 0.35), vein_b * 1.10)
        )

    elif style == "volcanic_inferno":
        cracks_major = smoothstep(0.84, 0.95, ridged_3d(wx, wy, wz, p2, octaves=5, base_freq=3.6, lacunarity=2.15, gain=0.54))
        cracks_fine = smoothstep(0.88, 0.97, ridged_3d(sx, sy, sz, p1, octaves=4, base_freq=10.5))
        caldera = smoothstep(0.24, 0.16, base)
        magma_mask = np.clip(cracks_major * 0.95 + cracks_fine * 0.55 + caldera * 0.75, 0.0, 1.0)

        crust = mix_rgb(rgb(0.06, 0.05, 0.055), rgb(0.24, 0.17, 0.14), smoothstep(0.22, 0.78, base * 0.6 + micro * 0.4))
        crust = mix_rgb(crust, rgb(0.42, 0.19, 0.10), smoothstep(0.55, 0.88, ridges) * 0.65)
        lava_col = mix_rgb(rgb(0.85, 0.14, 0.02), rgb(1.00, 0.62, 0.10), smoothstep(0.35, 0.95, magma_mask))
        col = mix_rgb(crust, lava_col, magma_mask)

        smoothness = np.clip(0.16 + magma_mask * 0.58 + (1.0 - base) * 0.14, 0.10, 0.78)
        craters = crater_field_3d(sx, sy, sz, seed=404, count=34, min_r=0.04, max_r=0.18)
        height = (1.0 - magma_mask * 0.85) * (0.48 + ridges * 0.42 + micro * 0.14) + craters * 0.45
        normal_strength = 14.5

        emissive = mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.95, 0.18, 0.02), smoothstep(0.25, 0.72, magma_mask) * 1.15)
        emissive += mix_rgb(rgb(0.0, 0.0, 0.0), rgb(1.00, 0.68, 0.14), smoothstep(0.75, 0.98, magma_mask) * 1.10)

    elif style == "vitreous_desert":
        wind = fbm_3d(sx * 1.2, sy * 4.5 + base * 0.8, sz * 1.2, p1, octaves=5, base_freq=3.8)
        craters = crater_field_3d(sx, sy, sz, seed=505, count=36, min_r=0.04, max_r=0.20)

        col = mix_rgb(rgb(0.66, 0.42, 0.20), rgb(0.84, 0.65, 0.36), smoothstep(0.25, 0.78, wind))
        col = mix_rgb(col, rgb(0.48, 0.27, 0.16), smoothstep(0.55, 0.85, ridges) * 0.75)
        glass_mask = smoothstep(0.36, 0.22, base) * (1.0 - smoothstep(0.60, 0.85, abs_lat))
        col = mix_rgb(col, rgb(0.34, 0.26, 0.44), glass_mask * 0.82)
        col = mix_rgb(col, rgb(0.84, 0.80, 0.74), smoothstep(0.82, 0.94, abs_lat) * 0.65)

        smoothness = np.clip(0.15 + glass_mask * 0.75, 0.12, 0.90)
        height = wind * 0.38 + ridges * 0.36 + micro * 0.12 + craters * 0.48
        normal_strength = 12.0

        mirage_vein = glass_mask * smoothstep(0.76, 0.94, ridged_3d(sx, sy, sz, p2, octaves=3, base_freq=11.0))
        emissive = mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.95, 0.66, 0.98), mirage_vein * 1.0)

    elif style == "khardun_rust_canyon":
        craters = crater_field_3d(sx, sy, sz, seed=606, count=52, min_r=0.035, max_r=0.22)
        canyon_mask = smoothstep(0.74, 0.90, ridged_3d(wx, wy, wz, p2, octaves=4, base_freq=3.0))

        col = mix_rgb(rgb(0.36, 0.15, 0.08), rgb(0.68, 0.36, 0.19), smoothstep(0.25, 0.72, base))
        col = mix_rgb(col, rgb(0.80, 0.52, 0.30), smoothstep(0.55, 0.85, micro * 0.5 + base * 0.5) * 0.65)
        col = mix_rgb(col, rgb(0.26, 0.22, 0.21), smoothstep(0.55, 0.82, ridges) * 0.60)
        col = mix_rgb(col, rgb(0.15, 0.09, 0.08), canyon_mask * 0.70)
        frost = smoothstep(0.84, 0.95, abs_lat + (base - 0.5) * 0.12)
        col = mix_rgb(col, rgb(0.85, 0.78, 0.72), frost * 0.72)

        crystal_vein = canyon_mask * smoothstep(0.72, 0.92, ridged_3d(sx, sy, sz, p1, octaves=3, base_freq=14.0))
        col = mix_rgb(col, rgb(0.22, 0.85, 0.98), crystal_vein * 0.65)

        smoothness = np.clip(0.16 + crystal_vein * 0.65 + frost * 0.25, 0.12, 0.85)
        height = base * 0.42 + ridges * 0.34 - canyon_mask * 0.35 + craters * 0.55 + micro * 0.12
        normal_strength = 14.5

        emissive = mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.18, 0.85, 1.00), crystal_vein * 1.30)

    elif style == "forge_industrial":
        craters = crater_field_3d(sx, sy, sz, seed=707, count=30, min_r=0.04, max_r=0.16)
        col = mix_rgb(rgb(0.11, 0.12, 0.15), rgb(0.28, 0.30, 0.34), smoothstep(0.30, 0.72, base * 0.6 + ridges * 0.4))
        col = mix_rgb(col, rgb(0.40, 0.22, 0.15), smoothstep(0.55, 0.85, micro) * 0.45)

        trench = smoothstep(0.80, 0.94, ridged_3d(wx, wy, wz, p1, octaves=4, base_freq=5.2))
        smelter_grid = smoothstep(0.76, 0.92, ridged_3d(sx, sy, sz, p2, octaves=3, base_freq=20.0)) * smoothstep(0.38, 0.65, base)
        col = mix_rgb(col, rgb(0.90, 0.38, 0.08), np.clip(trench * 0.7 + smelter_grid * 0.5, 0.0, 1.0))

        smoothness = np.clip(0.40 + (1.0 - micro) * 0.28, 0.25, 0.76)
        height = base * 0.38 + ridges * 0.40 - trench * 0.25 + craters * 0.35 + micro * 0.15
        normal_strength = 14.0

        emissive = (
            mix_rgb(rgb(0.0, 0.0, 0.0), rgb(1.00, 0.42, 0.06), trench * 1.45)
            + mix_rgb(rgb(0.0, 0.0, 0.0), rgb(1.00, 0.68, 0.20), smelter_grid * 1.15)
        )

    elif style == "biolum_jungle":
        sea_level = 0.42
        elev = base * 0.80 + ridges * 0.20
        is_land = smoothstep(sea_level - 0.015, sea_level + 0.015, elev)

        swamp_water = mix_rgb(rgb(0.04, 0.26, 0.24), rgb(0.02, 0.13, 0.15), smoothstep(0.0, 0.35, sea_level - elev))
        land_col = mix_rgb(rgb(0.04, 0.24, 0.12), rgb(0.12, 0.44, 0.22), smoothstep(0.25, 0.72, micro * 0.6 + base * 0.4))
        land_col = mix_rgb(land_col, rgb(0.30, 0.54, 0.20), smoothstep(0.58, 0.86, ridges) * 0.65)
        col = mix_rgb(swamp_water, land_col, is_land)

        spore_river = is_land * smoothstep(0.80, 0.94, ridged_3d(wx, wy, wz, p2, octaves=4, base_freq=6.2))
        col = mix_rgb(col, rgb(0.32, 0.96, 0.62), spore_river * 0.55)

        smoothness = np.clip((1.0 - is_land) * 0.82 + is_land * 0.22, 0.16, 0.86)
        height = is_land * (0.14 + (elev - sea_level) * 0.70 + ridges * 0.26 + micro * 0.16)
        normal_strength = 12.0

        emissive = mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.22, 1.00, 0.56), spore_river * 1.25)

    elif style == "shattered_rift":
        craters = crater_field_3d(sx, sy, sz, seed=909, count=48, min_r=0.04, max_r=0.22)
        rift_major = smoothstep(0.76, 0.92, ridged_3d(wx, wy, wz, p2, octaves=5, base_freq=3.3))
        rift_minor = smoothstep(0.84, 0.96, ridged_3d(sx, sy, sz, p1, octaves=4, base_freq=9.0))
        rift = np.clip(rift_major + rift_minor * 0.55, 0.0, 1.0)

        col = mix_rgb(rgb(0.06, 0.06, 0.10), rgb(0.18, 0.16, 0.27), smoothstep(0.22, 0.72, base))
        col = mix_rgb(col, rgb(0.36, 0.35, 0.45), smoothstep(0.60, 0.88, ridges) * 0.55)
        col = mix_rgb(col, rgb(0.58, 0.34, 1.00), rift * 0.85)

        smoothness = np.clip(0.24 + rift * 0.65 + (1.0 - base) * 0.18, 0.15, 0.90)
        height = (1.0 - rift_major * 0.85) * (0.42 + ridges * 0.42 + micro * 0.14) + craters * 0.45
        normal_strength = 14.5

        emissive = (
            mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.56, 0.22, 1.00), smoothstep(0.15, 0.75, rift) * 1.50)
            + mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.40, 0.86, 1.00), smoothstep(0.72, 0.98, rift) * 1.60)
        )

    elif style == "umbral_eclipse":
        craters = crater_field_3d(sx, sy, sz, seed=1010, count=40, min_r=0.04, max_r=0.19)
        col = mix_rgb(rgb(0.045, 0.048, 0.078), rgb(0.13, 0.13, 0.21), smoothstep(0.24, 0.74, base))
        col = mix_rgb(col, rgb(0.32, 0.31, 0.42), smoothstep(0.58, 0.88, ridges) * 0.65)

        sigil_vein = smoothstep(0.84, 0.95, ridged_3d(wx, wy, wz, p1, octaves=4, base_freq=5.5))
        eq_band = np.exp(-((sy * 6.5) ** 2)) * smoothstep(0.68, 0.88, ridged_3d(sx, sy, sz, p2, octaves=3, base_freq=14.0))
        gold_glow = np.clip(sigil_vein * 0.75 + eq_band * 1.0, 0.0, 1.0)
        col = mix_rgb(col, rgb(0.84, 0.66, 0.30), gold_glow * 0.62)

        smoothness = np.clip(0.32 + gold_glow * 0.55 + ridges * 0.15, 0.20, 0.88)
        height = base * 0.36 + ridges * 0.44 + craters * 0.42 + micro * 0.12
        normal_strength = 13.5

        emissive = (
            mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.62, 0.32, 1.00), sigil_vein * 1.15)
            + mix_rgb(rgb(0.0, 0.0, 0.0), rgb(1.00, 0.80, 0.32), eq_band * 1.55)
        )

    else:
        col = mix_rgb(rgb(0.46, 0.44, 0.48), rgb(0.78, 0.76, 0.72), smoothstep(0.22, 0.75, base * 0.65 + micro * 0.35))
        col = mix_rgb(col, rgb(0.88, 0.72, 0.36), smoothstep(0.62, 0.86, ridges) * 0.72)

        core_fracture = smoothstep(0.74, 0.91, ridged_3d(wx, wy, wz, p2, octaves=5, base_freq=3.6))
        fine_fracture = smoothstep(0.85, 0.96, ridged_3d(sx, sy, sz, p1, octaves=4, base_freq=10.5))
        radiant = np.clip(core_fracture + fine_fracture * 0.55, 0.0, 1.0)
        col = mix_rgb(col, rgb(1.00, 0.92, 0.64), radiant * 0.85)

        smoothness = np.clip(0.50 + ridges * 0.26 + radiant * 0.22, 0.32, 0.94)
        height = (1.0 - core_fracture * 0.78) * (0.48 + ridges * 0.38 + micro * 0.12)
        normal_strength = 14.0

        emissive = (
            mix_rgb(rgb(0.0, 0.0, 0.0), rgb(1.00, 0.78, 0.26), smoothstep(0.18, 0.70, radiant) * 1.55)
            + mix_rgb(rgb(0.0, 0.0, 0.0), rgb(0.55, 0.96, 1.00), smoothstep(0.72, 0.98, radiant) * 1.75)
        )

    albedo_rgba = np.empty((H, W, 4), dtype=np.float32)
    albedo_rgba[..., :3] = np.clip(col, 0.0, 1.0)
    albedo_rgba[..., 3] = np.clip(smoothness, 0.05, 0.98)

    normal_rgb = height_to_normal_map(height, strength=normal_strength)
    emissive_rgb = np.clip(emissive, 0.0, 1.0)
    return albedo_rgba, normal_rgb, emissive_rgb


def generate_cloud_layer(sx, sy, sz):
    p1 = make_perm(9901)
    p2 = make_perm(9973)

    shear = np.sin(sy * np.float32(5.2)) * np.float32(0.35)
    cos_s = np.cos(shear)
    sin_s = np.sin(shear)
    rx = sx * cos_s - sz * sin_s
    rz = sx * sin_s + sz * cos_s

    w1 = fbm_3d(rx, sy, rz, p1, octaves=4, base_freq=2.6) - 0.5
    w2 = fbm_3d(rx + 6.3, sy - 3.1, rz + 2.4, p2, octaves=4, base_freq=2.6) - 0.5

    wx = rx + w1 * 0.78
    wy = sy + w2 * 0.42
    wz = rz - w1 * 0.65

    macro = fbm_3d(wx, wy, wz, p1, octaves=6, base_freq=2.8, lacunarity=2.12, gain=0.55)
    wisps = ridged_3d(wx, wy, wz, p2, octaves=5, base_freq=5.4, lacunarity=2.15, gain=0.52)

    density = smoothstep(0.44, 0.76, macro * 0.72 + wisps * 0.34)
    density = density * (1.0 - smoothstep(0.92, 1.0, np.abs(sy)) * 0.45)

    out = np.empty((H, W, 4), dtype=np.float32)
    bright = 0.88 + 0.12 * smoothstep(0.3, 0.9, wisps)
    out[..., 0] = bright
    out[..., 1] = bright * 0.995
    out[..., 2] = np.minimum(1.0, bright * 1.01)
    out[..., 3] = np.clip(density, 0.0, 1.0)
    return out


# ==============================================================================
# 3. RENDER VISUAL PROOF ON THE USER'S ACTUAL ORIGINAL planet_1..11.fbx MESHES!
# ==============================================================================

def import_original_planet_mesh(index, loc, target_radius=1.18):
    fbx_path = os.path.join(ORIG_FBX_DIR, f"planet_{index}.fbx")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    imported = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    if not imported:
        return None
    obj = imported[0]
    for p in obj.data.polygons:
        p.use_smooth = True
    # Normalize scale so every original shape displays clearly in the showcase grid
    max_dim = max(obj.dimensions.x, obj.dimensions.y, obj.dimensions.z, 0.001)
    scale = (target_radius * 2.0) / max_dim
    obj.scale = (scale, scale, scale)
    obj.location = loc
    obj.rotation_euler = Euler((math.radians(18), math.radians(-16), math.radians(index * 24)), 'XYZ')
    return obj


def build_realistic_objectspace_material(index, atmo_col, cloud_opacity, tint=(1.0, 1.0, 1.0)):
    """Projects our 2K PBR maps using Object-Space Sphere projection (ignores broken low-poly Atlas UVs!)."""
    albedo_path = os.path.join(OUT_TEX_DIR, f"planet_{index}_albedo.png")
    normal_path = os.path.join(OUT_TEX_DIR, f"planet_{index}_normal.png")
    emissive_path = os.path.join(OUT_TEX_DIR, f"planet_{index}_emissive.png")
    cloud_path = os.path.join(OUT_TEX_DIR, "planet_clouds_realistic.png")

    mat = bpy.data.materials.new(name=f"RealisticObjMat_{index}")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")

    tex_coord = nt.nodes.new("ShaderNodeTexCoord")

    # Equirectangular / Spherical mapping from Object coordinates (identical to our Unity Shader!)
    tex_alb = nt.nodes.new("ShaderNodeTexEnvironment")
    tex_alb.image = bpy.data.images.load(albedo_path, check_existing=True)

    tex_em = nt.nodes.new("ShaderNodeTexEnvironment")
    tex_em.image = bpy.data.images.load(emissive_path, check_existing=True)

    # Box-blended Bump/Detail from Object-space normal texture for crisp micro-relief on ANY shape!
    tex_nrm_bump = nt.nodes.new("ShaderNodeTexImage")
    tex_nrm_bump.image = bpy.data.images.load(normal_path, check_existing=True)
    tex_nrm_bump.image.colorspace_settings.name = 'Non-Color'
    tex_nrm_bump.projection = 'BOX'
    tex_nrm_bump.projection_blend = 0.25

    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.55
    bump.inputs["Distance"].default_value = 0.06

    # Optional cloud blend directly on surface
    tex_cloud = nt.nodes.new("ShaderNodeTexEnvironment")
    tex_cloud.image = bpy.data.images.load(cloud_path, check_existing=True)

    cloud_mul = nt.nodes.new("ShaderNodeMath")
    cloud_mul.operation = 'MULTIPLY'
    cloud_mul.inputs[1].default_value = cloud_opacity * 0.65

    tint_mix = nt.nodes.new("ShaderNodeMixRGB")
    tint_mix.blend_type = 'MULTIPLY'
    tint_mix.inputs["Fac"].default_value = 1.0
    tint_mix.inputs[2].default_value = (tint[0], tint[1], tint[2], 1.0)

    alb_cloud_mix = nt.nodes.new("ShaderNodeMixRGB")
    alb_cloud_mix.blend_type = 'MIX'
    alb_cloud_mix.inputs[2].default_value = (0.94, 0.97, 1.0, 1.0)

    # Atmospheric Fresnel rim
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.24
    pow_node = nt.nodes.new("ShaderNodeMath")
    pow_node.operation = 'POWER'
    pow_node.inputs[1].default_value = 2.6

    atmo_rgb = nt.nodes.new("ShaderNodeRGB")
    atmo_rgb.outputs[0].default_value = (atmo_col[0], atmo_col[1], atmo_col[2], 1.0)
    atmo_mul = nt.nodes.new("ShaderNodeMixRGB")
    atmo_mul.blend_type = 'MULTIPLY'
    atmo_mul.inputs["Fac"].default_value = 1.0

    em_add = nt.nodes.new("ShaderNodeMixRGB")
    em_add.blend_type = 'ADD'
    em_add.inputs["Fac"].default_value = 1.0

    nt.links.new(tex_coord.outputs["Object"], tex_alb.inputs["Vector"])
    nt.links.new(tex_coord.outputs["Object"], tex_em.inputs["Vector"])
    nt.links.new(tex_coord.outputs["Object"], tex_cloud.inputs["Vector"])
    nt.links.new(tex_coord.outputs["Object"], tex_nrm_bump.inputs["Vector"])

    nt.links.new(tex_alb.outputs["Color"], tint_mix.inputs[1])
    nt.links.new(tex_cloud.outputs["Color"], cloud_mul.inputs[0])
    nt.links.new(cloud_mul.outputs["Value"], alb_cloud_mix.inputs["Fac"])
    nt.links.new(tint_mix.outputs["Color"], alb_cloud_mix.inputs[1])
    nt.links.new(alb_cloud_mix.outputs["Color"], bsdf.inputs["Base Color"])

    bsdf.inputs["Roughness"].default_value = 0.42
    bsdf.inputs["Specular"].default_value = 0.60

    nt.links.new(tex_nrm_bump.outputs["Color"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    nt.links.new(lw.outputs["Facing"], pow_node.inputs[0])
    nt.links.new(atmo_rgb.outputs[0], atmo_mul.inputs[1])
    nt.links.new(pow_node.outputs["Value"], atmo_mul.inputs[2])
    nt.links.new(tex_em.outputs["Color"], em_add.inputs[1])
    nt.links.new(atmo_mul.outputs["Color"], em_add.inputs[2])
    nt.links.new(em_add.outputs["Color"], bsdf.inputs["Emission"])
    bsdf.inputs["Emission Strength"].default_value = 1.35

    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def build_old_clay_material(index):
    old_tex = os.path.join(BACKUP_TEX_DIR, f"planet_{index}_tex.png")
    mat = bpy.data.materials.new(name=f"OldClayMat_{index}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(old_tex, check_existing=True)
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.68
    return mat


def setup_space_scene(res_x, res_y, ortho_scale):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.85
    scene.eevee.bloom_intensity = 0.08
    scene.eevee.taa_render_samples = 32
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.image_settings.file_format = 'PNG'
    scene.view_settings.view_transform = 'Filmic'
    scene.view_settings.look = 'High Contrast'

    world = bpy.data.worlds.new("SpaceWorld")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes.get("Background").inputs["Color"].default_value = (0.004, 0.006, 0.015, 1.0)

    sun_data = bpy.data.lights.new("SunKey", type='SUN')
    sun_data.energy = 4.5
    sun_data.color = (1.0, 0.96, 0.90)
    sun_obj = bpy.data.objects.new("SunKey", sun_data)
    bpy.context.collection.objects.link(sun_obj)
    sun_obj.rotation_euler = Euler((math.radians(30), math.radians(-18), math.radians(-52)), 'XYZ')

    rim_data = bpy.data.lights.new("GalaxyFill", type='SUN')
    rim_data.energy = 0.25
    rim_data.color = (0.38, 0.55, 0.98)
    rim_obj = bpy.data.objects.new("GalaxyFill", rim_data)
    bpy.context.collection.objects.link(rim_obj)
    rim_obj.rotation_euler = Euler((math.radians(-20), math.radians(15), math.radians(128)), 'XYZ')

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = ortho_scale
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    cam_obj.location = (0.0, -14.0, 0.0)
    cam_obj.rotation_euler = Euler((math.radians(90), 0.0, 0.0), 'XYZ')
    scene.camera = cam_obj
    return scene


def render_previews_on_original_meshes():
    # 1) All 11 ORIGINAL FBX meshes dressed with the new 2K PBR textures!
    scene = setup_space_scene(1920, 1080, ortho_scale=17.2)
    positions = [
        (-5.8, 0.0,  3.1), (-1.9, 0.0,  3.1), (1.9, 0.0,  3.1), (5.8, 0.0,  3.1),
        (-5.8, 0.0,  0.0), (-1.9, 0.0,  0.0), (1.9, 0.0,  0.0), (5.8, 0.0,  0.0),
        (-4.2, 0.0, -3.2), ( 0.0, 0.0, -3.2), (4.2, 0.0, -3.2),
    ]
    for i, spec in enumerate(PLANET_SPECS):
        p_idx, p_name, p_style, atmo_col, cloud_op = spec
        obj = import_original_planet_mesh(p_idx, positions[i], target_radius=1.35)
        if obj is None:
            continue
        mat = build_realistic_objectspace_material(p_idx, atmo_col, cloud_op)
        obj.data.materials.clear()
        obj.data.materials.append(mat)

    out_all = os.path.join(ARTIFACT_DIR, "realistic_11_planets_on_original_meshes.png")
    scene.render.filepath = out_all
    bpy.ops.render.render(write_still=True)
    print(f"[PREVIEW] Rendered ALL 11 original meshes with 2K PBR -> {out_all}")

    # 2) BEFORE (Top Row: 6KB massinha) vs AFTER (Bottom Row: 2K PBR on SAME original shapes!)
    scene = setup_space_scene(1600, 900, ortho_scale=12.2)
    sample_indices = [1, 4, 6, 9]
    xs = [-4.2, -1.4, 1.4, 4.2]
    for col_i, p_idx in enumerate(sample_indices):
        spec = PLANET_SPECS[p_idx - 1]
        _, _, _, atmo_col, cloud_op = spec

        # Top: OLD clay texture on original FBX
        old_obj = import_original_planet_mesh(p_idx, (xs[col_i], 0.0, 1.85), target_radius=1.22)
        if old_obj:
            old_obj.data.materials.clear()
            old_obj.data.materials.append(build_old_clay_material(p_idx))

        # Bottom: NEW 2K PBR texture on exact SAME original FBX!
        new_obj = import_original_planet_mesh(p_idx, (xs[col_i], 0.0, -1.85), target_radius=1.22)
        if new_obj:
            new_obj.data.materials.clear()
            new_obj.data.materials.append(build_realistic_objectspace_material(p_idx, atmo_col, cloud_op))

    out_cmp = os.path.join(ARTIFACT_DIR, "planets_before_vs_after_original_meshes.png")
    scene.render.filepath = out_cmp
    bpy.ops.render.render(write_still=True)
    print(f"[PREVIEW] Rendered BEFORE vs AFTER on original meshes -> {out_cmp}")


def main():
    t0 = time.time()
    print(f"[PLANET TEXTURES ONLY] Building 3D spherical grid ({W}x{H})... Original FBXs untouched!")
    sx, sy, sz, abs_lat = make_sphere_grid(W, H)

    print("[PLANET TEXTURES] Generating 2K realistic clouds...")
    clouds = generate_cloud_layer(sx, sy, sz)
    save_png(os.path.join(OUT_TEX_DIR, "planet_clouds_realistic.png"), clouds, is_srgb=True)

    for spec in PLANET_SPECS:
        p_idx, p_name, p_style, *_ = spec
        tp = time.time()
        print(f"[PLANET TEXTURES] ({p_idx}/11) Synthesizing 2K PBR maps for {p_name} [{p_style}]...")
        albedo_rgba, normal_rgb, emissive_rgb = generate_planet_maps(p_idx, p_style, sx, sy, sz, abs_lat)

        save_png(os.path.join(OUT_TEX_DIR, f"planet_{p_idx}_albedo.png"), albedo_rgba, is_srgb=True)
        save_png(os.path.join(OUT_TEX_DIR, f"planet_{p_idx}_tex.png"), albedo_rgba, is_srgb=True)
        save_png(os.path.join(OUT_TEX_DIR, f"planet_{p_idx}_normal.png"), normal_rgb, is_srgb=False)
        save_png(os.path.join(OUT_TEX_DIR, f"planet_{p_idx}_emissive.png"), emissive_rgb, is_srgb=True)
        print(f"    -> Saved planet_{p_idx}_(albedo/tex/normal/emissive).png in {time.time() - tp:.1f}s")

    print("[PLANET TEXTURES] Rendering Blender previews directly on the user's ORIGINAL FBX meshes...")
    render_previews_on_original_meshes()
    print(f"[PLANET TEXTURES] COMPLETED IN {time.time() - t0:.1f}s! Zero FBXs modified!")


if __name__ == "__main__":
    main()
