# Layout compartilhado (Blender + gerador de texturas) do forro interno da tampa do baú articulado.
# Coordenadas no frame local da tampa (malha: y para cima, z para a frente, origem na dobradiça).
X0, X1 = -0.965, 0.974      # borda externa do forro (lábio) — tampa na linha da dobradiça: x -0.986..0.973
Z0, Z1 = 0.025, 1.595       #                                  z 0..1.613
Y_LIP = 0.002               # plano do lábio (logo acima da linha da dobradiça)
# anéis a partir da borda externa (metros): (largura, profundidade +=em relevo para o observador)
CH_OUT = 0.020; CH_OUT_DEPTH = 0.012     # bisel externo (filete dourado)
FRAME = 0.070                            # moldura de metal escuro
CH_IN = 0.018; CH_IN_DEPTH = -0.030      # bisel para dentro do painel rebaixado
MARGIN = 0.060                           # margem de couro (pesponto)
BEAD_UP, BEAD_TOP, BEAD_DN = 0.006, 0.008, 0.006; BEAD_H = 0.005   # friso dourado interno
D_FRAME0 = CH_OUT; D_FRAME1 = CH_OUT + FRAME
D_PANEL0 = D_FRAME1 + CH_IN
D_BEAD0 = D_PANEL0 + MARGIN; D_BEAD1 = D_BEAD0 + BEAD_UP + BEAD_TOP + BEAD_DN
D_RIVET = CH_OUT + FRAME * 0.5           # linha dos rebites (centro da moldura)
FILETE_W = 0.008
RIVET_R = 0.016
CX, CZ = (X0 + X1) / 2, (Z0 + Z1) / 2    # centro do medalhão da runa
MED_R0, MED_R1 = 0.290, 0.300            # medalhão: topo / saia
MED_RING0 = 0.262                        # anel dourado do medalhão: MED_RING0..MED_R1
TEX = 2048
def rivets():
    pts = []
    xa, xb = X0 + D_RIVET, X1 - D_RIVET
    za, zb = Z0 + D_RIVET, Z1 - D_RIVET
    def run(a, b, n): return [a + (b - a) * i / n for i in range(n + 1)]
    nx = max(2, round((xb - xa) / 0.24)); nz = max(2, round((zb - za) / 0.24))
    for x in run(xa, xb, nx): pts += [(x, za), (x, zb)]
    for z in run(za, zb, nz)[1:-1]: pts += [(xa, z), (xb, z)]
    return pts
def uv(x, z): return ((x - X0) / (X1 - X0), (z - Z0) / (Z1 - Z0))
