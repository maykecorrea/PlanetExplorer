using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// Reator de cristais da Sala de Máquinas (Deck 2) "vivo": cristais pulsando (HDR/bloom) com a energia subindo do
    /// cacho de baixo para o de cima, feixe central + arcos elétricos atravessando o anel dourado, motes subindo nos vidros,
    /// casca de vidro com fresnel/refração animada, anel com veios girando, anéis de luz no piso, conduíte de pulsos no
    /// piso até o corredor e luz cintilante. Medidas tiradas da malha real (mothership_deck2_engineroom): centro (0.22, 1.37).
    /// </summary>
    public sealed class ReactorEnergyFx
    {
        public static readonly Vector3 Center = new Vector3(0.22f, 0f, 1.37f);
        public const float FloorY = 0.232f;
        // vidros e cachos (bounds reais das malhas object_0004_*)
        public const float LowerGlassY0 = 0.99f, LowerGlassY1 = 2.67f, UpperGlassY0 = 3.35f, UpperGlassY1 = 5.33f, GlassRadius = 1.14f;
        public const float LowerCrystalTopY = 2.25f, UpperCrystalBottomY = 3.95f, RingY0 = 2.60f, RingY1 = 3.42f;

        private readonly GameObject _root;
        private readonly ShipAliveTier _tier;
        private readonly List<LineRenderer> _arcs = new List<LineRenderer>();
        private readonly List<float> _arcAngles = new List<float>();
        private readonly Transform _lowerGlow, _upperGlow, _runeRingA, _runeRingB, _boreGlow;
        private readonly Material _lowerGlowMat, _upperGlowMat, _coreMat, _pulseMat, _boreMat;
        private readonly List<Transform> _pulses = new List<Transform>();
        private readonly Light _light;
        private readonly List<(Renderer r, int idx, Color baseEmission, bool upper)> _crystals = new List<(Renderer, int, Color, bool)>();
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        private readonly List<ParticleSystem> _motes = new List<ParticleSystem>();
        private float _lastArcRebuild = -99f;
        private int _arcSeed = 1;

        public GameObject Root => _root;
        public int CrystalRendererCount => _crystals.Count;

        public ReactorEnergyFx(Transform parent, GameObject deck2Room, ShipAliveTier tier)
        {
            _tier = tier;
            _root = new GameObject("ShipAlive_ReactorEnergy");
            _root.transform.SetParent(parent, false);
            var c = Center;
            var t = _root.transform;
            Color cyan = new Color(0.25f, 1.45f, 2.3f, 1f);
            Color white = new Color(1.6f, 2.6f, 3.2f, 1f);
            Color gold = new Color(2.6f, 1.65f, 0.45f, 1f);

            // 1) Casca de vidro "viva" (fresnel + faixas que sobem)
            var glassMat = ShipAliveKit.Energy("Reactor_GlassShell", new Color(0.08f, 0.5f, 0.9f, 1f), new Color(0.9f, 2.2f, 3.0f, 1f), 3f, speed: 0.22f, freq: 2.2f, sharp: 6f, alpha: 0.30f, endFade: 0.06f, noise: 0.5f);
            glassMat.SetFloat("_FresnelPow", 3.6f);
            ShipAliveKit.MeshObject("Reactor_GlassShell_Lower", t, ShipAliveKit.Cylinder(GlassRadius, GlassRadius, LowerGlassY1 - LowerGlassY0, 48, "ReactorGlassLower"), glassMat, new Vector3(c.x, LowerGlassY0, c.z));
            ShipAliveKit.MeshObject("Reactor_GlassShell_Upper", t, ShipAliveKit.Cylinder(GlassRadius, GlassRadius, UpperGlassY1 - UpperGlassY0, 48, "ReactorGlassUpper"), glassMat, new Vector3(c.x, UpperGlassY0, c.z));

            // 2) Feixe central (energia subindo de baixo para cima pelo anel)
            _coreMat = ShipAliveKit.Energy("Reactor_CoreBeam", cyan, new Color(1.1f, 1.8f, 2.2f, 1f), 0f, speed: 1.6f, freq: 3.2f, sharp: 5f, baseLevel: 0.22f, alpha: 0.95f, endFade: 0.12f, noise: 0.25f);
            var core = ShipAliveKit.Line("Reactor_CoreBeam", t, _coreMat, 0.09f, 2);
            core.SetPosition(0, new Vector3(c.x, 1.75f, c.z));
            core.SetPosition(1, new Vector3(c.x, 4.75f, c.z));
            var coreOuter = ShipAliveKit.Line("Reactor_CoreBeamHalo", t, ShipAliveKit.Energy("Reactor_CoreHalo", new Color(0.12f, 0.65f, 1.15f, 1f), cyan, 0f, speed: 0.9f, freq: 2f, sharp: 1.5f, baseLevel: 0.25f, alpha: 0.40f, endFade: 0.2f), 0.22f, 2);
            coreOuter.SetPosition(0, new Vector3(c.x, 1.8f, c.z));
            coreOuter.SetPosition(1, new Vector3(c.x, 4.7f, c.z));

            // 3) Arcos elétricos entre os cachos (regerados ~12x/s)
            int arcCount = tier == ShipAliveTier.High ? 4 : 2;
            var arcMat = ShipAliveKit.Energy("Reactor_Arc", new Color(0.5f, 1.8f, 2.8f, 1f), new Color(2.4f, 3.0f, 3.4f, 1f), 0f, speed: 3.2f, freq: 2.5f, sharp: 2f, baseLevel: 0.55f, alpha: 1f, endFade: 0.08f, noise: 0.7f);
            for (int i = 0; i < arcCount; i++)
            {
                var lr = ShipAliveKit.Line("Reactor_Arc_" + i, t, arcMat, 0.03f, 14);
                lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.6f));
                _arcs.Add(lr);
                _arcAngles.Add(i * (360f / arcCount) + 20f);
            }

            // 4) Trilhos verticais de luz (8 barras de vidro do modelo) com pulsos subindo
            var railMat = ShipAliveKit.Energy("Reactor_Rail", new Color(0.2f, 1.1f, 1.9f, 1f), white, 0f, speed: 0.9f, freq: 3f, sharp: 6f, baseLevel: 0.12f, alpha: 0.9f, endFade: 0.05f, noise: 0.2f);
            int rails = tier == ShipAliveTier.High ? 8 : 4;
            for (int i = 0; i < rails; i++)
            {
                float a = (i / (float)rails) * Mathf.PI * 2f + 0.39f;
                var p = new Vector3(c.x + Mathf.Cos(a) * 1.02f, 0f, c.z + Mathf.Sin(a) * 1.02f);
                var lr = ShipAliveKit.Line("Reactor_Rail_" + i, t, railMat, 0.035f, 2);
                lr.SetPosition(0, new Vector3(p.x, 1.02f, p.z));
                lr.SetPosition(1, new Vector3(p.x, 5.30f, p.z));
            }

            // 4b) Guias estáveis pelo furo do anel + pulsos que sobem (leitura clara do fluxo, sem estouro)
            var guideMat = ShipAliveKit.Energy("Reactor_RingGuide", new Color(0.25f, 1.15f, 1.7f, 1f), new Color(1.0f, 1.7f, 2.1f, 1f), 0f, speed: 1.8f, freq: 4f, sharp: 4f, baseLevel: 0.30f, alpha: 0.95f, endFade: 0.08f, noise: 0.15f);
            int guides = tier == ShipAliveTier.High ? 3 : 2;
            for (int i = 0; i < guides; i++)
            {
                float a = (i / (float)guides) * Mathf.PI * 2f + 0.4f;
                var lr = ShipAliveKit.Line("Reactor_RingGuide_" + i, t, guideMat, 0.028f, 10);
                lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.45f, 1.15f), new Keyframe(0.55f, 1.15f), new Keyframe(1f, 0.7f));
                for (int k = 0; k < 10; k++)
                {
                    float u = k / 9f;
                    float y = Mathf.Lerp(LowerCrystalTopY, UpperCrystalBottomY, u);
                    float rr = Mathf.Lerp(0.16f, 0.05f, Mathf.Sin(u * Mathf.PI));
                    float aa = a + u * 0.55f;
                    lr.SetPosition(k, new Vector3(c.x + Mathf.Cos(aa) * rr, y, c.z + Mathf.Sin(aa) * rr));
                }
            }
            _boreMat = ShipAliveKit.Energy("Reactor_RingBore", new Color(0.30f, 1.25f, 1.70f, 1f), new Color(1.15f, 1.80f, 2.10f, 1f), 2f, speed: 0.8f, sharp: 2.2f, baseLevel: 0.45f, alpha: 0.85f);
            _boreMat.SetVector("_Rings", new Vector4(0.62f, 0.88f, 0f, 0f));
            _boreMat.SetFloat("_RingWidth", 0.07f);
            _boreMat.SetFloat("_Comets", 3f);
            _boreGlow = ShipAliveKit.MeshObject("Reactor_RingBore", t, ShipAliveKit.FlatQuad(0.55f, 0.55f, "ReactorBore"), _boreMat, new Vector3(c.x, (RingY0 + RingY1) * 0.5f, c.z)).transform;
            _pulseMat = ShipAliveKit.Energy("Reactor_TravelPulse", new Color(0.40f, 1.35f, 1.80f, 1f), new Color(1.20f, 1.85f, 2.10f, 1f), 1f, alpha: 0.95f);
            int pulses = tier == ShipAliveTier.High ? 3 : 2;
            for (int i = 0; i < pulses; i++)
            {
                var go = ShipAliveKit.MeshObject("Reactor_Pulse_" + i, t, ShipAliveKit.Sphere(), _pulseMat, new Vector3(c.x, LowerCrystalTopY, c.z));
                go.transform.localScale = Vector3.one * 0.13f;
                _pulses.Add(go.transform);
            }

            // 5) Brilho dos cachos de cristal (pulsam em sequência baixo -> cima = fluxo)
            _lowerGlowMat = ShipAliveKit.Energy("Reactor_LowerGlow", new Color(0.25f, 1.35f, 2.5f, 1f), new Color(0.5f, 1.8f, 2.8f, 1f), 1f, alpha: 0.5f);
            _upperGlowMat = ShipAliveKit.Energy("Reactor_UpperGlow", new Color(0.25f, 1.35f, 2.5f, 1f), new Color(0.5f, 1.8f, 2.8f, 1f), 1f, alpha: 0.5f);
            _lowerGlow = ShipAliveKit.CrossGlow("Reactor_LowerCrystalGlow", t, new Vector3(c.x, 1.75f, c.z), 1.55f, _lowerGlowMat).transform;
            _upperGlow = ShipAliveKit.CrossGlow("Reactor_UpperCrystalGlow", t, new Vector3(c.x, 4.55f, c.z), 1.55f, _upperGlowMat).transform;

            // 6) Anel dourado: faixa de veios girando + 2 anéis rúnicos que giram em sentidos opostos
            var veinMat = ShipAliveKit.Energy("Reactor_RingVeins", gold, new Color(1.2f, 2.6f, 3.0f, 1f), 0f, speed: 0.12f, freq: 7f, sharp: 5f, baseLevel: 0.05f, alpha: 0.85f, edgeFade: 1f, endFade: 0f, noise: 0.6f);
            ShipAliveKit.MeshObject("Reactor_RingVeins", t, ShipAliveKit.Cylinder(1.30f, 1.30f, RingY1 - RingY0, 64, "ReactorRingVeins"), veinMat, new Vector3(c.x, RingY0, c.z));
            var runeMat = ShipAliveKit.Energy("Reactor_RuneRing", new Color(0.3f, 1.6f, 2.4f, 1f), gold, 0f, speed: 0f, freq: 28f, sharp: 10f, baseLevel: 0.0f, alpha: 1f, edgeFade: 1f, endFade: 0f, noise: 0f);
            _runeRingA = ShipAliveKit.MeshObject("Reactor_RuneRing_A", t, ShipAliveKit.Cylinder(1.36f, 1.36f, 0.05f, 96, "ReactorRuneA"), runeMat, new Vector3(c.x, RingY0 - 0.03f, c.z)).transform;
            _runeRingB = ShipAliveKit.MeshObject("Reactor_RuneRing_B", t, ShipAliveKit.Cylinder(1.36f, 1.36f, 0.05f, 96, "ReactorRuneB"), runeMat, new Vector3(c.x, RingY1 + 0.0f, c.z)).transform;

            // 7) Motes de energia subindo dentro dos vidros
            var moteMat = ShipAliveKit.Energy("Reactor_Mote", new Color(0.4f, 1.8f, 2.8f, 1f), new Color(2.2f, 3f, 3.4f, 1f), 1f, alpha: 1f);
            int maxP = tier == ShipAliveTier.High ? 48 : 16;
            float rate = tier == ShipAliveTier.High ? 14f : 5f;
            _motes.Add(ShipAliveKit.RisingMotes("Reactor_Motes_Lower", t, new Vector3(c.x, LowerGlassY0 + 0.05f, c.z), 0.85f, LowerGlassY1 - LowerGlassY0 - 0.1f, maxP, rate, moteMat, Color.white));
            _motes.Add(ShipAliveKit.RisingMotes("Reactor_Motes_Upper", t, new Vector3(c.x, UpperGlassY0 + 0.05f, c.z), 0.85f, UpperGlassY1 - UpperGlassY0 - 0.1f, maxP, rate, moteMat, Color.white));

            // 8) Anéis de luz no piso ao redor da base + conduíte de pulsos até o corredor central
            var floorRings = ShipAliveKit.Energy("Reactor_FloorRings", new Color(0.15f, 0.9f, 1.6f, 1f), gold, 2f, speed: 0.22f, sharp: 2.5f, baseLevel: 0.35f, alpha: 0.9f);
            floorRings.SetVector("_Rings", new Vector4(0.69f, 0.79f, 0.91f, 0f));
            floorRings.SetFloat("_RingWidth", 0.010f);
            floorRings.SetFloat("_Comets", 3f);
            ShipAliveKit.MeshObject("Reactor_FloorRings", t, ShipAliveKit.FlatQuad(4.4f, 4.4f, "ReactorFloorRings"), floorRings, new Vector3(c.x, FloorY + 0.006f, c.z));
            var conduitMat = ShipAliveKit.Energy("Reactor_FloorConduit", new Color(0.2f, 1.2f, 2.0f, 1f), white, 0f, speed: 0.55f, freq: 4.5f, sharp: 5f, baseLevel: 0.08f, alpha: 1f, edgeFade: 1f, endFade: 0.06f, noise: 0.15f);
            var conduit = ShipAliveKit.MeshObject("Reactor_FloorConduit", t, ConduitStrip(0.20f, 5.6f), conduitMat, new Vector3(0.21f, FloorY + 0.007f, 2.95f));

            // 9) Luz cintilante projetada no piso (só PC)
            if (tier == ShipAliveTier.High)
            {
                var lgo = new GameObject("Reactor_FlickerLight");
                lgo.transform.SetParent(t, false);
                lgo.transform.position = new Vector3(c.x, 1.6f, c.z + 1.9f);
                _light = lgo.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.color = new Color(0.35f, 0.85f, 1f);
                _light.range = 6.5f;
                _light.intensity = 2.2f;
                _light.shadows = LightShadows.None;
            }

            CollectCrystalRenderers(deck2Room);
        }

        /// <summary>Faixa no piso ao longo de +Z (uv.x = comprimento) — pulsos saem do reator para o corredor.</summary>
        private static Mesh ConduitStrip(float width, float length)
        {
            var mesh = new Mesh { name = "ReactorConduitStrip" };
            float hw = width * 0.5f;
            mesh.vertices = new[] { new Vector3(-hw, 0, 0), new Vector3(hw, 0, 0), new Vector3(-hw, 0, length), new Vector3(hw, 0, length) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 0), new Vector2(1, 1) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            ShipAliveKit.FillWhiteVertexColors(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        private readonly List<(Renderer r, Material[] original)> _swapped = new List<(Renderer, Material[])>();
        private readonly Dictionary<Material, Material> _emissiveClones = new Dictionary<Material, Material>();
        public string CrystalDiagnostics { get; private set; } = "";

        private static bool IsCrystalMaterialName(string n) =>
            n != null && (n.EndsWith("_mat_29") || n.EndsWith("_mat_30") || n.EndsWith("_mat_31") ||
                          n.EndsWith("_mat_29 (Instance)") || n.EndsWith("_mat_30 (Instance)") || n.EndsWith("_mat_31 (Instance)"));

        private void CollectCrystalRenderers(GameObject deck2Room)
        {
            if (deck2Room == null) return;
            int candidates = 0, cloned = 0;
            foreach (var r in deck2Room.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (r.transform.IsChildOf(_root.transform)) continue;
                var b = r.bounds;
                var dxz = new Vector2(b.center.x - Center.x, b.center.z - Center.z);
                if (dxz.magnitude > 1.5f || b.center.y < 0.6f || b.center.y > 6.0f || b.size.x > 3.0f) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !IsCrystalMaterialName(m.name)) continue;
                    candidates++;
                    Color e = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                    if (!m.IsKeywordEnabled("_EMISSION") || e.maxColorComponent < 0.01f)
                    {
                        // Material do cristal sem emissão: clone só em runtime (nunca altera o asset) com emissão = cor base.
                        if (!_emissiveClones.TryGetValue(m, out var clone))
                        {
                            clone = new Material(m) { name = m.name + "_ShipAliveEmissive" };
                            Color baseCol = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : new Color(0.3f, 0.8f, 1f));
                            e = new Color(baseCol.r * 0.55f + 0.05f, baseCol.g * 0.85f + 0.2f, baseCol.b * 1.0f + 0.4f, 1f);
                            clone.EnableKeyword("_EMISSION");
                            clone.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                            if (clone.HasProperty("_EmissionColor")) clone.SetColor("_EmissionColor", e);
                            _emissiveClones[m] = clone;
                            cloned++;
                        }
                        else e = clone.GetColor("_EmissionColor");
                        if (!changed) { _swapped.Add((r, (Material[])mats.Clone())); changed = true; }
                        mats[i] = clone;
                    }
                    bool upper = b.size.y < 2.6f && b.center.y > 3.4f;
                    _crystals.Add((r, i, e, upper));
                }
                if (changed) r.sharedMaterials = mats;
            }
            CrystalDiagnostics = $"candidates={candidates} clones={cloned} {CleanGlass(deck2Room)}";
        }

        private readonly Dictionary<Material, Material> _glassClones = new Dictionary<Material, Material>();

        /// <summary>
        /// Vidro do reator mais limpo: instância em runtime dos materiais transparentes dos tubos (alfa menor, tom ciano mais profundo,
        /// sem reflexo de ambiente/brilho especular que deixavam o vidro leitoso). Os assets não são alterados.
        /// </summary>
        private string CleanGlass(GameObject deck2Room)
        {
            int n = 0; var names = new System.Text.StringBuilder();
            foreach (var r in deck2Room.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r.transform.IsChildOf(_root.transform)) continue;
                var b = r.bounds;
                var dxz = new Vector2(b.center.x - Center.x, b.center.z - Center.z);
                if (dxz.magnitude > 1.6f || b.center.y < 0.6f || b.center.y > 6.0f || b.size.x > 3.2f) continue;
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || IsCrystalMaterialName(m.name) || !m.HasProperty("_Surface") || m.GetFloat("_Surface") < 0.5f) continue;
                    if (!_glassClones.TryGetValue(m, out var g))
                    {
                        g = new Material(m) { name = m.name + "_ShipAliveGlass" };
                        if (g.HasProperty("_BaseColor")) { var bc = g.GetColor("_BaseColor"); bc.a = Mathf.Min(bc.a, 0.26f) * 0.62f; bc.r *= 0.6f; g.SetColor("_BaseColor", bc); }
                        if (g.HasProperty("_Color")) { var bc = g.GetColor("_Color"); bc.a = Mathf.Min(bc.a, 0.26f) * 0.62f; bc.r *= 0.6f; g.SetColor("_Color", bc); }
                        if (g.HasProperty("_Smoothness")) g.SetFloat("_Smoothness", 0.35f);
                        if (g.HasProperty("_EnvironmentReflections")) g.SetFloat("_EnvironmentReflections", 0f);
                        if (g.HasProperty("_SpecularHighlights")) g.SetFloat("_SpecularHighlights", 0f);
                        g.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                        g.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                        _glassClones[m] = g;
                        names.Append(m.name).Append(' ');
                    }
                    if (!changed) { _swapped.Add((r, (Material[])mats.Clone())); changed = true; }
                    mats[i] = g; n++;
                }
                if (changed) r.sharedMaterials = mats;
            }
            return $"glassRenderers={n} glassMats=[{names}]";
        }

        /// <summary>Devolve os materiais originais e destrói os clones emissivos (chamado ao desmontar).</summary>
        public void RestoreCrystalMaterials()
        {
            for (int k = _swapped.Count - 1; k >= 0; k--)
                if (_swapped[k].r != null) _swapped[k].r.sharedMaterials = _swapped[k].original;
            _swapped.Clear();
            foreach (var kv in _emissiveClones) ShipAliveKit.SafeDestroy(kv.Value);
            foreach (var kv in _glassClones) ShipAliveKit.SafeDestroy(kv.Value);
            _glassClones.Clear();
            _emissiveClones.Clear();
            _crystals.Clear();
        }

        /// <summary>Pulso de energia (0..1) de cada cacho: o de cima atrasa ~0.45 s em relação ao de baixo (energia subindo).</summary>
        public static float CrystalPulse(float t, bool upper)
        {
            float tt = t - (upper ? 0.45f : 0f);
            float slow = 0.5f + 0.5f * Mathf.Sin(tt * 2.1f);
            float surge = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(tt * 0.9f)), 8f);
            return Mathf.Clamp01(0.35f + 0.45f * slow + 0.6f * surge);
        }

        public void Tick(float t, bool visible)
        {
            if (_root == null) return;
            float lower = CrystalPulse(t, false), upper = CrystalPulse(t, true);
            if (_lowerGlowMat != null) _lowerGlowMat.SetFloat("_Alpha", 0.22f + 0.48f * lower);
            if (_upperGlowMat != null) _upperGlowMat.SetFloat("_Alpha", 0.22f + 0.48f * upper);
            if (_lowerGlow != null) _lowerGlow.localScale = Vector3.one * (0.9f + 0.2f * lower);
            if (_upperGlow != null) _upperGlow.localScale = Vector3.one * (0.9f + 0.2f * upper);
            if (_runeRingA != null) _runeRingA.rotation = Quaternion.Euler(0f, t * 22f, 0f);
            if (_runeRingB != null) _runeRingB.rotation = Quaternion.Euler(0f, -t * 15f, 0f);
            if (_coreMat != null) _coreMat.SetFloat("_Alpha", 0.55f + 0.35f * Mathf.Max(lower, upper));
            if (_boreMat != null) _boreMat.SetFloat("_Alpha", 0.55f + 0.40f * Mathf.Max(lower, upper));
            if (_boreGlow != null)
            {
                float bs = 0.92f + 0.14f * Mathf.Max(lower, upper);
                _boreGlow.localScale = new Vector3(bs, 1f, bs);
            }
            for (int i = 0; i < _pulses.Count; i++)
            {
                if (_pulses[i] == null) continue;
                float u = Mathf.Repeat(t * 0.62f + i / (float)_pulses.Count, 1f);
                float y = Mathf.Lerp(LowerCrystalTopY, UpperCrystalBottomY, u);
                _pulses[i].position = new Vector3(Center.x, y, Center.z);
                float mid = 1f - Mathf.Abs(u - 0.5f) * 2f;
                _pulses[i].localScale = Vector3.one * (0.09f + 0.08f * mid);
            }
            if (_light != null)
            {
                float flicker = Mathf.PerlinNoise(t * 7.0f, 0.37f) * 0.6f + 0.4f * lower;
                _light.intensity = 1.4f + 1.6f * flicker;
            }

            if (!visible) return;
            for (int i = 0; i < _crystals.Count; i++)
            {
                var c = _crystals[i];
                if (c.r == null) continue;
                float k = 1.3f + 2.4f * (c.upper ? upper : lower);
                c.r.GetPropertyBlock(_mpb, c.idx);
                _mpb.SetColor("_EmissionColor", c.baseEmission * k);
                c.r.SetPropertyBlock(_mpb, c.idx);
            }

            float arcInterval = _tier == ShipAliveTier.High ? 0.08f : 0.14f;
            if (t - _lastArcRebuild >= arcInterval || t < _lastArcRebuild)
            {
                _lastArcRebuild = t;
                _arcSeed++;
                RebuildArcs(t);
            }
        }

        private void RebuildArcs(float t)
        {
            var c = Center;
            var rng = new System.Random(_arcSeed * 7919);
            for (int a = 0; a < _arcs.Count; a++)
            {
                var lr = _arcs[a];
                float ang = (_arcAngles[a] + t * 35f) * Mathf.Deg2Rad;
                float r0 = 0.22f + (float)rng.NextDouble() * 0.12f;
                int n = lr.positionCount;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)(n - 1);
                    float y = Mathf.Lerp(LowerCrystalTopY, UpperCrystalBottomY, u);
                    // estreita ao passar pelo centro do anel (gargalo de energia)
                    float r = Mathf.Lerp(r0, 0.08f, Mathf.Sin(u * Mathf.PI));
                    float j = (i == 0 || i == n - 1) ? 0f : 0.07f;
                    float jx = ((float)rng.NextDouble() * 2f - 1f) * j;
                    float jz = ((float)rng.NextDouble() * 2f - 1f) * j;
                    float aa = ang + u * 1.4f;
                    lr.SetPosition(i, new Vector3(c.x + Mathf.Cos(aa) * r + jx, y, c.z + Mathf.Sin(aa) * r + jz));
                }
                lr.widthMultiplier = 0.035f + (float)rng.NextDouble() * 0.035f;
            }
        }

        /// <summary>Captura em EditMode: posiciona as partículas no tempo t.</summary>
        public void SimulateForCapture(float t)
        {
            foreach (var ps in _motes)
                if (ps != null) ps.Simulate(Mathf.Max(0.01f, t), true, true, true);
        }
    }
}
