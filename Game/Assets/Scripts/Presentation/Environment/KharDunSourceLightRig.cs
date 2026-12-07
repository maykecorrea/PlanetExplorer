using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Luz VIVA das fontes do cenário (Mayke 06/12: "coloca uma luz maior nos cristais do ambiente, ao ponto de iluminar
    /// os monstros, e também nos fogos"). Regra fixa: cristal e fogo ILUMINAM a cena de verdade, não só brilham.
    /// Roda no carregamento do mapa (KharDunSceneRuntimeController.InitializeRuntime), é idempotente e não mexe na cena salva:
    /// - todo cristal de cenário (prop_crystal_cluster, cristal_destino*, prop_crystal_pedestal, prop_crystal_lantern, ZA_*)
    ///   ganha uma pontual da cor dele, alta (≈3 m) para a poça ser larga e pegar monstro e herói a 6–10 m; pulso suave;
    /// - fogueira/braseiro/fogo da nave e lanterna de mina: a luz que já existe sobe para o novo piso (nunca desce);
    ///   fogo sem luz ganha uma; flicker continua no KharDunEnvLight;
    /// - sem sombra (as sombras continuam só nas luzes-chave escolhidas pelo orçamento);
    /// - cristais colados (&lt; <see cref="MergeRadius"/>) dividem uma luz só (nada de pilha de pontuais iguais);
    /// - modo leve: não cria luz nova (só sobe as que já existem; o PerformanceProfile mantém 3 por quadro).
    /// Cristal do destino, núcleo da Gênese e luzes de gameplay (Steady) não são tocados aqui.
    /// API ESTÁVEL: <see cref="Apply"/>(bool caveScene), <see cref="RaiseTo"/>, <see cref="TuningFor"/>, <see cref="RigLightName"/>
    /// ("Light_FonteViva"); KharDunEnvLight.IrradianceAt/EvaluateForBatch/LanternScale idem. Luz própria de monstro/chefe
    /// (ex.: coração do Colosso) deve ser KharDunEnvLight (Mode=Steady/Fire) para entrar no orçamento Forward+ (MaxActiveDesktop=20).
    /// </summary>
    public static class KharDunSourceLightRig
    {
        public enum SourceKind { Crystal = 0, Campfire = 1, SmallFire = 2, Torch = 3 }

        public const string RigLightName = "Light_FonteViva";
        /// <summary>Cristais mais perto que isto dividem a mesma luz.</summary>
        public const float MergeRadius = 3.5f;
        /// <summary>Luz existente (do passe de cena) mais perto que isto no plano é "a luz desta fonte".</summary>
        public const float AdoptRadius = 2.6f;

        public static readonly string[] CrystalPropKeys =
        {
            "prop_crystal_cluster", "cristal_destino", "prop_crystal_pedestal", "prop_crystal_lantern", "ZA_prop_crystal_cluster", "ZA_Cristal"
        };

        public struct Tuning
        {
            public float Intensity;
            public float Range;
            /// <summary>Altura da luz acima do chão da fonte (m). Mais alto = poça mais larga e menos estouro perto.</summary>
            public float Height;
            public float Priority;
            public KharDunEnvLight.Mode Mode;
            public float PulseAmount;
        }

        /// <summary>Piso de cada tipo (valores medidos nas capturas da câmera tática; ver KharDunLightingProfile).</summary>
        public static Tuning TuningFor(SourceKind k)
        {
            switch (k)
            {
                case SourceKind.Crystal:
                    return new Tuning
                    {
                        Intensity = KharDunLightingProfile.Crystal.Intensity, Range = KharDunLightingProfile.Crystal.Range,
                        Height = KharDunLightingProfile.CrystalLightHeight, Priority = KharDunLightingProfile.Crystal.Priority,
                        Mode = KharDunEnvLight.Mode.CrystalPulse, PulseAmount = 0.15f
                    };
                case SourceKind.Campfire:
                    return new Tuning
                    {
                        Intensity = KharDunLightingProfile.Campfire.Intensity, Range = KharDunLightingProfile.Campfire.Range,
                        Height = KharDunLightingProfile.FireLightHeight, Priority = KharDunLightingProfile.Campfire.Priority,
                        Mode = KharDunEnvLight.Mode.Fire
                    };
                case SourceKind.SmallFire:
                    return new Tuning
                    {
                        Intensity = KharDunLightingProfile.Campfire.Intensity * 0.6f, Range = KharDunLightingProfile.Campfire.Range * 0.8f,
                        Height = KharDunLightingProfile.FireLightHeight, Priority = 1.6f, Mode = KharDunEnvLight.Mode.Fire
                    };
                default:
                    return new Tuning
                    {
                        Intensity = KharDunLightingProfile.CaveLantern.Intensity, Range = KharDunLightingProfile.CaveLantern.Range,
                        Height = 0f, Priority = KharDunLightingProfile.CaveLantern.Priority, Mode = KharDunEnvLight.Mode.Torch
                    };
            }
        }

        /// <summary>true se o nome é de um prop de cristal de cenário (prefixo, sem caixa).</summary>
        public static bool IsCrystalPropName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            for (int i = 0; i < CrystalPropKeys.Length; i++)
                if (n.StartsWith(CrystalPropKeys[i], StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Cor da luz a partir da emissão/núcleo do material (saturada, brilho 1). Sem pista = ciano #5CCBFF.</summary>
        public static Color HueFrom(Color emission, Color fallback)
        {
            float mx = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b));
            if (mx < 0.05f) return fallback;
            var c = new Color(emission.r / mx, emission.g / mx, emission.b / mx, 1f);
            // muito branco lê como lâmpada: puxa um pouco para a cor de reserva
            float mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            if (mn > 0.8f) c = Color.Lerp(c, fallback, 0.5f);
            return c;
        }

        /// <summary>Sobe uma luz para o piso (nunca abaixa o que já é mais forte).</summary>
        public static void RaiseTo(Light l, KharDunEnvLight el, Tuning t)
        {
            if (l == null) return;
            float bi = el != null && el.BaseIntensity > 0f ? el.BaseIntensity : l.intensity;
            float br = el != null && el.BaseRange > 0f ? el.BaseRange : l.range;
            bi = Mathf.Max(bi, t.Intensity);
            br = Mathf.Max(br, t.Range);
            l.intensity = bi;
            l.range = br;
            if (el != null) { el.BaseIntensity = bi; el.BaseRange = br; el.Priority = Mathf.Max(el.Priority, t.Priority); }
        }

        private struct CrystalSrc { public Transform Root; public Bounds B; public Color Hue; }

        private static readonly List<CrystalSrc> Crystals = new List<CrystalSrc>(32);
        private static readonly List<Vector3> Lit = new List<Vector3>(32);

        /// <summary>Aplica o rig na cena ativa. Retorna quantas luzes foram criadas + ajustadas.</summary>
        public static int Apply(bool caveScene)
        {
            bool low = PerformanceProfile.IsLowSpec;
            int changed = 0;
            var envLights = UnityEngine.Object.FindObjectsByType<KharDunEnvLight>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            // ---------------- CRISTAIS ----------------
            Crystals.Clear();
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!IsCrystalPropName(t.name) || t.name.StartsWith("Light_", StringComparison.Ordinal)) continue;
                bool nested = false;
                for (var p = t.parent; p != null && !nested; p = p.parent) nested = IsCrystalPropName(p.name);
                if (nested) continue;
                if (!TryBounds(t, out Bounds b, out Color emi)) continue;
                Crystals.Add(new CrystalSrc { Root = t, B = b, Hue = HueFrom(emi, KharDunLightingProfile.Crystal.Color) });
            }
            Lit.Clear();
            var tc = TuningFor(SourceKind.Crystal);
            foreach (var c in Crystals)
            {
                Vector3 center = c.B.center;
                bool merged = false;
                foreach (var p in Lit) if (FlatDist(p, center) < MergeRadius) { merged = true; break; }
                if (merged) continue;
                Lit.Add(center);

                float ground = c.B.min.y;
                Vector3 pos = new Vector3(center.x, Mathf.Max(ground + tc.Height, c.B.max.y + 0.6f), center.z);
                // já tem luz fria (do passe da cena ou deste rig)? sobe ela e reposiciona alto
                KharDunEnvLight have = null;
                foreach (var el in envLights)
                {
                    if (el == null || el.LightMode != KharDunEnvLight.Mode.CrystalPulse) continue;
                    var l = el.GetComponent<Light>();
                    if (l == null || l.type != LightType.Point || l.color.b < l.color.r) continue;
                    if (FlatDist(el.transform.position, center) > AdoptRadius) continue;
                    have = el; break;
                }
                if (have == null)
                {
                    var existing = c.Root.Find(RigLightName);
                    if (existing != null) have = existing.GetComponent<KharDunEnvLight>();
                }
                if (have == null && low) continue; // modo leve: sem luz nova
                Light light;
                if (have == null)
                {
                    var go = new GameObject(RigLightName);
                    go.transform.SetParent(c.Root, true);
                    light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.shadows = LightShadows.None;
                    light.color = c.Hue;
                    light.intensity = tc.Intensity;
                    light.range = tc.Range;
                    have = go.AddComponent<KharDunEnvLight>();
                    have.LightMode = tc.Mode;
                    have.AllowShadows = false;
                    have.CullDistance = caveScene ? 34f : 38f;
                }
                else light = have.GetComponent<Light>();
                have.transform.position = pos;
                have.PulseAnchor = c.Root;
                have.PulseAmount = tc.PulseAmount;
                RaiseTo(light, have, tc);
                light.shadows = LightShadows.None;
                have.AllowShadows = false;
                changed++;
            }

            // ---------------- FOGO ----------------
            var fireRoots = new List<Transform>();
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.name == "Chamas" && t.parent != null && t.parent.Find("Brasas") != null && !fireRoots.Contains(t.parent)) fireRoots.Add(t.parent);
            foreach (var root in fireRoots)
            {
                bool camp = root.name.IndexOf("Fogueira", StringComparison.OrdinalIgnoreCase) >= 0
                            || root.name.IndexOf("Braseiro", StringComparison.OrdinalIgnoreCase) >= 0;
                var tf = TuningFor(camp ? SourceKind.Campfire : SourceKind.SmallFire);
                KharDunEnvLight have = null;
                foreach (var el in envLights)
                {
                    if (el == null || el.LightMode != KharDunEnvLight.Mode.Fire) continue;
                    if (FlatDist(el.transform.position, root.position) > AdoptRadius + 0.6f) continue;
                    have = el; break;
                }
                if (have == null)
                {
                    var existing = root.Find(RigLightName);
                    if (existing != null) have = existing.GetComponent<KharDunEnvLight>();
                }
                if (have == null)
                {
                    // fogo pequeno colado num fogo com luz: a luz vizinha já cobre
                    bool covered = false;
                    foreach (var el in envLights)
                        if (el != null && el.LightMode == KharDunEnvLight.Mode.Fire && FlatDist(el.transform.position, root.position) < MergeRadius + 1.5f) { covered = true; break; }
                    if (covered || low) continue;
                    var go = new GameObject(RigLightName);
                    go.transform.SetParent(root, false);
                    go.transform.position = root.position + Vector3.up * tf.Height;
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.shadows = LightShadows.None;
                    l.color = new Color(1f, 0.62f, 0.30f);
                    l.intensity = tf.Intensity; l.range = tf.Range;
                    have = go.AddComponent<KharDunEnvLight>();
                    have.LightMode = KharDunEnvLight.Mode.Fire;
                    have.AllowShadows = false;
                    have.CullDistance = caveScene ? 34f : 38f;
                }
                else
                {
                    // luz do fogo um pouco mais alta: poça larga (o flicker mexe só alguns cm em volta da base)
                    var p = have.transform.position;
                    float want = root.position.y + tf.Height;
                    if (p.y < want) have.transform.position = new Vector3(p.x, want, p.z);
                }
                RaiseTo(have.GetComponent<Light>(), have, tf);
                changed++;
            }

            // ---------------- LANTERNA / TOCHA DE MINA ----------------
            var tt = TuningFor(SourceKind.Torch);
            foreach (var el in envLights)
            {
                if (el == null || el.LightMode != KharDunEnvLight.Mode.Torch) continue;
                RaiseTo(el.GetComponent<Light>(), el, tt);
                changed++;
            }
            return changed;
        }

        private static float FlatDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static bool TryBounds(Transform root, out Bounds b, out Color emission)
        {
            b = default;
            emission = Color.black;
            bool any = false;
            float best = 0f;
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    Color e = Color.black;
                    if (m.HasProperty("_CoreColor")) e = m.GetColor("_CoreColor");
                    else if (m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION")) e = m.GetColor("_EmissionColor");
                    float mx = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
                    if (mx > best) { best = mx; emission = e; }
                }
            }
            return any && b.size.sqrMagnitude > 1e-4f && b.size.magnitude < 40f;
        }
    }
}
