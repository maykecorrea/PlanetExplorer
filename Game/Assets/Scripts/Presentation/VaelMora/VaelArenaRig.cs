using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>Paleta da emissão do chão (telégrafos diegéticos do design: azul neutro, dourado eco, violeta sentença, âmbar pêndulo/especial).</summary>
    public enum VaelArenaPalette { Azul = 0, Dourado = 1, Violeta = 2, Ambar = 3 }

    /// <summary>Um nicho de cristal endereçável (Mãos dos Nichos / Especial T2).</summary>
    [System.Serializable]
    public sealed class VaelArenaNiche
    {
        public int Index; public float AngleDeg;
        public Transform Root, Crystal, BeamOrigin;
        public Renderer[] CrystalRenderers;
        public Light Glow; public float GlowBase; // luz do cristal no nicho (rim/bounce no entalhe); segue SetNicheLit
    }

    /// <summary>
    /// Ganchos da arena final de Vael para o boss (feat/phase3-boss). Fica no root da arena (<c>VaelMoraWorld.ArenaRig</c>).
    /// Anéis da mandala (0 = centro … 7 = borda) acendem um a um; nichos acendem/apagam e dão a origem dos feixes; a emissão
    /// do chão troca de paleta; as galáxias do céu giram devagar e o Especial acelera (<see cref="GalaxySpeedMultiplier"/>).
    /// Tudo por MaterialPropertyBlock/instância própria — nenhum material compartilhado é alterado.
    /// </summary>
    public sealed class VaelArenaRig : MonoBehaviour
    {
        public static readonly Color[] PaletteHdr =
        {
            new Color(0.35f, 0.7f, 1.7f), new Color(1.7f, 1.15f, 0.35f), new Color(1.15f, 0.5f, 1.9f), new Color(1.9f, 0.8f, 0.2f),
        };

        public Renderer[] Rings = new Renderer[0];       // ArenaRing_0..7
        public float[] RingRadii = new float[0];
        public Renderer Mandala, FloorStone, FloorOverlay, GodRays;
        public Transform Sky;
        public Light ZenithLight;
        public readonly List<VaelArenaNiche> Niches = new List<VaelArenaNiche>();
        public float GalaxyDegPerSec = 0.5f;
        public float GalaxySpeedMultiplier = 1f;
        public VaelArenaPalette Palette { get; private set; } = VaelArenaPalette.Azul;

        private MaterialPropertyBlock _mpb, _empty;
        private readonly Dictionary<Renderer, int> _glowSlot = new Dictionary<Renderer, int>();
        private float[] _ringK = new float[0];
        private Color[] _ringColor = new Color[0];
        private float _floorK = 1f;

        /// <summary>Ângulos (0 = norte/+Z, horário) dos nichos que o boss usa (IVaelArena.NicheCrystals): 4 feixes nas diagonais.</summary>
        public static readonly float[] ActiveNicheAngles = { 45f, 135f, 225f, 315f };
        /// <summary>Índices em Niches dos 4 nichos ativos (os outros 31 são cenário).</summary>
        public int[] ActiveNiches { get; private set; } = new int[0];
        /// <summary>Cristal do k-ésimo nicho ativo (0..3) — para o adaptador IVaelArena.</summary>
        public Transform ActiveNicheCrystal(int k) => Niches[ActiveNiches[k]].Crystal;
        /// <summary>Luz do k-ésimo nicho ativo (0..3).</summary>
        public void SetActiveNicheLit(int k, float intensity, Color? color = null) { if (k >= 0 && k < ActiveNiches.Length) SetNicheLit(ActiveNiches[k], intensity, color); }

        public int RingCount => Rings.Length;
        public int NicheCount => Niches.Count;
        public float RingRadius(int i) => i >= 0 && i < RingRadii.Length ? RingRadii[i] : 0f;
        public Vector3 NicheBeamOrigin(int i) => Niches[i].BeamOrigin.position;

        public void Init()
        {
            _mpb = new MaterialPropertyBlock();
            _ringK = new float[Rings.Length]; _ringColor = new Color[Rings.Length];
            for (int i = 0; i < Rings.Length; i++) { _ringK[i] = 1f; _ringColor[i] = PaletteHdr[0]; }
            foreach (var r in AllFloorEmissive()) _glowSlot[r] = GlowSlot(r);
            SetPalette(VaelArenaPalette.Azul);
            var act = new List<int>();
            if (Niches.Count > 0) foreach (var a in ActiveNicheAngles) { int i = NicheNearestAngle(a); if (!act.Contains(i)) act.Add(i); }
            ActiveNiches = act.ToArray();
        }

        private IEnumerable<Renderer> AllFloorEmissive()
        {
            foreach (var r in Rings) if (r != null) yield return r;
            if (Mandala != null) yield return Mandala;
            if (FloorStone != null) yield return FloorStone;
            if (FloorOverlay != null) yield return FloorOverlay;
        }

        private static int GlowSlot(Renderer r)
        {
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++) if (m[i] != null && m[i].IsKeywordEnabled("_EMISSION")) return i;
            return -1;
        }

        private void Apply(Renderer r, Color hdr)
        {
            if (r == null || !_glowSlot.TryGetValue(r, out int slot) || slot < 0) return;
            r.GetPropertyBlock(_mpb, slot); _mpb.SetColor("_EmissionColor", hdr); r.SetPropertyBlock(_mpb, slot);
        }

        /// <summary>Troca a cor da emissão do chão inteiro (mandala, anéis, faixas radiais).</summary>
        public void SetPalette(VaelArenaPalette p, float intensity = 1f)
        {
            if (_mpb == null) Init();
            Palette = p; _floorK = intensity;
            var c = PaletteHdr[(int)p] * intensity;
            Apply(Mandala, c); Apply(FloorStone, c); Apply(FloorOverlay, c * 0.7f);
            for (int i = 0; i < Rings.Length; i++) { _ringColor[i] = PaletteHdr[(int)p]; _ringK[i] = intensity; Apply(Rings[i], c); }
        }

        /// <summary>Acende um anel (0 = centro). k: 0 apagado, 1 normal, 3–6 = explosão. cor opcional (padrão = paleta atual).</summary>
        public void SetRingGlow(int i, float k, Color? hdr = null)
        {
            if (_mpb == null) Init();
            if (i < 0 || i >= Rings.Length) return;
            _ringK[i] = k; if (hdr.HasValue) _ringColor[i] = hdr.Value;
            Apply(Rings[i], _ringColor[i] * k);
        }

        public void ResetRings() { for (int i = 0; i < Rings.Length; i++) SetRingGlow(i, _floorK, PaletteHdr[(int)Palette]); }

        /// <summary>Acende/apaga o cristal de um nicho (k 0 = apagado, 1 = base, 4+ = disparando). Cor padrão violeta-gelo.</summary>
        public void SetNicheLit(int i, float k, Color? hdr = null)
        {
            if (_mpb == null) Init();
            if (i < 0 || i >= Niches.Count) return;
            var col = (hdr ?? new Color(0.75f, 0.7f, 1.9f)) * k;
            var gl = Niches[i].Glow;
            if (gl != null) { gl.intensity = Niches[i].GlowBase * Mathf.Min(k, 3f); gl.enabled = k > 0.01f; if (hdr.HasValue) gl.color = new Color(hdr.Value.r, hdr.Value.g, hdr.Value.b).gamma; }
            foreach (var r in Niches[i].CrystalRenderers)
            {
                if (r == null) continue;
                if (Mathf.Approximately(k, 1f) && !hdr.HasValue)
                {
                    // volta ao material: limpa o bloco geral E os blocos por submesh (senão o brilho anterior fica preso)
                    _empty ??= new MaterialPropertyBlock(); r.SetPropertyBlock(null);
                    for (int s = 0; s < r.sharedMaterials.Length; s++) r.SetPropertyBlock(_empty, s);
                    continue;
                }
                for (int s = 0; s < r.sharedMaterials.Length; s++)
                {
                    var m = r.sharedMaterials[s]; if (m == null || !m.IsKeywordEnabled("_EMISSION")) continue;
                    r.GetPropertyBlock(_mpb, s); _mpb.SetColor("_EmissionColor", col); r.SetPropertyBlock(_mpb, s);
                }
            }
        }

        public void SetAllNichesLit(float k, Color? hdr = null) { for (int i = 0; i < Niches.Count; i++) SetNicheLit(i, k, hdr); }

        /// <summary>Nicho mais próximo de um ângulo (graus, 0 = norte/+Z, horário visto de cima).</summary>
        public int NicheNearestAngle(float deg)
        {
            int best = 0; float bd = 999f;
            for (int i = 0; i < Niches.Count; i++) { float d = Mathf.Abs(Mathf.DeltaAngle(deg, Niches[i].AngleDeg)); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        private void Update()
        {
            if (Sky != null) Sky.Rotate(0f, GalaxyDegPerSec * GalaxySpeedMultiplier * Time.deltaTime, 0f, Space.Self);
        }
    }
}
