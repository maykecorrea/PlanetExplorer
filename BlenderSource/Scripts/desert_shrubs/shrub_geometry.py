"""Geometria procedural dos arbustos secos do deserto (Zona A). Python puro + numpy; sem bpy.
build_shrub(variant, lod) -> (wood, leaves) como Mesh. Unidades em metros (arbusto ~1 m; o jogo escala 1.3x..2.6x).
- Galhos: tubos afilados, curvos, com aneis suficientes, ramificacao recursiva, base alargada, UV de casca (V = comprimento/0.3 m).
- Folhagem: cartoes curvos (copa/dobra) com UV no atlas de 2x2 celulas; normais "dobradas" para fora da copa (sombreado macio).
- Cor de vertice RGB = multiplicador (guardado /GAIN); A = rigidez ao vento (0 base presa .. 1 ponta solta).
"""
import math, random
import numpy as np

GAIN = 1.25          # o shader multiplica a cor de vertice por 1.25 (_TintGain)
STEP = {0: 0.07, 1: 0.085, 2: 0.10, 3: 0.12}


def nrm(v):
    n = np.linalg.norm(v)
    return v / n if n > 1e-9 else np.array([0.0, 1.0, 0.0])


class Mesh:
    def __init__(self, name):
        self.name = name
        self.P, self.N, self.UV, self.C, self.T = [], [], [], [], []

    def add(self, p, n, uv, c):
        self.P.append(tuple(map(float, p))); self.N.append(tuple(map(float, nrm(np.asarray(n)))))
        self.UV.append((float(uv[0]), float(uv[1]))); self.C.append(tuple(float(x) for x in c))
        return len(self.P) - 1

    def tri(self, a, b, c):
        self.T.append((a, b, c))

    def stats(self):
        return len(self.P), len(self.T)


VARIANTS = {
    # 0: cupula densa de salvia (redondo, muitos talos)
    0: dict(seed=4101, stems=9, ang=(16, 40), length=(0.60, 0.84), r0=0.0215, kids=((4, 5), (3, 3), (1, 2)),
            kid_ang=(28, 62), up=0.55, curl=0.55, droop=0.0, cards=400, cells=((0, .55), (1, .30), (3, .15)),
            tone=(1.04, 0.96, 0.84), bark=1.0, kid_len=(0.42, 0.62), rise=1.0),
    # 1: alto e desgrenhado (ferrugem/palha, poucas folhas)
    1: dict(seed=5207, stems=6, ang=(5, 20), length=(1.00, 1.32), r0=0.0185, kids=((3, 4), (2, 3), (1, 2)),
            kid_ang=(20, 46), up=0.80, curl=0.45, droop=0.0, cards=230, cells=((2, .50), (3, .30), (0, .20)),
            tone=(1.08, 0.94, 0.76), bark=0.92, kid_len=(0.40, 0.58), rise=0.6),
    # 2: espalhado em arco (galhos caem nas pontas)
    2: dict(seed=6311, stems=7, ang=(46, 68), length=(0.70, 1.00), r0=0.0205, kids=((3, 4), (3, 3), (1, 2)),
            kid_ang=(30, 66), up=0.30, curl=0.60, droop=0.75, cards=350, cells=((1, .45), (0, .30), (3, .25)),
            tone=(1.02, 0.97, 0.82), bark=1.08, kid_len=(0.42, 0.60), rise=3.2),
}


class Branch:
    __slots__ = ("pts", "rad", "level", "stiff0")

    def __init__(self, pts, rad, level):
        self.pts, self.rad, self.level = pts, rad, level


