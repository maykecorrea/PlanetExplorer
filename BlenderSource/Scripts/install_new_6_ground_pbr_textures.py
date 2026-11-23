import glob
import os
import bpy
import numpy as np

# ==============================================================================
# PLANET DISCOVER — INSTALADOR OFICIAL DAS 6 NOVAS TEXTURAS PBR SEAMLESS DO CHÃO
# Fonte: D:\Planet Discover\BlenderSource\TEXTURA\textura nova
# Destino: D:\Planet Discover\Game\Assets\Resources\Textures\PBR
# Gera Albedo 1024x1024 (.jpg) + Tangent-Space Normal Map Seamless 512x512 (_normal.png)
# ==============================================================================

PROJECT_ROOT = r"d:\Planet Discover"
SRC_DIR = os.path.join(PROJECT_ROOT, "BlenderSource", "TEXTURA", "textura nova")
UNITY_PBR_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Textures", "PBR")
os.makedirs(UNITY_PBR_DIR, exist_ok=True)

# Mapeamento de cada textura nova para seu ID oficial do Grupo F + aliases do motor PBR da Unity/Blender
TEXTURE_MAPPING = [
    (
        "*Planetary_citadel_plaza_flooring*",
        [
            "ground_pbr_01_sovereign_plaza",
            "ground_plaza",
            "mat_concrete",
        ],
        2.8,
    ),
    (
        "*Moss_and_clover_ground_texture*",
        [
            "ground_pbr_02_bioluminescent_meadow",
            "ground_grass",
        ],
        2.4,
    ),
    (
        "*Basalt_bedrock_with_crystal_seams*",
        [
            "ground_pbr_03_crystal_vein_bedrock",
            "ground_rock",
            "mat_basalt_ore",
        ],
        3.2,
    ),
    (
        "*Exotic_planetary_desert_floor*",
        [
            "ground_pbr_04_quartz_singing_sand",
            "ground_sand",
        ],
        2.2,
    ),
    (
        "*Energy_conduit_roadway_top_view*",
        [
            "ground_pbr_05_collector_grav_road",
            "ground_asphalt",
        ],
        2.8,
    ),
    (
        "*Travertine_stone_basins_underwater*",
        [
            "ground_pbr_06_liquid_aether_shallows",
            "ground_water",
        ],
        2.0,
    ),
]


def generate_albedo_and_normal(src_path, out_stems, size_albedo=1024, size_normal=512, normal_strength=2.5):
    img = bpy.data.images.load(src_path, check_existing=False)
    img.scale(size_albedo, size_albedo)

    scene = bpy.context.scene
    scene.render.image_settings.file_format = "JPEG"
    scene.render.image_settings.quality = 92

    for stem in out_stems:
        out_albedo = os.path.join(UNITY_PBR_DIR, f"{stem}.jpg")
        img.save_render(out_albedo, scene=scene)
        print(f"[NEW_PBR_ALBEDO] {stem}.jpg ({size_albedo}x{size_albedo}) <- {os.path.basename(src_path)}")

    # Gera Normal Map tangente 100% seamless com filtro Sobel circular (np.roll)
    img.scale(size_normal, size_normal)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape((h, w, 4))
    lum = 0.299 * px[:, :, 0] + 0.587 * px[:, :, 1] + 0.114 * px[:, :, 2]

    tl = np.roll(np.roll(lum,  1, axis=0),  1, axis=1)
    tc = np.roll(lum,          1, axis=0)
    tr = np.roll(np.roll(lum,  1, axis=0), -1, axis=1)
    ml = np.roll(lum,          1, axis=1)
    mr = np.roll(lum,         -1, axis=1)
    bl = np.roll(np.roll(lum, -1, axis=0),  1, axis=1)
    bc = np.roll(lum,         -1, axis=0)
    br = np.roll(np.roll(lum, -1, axis=0), -1, axis=1)

    dx = (tr + 2.0 * mr + br) - (tl + 2.0 * ml + bl)
    dy = (bl + 2.0 * bc + br) - (tl + 2.0 * tc + tr)

    nx = -dx * normal_strength
    ny = -dy * normal_strength
    nz = np.ones_like(nx)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nx = (nx * inv_len) * 0.5 + 0.5
    ny = (ny * inv_len) * 0.5 + 0.5
    nz = (nz * inv_len) * 0.5 + 0.5

    n_rgba = np.ones((h, w, 4), dtype=np.float32)
    n_rgba[:, :, 0] = np.clip(nx, 0.0, 1.0)
    n_rgba[:, :, 1] = np.clip(ny, 0.0, 1.0)
    n_rgba[:, :, 2] = np.clip(nz, 0.0, 1.0)

    n_img = bpy.data.images.new("temp_normal", width=w, height=h, alpha=False)
    n_img.colorspace_settings.name = "Non-Color"
    n_img.pixels[:] = n_rgba.ravel()

    for stem in out_stems:
        out_normal = os.path.join(UNITY_PBR_DIR, f"{stem}_normal.png")
        n_img.filepath_raw = out_normal
        n_img.file_format = "PNG"
        n_img.save()
        print(f"[NEW_PBR_NORMAL] {stem}_normal.png ({w}x{h})")

    bpy.data.images.remove(n_img)
    bpy.data.images.remove(img)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    processed = 0
    for pattern, stems, strength in TEXTURE_MAPPING:
        matches = glob.glob(os.path.join(SRC_DIR, pattern))
        if not matches:
            raise FileNotFoundError(f"Textura nao encontrada em {SRC_DIR} para padrao {pattern}")
        generate_albedo_and_normal(matches[0], stems, size_albedo=1024, size_normal=512, normal_strength=strength)
        processed += 1
    print(f"[INSTALL_6_GROUND_PBR] Concluido com sucesso: {processed}/6 conjuntos de texturas instalados!")


if __name__ == "__main__":
    main()
