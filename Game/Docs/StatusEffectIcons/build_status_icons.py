#!/usr/bin/env python3
"""Gera Resources/Textures/UI/StatusEffects/fx_<status>.png (+ .meta) a partir das artes do Mayke.

Fontes (repo): BlenderSource/icones DEBUFF/extracted/*.jpg  e  BlenderSource/ICONESEFEITO BUFF -DEBUFF/*.jpg
Pipeline por arte (1024 jpg -> 128 png RGBA):
  1. fundo = cor das bordas (preto de jpg ou cinza liso 206); flood-fill a partir das bordas = fundo conectado.
  2. franja externa: fundo preto vira alpha = max(rgb)/80 com cor des-premultiplicada (compoe EXATO sobre preto);
     fundo cinza vira alpha por distancia ao cinza (corte limpo, 1px erodido).
  3. recorta no bbox do conteudo, escala para o circulo envolvente caber em 94% do circulo inscrito (nada e cortado
     pelo disco do shader), reamostra em espaco premultiplicado (sem halo) para 128x128.
Uso: python3 build_status_icons.py <repo_root>
"""
import sys, os, glob, uuid, hashlib
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

SIZE = 128
SUPER = 512  # trabalho em 512 antes do downsample final

# status (nome minusculo do enum) -> (substring da arte-fonte, pasta 'D'=icones DEBUFF/extracted, 'B'=ICONESEFEITO)
MAP = {
    # --- debuffs com arte dedicada (pasta icones DEBUFF) ---
    'poison':     ('Poison_biohazard', 'D'),
    'slow':       ('Hourglass_slowed', 'D'),
    'stop':       ('Frozen_clockwork', 'D'),
    'immobilize': ('Immobilized_boot', 'D'),
    'disable':    ('Cyber_gauntlet', 'D'),
    'sleep':      ('Crescent_mask', 'D'),
    'blind':      ('Cyber_visor', 'D'),
    'silence':    ('Silence_status', 'D'),
    'petrify':    ('Petrify_status', 'D'),
    'confuse':    ('Cyber-cranial', 'D'),
    'berserk':    ('Berserk_neural', 'D'),
    'charm':      ('Neural_charm', 'D'),
    'doom':       ('Mechanical_skull', 'D'),
    'toad':       ('Toad_crystal', 'D'),
    'undead':     ('Necro-virus', 'D'),
    'atheist':    ('Arcane_crystal_eye', 'D'),
    # --- debuffs sem arte dedicada -> pasta BUFF-DEBUFF (brilhantes) ---
    'burn':       ('solar_plasma_flame', 'B'),
    'stun':       ('Cosmic_vortex', 'B'),
    'pressagio':  ('cosmic_skull', 'B'),
    # --- buffs ---
    'protect':    ('war-helm_crest_b27a69ab', 'B'),
    'shield':     ('sci-fi_vocal_rune', 'B'),
    'shell':      ('Shattered_arcane_star', 'B'),
    'haste':      ('Electric_shock_burst', 'B'),
    'regen':      ('crystalline_heart', 'B'),
    'reraise':    ('skull_rising_from_chalice', 'B'),
    'reflect':    ('quantum_clock', 'B'),
    'float':      ('crescent_moon', 'B'),
    'invisible':  ('cosmic_crystal_mask', 'B'),
    'faith':      ('celestial_eye', 'B'),
    # --- reservas (sem status ainda): ficam prontas para novos efeitos ---
    'spare_hourglass':   ('cosmic_hourglass', 'B'),
    'spare_gravitylock': ('cosmic_gravity_lock', 'B'),
    'spare_frog':        ('war-helm_crest_2a032f0d', 'B'),
    'spare_toxicskull':  ('toxic_skull', 'B'),
    'spare_energysword': ('energy_sword', 'B'),
}

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 1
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
  maxTextureSize: 128
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 80
  spriteMode: 0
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
  textureType: 0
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
    maxTextureSize: 128
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 80
    crunchedCompression: 1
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
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def find_source(root, key, folder):
    base = os.path.join(root, 'BlenderSource', 'icones DEBUFF', 'extracted') if folder == 'D' \
        else os.path.join(root, 'BlenderSource', 'ICONESEFEITO BUFF -DEBUFF')
    hits = [f for f in glob.glob(os.path.join(base, '*.jpg')) if key.lower() in os.path.basename(f).lower()]
    if len(hits) != 1:
        raise SystemExit(f'fonte ambigua/ausente para {key}: {hits}')
    return hits[0]


