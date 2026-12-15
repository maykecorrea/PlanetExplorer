"""Porte em Python do gerador ANTIGO do arbusto (KharDunPhase1EnvironmentPass.MakeShrub) so para o "antes" do sheet:
galhos prisma triangular (3 lados) em palito e 220 triangulos chapados de folha. NAO usado no jogo."""
import math, random
import numpy as np
from shrub_geometry import Mesh, nrm


def lin(c):
    return tuple((x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4) for x in c)


def build_old(seed=303, variant=0):
    r = random.Random(seed)
    m = Mesh("OLD")
    Rf = lambda a, b: a + r.random() * (b - a)
    c0 = lin((0.34, 0.27, 0.20)); c1 = lin((0.62, 0.52, 0.40))

    def branch(p0, d, ln, rad, depth, ca, cb):
        seg = 3
        d = nrm(np.array(d, float)); up = np.array([1.0, 0, 0]) if abs(d[1]) > 0.9 else np.array([0, 1.0, 0])
        s1 = nrm(np.cross(d, up)); s2 = nrm(np.cross(d, s1))
        prev = None; p = np.array(p0, float)
        for i in range(seg + 1):
            t = i / seg; rr = rad * (1 - t * 0.75)
            col = tuple(ca[k] + (cb[k] - ca[k]) * t for k in range(3)) + (1,)
            ring = []
            for k in range(3):
                an = k * 2.0944
                o = s1 * math.cos(an) + s2 * math.sin(an)
                ring.append(m.add(p + o * rr, o, (0, 0), col))
            if prev:
                for k in range(3):
                    k2 = (k + 1) % 3
                    m.tri(prev[k], ring[k], ring[k2]); m.tri(prev[k], ring[k2], prev[k2])
            prev = ring
            if i < seg:
                d = nrm(d + np.array([Rf(-0.25, 0.25), Rf(-0.05, 0.2), Rf(-0.25, 0.25)]))
                p = p + d * (ln / seg)
        if depth <= 0: return
        for _ in range(r.randint(2, 3) if depth >= 2 else r.randint(1, 2)):
            t = Rf(0.45, 0.9); bp = np.array(p0) + (p - np.array(p0)) * t
            nd = nrm(d + np.array([Rf(-0.9, 0.9), Rf(0, 0.5), Rf(-0.9, 0.9)]))
            branch(bp, nd, ln * Rf(0.45, 0.65), rad * 0.55, depth - 1, ca, cb)

    stems = r.randint(7, 10)
    for i in range(stems):
        ang = math.radians(i * (360.0 / stems) + Rf(-18, 18))
        z = Rf(0.4, 1.0)
        d = (math.sin(ang) * z, 1.0, math.cos(ang) * z)
        branch((Rf(-.08, .08), -0.02, Rf(-.08, .08)), d, Rf(0.6, 1.0), 0.03, 2, c0, c1)
    nv = len(m.P)
    for i in range(220):
        vi = r.randint(nv // 3, nv - 1); p = np.array(m.P[vi])
        if p[1] < 0.2: continue
        a = nrm(np.array([Rf(-1, 1), Rf(-.3, .6), Rf(-1, 1)])) * Rf(0.06, 0.10)
        b = nrm(np.cross(a, [0, 1, 0])) * Rf(0.03, 0.05)
        k = r.random()
        base = (0.74, 0.62, 0.36) if k < 0.5 else ((0.54, 0.54, 0.30) if k < 0.85 else (0.46, 0.58, 0.28))
        s = Rf(0.85, 1.12); col = lin(tuple(x * s for x in base)) + (1,)
        n = nrm(np.cross(a, b))
        i0 = m.add(p, n, (0, 0), col); i1 = m.add(p + a + b, n, (0, 0), col); i2 = m.add(p + a - b, n, (0, 0), col)
        m.tri(i0, i1, i2)
    return m
