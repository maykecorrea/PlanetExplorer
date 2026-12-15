#!/usr/bin/env python3
"""Arbustos secos do deserto (Zona A): gera proceduralmente o atlas de folhagem (cartoes alpha-cutout) e a casca.
Sem arte reaproveitada. Saida: Game/Assets/Resources/Textures/KharDun/ZoneA/Shrubs/
  zoneA_shrub_leaf_atlas.png  (1024x1024 RGBA, 2x2 celulas: sprays de folhas secas)
  zoneA_shrub_bark.png        (256x256 RGB, tileavel, fibras no eixo V)
Uso: python3 gen_shrub_textures.py <pasta_saida>
"""
import math, os, random, sys
import numpy as np
from PIL import Image, ImageDraw

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
os.makedirs(OUT, exist_ok=True)
SS = 2            # supersample
CELL = 512
rng = random.Random(7041)


def hsv(h, s, v):
    import colorsys
    r, g, b = colorsys.hsv_to_rgb(h % 1.0, max(0, min(1, s)), max(0, min(1, v)))
    return (int(r * 255), int(g * 255), int(b * 255))


def leaf_poly(L, W, curv, n=14):
    """Folha lanceolada: ponta fina, base estreita; retorna (esq, dir, eixo) em coords locais (x lateral, y ao longo)."""
    left, right, axis = [], [], []
    for i in range(n + 1):
        t = i / n
        w = W * (math.sin(math.pi * (t ** 0.72)) ** 0.85) * (1.0 - 0.25 * t)
        cx = curv * L * t * t
        y = L * t
        left.append((cx - w * 0.5, y)); right.append((cx + w * 0.5, y)); axis.append((cx, y))
    return left, right, axis


def xform(pts, ang, ox, oy, sc=1.0):
    ca, sa = math.cos(ang), math.sin(ang)
    out = []
    for x, y in pts:
        x *= sc; y *= sc
        out.append((ox + x * ca - y * sa, oy - (x * sa + y * ca)))  # y da imagem cresce para baixo
    return out


def shade(c, k):
    return tuple(max(0, min(255, int(v * k))) for v in c)


def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def draw_leaf(d, ox, oy, ang, L, W, curv, base_col, ao=1.0, fold=True, round_shape=False):
    sc = SS
    if round_shape:
        left, right, axis = leaf_poly(L, W, curv, 12)
        # folha oval: largura maxima no meio, ponta arredondada
        left, right, axis = [], [], []
        n = 12
        for i in range(n + 1):
            t = i / n
            w = W * math.sin(math.pi * t) ** 0.6
            cx = curv * L * t * t
            left.append((cx - w * 0.5, L * t)); right.append((cx + w * 0.5, L * t)); axis.append((cx, L * t))
    else:
        left, right, axis = leaf_poly(L, W, curv)
    pl = xform(left, ang, ox, oy, sc); pr = xform(right, ang, ox, oy, sc); pa = xform(axis, ang, ox, oy, sc)
    c_main = shade(base_col, ao * rng.uniform(1.0, 1.18))
    c_a = shade(c_main, 1.07) if fold else c_main     # metade iluminada
    c_b = shade(c_main, 0.86) if fold else c_main     # metade em dobra
    d.polygon(pl + pa[::-1], fill=c_a + (255,))
    d.polygon(pr + pa[::-1], fill=c_b + (255,))
    d.line(pa, fill=shade(mix(c_main, (210, 190, 130), 0.35), 1.0) + (255,), width=max(1, int(1.4 * sc)))


def twig(d, pts, w0, w1, col):
    n = len(pts) - 1
    for i in range(n):
        t = i / max(1, n)
        w = max(1, int((w0 + (w1 - w0) * t) * SS))
        d.line([pts[i], pts[i + 1]], fill=col + (255,), width=w)
        d.ellipse([pts[i][0] - w / 2, pts[i][1] - w / 2, pts[i][0] + w / 2, pts[i][1] + w / 2], fill=col + (255,))


def curve_pts(x0, y0, x1, y1, bend, n=24):
    pts = []
    for i in range(n + 1):
        t = i / n
        x = x0 + (x1 - x0) * t + bend * math.sin(math.pi * t) * 1.0
        y = y0 + (y1 - y0) * t
        pts.append((x * SS, y * SS))
    return pts


