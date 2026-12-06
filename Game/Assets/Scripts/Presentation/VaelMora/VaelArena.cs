using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>Anel de bronze da mandala (raios em metros a partir do centro da MandalaFloor).</summary>
    [System.Serializable]
    public struct VaelArenaRing
    {
        public float InnerRadius, OuterRadius;
        public Renderer Renderer; // opcional: brilho do anel (a arena controla o material)
    }

    /// <summary>
    /// Contrato da arena do Vael (feat/phase3-arena implementa). Nomes combinados no NOTES.md:
    /// MandalaFloor (centro, y = chão), ArenaRings (de dentro para fora), NicheCrystals (4+ nichos), BossSpawn.
    /// </summary>
    public interface IVaelArena
    {
        Transform MandalaFloor { get; }
        IReadOnlyList<VaelArenaRing> ArenaRings { get; }
        IReadOnlyList<Transform> NicheCrystals { get; }
        Transform BossSpawn { get; }
        /// <summary>Acende/apaga o anel (telégrafo diegético). intensity 0 = apagado.</summary>
        void SetRingGlow(int ring, Color color, float intensity);
        /// <summary>Luz do cristal do nicho (Especial apaga todos; Mãos dos Nichos acende).</summary>
        void SetNicheGlow(int niche, Color color, float intensity);
    }

    public static class VaelArenaUtil
    {
        public static VmVec2 Flat(Vector3 p) => new VmVec2(p.x, p.z);
        public static Vector3 World(VmVec2 p, float y) => new Vector3(p.X, y, p.Z);

        public static VaelArenaGeometry ToGeometry(IVaelArena a)
        {
            var c = a.MandalaFloor != null ? a.MandalaFloor.position : Vector3.zero;
            var g = new VaelArenaGeometry { Center = Flat(c) };
            float maxR = 0f;
            if (a.ArenaRings != null) foreach (var r in a.ArenaRings) { g.Rings.Add((r.InnerRadius, r.OuterRadius)); maxR = Mathf.Max(maxR, r.OuterRadius); }
            if (a.NicheCrystals != null) foreach (var n in a.NicheCrystals) if (n != null) g.Niches.Add(Flat(n.position));
            g.ArenaRadius = maxR > 1f ? maxR : 26f;
            if (g.Rings.Count == 0 || g.Niches.Count == 0)
            {
                var d = VaelArenaGeometry.Default(g.Center, g.ArenaRadius);
                if (g.Rings.Count == 0) g.Rings.AddRange(d.Rings);
                if (g.Niches.Count == 0) g.Niches.AddRange(d.Niches);
            }
            return g;
        }
    }

    /// <summary>
    /// Arena substituta (greybox) até o merge de feat/phase3-arena: mandala plana com anéis em LineRenderer e 4 nichos de cristal.
    /// Só lógica/telegrafia — a arte final é da arena.
    /// </summary>
    public sealed class VaelArenaProxy : MonoBehaviour, IVaelArena
    {
        private readonly List<VaelArenaRing> _rings = new List<VaelArenaRing>();
        private readonly List<Transform> _niches = new List<Transform>();
        private readonly List<LineRenderer> _ringLines = new List<LineRenderer>();
        private readonly List<Light> _nicheLights = new List<Light>();
        public Transform MandalaFloor { get; private set; }
        public Transform BossSpawn { get; private set; }
        public IReadOnlyList<VaelArenaRing> ArenaRings => _rings;
        public IReadOnlyList<Transform> NicheCrystals => _niches;

        public static VaelArenaProxy Build(Transform parent, Vector3 center, float radius = 26f, int rings = 5, int niches = 4)
        {
            var go = new GameObject("VaelArenaProxy"); go.transform.SetParent(parent, false); go.transform.position = center;
            var a = go.AddComponent<VaelArenaProxy>();
            a.MandalaFloor = go.transform;
            a.BossSpawn = new GameObject("BossSpawn").transform; a.BossSpawn.SetParent(go.transform, false);
            var geo = VaelArenaGeometry.Default(new VmVec2(0f, 0f), radius, rings, niches);
            var lineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            for (int i = 0; i < geo.Rings.Count; i++)
            {
                var (inner, outer) = geo.Rings[i];
                var lr = new GameObject("ArenaRing_" + i).AddComponent<LineRenderer>(); lr.transform.SetParent(go.transform, false);
                lr.useWorldSpace = false; lr.loop = true; lr.positionCount = 96; lr.widthMultiplier = 0.18f; lr.sharedMaterial = lineMat;
                float r = (inner + outer) * 0.5f;
                for (int k = 0; k < 96; k++) { float t = k / 96f * Mathf.PI * 2f; lr.SetPosition(k, new Vector3(Mathf.Sin(t) * r, 0.04f, Mathf.Cos(t) * r)); }
                lr.startColor = lr.endColor = new Color(0.35f, 0.28f, 0.18f);
                a._ringLines.Add(lr);
                a._rings.Add(new VaelArenaRing { InnerRadius = inner, OuterRadius = outer, Renderer = lr });
            }
            for (int i = 0; i < geo.Niches.Count; i++)
            {
                var n = GameObject.CreatePrimitive(PrimitiveType.Cube); n.name = "NicheCrystal_" + i; Object.DestroyImmediate(n.GetComponent<Collider>());
                n.transform.SetParent(go.transform, false); n.transform.localPosition = new Vector3(geo.Niches[i].X, 3f, geo.Niches[i].Z);
                n.transform.localScale = new Vector3(1.2f, 4f, 1.2f); n.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                var l = new GameObject("Glow").AddComponent<Light>(); l.transform.SetParent(n.transform, false); l.type = LightType.Point; l.range = 12f; l.intensity = 0.6f; l.color = new Color(0.7f, 0.6f, 1f);
                a._niches.Add(n.transform); a._nicheLights.Add(l);
            }
            return a;
        }

        public void SetRingGlow(int ring, Color color, float intensity)
        {
            if (ring < 0 || ring >= _ringLines.Count) return;
            var c = Color.Lerp(new Color(0.35f, 0.28f, 0.18f), color, Mathf.Clamp01(intensity));
            _ringLines[ring].startColor = _ringLines[ring].endColor = c;
            _ringLines[ring].widthMultiplier = 0.18f + 0.5f * Mathf.Clamp01(intensity);
        }

        public void SetNicheGlow(int niche, Color color, float intensity)
        {
            if (niche < 0 || niche >= _nicheLights.Count) return;
            _nicheLights[niche].color = color; _nicheLights[niche].intensity = intensity * 4f;
        }
    }
}
