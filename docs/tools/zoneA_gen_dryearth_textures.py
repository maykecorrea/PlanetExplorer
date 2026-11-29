# Zona A v2 (terra seca de Khar-Dûn): texturas procedurais tileáveis. Sem IA: ruído FFT, Voronoi periódico, traços.
import numpy as np
from PIL import Image, ImageDraw
from scipy.spatial import cKDTree
import sys
OUT = sys.argv[1] if len(sys.argv) > 1 else '/workspace/zoneA_work/tex2'
N = 1024
fx = np.fft.fftfreq(N)[None, :]; fy = np.fft.fftfreq(N)[:, None]; FF = np.sqrt(fx*fx+fy*fy)

def band(f0, seed, width=0.45, n=N):
    w = np.random.default_rng(seed).standard_normal((n, n)); F = np.fft.fft2(w)
    f = FF if n == N else np.sqrt(np.fft.fftfreq(n)[None,:]**2+np.fft.fftfreq(n)[:,None]**2)
    a = np.exp(-((np.log(f+1e-9)-np.log(f0))/width)**2); a[0,0] = 0
    o = np.real(np.fft.ifft2(F*a)); return (o-o.mean())/(o.std()+1e-9)

def blur(img, sigma):
    a = np.exp(-(FF**2)*(2*np.pi**2)*sigma**2)
    return np.real(np.fft.ifft2(np.fft.fft2(img)*a))

def voronoi(npts, seed, jitter_warp=None):
    r = np.random.default_rng(seed); p = r.random((npts, 2))
    tiles = np.concatenate([p + np.array([dx, dy]) for dx in (-1,0,1) for dy in (-1,0,1)])
    tree = cKDTree(tiles)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float64)/N
    if jitter_warp is not None:
        xx = xx + jitter_warp[0]; yy = yy + jitter_warp[1]
    d, i = tree.query(np.stack([xx.ravel(), yy.ravel()], 1), k=2)
    f1 = d[:,0].reshape(N,N); f2 = d[:,1].reshape(N,N); cid = (i[:,0] % npts).reshape(N,N)
    return f1, f2, cid

def normal_from(h, s, path):
    dx = (np.roll(h,-1,1)-np.roll(h,1,1))*0.5; dy = (np.roll(h,-1,0)-np.roll(h,1,0))*0.5
    nx = -dx*s; ny = dy*s; nz = np.ones_like(h); l = np.sqrt(nx*nx+ny*ny+nz*nz)
    Image.fromarray(np.clip(np.dstack([nx/l*0.5+0.5, ny/l*0.5+0.5, nz/l*0.5+0.5])*255,0,255).astype(np.uint8),'RGB').save(path)

# ======================= SOLO SECO RACHADO =======================
wx = band(0.006, 1, 0.6)*0.012; wy = band(0.006, 2, 0.6)*0.012
f1, f2, cid = voronoi(120, 3, (wx, wy))
edge = f2 - f1                                  # 0 na rachadura
crack_w = 0.0035 + 0.0025*np.clip(band(0.01, 4, 0.5)*0.5+0.5, 0, 1)
crack = np.clip(1 - edge/crack_w, 0, 1)**1.5    # 1 = dentro da rachadura
# rachaduras finas secundárias (voronoi mais denso, fracas e interrompidas)
g1, g2, _ = voronoi(260, 5, (wx*1.4, wy*1.4))
fine = np.clip(1 - (g2-g1)/0.0018, 0, 1) * np.clip(band(0.02, 6, 0.5)*0.8+0.2, 0, 1)
r = np.random.default_rng(7)
plate_h = r.random(120)[cid]*0.25                # cada placa levemente diferente
dome = np.clip(edge/0.03, 0, 1)**0.5            # bordas das placas curvam para baixo
grain = band(0.30, 8, 0.45); grain2 = band(0.10, 9, 0.5); mid = band(0.02, 10, 0.6)
height = 0.55*dome + plate_h + 0.05*grain + 0.07*grain2 + 0.10*mid - 0.9*crack - 0.25*fine
# pedrinhas (seixos meio enterrados) + cascalho
peb_f = band(0.05, 11, 0.35); peb = np.clip((peb_f-2.2)*2.0, 0, 1)
grav_f = band(0.16, 12, 0.3); grav = np.clip((grav_f-2.4)*2.5, 0, 1)
height += 0.9*peb + 0.35*grav
# cor (v2.2): terra seca QUENTE e legível — ocre / marrom claro / avermelhado, com manchas mais escuras
hue = np.clip(band(0.0018, 13, 0.5)*0.35+0.45, 0, 1)            # manchas grandes: ocre <-> ferrugem
ochre = np.array([178, 140, 96.]); lbrown = np.array([166, 132, 100.]); rust = np.array([152, 108, 80.])
h2 = hue[...,None]*2
base = np.where(hue[...,None] < 0.5, ochre*(1-h2) + lbrown*h2, lbrown*(2-h2) + rust*(h2-1))
dark = np.clip(band(0.006, 30, 0.5)*0.5+0.5, 0, 1)
dark = np.clip((dark-0.62)*2.2, 0, 1)                         # manchas escuras (terra úmida/queimada)
col = base*(1 - 0.26*dark[...,None]) * (0.92 + plate_h[...,None]*0.5)
col *= (1 + 0.07*grain[...,None] + 0.06*grain2[...,None] + 0.05*mid[...,None])
col *= (1 - 0.10*(1-dome)[...,None])            # borda da placa um tico mais escura
col = col*(1-0.62*crack[...,None]) + np.array([58,40,28.])*(0.62*crack[...,None])
col = col*(1-0.25*fine[...,None]) + np.array([92,66,46.])*(0.25*fine[...,None])
# poeira clara nas placas altas
dust = np.clip(band(0.03, 14, 0.5)-0.9, 0, 1)*dome
col = col*(1-0.25*dust[...,None]) + np.array([214,190,150.])*(0.25*dust[...,None])
pebc = np.array([150, 138, 122.]) * (1 + 0.2*band(0.2, 15, 0.4))[...,None]
col = col*(1-peb[...,None]) + pebc*peb[...,None]
col = col*(1-0.6*grav[...,None]) + np.array([170,152,128.])*(0.6*grav[...,None])
hn = (height-height.min())/(height.max()-height.min())
Image.fromarray(np.dstack([np.clip(col,0,255), hn*255]).astype(np.uint8),'RGBA').save(f'{OUT}/zoneA_soil_albedo.png')
normal_from(height, 2.2, f'{OUT}/zoneA_soil_normal.png')