def _grow(rng, p0, d0, length, r0, r1, level, prm, out, depth_limit):
    n = max(4 if level >= 3 else 5, int(length / STEP[min(level, 3)]))
    p = np.array(p0, float); d = nrm(np.array(d0, float))
    pts, rad = [p.copy()], []
    wander = np.zeros(3)
    ph = rng.uniform(0, 6.28)
    for i in range(n):
        t = i / n
        wander = wander * 0.72 + np.array([rng.gauss(0, 1), rng.gauss(0, 0.6), rng.gauss(0, 1)]) * 0.28
        up_pull = prm["up"] * (0.5 + 0.5 * (1 - t)) * (0.7 if level else 1.0)
        d = nrm(d + wander * prm["curl"] * 0.16 + np.array([0, 1, 0]) * up_pull * 0.045
                - np.array([0, 1, 0]) * prm["droop"] * 0.16 * (t ** 1.6) * (1.0 if level else 0.7)
                + np.array([math.sin(ph + t * 5.0), 0, math.cos(ph + t * 5.0)]) * 0.035
                + (np.array([0, 1, 0]) * max(0.0, 0.22 - t) * prm.get("rise", 1.0) * 0.55 if level == 0 else 0))
        p = p + d * (length / n)
        pts.append(p.copy())
    pts = np.array(pts)
    N = len(pts)
    for i in range(N):
        t = i / (N - 1)
        r = r0 + (r1 - r0) * (t ** 0.8)
        if level == 0:
            r *= 1.0 + 0.55 * max(0.0, 1.0 - t / 0.16) ** 2          # base alargada
        rad.append(max(r, 0.0016))
    br = Branch(pts, np.array(rad), level)
    out.append(br)
    if level >= depth_limit:
        return
    lo, hi = prm["kids"][level] if level < len(prm["kids"]) else (1, 2)
    k = rng.randint(lo, hi)
    for j in range(k):
        t = rng.uniform(0.28 if level == 0 else 0.22, 0.92)
        idx = min(N - 2, int(t * (N - 1)))
        q = pts[idx]; tang = nrm(pts[idx + 1] - pts[idx])
        a = math.radians(rng.uniform(*prm["kid_ang"]))
        ax = nrm(np.cross(tang, np.array([rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1)])))
        nd = tang * math.cos(a) + np.cross(ax, tang) * math.sin(a) * 0 + ax * math.sin(a)
        nd = nrm(nd + np.array([0, 0.18, 0]))
        clen = length * rng.uniform(*prm["kid_len"]) * (1.0 - 0.25 * t)
        cr0 = max(0.0035, rad[idx] * 0.62)
        _grow(rng, q - tang * 0.0, nd, clen, cr0, 0.0022, level + 1, prm, out, depth_limit)


def make_skeleton(variant):
    prm = VARIANTS[variant]
    rng = random.Random(prm["seed"])
    out = []
    ns = prm["stems"]
    off = rng.uniform(0, 360)
    for i in range(ns):
        az = math.radians(off + i * 360.0 / ns + rng.uniform(-20, 20))
        tilt = math.radians(rng.uniform(*prm["ang"]))
        d = np.array([math.sin(tilt) * math.cos(az), math.cos(tilt), math.sin(tilt) * math.sin(az)])
        base = np.array([rng.uniform(-0.05, 0.05), -0.13, rng.uniform(-0.05, 0.05)])
        L = rng.uniform(*prm["length"])
        _grow(rng, base, d, L, prm["r0"] * rng.uniform(0.85, 1.15), 0.0045, 0, prm, out, 3)
    return prm, out


def bounds(branches):
    pts = np.vstack([b.pts for b in branches])
    return pts.min(0), pts.max(0)


def stiff_at(p, R=1.1):
    r = math.sqrt(p[0] ** 2 + p[2] ** 2 + max(p[1], 0) ** 2)
    return float(np.clip(0.04 + 0.96 * (r / R) ** 1.2, 0, 1))


def wood_color(rng, br, t, prm, shade):
    # multiplicador sobre a textura de casca; galhos finos/tips mais claros e acinzentados
    lv = br.level
    k = (0.78 + 0.10 * lv + 0.22 * t) * shade * prm["bark"]
    k *= rng.uniform(0.94, 1.06)
    return k