PALETTES = {
    # salvia acinzentada / oliva seco
    0: [(150, 144, 104), (168, 152, 106), (134, 132, 94), (188, 162, 110), (122, 122, 86), (172, 130, 86)],
    # folhinhas pequenas de creosoto, verde-oliva queimado e palha
    1: [(140, 132, 80), (174, 152, 92), (152, 132, 76), (190, 162, 102), (124, 118, 72), (180, 124, 74)],
    # agulhas secas: palha e ferrugem
    2: [(176, 148, 86), (160, 118, 64), (142, 96, 56), (188, 160, 98), (118, 84, 50)],
    # folhas largas enrolando: tostado e ferrugem
    3: [(172, 130, 80), (148, 106, 64), (190, 154, 98), (126, 94, 60), (164, 142, 86)],
}


def cell_spray(kind):
    img = Image.new("RGBA", (CELL * SS, CELL * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    pal = PALETTES[kind]
    twig_col = (84, 66, 48)
    cx = CELL / 2
    # eixo principal levemente curvo
    top_x = cx + rng.uniform(-45, 45)
    top_y = rng.uniform(30, 55)
    bend = rng.uniform(-30, 30)
    main = curve_pts(cx, CELL - 6, top_x, top_y, bend)
    twig(d, main, 5.5, 2.0, twig_col)

    def at(t):
        i = min(len(main) - 1, int(t * (len(main) - 1)))
        i2 = min(len(main) - 1, i + 1)
        (x, y), (x2, y2) = main[i], main[i2]
        ang = math.atan2(-(y2 - y), (x2 - x))      # direcao do eixo
        return x, y, ang

    def spray_on(path_t0, path_t1, count, size, side_branch=None):
        for k in range(count):
            t = path_t0 + (path_t1 - path_t0) * (k + rng.uniform(-0.2, 0.2)) / max(1, count - 1)
            t = max(0.0, min(1.0, t))
            x, y, ax = at(t)
            for side in (-1, 1):
                if kind == 1 and False:
                    pass
                spread = math.radians(rng.uniform(32, 62))
                ang = ax + side * spread
                taper = 1.0 - 0.45 * t if side_branch is None else 1.0
                if kind == 0:
                    L, W = rng.uniform(70, 105) * size * taper, rng.uniform(15, 24) * size
                elif kind == 1:
                    L, W = rng.uniform(34, 50) * size * taper, rng.uniform(22, 32) * size
                elif kind == 2:
                    L, W = rng.uniform(95, 140) * size * taper, rng.uniform(6, 9) * size
                else:
                    L, W = rng.uniform(60, 92) * size * taper, rng.uniform(26, 38) * size
                col = rng.choice(pal)
                ao = 0.78 + 0.28 * (1.0 - t) if kind != 2 else 0.85 + 0.2 * (1.0 - t)
                curv = rng.uniform(-0.22, 0.22) if kind != 3 else rng.uniform(-0.45, 0.45)
                draw_leaf(d, x, y, ang, L * SS / SS, W, curv, col, ao, fold=(kind != 2), round_shape=(kind in (1, 3)))
        # folha terminal
        x, y, ax = at(path_t1)
        col = rng.choice(pal)
        Lt = {0: 85, 1: 44, 2: 120, 3: 78}[kind] * size * 0.8
        Wt = {0: 20, 1: 28, 2: 8, 3: 32}[kind] * size * 0.8
        draw_leaf(d, x, y, ax, Lt, Wt, rng.uniform(-0.15, 0.15), col, 0.95, fold=(kind != 2), round_shape=(kind in (1, 3)))

    n_main = {0: 13, 1: 16, 2: 12, 3: 9}[kind]
    # primeiras folhas so a partir de 22% do eixo (haste nua na base)
    spray_on(0.16, 0.98, n_main, 1.35)
    # galhinhos laterais curtos com folhas menores
    for _ in range(rng.randint(4, 5)):
        t = rng.uniform(0.12, 0.62)
        x, y, ax = at(t)
        side = rng.choice((-1, 1))
        ang = ax + side * math.radians(rng.uniform(30, 62))
        ln = rng.uniform(150, 230)
        ex, ey = x + math.cos(ang) * ln * SS, y - math.sin(ang) * ln * SS
        sub = [(x + (ex - x) * i / 16 + math.sin(i / 16 * math.pi) * rng.uniform(-8, 8) * SS, y + (ey - y) * i / 16) for i in range(17)]
        twig(d, sub, 3.2, 1.4, twig_col)
        for k in range(6):
            tt = 0.25 + 0.75 * k / 5
            i = int(tt * 16)
            px, py = sub[i]
            for s2 in (-1, 1):
                a2 = ang + s2 * math.radians(rng.uniform(32, 58))
                sz = 1.0
                if kind == 0: L, W = rng.uniform(70, 100) * sz, rng.uniform(16, 24)
                elif kind == 1: L, W = rng.uniform(38, 52), rng.uniform(26, 36)
                elif kind == 2: L, W = rng.uniform(95, 130) * sz, rng.uniform(7, 10)
                else: L, W = rng.uniform(62, 88) * sz, rng.uniform(28, 40)
                draw_leaf(d, px, py, a2, L, W, rng.uniform(-0.2, 0.2), rng.choice(pal), 0.9, fold=(kind != 2), round_shape=(kind in (1, 3)))
        px, py = sub[-1]
        draw_leaf(d, px, py, ang, {0: 60, 1: 32, 2: 80, 3: 52}[kind], {0: 14, 1: 20, 2: 6, 3: 22}[kind], 0.05, rng.choice(pal), 0.95, fold=(kind != 2), round_shape=(kind in (1, 3)))
    return img


def downsample_bleed(img):
    """Reduz SSx com alfa correto e preenche o RGB dos pixels transparentes com a cor vizinha (sem halo escuro nos mips)."""
    a = np.asarray(img).astype(np.float32) / 255.0
    h, w = a.shape[0] // SS, a.shape[1] // SS
    al = a[..., 3].reshape(h, SS, w, SS).mean(axis=(1, 3))
    rgb = (a[..., :3] * a[..., 3:4]).reshape(h, SS, w, SS, 3).mean(axis=(1, 3))
    col = np.where(al[..., None] > 1e-4, rgb / np.maximum(al[..., None], 1e-4), 0.0)
    known = al > 0.02
    # dilatacao iterativa do RGB
    for _ in range(24):
        if known.all():
            break
        acc = np.zeros_like(col); cnt = np.zeros(al.shape, np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                k = np.roll(np.roll(known, dy, 0), dx, 1)
                c = np.roll(np.roll(col, dy, 0), dx, 1)
                acc += c * k[..., None]; cnt += k
        fill = (~known) & (cnt > 0)
        col[fill] = acc[fill] / cnt[fill][:, None]
        known = known | fill
    out = np.dstack([col, al])
    return Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


def build_atlas():
    atlas = Image.new("RGBA", (CELL * 2, CELL * 2), (0, 0, 0, 0))
    for k in range(4):
        cell = downsample_bleed(cell_spray(k))
        # borda da celula some suave (sem corte seco no limite do cartao)
        arr = np.asarray(cell).astype(np.float32)
        yy, xx = np.mgrid[0:CELL, 0:CELL]
        e = np.minimum(np.minimum(xx, CELL - 1 - xx), np.minimum(yy, CELL - 1 - yy)).astype(np.float32)
        m = np.clip(e / 14.0, 0, 1); m = m * m * (3 - 2 * m)
        arr[..., 3] *= m
        cell = Image.fromarray(arr.astype(np.uint8), "RGBA")
        atlas.paste(cell, ((k % 2) * CELL, (k // 2) * CELL))
    atlas.save(os.path.join(OUT, "zoneA_shrub_leaf_atlas.png"))


def tileable_noise(n, ax, ay, p, seed):
    r = np.random.RandomState(seed)
    f = np.fft.fftfreq(n)
    fx, fy = np.meshgrid(f, f)
    amp = 1.0 / (1.0 + (fx * ax * n) ** 2 + (fy * ay * n) ** 2) ** (p / 2.0)
    amp[0, 0] = 0
    spec = amp * np.exp(2j * np.pi * r.rand(n, n))
    z = np.real(np.fft.ifft2(spec))
    z = (z - z.min()) / (z.max() - z.min() + 1e-9)
    return z


def build_bark():
    n = 256
    # fibras: muito alta freq em U (X), baixa em V (Y)
    fibre = tileable_noise(n, 0.10, 9.0, 1.4, 3) * 0.55 + tileable_noise(n, 0.05, 5.0, 1.2, 11) * 0.45
    ridge = 1.0 - np.abs(tileable_noise(n, 0.08, 7.0, 1.6, 29) * 2 - 1)   # fissuras
    ridge = ridge ** 3
    blot = tileable_noise(n, 0.7, 0.7, 2.4, 5)
    v = 0.55 * fibre + 0.25 * ridge + 0.2 * blot
    v = (v - v.min()) / (v.max() - v.min())
    dark = np.array([58, 45, 36], np.float32); light = np.array([163, 142, 112], np.float32)
    col = dark[None, None, :] + (light - dark)[None, None, :] * v[..., None]
    # fissuras mais escuras
    crack = np.clip((0.42 - v) * 3.0, 0, 1)[..., None]
    col = col * (1 - 0.35 * crack)
    Image.fromarray(np.clip(col, 0, 255).astype(np.uint8), "RGB").save(os.path.join(OUT, "zoneA_shrub_bark.png"))


if __name__ == "__main__":
    build_atlas()
    build_bark()
    print("ok", OUT)