def cut_background(rgb):
    """rgb: HxWx3 uint8 -> HxWx4 float (rgb 0..255 des-premultiplicado, a 0..1)."""
    a = rgb.astype(np.float32)
    h, w, _ = a.shape
    border = np.concatenate([a[:6].reshape(-1, 3), a[-6:].reshape(-1, 3), a[:, :6].reshape(-1, 3), a[:, -6:].reshape(-1, 3)])
    bg = np.median(border, axis=0)
    gray_bg = bg.mean() > 100
    dist = np.sqrt(((a - bg) ** 2).sum(axis=2))
    if gray_bg:
        cand = dist < 18
    else:
        cand = a.max(axis=2) < 26
    lab, n = ndi.label(cand)
    edge_labels = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
    bgmask = np.isin(lab, list(edge_labels))
    # franja: ate 10px do fundo conectado
    near = ndi.binary_dilation(bgmask, iterations=10)
    if gray_bg:
        alpha = np.clip((dist - 10) / 40.0, 0, 1)
        alpha = np.where(near, alpha, 1.0)
        alpha = np.where(bgmask, 0.0, alpha)
        alpha = ndi.grey_erosion(alpha, size=(3, 3))
        alpha = ndi.gaussian_filter(alpha, 0.7)
        out_rgb = a
    else:
        mx = a.max(axis=2)
        alpha_fringe = np.clip(mx / 80.0, 0, 1)
        alpha = np.where(near, alpha_fringe, 1.0)
        alpha = np.where(bgmask & (mx < 12), 0.0, alpha)
        out_rgb = np.where(alpha[..., None] > 0.003, a / np.maximum(alpha[..., None], 0.003), 0)
        out_rgb = np.clip(out_rgb, 0, 255)
    return out_rgb, alpha


def process(src):
    im = Image.open(src).convert('RGB')
    im = im.resize((SUPER * 2, SUPER * 2), Image.LANCZOS)  # trabalho em 1024 (ja e) -> mantem
    rgb = np.asarray(im)
    col, alpha = cut_background(rgb)
    mask = alpha > 0.12
    ys, xs = np.where(mask)
    cy, cx = (ys.min() + ys.max()) / 2.0, (xs.min() + xs.max()) / 2.0
    r = np.sqrt((ys - cy) ** 2 + (xs - cx) ** 2).max()
    # premultiplica
    pm = np.dstack([col * alpha[..., None], alpha * 255.0]).astype(np.float32)
    canvas_r = r / 0.94  # meia-largura do canvas de saida: o circulo envolvente ocupa 94% do raio inscrito
    half = canvas_r
    # janela quadrada centrada em (cx,cy) com meia-largura 'half' (pode passar da borda -> preenche 0)
    x0, y0 = int(round(cx - half)), int(round(cy - half))
    side = int(round(2 * half))
    padded = np.zeros((side, side, 4), np.float32)
    sx0, sy0 = max(0, x0), max(0, y0)
    sx1, sy1 = min(pm.shape[1], x0 + side), min(pm.shape[0], y0 + side)
    padded[sy0 - y0:sy1 - y0, sx0 - x0:sx1 - x0] = pm[sy0:sy1, sx0:sx1]
    chans = [Image.fromarray(padded[..., i], mode='F').resize((SIZE, SIZE), Image.BOX if side > SIZE * 2 else Image.LANCZOS) for i in range(4)]
    small = np.dstack([np.asarray(c) for c in chans])
    a8 = np.clip(small[..., 3], 0, 255)
    rgbp = np.clip(small[..., :3], 0, 255)
    with np.errstate(divide='ignore', invalid='ignore'):
        rgbu = np.where(a8[..., None] > 0.5, rgbp / (a8[..., None] / 255.0), 0)
    out = np.dstack([np.clip(rgbu, 0, 255), a8]).round().astype(np.uint8)
    return Image.fromarray(out, 'RGBA')


def guid_for(name):
    return hashlib.md5(('pd.statusfx.icon.' + name).encode()).hexdigest()


def main():
    root = sys.argv[1]
    dest = os.path.join(root, 'Game', 'Assets', 'Resources', 'Textures', 'UI', 'StatusEffects')
    os.makedirs(dest, exist_ok=True)
    for status, (key, folder) in MAP.items():
        src = find_source(root, key, folder)
        im = process(src)
        name = f'fx_{status}'
        im.save(os.path.join(dest, name + '.png'), optimize=True)
        with open(os.path.join(dest, name + '.png.meta'), 'w', newline='\n') as f:
            f.write(META.format(guid=guid_for(name)))
        print(f'{name}.png <- {os.path.basename(src)}')


if __name__ == '__main__':
    main()
