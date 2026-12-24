using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Arbustos secos refeitos (galhos orgânicos + folhagem em cartões alpha-cutout, 3 formas, 3 LODs por instância).
    /// Os tipos "Arbusto seco *" gravados na cena (malha antiga de triângulos chapados) são redirecionados em runtime
    /// para o <see cref="DesertShrubKit"/>, mantendo as MESMAS instâncias (posição, giro, escala) do .bytes — densidade intacta.
    /// </summary>
    public sealed partial class KharDunZoneAVegetation
    {
        public const string ShrubTypePrefix = "Arbusto seco";
        /// <summary>Distâncias (m) de troca de LOD por instância (LOD0 perto, LOD1 médio, LOD2 longe).</summary>
        public const float ShrubLod0Distance = 26f, ShrubLod1Distance = 58f;
        /// <summary>Meia largura (m) da faixa de cross-fade entre LODs: nela a instância é desenhada nos dois LODs e o dither mistura.</summary>
        public const float ShrubLodFadeHalfWidth = 6f;
        private const int BatchSize = 1023;

        private List<Chunk> _shrubChunks;
        private DesertShrubKit _kit;
        private float _shrubFar = 120f, _shrubFull = 70f;
        private Matrix4x4[][] _shrubBuf;
        private int[] _shrubCnt;
        private int _shrubAlphaCheckFrame = -999;
        private float _lodFadeL0 = -1f, _lodFadeL1 = -1f;

        /// <summary>Quantas instâncias de arbusto são desenhadas pelo kit novo (0 = kit indisponível, desenho antigo).</summary>
        public int ShrubKitInstances
        {
            get
            {
                EnsureBuilt();
                int n = 0;
                if (_shrubChunks != null) foreach (var c in _shrubChunks) n += c.M.Length;
                return n;
            }
        }

        private static bool IsShrubType(TypeDef t) =>
            t != null && !string.IsNullOrEmpty(t.Name) && (
                t.Name.StartsWith(ShrubTypePrefix, StringComparison.OrdinalIgnoreCase)
                || t.Name.StartsWith("Arbusto", StringComparison.OrdinalIgnoreCase)
                || t.Name.StartsWith("Moita", StringComparison.OrdinalIgnoreCase)
                || t.Name.StartsWith("Planta", StringComparison.OrdinalIgnoreCase));

        /// <summary>Chamado no fim do EnsureBuilt: tira os pedaços dos tipos de arbusto da lista antiga e os entrega ao kit.</summary>
        private void PrepareShrubs()
        {
            _shrubChunks = null;
            _kit = DesertShrubKit.Shared;
            if (_kit == null || _chunks == null) return;
            var acc = new List<Chunk>();
            for (int t = 0; t < Types.Length && t < _chunks.Length; t++)
            {
                if (!IsShrubType(Types[t]) || _chunks[t] == null) continue;
                _shrubFar = Types[t].DrawDistance; _shrubFull = Types[t].FullDensityDistance;
                foreach (var c in _chunks[t])
                {
                    c.V = new byte[c.M.Length];
                    for (int i = 0; i < c.M.Length; i++)
                    {
                        Vector3 p = c.M[i].GetColumn(3);
                        c.V[i] = (byte)DesertShrubKit.VariantFor(p.x, p.z);
                    }
                    c.Bounds.Expand(4f); // copa de ate ~3 m com a escala do arbusto
                    acc.Add(c);
                }
                _chunks[t] = null; // não desenha mais a malha antiga
            }
            _shrubChunks = acc.Count > 0 ? acc : null;
        }

        private void RefreshShrubAlphaMode()
        {
            int f = Time.frameCount;
            if (f - _shrubAlphaCheckFrame < 30 && _shrubAlphaCheckFrame >= 0) return;
            _shrubAlphaCheckFrame = f;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool a2c = urp != null && urp.msaaSampleCount > 1;
            if (a2c != _kit.AlphaToCoverage || f <= 1) _kit.SetAlphaToCoverage(a2c);
        }

        private void DrawShrubs(Camera cam, Vector3 cp, float effDensity, float effDistance)
        {
            if (_shrubChunks == null || _kit == null) return;
            RefreshShrubAlphaMode();
            if (_shrubBuf == null)
            {
                _shrubBuf = new Matrix4x4[DesertShrubKit.Variants * DesertShrubKit.Lods][];
                for (int i = 0; i < _shrubBuf.Length; i++) _shrubBuf[i] = new Matrix4x4[BatchSize];
                _shrubCnt = new int[_shrubBuf.Length];
            }
            Array.Clear(_shrubCnt, 0, _shrubCnt.Length);
            bool castShrubShadows = GameSettingsManager.ActiveQualityProfile.ShadowsEnabled;
            bool nearShadowsOnly = PerformanceProfile.IsReducedQuality;
            float far = _shrubFar * effDistance, full = _shrubFull * effDistance;
            float sc = Mathf.Clamp(effDistance, 0.55f, 1.5f);
            float l0 = ShrubLod0Distance * sc, l1 = ShrubLod1Distance * sc;
            float hw = ShrubLodFadeHalfWidth;
            if (!Mathf.Approximately(l0, _lodFadeL0) || !Mathf.Approximately(l1, _lodFadeL1))
            {
                _lodFadeL0 = l0; _lodFadeL1 = l1;
                _kit.SetLodFade(l0, l1, hw);
            }
            float farSq = far * far;
            var bounds = new Bounds(cp, Vector3.one * (far * 2f + 16f));
            foreach (var c in _shrubChunks)
            {
                float d = Mathf.Sqrt(c.Bounds.SqrDistance(cp));
                if (d > far) continue;
                if (!GeometryUtility.TestPlanesAABB(_planes, c.Bounds)) continue;
                float frac = d <= full ? 1f : Mathf.Lerp(1f, 0.25f, (d - full) / Mathf.Max(1f, far - full));
                int count = Mathf.Clamp(Mathf.RoundToInt(c.M.Length * frac * effDensity), 0, c.M.Length);
                for (int i = 0; i < count; i++)
                {
                    Vector3 p = c.M[i].GetColumn(3);
                    float dx = p.x - cp.x, dy = p.y - cp.y, dz = p.z - cp.z;
                    float dsq = dx * dx + dy * dy + dz * dz;
                    if (dsq > farSq) continue;
                    float dist = Mathf.Sqrt(dsq);
                    // cada LOD recebe a instância enquanto sua visibilidade > 0 (na faixa de cross-fade entra nos dois)
                    for (int lod = 0; lod < DesertShrubKit.Lods; lod++)
                    {
                        if (DesertShrubKit.LodVisibility(lod, dist, l0, l1, hw) <= 0f) continue;
                        int slot = c.V[i] * DesertShrubKit.Lods + lod;
                        _shrubBuf[slot][_shrubCnt[slot]++] = c.M[i];
                        if (_shrubCnt[slot] == BatchSize) FlushShrub(cam, slot, bounds, castShrubShadows, nearShadowsOnly);
                    }
                }
            }
            for (int s = 0; s < _shrubCnt.Length; s++) if (_shrubCnt[s] > 0) FlushShrub(cam, s, bounds, castShrubShadows, nearShadowsOnly);
        }

        private void FlushShrub(Camera cam, int slot, Bounds bounds, bool castShrubShadows, bool nearShadowsOnly)
        {
            int n = _shrubCnt[slot];
            _shrubCnt[slot] = 0;
            if (n <= 0) return;
            int lod = slot % DesertShrubKit.Lods;
            var shadows = castShrubShadows && (nearShadowsOnly ? lod == 0 : lod <= 1) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            var rpWood = new RenderParams(_kit.WoodMaterials[lod]) { camera = cam, layer = gameObject.layer, shadowCastingMode = shadows, receiveShadows = true, worldBounds = bounds };
            var rpLeaf = new RenderParams(_kit.LeafMaterials[lod]) { camera = cam, layer = gameObject.layer, shadowCastingMode = shadows, receiveShadows = true, worldBounds = bounds };
            Graphics.RenderMeshInstanced(rpWood, _kit.Wood[slot], 0, _shrubBuf[slot], n);
            Graphics.RenderMeshInstanced(rpLeaf, _kit.Leaf[slot], 0, _shrubBuf[slot], n);
        }
    }
}
