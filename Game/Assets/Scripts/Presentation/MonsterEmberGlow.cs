using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Brilho de magma dos monstros "de brasa" (Mayke t535u: "a luz desse monstro não existe, coloca luz no coração dele
    /// e nas ranhuras dele"). Hoje: Colosso de Pedra da Crosta (magma vermelho-carmesim, batimento lub-dub 48 bpm) e Monstro de Pedra
    /// da Caverna (cristal ciano, respiração lenta de ~5 s — outro ritmo e outra cor para não virar clone do Colosso).
    /// O emissivo HDR das ranhuras e do cristal do peito mora no material (Prop_monster_colosso_pedra_general: mapa de
    /// emissão isolando as fissuras + coração, _EmissionColor HDR → o Bloom do URP pega). Este componente só dá vida:
    ///  1) pulso de batimento (lub-dub, 48 bpm) multiplicando o _EmissionColor via MaterialPropertyBlock (não duplica material,
    ///     não mexe no asset e convive com o piso de albedo/contorno de KharDunMonsterReadability, que pula emissivo forte);
    ///  2) UMA point light sem sombra no peito (filha do osso Spine2, posicionada no cristal pelo bind pose) que ilumina o
    ///     entorno no mesmo ritmo. Custo: 1 luz + 1 SetPropertyBlock por frame.
    /// Idempotente (AttachIfSupported duas vezes não duplica). Ao morrer (NotifyDying) o brilho apaga em ~1,2 s.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MonsterEmberGlow : MonoBehaviour
    {
        public const string ColossusSpeciesId = "monster_colosso_pedra_general";
        public const string CavernSpeciesId = "cavern_stone_monster";
        public const string LightObjectName = "EmberHeartLight";
        public const string BoneName = "mixamorig:Spine2";

        /// <summary>Centro do cristal do peito no espaço local da MALHA (cm→m, X espelhado pelo import do Unity).</summary>
        public static readonly Vector3 HeartMeshLocal = new Vector3(0.0107f, -0.2498f, 1.4027f);
        /// <summary>Luz um pouco à frente do cristal para a luz sair do peito (m, espaço do modelo 2 m).</summary>
        public const float LightForwardPushMeters = 0.10f;

        public const float BeatsPerMinute = 48f;
        public const float EmissionMin = 0.80f;
        public const float EmissionMax = 1.35f;
        // Perfil ENCANTADO: luz de entorno −40% (o emissivo HDR das ranhuras/coração continua igual e floresce)
        public const float LightIntensityMin = 1.5f * EnchantedLookRules.EnvironmentLightScale;
        public const float LightIntensityMax = 3.1f * EnchantedLookRules.EnvironmentLightScale;
        public const float LightRangeModelMeters = 2.7f; // × escala do monstro no mundo
        public static readonly Color LightColor = new Color(1.0f, 0.20f, 0.30f);
        public const float DeathFadeSeconds = 1.2f;

        // ---- Monstro de Pedra da Caverna: veios de cristal ciano, respiração lenta (não é coração) ----
        /// <summary>Peito do Monstro da Caverna no espaço local da malha (frente = -Y), onde nasce a luz.</summary>
        public static readonly Vector3 CavernChestMeshLocal = new Vector3(0f, -0.20f, 1.45f);
        public const float CavernBreathSeconds = 5.2f;
        public const float CavernEmissionMin = 0.45f;
        public const float CavernEmissionMax = 1.30f;
        public const float CavernLightIntensityMin = 1.0f * EnchantedLookRules.EnvironmentLightScale;
        public const float CavernLightIntensityMax = 2.3f * EnchantedLookRules.EnvironmentLightScale;
        public const float CavernLightRangeModelMeters = 2.4f;
        public static readonly Color CavernLightColor = new Color(0.18f, 0.85f, 1.0f);

        /// <summary>Parâmetros de brilho de uma espécie (cor, ritmo e posição da luz).</summary>
        public sealed class Profile
        {
            public string SpeciesId; public Vector3 LightMeshLocal; public Color LightColor; public float LightRangeModelMeters;
            public float EmissionMin, EmissionMax, LightIntensityMin, LightIntensityMax; public bool Breath; public float PeriodSeconds;
            public float Pulse(float t) => Breath ? MonsterEmberGlow.Breath(t, PeriodSeconds) : Heartbeat(t);
            public float EmissionScale(float p) => Mathf.Lerp(EmissionMin, EmissionMax, Mathf.Clamp01(p));
            public float LightIntensity(float p) => Mathf.Lerp(LightIntensityMin, LightIntensityMax, Mathf.Clamp01(p));
        }

        private static readonly Profile ColossusProfile = new Profile
        {
            SpeciesId = ColossusSpeciesId, LightMeshLocal = HeartMeshLocal, LightColor = LightColor, LightRangeModelMeters = LightRangeModelMeters,
            EmissionMin = EmissionMin, EmissionMax = EmissionMax, LightIntensityMin = LightIntensityMin, LightIntensityMax = LightIntensityMax,
            Breath = false, PeriodSeconds = 60f / BeatsPerMinute
        };
        private static readonly Profile CavernProfile = new Profile
        {
            SpeciesId = CavernSpeciesId, LightMeshLocal = CavernChestMeshLocal, LightColor = CavernLightColor, LightRangeModelMeters = CavernLightRangeModelMeters,
            EmissionMin = CavernEmissionMin, EmissionMax = CavernEmissionMax, LightIntensityMin = CavernLightIntensityMin, LightIntensityMax = CavernLightIntensityMax,
            Breath = true, PeriodSeconds = CavernBreathSeconds
        };

        public static Profile ProfileFor(string speciesId)
        {
            if (string.IsNullOrEmpty(speciesId)) return null;
            if (string.Equals(speciesId, ColossusSpeciesId, StringComparison.OrdinalIgnoreCase)) return ColossusProfile;
            if (string.Equals(speciesId, CavernSpeciesId, StringComparison.OrdinalIgnoreCase)) return CavernProfile;
            return null;
        }

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Light _light;
        private bool _budgeted;
        private Profile _profile = ColossusProfile;
        private Renderer[] _renderers;
        private Color[] _baseEmission;
        private MaterialPropertyBlock _mpb;
        private float _phase;
        private float _dying = -1f;

        public Light HeartLight => _light;
        public bool IsDying => _dying >= 0f;

        public static bool IsSupported(string speciesId) => ProfileFor(speciesId) != null;

        /// <summary>Liga o brilho no visual do monstro se a espécie for suportada. Seguro chamar várias vezes.</summary>
        public static MonsterEmberGlow AttachIfSupported(Transform visual, string speciesId)
        {
            if (visual == null || !IsSupported(speciesId)) return null;
            var glow = visual.GetComponent<MonsterEmberGlow>();
            if (glow == null) glow = visual.gameObject.AddComponent<MonsterEmberGlow>();
            glow._profile = ProfileFor(speciesId);
            glow.Build();
            return glow;
        }

        public static void NotifyDying(Transform visual)
        {
            if (visual == null) return;
            var glow = visual.GetComponent<MonsterEmberGlow>();
            if (glow != null && glow._dying < 0f) glow._dying = 0f;
        }

        // ---------- batimento (puro, testável) ----------

        /// <summary>Pulso 0..1 de um coração: "lub" forte em 0,05 e "dub" (60%) em 0,27 do ciclo; entre eles repousa em 0.</summary>
        public static float Heartbeat(float timeSeconds, float bpm = BeatsPerMinute)
        {
            float period = 60f / Mathf.Max(1f, bpm);
            float p = timeSeconds / period;
            p -= Mathf.Floor(p);
            float lub = Bump(p, 0.05f, 0.050f);
            float dub = 0.60f * Bump(p, 0.27f, 0.060f);
            return Mathf.Clamp01(Mathf.Max(lub, dub));
        }

        /// <summary>Respiração lenta 0..1 (período em s): sobe e desce suave com um leve tremor de cristal por cima. Período ≠ batimento do Colosso.</summary>
        public static float Breath(float timeSeconds, float periodSeconds = CavernBreathSeconds)
        {
            float p = timeSeconds / Mathf.Max(0.5f, periodSeconds);
            float swell = 0.5f - 0.5f * Mathf.Cos(p * 2f * Mathf.PI);
            float shimmer = 0.5f + 0.5f * Mathf.Sin(timeSeconds * 7.1f + 1.3f);
            return Mathf.Clamp01(0.90f * swell * swell * (3f - 2f * swell) + 0.10f * shimmer * swell + 0.0f);
        }

        private static float Bump(float p, float center, float width)
        {
            float d = (p - center) / width;
            return Mathf.Exp(-d * d);
        }

        public static float EmissionScale(float beat01) => Mathf.Lerp(EmissionMin, EmissionMax, Mathf.Clamp01(beat01));
        public static float LightIntensity(float beat01) => Mathf.Lerp(LightIntensityMin, LightIntensityMax, Mathf.Clamp01(beat01));

        // ---------- montagem ----------

        private void OnEnable()
        {
            _phase = (Unity67IdCompat.LegacyInstanceId(this) & 0xFFFF) / 65535f * (_profile != null ? _profile.PeriodSeconds : 60f / BeatsPerMinute); // cada monstro fora de fase
            _dying = -1f;
        }

        private void Build()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            var list = new List<Renderer>();
            foreach (var r in _renderers)
            {
                if (r == null || !(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                if (r.name.StartsWith("EmberHeart", StringComparison.Ordinal)) continue;
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty(EmissionColorId)) continue;
                if (Color.black == m.GetColor(EmissionColorId)) continue; // sem emissivo no material: nada a pulsar
                list.Add(r);
            }
            _renderers = list.ToArray();
            _baseEmission = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _baseEmission[i] = _renderers[i].sharedMaterial.GetColor(EmissionColorId);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            if (_light == null)
            {
                var existing = FindDeep(transform, LightObjectName);
                _light = existing != null ? existing.GetComponent<Light>() : null;
                if (_light != null)
                {
                    var bt = typeof(MonsterEmberGlow).Assembly.GetType("PlanetDiscover.Presentation.KharDunEnvLight");
                    _budgeted = bt != null && _light.GetComponent(bt) != null;
                }
            }
            if (_light == null) _light = CreateHeartLight();
        }

        private Light CreateHeartLight()
        {
            Transform bone = FindDeep(transform, BoneName);
            var go = new GameObject(LightObjectName);
            Vector3 worldPos;
            SkinnedMeshRenderer smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (bone != null && smr != null && TryLocalToBone(smr, bone, _profile.LightMeshLocal, out Vector3 boneLocal))
            {
                go.transform.SetParent(bone, false);
                go.transform.localPosition = boneLocal;
                worldPos = go.transform.position;
            }
            else
            {
                // sem rig legível: ancora no tronco do modelo (68% da altura, um pouco à frente)
                float h = 2.0f * Mathf.Max(0.1f, transform.lossyScale.y);
                go.transform.SetParent(transform, false);
                go.transform.position = transform.position + transform.up * (h * 0.68f) + transform.forward * (h * 0.12f);
                worldPos = go.transform.position;
            }
            // empurra um pouco para fora do peito (para frente do modelo, em mundo) — só na pose de bind; a luz segue o osso depois
            float scale = Mathf.Max(0.1f, transform.lossyScale.y);
            go.transform.position = worldPos + transform.forward * (LightForwardPushMeters * scale);

            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = _profile.LightColor;
            l.intensity = _profile.LightIntensityMax;
            l.range = _profile.LightRangeModelMeters * scale;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
            _budgeted = RegisterInEnvLightBudget(go);
            return l;
        }

        /// <summary>
        /// A luz do coração entra no orçamento Forward+ do cenário (KharDunEnvLight, fx/env-lights-monsters: máx. 20 pontuais
        /// ligadas, corte por distância). Por reflexão: esta branch compila sem o tipo e, depois do merge, a luz passa a ser
        /// gerenciada por ele. Modo Steady: o orçamento só liga/desliga; intensidade/cor continuam sendo do batimento daqui.
        /// </summary>
        private static bool RegisterInEnvLightBudget(GameObject lightGo)
        {
            try
            {
                var t = typeof(MonsterEmberGlow).Assembly.GetType("PlanetDiscover.Presentation.KharDunEnvLight");
                if (t == null) return false;
                if (lightGo.GetComponent(t) != null) return true;
                var c = lightGo.AddComponent(t);
                void Set(string field, object v) { var f = t.GetField(field); if (f != null) f.SetValue(c, v); }
                Set("LightMode", Enum.ToObject(t.GetNestedType("Mode"), 0)); // Steady
                Set("Priority", 2f);        // monstro raro perto do herói vale mais que cristal decorativo
                Set("CullDistance", 30f);
                Set("AllowShadows", false);
                return true;
            }
            catch (Exception) { return false; /* sem o tipo/campos: a luz continua funcionando sozinha */ }
        }

        /// <summary>Converte o centro do cristal (espaço da malha) para o espaço local do osso usando o bind pose.</summary>
        public static bool TryHeartLocalToBone(SkinnedMeshRenderer smr, Transform bone, out Vector3 boneLocal) =>
            TryLocalToBone(smr, bone, HeartMeshLocal, out boneLocal);

        public static bool TryLocalToBone(SkinnedMeshRenderer smr, Transform bone, Vector3 meshLocal, out Vector3 boneLocal)
        {
            boneLocal = Vector3.zero;
            if (smr == null || bone == null || smr.sharedMesh == null) return false;
            var bones = smr.bones;
            int idx = Array.IndexOf(bones, bone);
            var bind = smr.sharedMesh.bindposes;
            if (idx < 0 || idx >= bind.Length) return false;
            boneLocal = bind[idx].MultiplyPoint3x4(meshLocal);
            return true;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        // ---------- por frame ----------

        private void LateUpdate()
        {
            float fade = 1f;
            if (_dying >= 0f)
            {
                _dying += Time.deltaTime;
                fade = 1f - Mathf.Clamp01(_dying / DeathFadeSeconds);
                fade *= fade;
            }
            Apply(_profile.Pulse(Time.time + _phase), fade);
        }

        /// <summary>Capturas (Editor/batchmode sem frames): força o estado do batimento em um instante.</summary>
        public void EvaluateAt(float timeSeconds, float fade = 1f) => Apply(_profile.Pulse(timeSeconds), fade);

        private void Apply(float beat, float fade)
        {
            float k = _profile.EmissionScale(beat) * fade;
            if (_renderers != null && _mpb != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    var r = _renderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    Color b = _baseEmission[i];
                    _mpb.SetColor(EmissionColorId, new Color(b.r * k, b.g * k, b.b * k, 1f));
                    r.SetPropertyBlock(_mpb);
                }
            }
            if (_light != null)
            {
                _light.intensity = _profile.LightIntensity(beat) * fade;
                if (fade <= 0.01f) _light.enabled = false;
                else if (!_budgeted) _light.enabled = true; // com KharDunEnvLight o orçamento é quem liga/desliga
            }
        }

        private void OnDestroy()
        {
            if (_light != null) Destroy(_light.gameObject);
        }
    }
}