def build_wood(branches, prm, sides, max_level, name, seed):
    m = Mesh(name)
    rng = random.Random(seed)
    for br in branches:
        if br.level > max_level:
            continue
        pts, rad = br.pts, br.rad
        N = len(pts)
        sides_b = max(3, sides - (0, 2, 4, 5)[min(br.level, 3)])
        circ0 = 2 * math.pi * float(rad[0])
        ucount = max(1, int(round(circ0 / 0.30)))
        shade = rng.uniform(0.9, 1.1)
        # quadros por transporte paralelo
        tang = [nrm(pts[min(i + 1, N - 1)] - pts[max(i - 1, 0)]) for i in range(N)]
        ref = np.array([0, 0, 1.0]) if abs(tang[0][2]) < 0.9 else np.array([1.0, 0, 0])
        s1 = nrm(np.cross(tang[0], ref)); s2 = np.cross(tang[0], s1)
        frames = []
        for i in range(N):
            if i > 0:
                axis = np.cross(tang[i - 1], tang[i])
                an = np.linalg.norm(axis)
                if an > 1e-6:
                    axis /= an
                    ang = math.asin(min(1, an))
                    def rot(v, ax=axis, a=ang):
                        return v * math.cos(a) + np.cross(ax, v) * math.sin(a) + ax * np.dot(ax, v) * (1 - math.cos(a))
                    s1 = rot(s1); s2 = rot(s2)
                s1 = nrm(s1 - tang[i] * np.dot(s1, tang[i])); s2 = np.cross(tang[i], s1)
            frames.append((s1.copy(), s2.copy()))
        rings = []
        vlen = 0.0
        for i in range(N):
            if i > 0:
                vlen += float(np.linalg.norm(pts[i] - pts[i - 1]))
            t = i / (N - 1)
            slope = 0.0 if i == N - 1 else float((rad[i + 1] - rad[i]) / max(1e-6, np.linalg.norm(pts[i + 1] - pts[i])))
            sA = stiff_at(pts[i])
            k = wood_color(rng, br, t, prm, shade)
            col = (k / GAIN, k / GAIN * 0.99, k / GAIN * 0.97, sA)
            ring = []
            for j in range(sides_b + 1):
                a = 2 * math.pi * (j % sides_b) / sides_b
                o = frames[i][0] * math.cos(a) + frames[i][1] * math.sin(a)
                rr = rad[i] * (1.0 + 0.06 * math.sin(a * 3 + i * 1.7))      # irregularidade leve da casca
                nn = nrm(o - tang[i] * slope)
                ring.append(m.add(pts[i] + o * rr, nn, (ucount * j / sides_b, vlen / 0.30), col))
            rings.append(ring)
        for i in range(N - 1):
            for j in range(sides_b):
                a, b, c, d = rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]
                m.tri(a, b, c); m.tri(a, c, d)
        # ponta fechada
        tip = m.add(pts[-1] + tang[-1] * rad[-1] * 1.2, tang[-1], (0.5, vlen / 0.30 + 0.05),
                    (m.C[rings[-1][0]][0], m.C[rings[-1][0]][1], m.C[rings[-1][0]][2], m.C[rings[-1][0]][3]))
        for j in range(sides_b):
            m.tri(rings[-1][j], rings[-1][j + 1], tip)
    return m


def card_candidates(branches, prm, seed):
    rng = random.Random(seed)
    lo, hi = bounds(branches)
    centre = np.array([0.0, (lo[1] + hi[1]) * 0.42, 0.0])
    cands = []
    for br in branches:
        pts, rad = br.pts, br.rad
        N = len(pts)
        if br.level == 0:
            span = (0.78, 1.0)
        elif br.level == 1:
            span = (0.35, 1.0)
        else:
            span = (0.10, 1.0)
        L = float(np.sum(np.linalg.norm(np.diff(pts, axis=0), axis=1)))
        n = max(1, int(L * (7.0 if br.level >= 2 else 4.5)))
        for k in range(n):
            t = rng.uniform(*span)
            idx = min(N - 2, int(t * (N - 1)))
            if rad[idx] > 0.011 or pts[idx][1] < 0.20:
                continue
            q = pts[idx]; d = nrm(pts[idx + 1] - pts[idx])
            cands.append((q, d, br.level, t))
        # cartao terminal
        if pts[-1][1] > 0.25:
            cands.append((pts[-1], nrm(pts[-1] - pts[-2]), br.level, 1.0))
    rng.shuffle(cands)
    return cands, centre


def pick_cell(rng, cells):
    r = rng.random(); a = 0
    for c, w in cells:
        a += w
        if r <= a:
            return c
    return cells[-1][0]


def build_leaves(branches, prm, n_cards, size_mul, rows, cols, name, seed, cands, centre, outwards=0.45):
    m = Mesh(name)
    rng = random.Random(seed)
    sel = cands[:n_cards]
    for (q, d, level, t) in sel:
        out = nrm(q - centre)
        f = nrm(d * 0.55 + out * outwards + np.array([0, 0.12, 0]) + np.array([rng.gauss(0, .22), rng.gauss(0, .15), rng.gauss(0, .22)]))
        roll = nrm(np.array([rng.gauss(0, 1), rng.gauss(0, 1), rng.gauss(0, 1)]))
        s = nrm(np.cross(f, roll)); nn = np.cross(s, f)
        if np.dot(nn, out) < 0:
            nn = -nn
        Lc = rng.uniform(0.19, 0.29) * size_mul
        Wc = Lc * rng.uniform(0.78, 1.0)
        cell = pick_cell(rng, prm["cells"])
        u0 = (cell % 2) * 0.5 + 0.008; v0 = (0.5 if cell < 2 else 0.0) + 0.008
        us = 0.484
        # tom por manchas (copa seca irregular)
        patch = 0.5 + 0.5 * math.sin(q[0] * 5.1 + q[2] * 3.7) * math.sin(q[1] * 4.3 + 1.3)
        tone = np.array(prm["tone"]) * (0.90 + 0.20 * rng.random())
        tone = tone * 1.04 * (1.0 + (patch - 0.5) * np.array([0.22, 0.08, -0.14]))
        stA = stiff_at(q)
        bent_base = nrm(out * 0.75 + nn * 0.35)
        ids = []
        droop = rng.uniform(0.10, 0.28)
        cup = rng.uniform(0.10, 0.22)
        for r in range(rows + 1):
            v = r / rows
            for c in range(cols + 1):
                u = c / cols - 0.5
                pos = q + f * (Lc * v) + s * (Wc * u * (0.35 + 0.65 * math.sin(math.pi * min(1, v * 0.9 + 0.1))))
                pos = pos - nn * (cup * Lc * (u * 2) ** 2 * 0.5) + np.array([0, -1, 0]) * droop * Lc * v * v
                pos[1] = max(pos[1], 0.015)
                bn = nrm(bent_base + s * u * 0.35 + f * (v - 0.4) * 0.25)
                col = tuple(np.clip(tone / GAIN * (0.88 + 0.30 * v), 0, 1)) + (float(np.clip(stA * (0.9 + 0.1 * v) + 0.08 * v, 0, 1)),)
                ids.append(m.add(pos, bn, (u0 + us * (c / cols), v0 + us * v), col))
        for r in range(rows):
            for c in range(cols):
                a = ids[r * (cols + 1) + c]; b = ids[r * (cols + 1) + c + 1]
                cc = ids[(r + 1) * (cols + 1) + c + 1]; dd = ids[(r + 1) * (cols + 1) + c]
                m.tri(a, b, cc); m.tri(a, cc, dd)
    return m


