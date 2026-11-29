# Texturas procedurais tileáveis da Zona A (deserto de cinza vulcânica). Sem IA: só ruído (numpy/FFT).
import numpy as np
from PIL import Image
rng = np.random.default_rng(2911)
N = 1024

def spectral_noise(n, beta, seed, lo=0.0, hi=None):
    r = np.random.default_rng(seed)
    w = r.standard_normal((n, n))
    F = np.fft.fft2(w)
    fx = np.fft.fftfreq(n)[None, :]
    fy = np.fft.fftfreq(n)[:, None]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    amp = f ** (-beta / 2.0)
    if hi is not None:
        amp *= np.exp(-(f / hi) ** 2)
    if lo > 0:
        amp *= 1.0 - np.exp(-(f / lo) ** 2)
    amp[0, 0] = 0
    out = np.real(np.fft.ifft2(F * amp))
    out = (out - out.mean()) / (out.std() + 1e-9)
    return out

def band(n, f0, seed, width=0.35):
    # ruído em banda ao redor de f0 (ciclos/pixel) -> tileável
    r = np.random.default_rng(seed)
    w = r.standard_normal((n, n))
    F = np.fft.fft2(w)
    fx = np.fft.fftfreq(n)[None, :]
    fy = np.fft.fftfreq(n)[:, None]
    f = np.sqrt(fx * fx + fy * fy)
    amp = np.exp(-((np.log(f + 1e-9) - np.log(f0)) / width) ** 2)
    amp[0, 0] = 0
    out = np.real(np.fft.ifft2(F * amp))
    return (out - out.mean()) / (out.std() + 1e-9)

yy, xx = np.mgrid[0:N, 0:N].astype(np.float64) / N  # 0..1 periódico

# ---------------- ALTURA da cinza ----------------
# ondulações de vento (ripples): direção fixa, número inteiro de ciclos -> tileável; deformadas por ruído baixo.
warp = spectral_noise(N, 3.2, 11, hi=0.02)
warp2 = spectral_noise(N, 3.0, 12, hi=0.03)
k = 2 * np.pi
phase = k * (9 * xx + 5 * yy) + 1.9 * warp + 0.8 * warp2   # ~10 ripples por tile, curvas
rip = np.sin(phase)
rip = np.sign(rip) * np.abs(rip) ** 0.8
# assimetria (face de barlavento suave, sotavento íngreme)
rip = 0.65 * rip + 0.35 * np.sin(2 * phase + 0.6)
ripMask = np.clip(0.55 + 0.45 * spectral_noise(N, 2.6, 13, hi=0.05), 0, 1)  # ripples somem em manchas
mid = band(N, 0.012, 14, 0.5)
grain = band(N, 0.28, 15, 0.45)
grain2 = band(N, 0.12, 16, 0.5)
height = 0.75 * rip * ripMask + 0.14 * mid + 0.12 * grain2 + 0.08 * grain

# pedrinhas de basalto (poucas, meio enterradas)
pebble_field = band(N, 0.045, 17, 0.35)
pebbles = np.clip((pebble_field - 2.35) * 2.2, 0, 1)
height += 0.9 * pebbles

# ---------------- ALBEDO ----------------
# grafite -> marrom escuro (sRGB), variação média + grãos quentes sutis
base_dark = np.array([40, 38, 37], np.float64)   # grafite quente
base_brown = np.array([62, 52, 45], np.float64)  # marrom escuro
m = np.clip(0.5 + 0.30 * spectral_noise(N, 2.4, 21, hi=0.03), 0, 1)
col = base_dark[None, None, :] * (1 - m[..., None]) + base_brown[None, None, :] * m[..., None]
# cristas das ripples um tico mais claras (poeira fina assentada), vales mais escuros
col *= (1.0 + 0.10 * (rip * ripMask)[..., None])
# grão fino (sal-e-pimenta suave)
col *= (1.0 + 0.10 * grain[..., None] + 0.05 * grain2[..., None])
# grãos quentes esparsos (óxido/escória): pontos pequenos
r = np.random.default_rng(31)
specks = np.zeros((N, N))
idx = r.integers(0, N, size=(5200, 2))
specks[idx[:, 0], idx[:, 1]] = r.uniform(0.5, 1.0, 5200)
from numpy.fft import fft2, ifft2
fx = np.fft.fftfreq(N)[None, :]; fy = np.fft.fftfreq(N)[:, None]
blur = np.exp(-(fx * fx + fy * fy) * (np.pi * 1.1) ** 2 * 2)
specks = np.real(ifft2(fft2(specks) * blur))
specks = np.clip(specks / (specks.max() + 1e-9) * 2.2, 0, 1)
warm = np.array([150, 82, 44], np.float64)
col = col * (1 - 0.55 * specks[..., None]) + warm[None, None, :] * (0.55 * specks[..., None])
# grãos claros de pedra-pomes/quartzo cinza (bem poucos)
idx2 = r.integers(0, N, size=(2600, 2))
lights = np.zeros((N, N)); lights[idx2[:, 0], idx2[:, 1]] = 1
lights = np.real(ifft2(fft2(lights) * blur)); lights = np.clip(lights / (lights.max() + 1e-9) * 1.8, 0, 1)
col = col * (1 - 0.35 * lights[..., None]) + np.array([118, 112, 108])[None, None, :] * (0.35 * lights[..., None])
# pedrinhas de basalto: mais escuras e frias
col = col * (1 - 0.6 * pebbles[..., None]) + np.array([30, 30, 33])[None, None, :] * (0.6 * pebbles[..., None])
col = np.clip(col, 0, 255)
alpha = np.clip(specks * 255, 0, 255)  # A = máscara dos grãos quentes (brasa sutil perto da nave)
alb = np.dstack([col, alpha]).astype(np.uint8)
Image.fromarray(alb, 'RGBA').save('/workspace/zoneA_work/tex/zoneA_ash_albedo.png')

# ---------------- NORMAL (tangente, OpenGL +Y) ----------------
h = height * 1.0
dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5
dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
s = 3.0
nx = -dx * s; ny = dy * s; nz = np.ones_like(h)
l = np.sqrt(nx * nx + ny * ny + nz * nz)
nrm = np.dstack([(nx / l * 0.5 + 0.5), (ny / l * 0.5 + 0.5), (nz / l * 0.5 + 0.5)]) * 255
Image.fromarray(np.clip(nrm, 0, 255).astype(np.uint8), 'RGB').save('/workspace/zoneA_work/tex/zoneA_ash_normal.png')

# ---------------- MACRO (512, tileável, baixa frequência) ----------------
M = 512
def sn(beta, seed, hi):
    w = np.random.default_rng(seed).standard_normal((M, M))
    F = np.fft.fft2(w); fx = np.fft.fftfreq(M)[None, :]; fy = np.fft.fftfreq(M)[:, None]
    f = np.sqrt(fx * fx + fy * fy); f[0, 0] = 1
    a = f ** (-beta / 2) * np.exp(-(f / hi) ** 2); a[0, 0] = 0
    o = np.real(np.fft.ifft2(F * a)); o = (o - o.mean()) / o.std()
    return np.clip(0.5 + 0.22 * o, 0, 1)
R = sn(2.6, 41, 0.06); G = sn(2.2, 42, 0.12); B = sn(3.0, 43, 0.03)
Image.fromarray((np.dstack([R, G, B]) * 255).astype(np.uint8), 'RGB').save('/workspace/zoneA_work/tex/zoneA_macro_noise.png')
print('ok')
