# Texturas procedurais do forro da tampa (sem IA): albedo (com AO), normal, metálico/suavidade, emissão.
import numpy as np, sys
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, '/workspace/pe_chestmist_run/liner'); from liner_layout import *
S = TEX; OUT = sys.argv[1] if len(sys.argv) > 1 else '.'
rng = np.random.default_rng(7)
px = (np.arange(S) + 0.5) / S
U, Vv = np.meshgrid(px, 1 - px)             # linha 0 da imagem = v=1
X = X0 + U * (X1 - X0); Z = Z0 + Vv * (Z1 - Z0)
D = np.minimum.reduce([X - X0, X1 - X, Z - Z0, Z1 - Z])
R = np.hypot(X - CX, Z - CZ); TH = np.arctan2(Z - CZ, X - CX)
mpp = (X1 - X0) / S                          # metros por pixel (u)
def noise(scale_px, octaves=4, seed=0):
    r = np.random.default_rng(seed); acc = np.zeros((S, S)); amp = 1; tot = 0
    for o in range(octaves):
        n = max(2, int(S / scale_px)); g = r.random((n, n)).astype(np.float32)
        im = Image.fromarray((g * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC)
        acc += amp * (np.asarray(im, np.float32) / 255 - 0.5); tot += amp; amp *= 0.5; scale_px /= 2
    return acc / tot
def band(d, a, b, soft=0.0015):
    return np.clip((d - a) / soft + 0.5, 0, 1) * np.clip((b - d) / soft + 0.5, 0, 1)
def lin(c): c = np.array(c, np.float32) / 255; return c
# --- zonas
z_chout = band(D, -1, D_FRAME0)
z_frame = band(D, D_FRAME0, D_FRAME1)
z_chin = band(D, D_FRAME1, D_PANEL0)
z_bead = band(D, D_BEAD0, D_BEAD1)
z_panel = np.clip(1 - z_chout - z_frame - z_chin - z_bead, 0, 1)
z_filete = band(D, D_RIVET - FILETE_W / 2, D_RIVET + FILETE_W / 2, 0.001) * z_frame
z_med = np.clip((MED_R1 - R) / 0.0015 + 0.5, 0, 1)
z_medring = band(R, MED_RING0, MED_R1 + 0.002) * z_med
z_medcore = np.clip((MED_RING0 - R) / 0.0015 + 0.5, 0, 1)
riv = np.zeros((S, S), np.float32); rivd = np.full((S, S), 9.0, np.float32)
for (rx, rz) in rivets():
    d = np.hypot(X - rx, Z - rz); rivd = np.minimum(rivd, d)
riv = np.clip((RIVET_R + 0.003 - rivd) / 0.0015 + 0.5, 0, 1)
# --- cores (sRGB 0..1)
gold = lin((206, 160, 82)); gold_dk = lin((128, 92, 40))
gun = lin((44, 50, 58)); gun_dk = lin((24, 28, 34))
leather = lin((14, 47, 56)); leather_dk = lin((7, 26, 32))
enamel = lin((8, 22, 30)); teal = lin((70, 230, 214))
n_big = noise(220, 3, 1); n_grain = noise(10, 3, 2); n_brush = noise(6, 2, 3)
brush = np.asarray(Image.fromarray(((n_brush + 0.5) * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(0)).resize((S, S)), np.float32) / 255 - 0.5
# couro: grão + variação larga + desgaste leve
lt = np.clip(0.55 + 1.4 * n_big + 0.9 * n_grain, 0, 1)[..., None]
alb = leather_dk * (1 - lt) + leather * lt
alb = alb * (1 + 0.25 * n_grain[..., None])
# pesponto (tracejado teal-escuro) na margem
sd = D_PANEL0 + 0.026
along = np.where(np.minimum(X - X0, X1 - X) < np.minimum(Z - Z0, Z1 - Z), Z, X)
dash = (np.mod(along / 0.022, 1) < 0.55).astype(np.float32)
z_stitch = band(D, sd - 0.0022, sd + 0.0022, 0.001) * dash * z_panel
alb = alb * (1 - z_stitch[..., None]) + lin((62, 112, 112)) * z_stitch[..., None]
# metal escuro escovado na moldura e biseis internos
gm = (gun * (0.85 + 0.6 * brush[..., None] + 0.4 * n_big[..., None]))
alb = alb * (1 - z_frame - z_chin)[..., None] + gm * z_frame[..., None] + gun_dk * z_chin[..., None]
goldv = gold * (0.9 + 0.35 * n_big[..., None] + 0.15 * n_grain[..., None])
for z in (z_chout, z_bead, z_filete, riv):
    alb = alb * (1 - z[..., None]) + goldv * z[..., None]
# medalhão: anel dourado + esmalte escuro
alb = alb * (1 - z_medring[..., None]) + goldv * z_medring[..., None]
mc = z_medcore * z_med
alb = alb * (1 - mc[..., None]) + (enamel * (1 + 0.3 * n_grain[..., None])) * mc[..., None]
# --- runa cósmica (desenhada em 2x e reduzida)
SS = 2; big = Image.new('L', (S * SS, S * SS), 0); dr = ImageDraw.Draw(big)
def P(x, z): u, v = uv(x, z); return (u * S * SS, (1 - v) * S * SS)
def W(m): return max(1, int(m / mpp * SS))
def circle(r, w):
    a = P(CX - r, CZ + r); b = P(CX + r, CZ - r); dr.ellipse([a, b], outline=255, width=W(w))
circle(0.205, 0.006); circle(0.150, 0.003)
for k in range(12):
    t = k * np.pi / 6; r0, r1 = (0.215, 0.240) if k % 3 == 0 else (0.218, 0.230)
    dr.line([P(CX + r0 * np.cos(t), CZ + r0 * np.sin(t)), P(CX + r1 * np.cos(t), CZ + r1 * np.sin(t))], fill=255, width=W(0.005))
def star(r, rot, w):
    pts = [P(CX + r * np.cos(rot + k * np.pi / 2), CZ + r * np.sin(rot + k * np.pi / 2)) for k in range(4)]
    dr.line(pts + [pts[0]], fill=255, width=W(w))
star(0.150, 0, 0.004); star(0.150, np.pi / 4, 0.004)
for k in range(4):   # raios do núcleo
    t = np.pi / 4 + k * np.pi / 2
    dr.line([P(CX + 0.045 * np.cos(t), CZ + 0.045 * np.sin(t)), P(CX + 0.205 * np.cos(t), CZ + 0.205 * np.sin(t))], fill=255, width=W(0.003))
circle(0.040, 0.006)
r = 0.012; a = P(CX - r, CZ + r); b = P(CX + r, CZ - r); dr.ellipse([a, b], fill=255)
for k in range(4):   # "planetas" no anel
    t = k * np.pi / 2 + np.pi / 4; x, z = CX + 0.205 * np.cos(t), CZ + 0.205 * np.sin(t); r = 0.012
    a = P(x - r, z + r); b = P(x + r, z - r); dr.ellipse([a, b], fill=255)
rune = np.asarray(big.resize((S, S), Image.LANCZOS), np.float32) / 255 * mc
glow = np.asarray(Image.fromarray((rune * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(10)), np.float32) / 255
alb = alb * (1 - rune[..., None]) + (teal * 0.75) * rune[..., None]
alb = alb + (teal * 0.10) * glow[..., None] * mc[..., None]
# estrelas sutis no couro (pó cósmico)
st = (rng.random((S, S)) > 0.99965).astype(np.float32)
st = np.asarray(Image.fromarray((st * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255 * 4
st = np.clip(st, 0, 1) * z_panel * (1 - z_med)
alb = alb + lin((90, 200, 190)) * 0.35 * st[..., None]
# --- AO leve
ao = np.ones((S, S), np.float32)
ao *= 1 - 0.55 * np.exp(-np.maximum(D - D_PANEL0, 0) / 0.022) * (D >= D_PANEL0)   # sombra da moldura no painel
ao *= 1 - 0.25 * np.exp(-np.abs(D - D_BEAD0) / 0.006) - 0.18 * np.exp(-np.abs(D - D_BEAD1) / 0.006)
ao *= 1 - 0.35 * np.exp(-np.maximum(R - MED_R1, 0) / 0.016) * (R >= MED_R1)
ao *= 1 - 0.30 * np.exp(-np.maximum(MED_RING0 - R, 0) / 0.010) * (R < MED_RING0)
ao *= 1 - 0.45 * np.exp(-np.maximum(rivd - RIVET_R, 0) / 0.007) * (rivd > RIVET_R) * z_frame
ao *= 1 - 0.45 * np.exp(-D / 0.005)                                                  # junção com a casca
ao *= 1 - 0.20 * np.exp(-np.maximum(D - D_FRAME0, 0) / 0.010) * z_frame
ao *= 1 - 0.18 * (1 - np.clip((D) / 0.5, 0, 1))                                       # oclusão geral na borda
alb = np.clip(alb * ao[..., None], 0, 1)
Image.fromarray((alb * 255 + 0.5).astype(np.uint8), 'RGB').save(f'{OUT}/treasure_chest_anu_lid_liner_albedo.png')
# --- emissão (só a runa + halo)
em = np.clip(rune * 1.0 + glow * 0.35, 0, 1)[..., None] * teal
Image.fromarray((em * 255 + 0.5).astype(np.uint8), 'RGB').save(f'{OUT}/treasure_chest_anu_lid_liner_emissive.png')
# --- metálico (R) / suavidade (A)
metal_z = np.clip(z_chout + z_bead + z_filete + riv + z_medring + z_frame + z_chin, 0, 1)
gold_z = np.clip(z_chout + z_bead + z_filete + riv + z_medring, 0, 1)
met = np.clip(0.85 * metal_z + 0.15 * gold_z, 0, 1)
smo = 0.22 + 0.10 * n_grain              # couro
smo = smo * (1 - metal_z) + (0.42 + 0.15 * brush) * (metal_z - gold_z).clip(0) + 0.62 * gold_z
smo = smo * (1 - mc * (1 - z_medring)) + 0.55 * mc * (1 - z_medring)
smo *= (0.75 + 0.25 * ao)
mg = np.zeros((S, S, 4), np.float32); mg[..., 0] = met; mg[..., 3] = np.clip(smo, 0, 1)
Image.fromarray((mg * 255 + 0.5).astype(np.uint8), 'RGBA').save(f'{OUT}/treasure_chest_anu_lid_liner_metallic.png')
# --- normal (altura procedural: grão do couro, escovado, sulco do filete, pesponto, gravação da runa)
H = 0.00035 * n_grain * z_panel + 0.00008 * brush * z_frame
H -= 0.0006 * z_filete + 0.0004 * z_stitch + 0.00035 * rune
H += 0.0004 * st
Hp = H / mpp
gy, gx = np.gradient(Hp)                 # gy: por linha (linha cresce = v decresce)
nx, ny, nz = -gx * 6, gy * 6, np.ones_like(gx)
l = np.sqrt(nx * nx + ny * ny + nz * nz)
nrm = np.stack([nx / l, ny / l, nz / l], -1) * 0.5 + 0.5
Image.fromarray((nrm * 255 + 0.5).astype(np.uint8), 'RGB').save(f'{OUT}/treasure_chest_anu_lid_liner_normal.png')
print('ok', S, 'albedo mean', alb.mean(0).mean(0))