LODS = {
    # sides, max wood level, card share, card size mul, rows, cols
    0: dict(sides=8, max_level=3, share=1.00, size=1.00, rows=3, cols=2),
    1: dict(sides=5, max_level=2, share=0.50, size=1.38, rows=2, cols=2),
    2: dict(sides=3, max_level=1, share=0.30, size=2.0, rows=1, cols=1),
}


def build_shrub(variant, lod):
    prm, branches = make_skeleton(variant)
    cands, centre = card_candidates(branches, prm, prm["seed"] + 77)
    L = LODS[lod]
    wood = build_wood(branches, prm, L["sides"], L["max_level"], f"S{variant+1}_L{lod}_Wood", prm["seed"] + lod)
    n = int(prm["cards"] * L["share"])
    leaves = build_leaves(branches, prm, n, L["size"], L["rows"], L["cols"], f"S{variant+1}_L{lod}_Leaf", prm["seed"] + 500 + lod, cands, centre)
    return wood, leaves


def export_bytes(meshes, path):
    import struct
    out = bytearray()
    out += struct.pack("<iii", 0x4D485A53, 1, len(meshes))      # "SZHM"
    for m in meshes:
        nb = m.name.encode("utf-8")
        out += bytes([len(nb)]) + nb
        nv = len(m.P); ni = len(m.T) * 3
        out += struct.pack("<ii", nv, ni)
        for p in m.P: out += struct.pack("<3f", *p)
        for n in m.N: out += struct.pack("<3f", *n)
        for u in m.UV: out += struct.pack("<2f", *u)
        for c in m.C: out += bytes(int(max(0, min(255, round(x * 255)))) for x in c)
        for t in m.T: out += struct.pack("<3i", *t)
    open(path, "wb").write(bytes(out))
    return len(out)


def load_bytes(path):
    """Le o .bytes exportado (mesmo formato do C# DesertShrubKit.Parse) -> {nome: Mesh}."""
    import struct
    b = open(path, "rb").read()
    mg, ver, cnt = struct.unpack_from("<iii", b, 0); o = 12
    assert mg == 0x4D485A53 and ver == 1
    out = {}
    for _ in range(cnt):
        ln = b[o]; o += 1; name = b[o:o + ln].decode(); o += ln
        nv, ni = struct.unpack_from("<ii", b, o); o += 8
        m = Mesh(name)
        P = struct.unpack_from("<%df" % (3 * nv), b, o); o += 12 * nv
        N = struct.unpack_from("<%df" % (3 * nv), b, o); o += 12 * nv
        U = struct.unpack_from("<%df" % (2 * nv), b, o); o += 8 * nv
        C = b[o:o + 4 * nv]; o += 4 * nv
        I = struct.unpack_from("<%di" % ni, b, o); o += 4 * ni
        for i in range(nv):
            m.P.append(P[3 * i:3 * i + 3]); m.N.append(N[3 * i:3 * i + 3]); m.UV.append(U[2 * i:2 * i + 2])
            m.C.append(tuple(c / 255.0 for c in C[4 * i:4 * i + 4]))
        m.T = [tuple(I[i:i + 3]) for i in range(0, ni, 3)]
        out[name] = m
    assert o == len(b), (o, len(b))
    return out


if __name__ == "__main__":
    for v in range(3):
        for l in range(3):
            w, lf = build_shrub(v, l)
            print(v, l, "wood", w.stats(), "leaf", lf.stats())