# ======================= CAPIM SECO RASTEIRO (palha) =======================
S = 2048
img = Image.new('RGB', (S, S), (0,0,0)); hgt = Image.new('L', (S, S), 0)
d = ImageDraw.Draw(img); dh = ImageDraw.Draw(hgt)
r = np.random.default_rng(21)
clump = np.clip(band(0.012, 22, 0.5, n=N)*0.5+0.5, 0, 1)   # tufos: densidade varia
pal = np.array([[150, 124, 70], [176, 148, 88], [120, 116, 64], [142, 112, 66], [110, 104, 60], [190, 162, 100]], float)
for i in range(110000):
    x, y = r.random()*S, r.random()*S
    if r.random() > 0.25 + 0.75*clump[int(y/2)%N, int(x/2)%N]: continue
    ang = r.normal(0.6, 1.1); L = r.uniform(18, 60)
    x2, y2 = x + np.cos(ang)*L, y + np.sin(ang)*L
    c = pal[r.integers(len(pal))] * r.uniform(0.55, 1.1) * 0.95
    w = int(r.integers(1, 4)); hv = int(r.uniform(90, 255))
    for ox in (-S, 0, S):
        for oy in (-S, 0, S):
            if (min(x, x2)+ox > S) or (max(x, x2)+ox < 0) or (min(y, y2)+oy > S) or (max(y, y2)+oy < 0): continue
            d.line([(x+ox, y+oy), (x2+ox, y2+oy)], fill=tuple(int(v) for v in c), width=w)
            dh.line([(x+ox, y+oy), (x2+ox, y2+oy)], fill=hv, width=w)
gr = np.asarray(img.resize((N, N), Image.LANCZOS)).astype(float)
gh = np.asarray(hgt.resize((N, N), Image.LANCZOS)).astype(float)/255
cover = np.clip(gh*1.6, 0, 1)**0.8
soil_under = np.array([96, 74, 50.]) * (1 + 0.1*band(0.2, 23, 0.4))[...,None]
gcol = gr*cover[...,None] / np.maximum(cover[...,None], 1e-3)
gcol = np.where(cover[...,None] > 0.02, gcol, soil_under)
gcol = gcol*cover[...,None] + soil_under*(1-cover[...,None])
gcol *= (1 + 0.10*band(0.01, 24, 0.6))[...,None]
gH = 0.65*gh + 0.25*blur(gh, 3) + 0.05*band(0.15, 25, 0.4)
gHn = (gH-gH.min())/(gH.max()-gH.min())
Image.fromarray(np.dstack([np.clip(gcol,0,255), gHn*255]).astype(np.uint8),'RGBA').save(f'{OUT}/zoneA_drygrass_albedo.png')
normal_from(gH, 3.0, f'{OUT}/zoneA_drygrass_normal.png')
print('ok')
