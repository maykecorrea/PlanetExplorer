using System;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador AAA de VFX &amp; UI-UX de Magias para TODOS os Monstros 3D do Bestiário:
    /// - Reutiliza os shaders URP HDR procedurais (`VFX_LavaWolfFireball` e `VFX_FireballParticleAndRibbon`, 100% em Resources/)
    ///   com paleta dinâmica para todos os 8 Elementos + Cósmico + Físico!
    /// - Em `IsTelegraphStart`: projeta **Anel de Alerta ARPG no Solo** com preenchimento progressivo `0 -> 1` no raio exato
    ///   da habilidade + **Aviso Flutuante com o Nome da Magia** acima do monstro (leitura imediata para esquiva/defesa!).
    /// - No disparo: projéteis volumétricos com cauda de cometa e explosão de impacto (para magias/skills à distância),
    ///   ondas de choque elementais + fagulhas + marca no solo (para AoEs/Cones) e aura ascendente (para SelfBuff/Cura).
    /// </summary>
    public static class MonsterSpellVfxAndTelegraphController
    {
        public struct ElementSpellPalette
        {
            public Color Hot;
            public Color Mid;
            public Color Cool;
            public Color LightColor;
            public DamagePopupKind PopupKind;
        }

        private static Mesh _sphereMesh;
        private static Mesh _quadMesh;
        private static Shader _fireballShader;
        private static Shader _particleShader;

        private static readonly int PropHotColor = Shader.PropertyToID("_HotColor");
        private static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
        private static readonly int PropCoolColor = Shader.PropertyToID("_CoolColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropAdditive = Shader.PropertyToID("_Additive");
        private static readonly int PropScorchMode = Shader.PropertyToID("_ScorchMode");
        private static readonly int PropFillProgress = Shader.PropertyToID("_FillProgress");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropLayerMode = Shader.PropertyToID("_LayerMode");
        private static readonly int PropTailStretch = Shader.PropertyToID("_TailStretch");
        private static readonly int PropDisplaceAmp = Shader.PropertyToID("_DisplaceAmp");

        public static ElementSpellPalette GetPalette(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire:
                    return new ElementSpellPalette
                    {
                        Hot = new Color(3.8f, 3.0f, 1.4f, 1f),
                        Mid = new Color(2.5f, 0.68f, 0.08f, 1f),
                        Cool = new Color(1.25f, 0.12f, 0.02f, 1f),
                        LightColor = new Color(1.00f, 0.48f, 0.12f),
                        PopupKind = DamagePopupKind.Fire
                    };
                case ElementType.Lightning:
                    return new ElementSpellPalette
                    {
                        Hot = new Color(3.6f, 3.8f, 4.2f, 1f),
                        Mid = new Color(0.55f, 1.95f, 3.4f, 1f),
                        Cool = new Color(0.18f, 0.45f, 1.6f, 1f),
                        LightColor = new Color(0.45f, 0.85f, 1.00f),
                        PopupKind = DamagePopupKind.Lightning
                    };
                case ElementType.Ice:
                case ElementType.Water:
                    return new ElementSpellPalette
                    {
                        Hot = new Color(2.8f, 3.6f, 4.0f, 1f),
                        Mid = new Color(0.28f, 1.85f, 2.6f, 1f),
                        Cool = new Color(0.06f, 0.45f, 1.2f, 1f),
                        LightColor = new Color(0.32f, 0.88f, 1.00f),
                        PopupKind = element == ElementType.Ice ? DamagePopupKind.Ice : DamagePopupKind.Water
                    };
                case ElementType.Earth:
                case ElementType.Wind:
                    return new ElementSpellPalette
                    {
                        Hot = new Color(2.6f, 3.6f, 1.5f, 1f),
                        Mid = new Color(0.48f, 2.15f, 0.42f, 1f),
                        Cool = new Color(0.12f, 0.65f, 0.16f, 1f),
                        LightColor = new Color(0.45f, 0.95f, 0.35f),
                        PopupKind = element == ElementType.Wind ? DamagePopupKind.Wind : DamagePopupKind.Poison
                    };
                case ElementType.Light:
                case ElementType.Cosmic:
                    return new ElementSpellPalette
                    {
                        Hot = new Color(4.0f, 3.8f, 2.6f, 1f),
                        Mid = new Color(2.6f, 2.0f, 0.55f, 1f),
                        Cool = new Color(0.45f, 1.15f, 2.1f, 1f),
                        LightColor = new Color(1.00f, 0.90f, 0.50f),
                        PopupKind = element == ElementType.Cosmic ? DamagePopupKind.Cosmic : DamagePopupKind.Light
                    };
                case ElementType.Dark:
                    return new ElementSpellPalette
                    {
                        Hot = new Color(3.2f, 1.4f, 3.8f, 1f),
                        Mid = new Color(1.65f, 0.24f, 2.4f, 1f),
                        Cool = new Color(0.48f, 0.04f, 0.72f, 1f),
                        LightColor = new Color(0.75f, 0.25f, 1.00f),
                        PopupKind = DamagePopupKind.Dark
                    };
                default:
                    return new ElementSpellPalette
                    {
                        Hot = new Color(3.4f, 2.6f, 1.4f, 1f),
                        Mid = new Color(2.1f, 0.85f, 0.22f, 1f),
                        Cool = new Color(1.1f, 0.22f, 0.08f, 1f),
                        LightColor = new Color(1.00f, 0.72f, 0.32f),
                        PopupKind = DamagePopupKind.Physical
                    };
            }
        }

        /// <summary>
        /// Ponto único chamado pelo PlanetSurfaceRenderer para todo evento de combate/habilidade de monstro 3D.
        /// </summary>
        public static void PlayMonsterCombatEvent(
            MonsterCombatActionEvent ev,
            Vector3 casterPos,
            Vector3 targetPos,
            MonoBehaviour coroutineHost = null,
            Transform owner = null)
        {
            EnsureAssets();
            var prof = MonsterBattleCatalog.Get(ev.MonsterProfileId);
            MonsterSkillDefinition skill = FindSkill(prof, ev.SkillId);
            var pal = GetPalette(ev.Element);

            if (ev.IsTelegraphStart)
            {
                float teleSec = skill != null && skill.TelegraphSeconds > 0.1f ? skill.TelegraphSeconds : 1.0f;
                float radius = ResolveTelegraphRadius(skill);
                bool isSelfSkill = skill != null && (skill.TargetKind == MonsterSkillTargetKind.RadialAroundSelf || skill.TargetKind == MonsterSkillTargetKind.SelfBuff);
                bool skipTargetRing = !isSelfSkill
                    && (Vector3.Distance(casterPos, targetPos) > 25f || Mathf.Abs(casterPos.y - targetPos.y) > 6f);
                if (!skipTargetRing)
                {
                    Vector3 ringCenter = isSelfSkill ? casterPos : targetPos;
                    SpawnElementalGroundRing(ringCenter, radius, teleSec, pal, scorchMode: false, owner: owner);
                }

                string callout = skill != null && !string.IsNullOrEmpty(skill.DisplayName)
                    ? $"{skill.DisplayName.ToUpperInvariant()}!"
                    : "HABILIDADE INIMIGA!";
                FloatingDamageNumberSystem.Spawn(
                    casterPos + Vector3.up * 2.55f,
                    0, pal.PopupKind, false, false, callout);

                AetherMagicArtEffect3DController.PlaySkillEffect("mon_aura", casterPos, casterPos + Vector3.up * 0.6f, coroutineHost);
                return;
            }

            // Execução real da magia/habilidade
            bool isFireProjectile = ev.Element == ElementType.Fire &&
                                    ((skill != null && skill.RangeMeters >= 6.0f) || (prof != null && prof.IsRanged));
            if (isFireProjectile)
            {
                LavaWolfFireSpitProjectile.Spawn(
                    casterPos + Vector3.up * 1.35f,
                    targetPos + Vector3.up * 0.90f,
                    null,
                    17.5f,
                    onImpact: null,
                    isMagmaBarrage: skill != null && (skill.AoeRadiusMeters >= 4.0f || skill.DamageMultiplier >= 1.65f));
                return;
            }

            bool isRangedOrb = (skill != null && skill.RangeMeters >= 6.5f && skill.TargetKind == MonsterSkillTargetKind.SingleTarget)
                               || (prof != null && prof.IsRanged && skill == null);
            if (isRangedOrb)
            {
                SpawnElementalProjectile(casterPos + Vector3.up * 1.35f, targetPos + Vector3.up * 0.95f, pal, isHeavy: skill != null && skill.DamageMultiplier >= 1.5f);
            }
            else if (skill != null && (skill.TargetKind == MonsterSkillTargetKind.RadialAroundSelf || skill.TargetKind == MonsterSkillTargetKind.FrontalCone))
            {
                float rad = Mathf.Clamp(skill.AoeRadiusMeters > 0.5f ? skill.AoeRadiusMeters : 3.6f, 2.0f, 7.5f);
                Vector3 center = skill.TargetKind == MonsterSkillTargetKind.FrontalCone
                    ? Vector3.Lerp(casterPos, targetPos, 0.55f)
                    : casterPos;
                SpawnElementalBurstExplosion(center, rad, pal, heavy: skill.DamageMultiplier >= 1.75f);
            }
            else if (skill != null && skill.TargetKind == MonsterSkillTargetKind.SelfBuff)
            {
                SpawnElementalGroundRing(casterPos, 2.4f, 0.85f, pal, scorchMode: false, owner: owner);
            }

            if (!string.IsNullOrEmpty(ev.VfxCueId))
                AetherMagicArtEffect3DController.PlaySkillEffect(ev.VfxCueId, casterPos, targetPos, coroutineHost);
        }

        public static GameObject SpawnElementalGroundRing(
            Vector3 worldPos,
            float radiusMeters,
            float durationSeconds,
            ElementSpellPalette palette,
            bool scorchMode,
            Transform owner = null)
        {
            EnsureAssets();
            var go = new GameObject(scorchMode ? "MonsterSpellScorchDecal" : "MonsterSpellTelegraphRing");
            var runner = go.AddComponent<ElementalMonsterGroundEffectRunner>();
            runner.Initialize(worldPos, radiusMeters, durationSeconds, palette, scorchMode, _quadMesh, _particleShader, owner);
            return go;
        }

        public static GameObject SpawnElementalProjectile(
            Vector3 startPos,
            Vector3 targetPos,
            ElementSpellPalette palette,
            bool isHeavy)
        {
            EnsureAssets();
            var go = new GameObject("MonsterElementalSpellOrb");
            go.transform.position = startPos;
            var orb = go.AddComponent<ElementalMonsterOrbRunner>();
            orb.Initialize(startPos, targetPos, palette, isHeavy, _sphereMesh, _quadMesh, _fireballShader, _particleShader);
            return go;
        }

        public static void SpawnElementalBurstExplosion(Vector3 worldPos, float radiusMeters, ElementSpellPalette palette, bool heavy)
        {
            EnsureAssets();
            SpawnElementalGroundRing(worldPos, radiusMeters, heavy ? 1.15f : 0.75f, palette, scorchMode: true);
            VfxDynamicLightPool.SpawnFlashLight(worldPos + Vector3.up * 0.8f, palette.LightColor, heavy ? 11.5f : 7.5f, radiusMeters + 3.5f, 0.36f);
            if (heavy)
                HD2DCameraRig.TriggerGlobalMicroShake(0.22f, 0.16f);
        }

        private static MonsterSkillDefinition FindSkill(MonsterBattleProfile prof, string skillId)
        {
            if (prof?.Skills == null || string.IsNullOrEmpty(skillId)) return null;
            for (int i = 0; i < prof.Skills.Count; i++)
            {
                if (string.Equals(prof.Skills[i].SkillId, skillId, StringComparison.OrdinalIgnoreCase))
                    return prof.Skills[i];
            }
            return null;
        }

        private static float ResolveTelegraphRadius(MonsterSkillDefinition skill)
        {
            if (skill == null) return 2.4f;
            if (skill.AoeRadiusMeters >= 1.5f) return Mathf.Clamp(skill.AoeRadiusMeters, 2.0f, 7.5f);
            return skill.TargetKind == MonsterSkillTargetKind.FrontalCone ? 3.8f : 2.3f;
        }

        private static void EnsureAssets()
        {
            if (_sphereMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sphereMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.DestroyImmediate(tmp);
            }
            if (_quadMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _quadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                UnityEngine.Object.DestroyImmediate(tmp);
            }
            if (_fireballShader == null)
            {
                _fireballShader = Resources.Load<Shader>(LavaWolfFireSpitProjectile.FireballShaderResource)
                    ?? Shader.Find(LavaWolfFireSpitProjectile.FireballShaderName)
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
            }
            if (_particleShader == null)
            {
                _particleShader = Resources.Load<Shader>(LavaWolfFireSpitProjectile.ParticleShaderResource)
                    ?? Shader.Find(LavaWolfFireSpitProjectile.ParticleShaderName)
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
            }
        }

        internal static void ApplyElementProps(Material m, ElementSpellPalette p, float mode, float additive, float scorchMode, float intensity)
        {
            if (m == null) return;
            if (m.HasProperty(PropHotColor)) m.SetColor(PropHotColor, p.Hot);
            if (m.HasProperty(PropMidColor)) m.SetColor(PropMidColor, p.Mid);
            if (m.HasProperty(PropCoolColor)) m.SetColor(PropCoolColor, p.Cool);
            if (m.HasProperty(PropCoreColor)) m.SetColor(PropCoreColor, p.Hot);
            if (m.HasProperty(PropEdgeColor)) m.SetColor(PropEdgeColor, p.Cool);
            if (m.HasProperty(PropMode)) m.SetFloat(PropMode, mode);
            if (m.HasProperty(PropAdditive)) m.SetFloat(PropAdditive, additive);
            if (m.HasProperty(PropScorchMode)) m.SetFloat(PropScorchMode, scorchMode);
            if (m.HasProperty(PropIntensity)) m.SetFloat(PropIntensity, intensity);
            if (m.HasProperty(PropAlpha)) m.SetFloat(PropAlpha, 1f);
        }

        internal static void ApplyOrbProps(Material m, ElementSpellPalette p, float layerMode, float additive, float tailStretch, float displaceAmp)
        {
            if (m == null) return;
            if (m.HasProperty(PropCoreColor)) m.SetColor(PropCoreColor, p.Hot);
            if (m.HasProperty(PropMidColor)) m.SetColor(PropMidColor, p.Mid);
            if (m.HasProperty(PropEdgeColor)) m.SetColor(PropEdgeColor, p.Cool);
            if (m.HasProperty(PropLayerMode)) m.SetFloat(PropLayerMode, layerMode);
            if (m.HasProperty(PropAdditive)) m.SetFloat(PropAdditive, additive);
            if (m.HasProperty(PropTailStretch)) m.SetFloat(PropTailStretch, tailStretch);
            if (m.HasProperty(PropDisplaceAmp)) m.SetFloat(PropDisplaceAmp, displaceAmp);
            if (m.HasProperty(PropIntensity)) m.SetFloat(PropIntensity, 1.35f);
            if (m.HasProperty(PropAlpha)) m.SetFloat(PropAlpha, 0.95f);
        }
    }

    public sealed class ElementalMonsterGroundEffectRunner : MonoBehaviour
    {
        private const float CancelFadeDuration = 0.18f;
        private static readonly int PropFillProgress = Shader.PropertyToID("_FillProgress");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly System.Collections.Generic.List<ElementalMonsterGroundEffectRunner> _activeTelegraphs
            = new System.Collections.Generic.List<ElementalMonsterGroundEffectRunner>();

        /// <summary>Telegraphs ativos de magia em área de monstros (usado pela IA de parceiros para sair da área).</summary>
        public static System.Collections.Generic.IReadOnlyList<ElementalMonsterGroundEffectRunner> ActiveTelegraphs => _activeTelegraphs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _activeTelegraphs.Clear();
        }

        /// <summary>
        /// Cancela e desvanece/destrói qualquer telegraph ativo pertencente a <paramref name="owner"/> (ou a qualquer filho dele).
        /// </summary>
        public static void CancelForOwner(Transform owner)
        {
            if (owner == null) return;
            for (int i = _activeTelegraphs.Count - 1; i >= 0; i--)
            {
                var tg = _activeTelegraphs[i];
                if (tg == null)
                {
                    _activeTelegraphs.RemoveAt(i);
                    continue;
                }
                if (tg._owner == owner || (tg._owner != null && tg._owner.IsChildOf(owner)))
                {
                    tg.BeginCancelFadeOut();
                }
            }
        }

        public Vector3 WorldCenter { get; private set; }
        public float RadiusMeters { get; private set; }

        private Material _mat;
        private float _duration;
        private float _elapsed;
        private bool _scorchMode;
        private Transform _owner;
        private bool _hasOwner;
        private bool _cancelled;
        private float _cancelElapsed;
        private float _cancelStartAlpha;

        public void Initialize(
            Vector3 worldPos,
            float radiusMeters,
            float durationSeconds,
            MonsterSpellVfxAndTelegraphController.ElementSpellPalette palette,
            bool scorchMode,
            Mesh quadMesh,
            Shader shader,
            Transform owner = null)
        {
            _duration = Mathf.Max(0.20f, durationSeconds);
            _scorchMode = scorchMode;
            _owner = owner;
            _hasOwner = owner != null;
            _cancelled = false;
            _cancelElapsed = 0f;
            _cancelStartAlpha = 0.92f;
            WorldCenter = worldPos;
            RadiusMeters = Mathf.Max(0.7f, radiusMeters);
            if (!scorchMode && !_activeTelegraphs.Contains(this))
                _activeTelegraphs.Add(this);

            Vector3 grounded = worldPos;
            if (Physics.Raycast(worldPos + Vector3.up * 2.0f, Vector3.down, out RaycastHit hit, 6.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                grounded = hit.point;

            transform.position = grounded + Vector3.up * 0.06f;
            transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            float dia = Mathf.Max(1.4f, radiusMeters * 2f);
            transform.localScale = new Vector3(dia, dia, 1f);

            gameObject.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            _mat = new Material(shader) { name = scorchMode ? "PD_MonsterScorchInst" : "PD_MonsterTelegraphInst" };
            MonsterSpellVfxAndTelegraphController.ApplyElementProps(_mat, palette, 4f, 0.88f, scorchMode ? 1f : 0f, scorchMode ? 1.75f : 1.35f);
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BeginCancelFadeOut()
        {
            if (_cancelled) return;
            _cancelled = true;
            _cancelElapsed = 0f;
            float u = _duration > 0f ? Mathf.Clamp01(_elapsed / _duration) : 1f;
            _cancelStartAlpha = _scorchMode
                ? Mathf.Clamp01((1f - u) * 1.4f)
                : (u > 0.88f ? Mathf.Lerp(0.92f, 0f, (u - 0.88f) / 0.12f) : 0.92f);
            _activeTelegraphs.Remove(this);
            if (!Application.isPlaying)
                DestroyImmediate(gameObject);
        }

        private void Update()
        {
            if (_hasOwner && !_cancelled && (_owner == null || !_owner.gameObject.activeInHierarchy))
            {
                BeginCancelFadeOut();
                if (!Application.isPlaying) return;
            }

            if (_cancelled)
            {
                _cancelElapsed += Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
                float f = Mathf.Clamp01(_cancelElapsed / CancelFadeDuration);
                if (_mat != null)
                    _mat.SetFloat(PropAlpha, Mathf.Lerp(_cancelStartAlpha, 0f, f));
                if (_cancelElapsed >= CancelFadeDuration)
                    Destroy(gameObject);
                return;
            }

            _elapsed += Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            float u = Mathf.Clamp01(_elapsed / _duration);
            if (_mat != null)
            {
                if (_scorchMode)
                {
                    _mat.SetFloat(PropFillProgress, Mathf.Pow(1f - u, 1.35f));
                    _mat.SetFloat(PropAlpha, Mathf.Clamp01((1f - u) * 1.4f));
                }
                else
                {
                    _mat.SetFloat(PropFillProgress, Mathf.Lerp(0.08f, 1.0f, u));
                    _mat.SetFloat(PropAlpha, u > 0.88f ? Mathf.Lerp(0.92f, 0f, (u - 0.88f) / 0.12f) : 0.92f);
                }
            }
            if (_elapsed >= _duration)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            _activeTelegraphs.Remove(this);
            if (_mat != null)
            {
                if (Application.isPlaying) Destroy(_mat);
                else DestroyImmediate(_mat);
                _mat = null;
            }
        }
    }

    public sealed class ElementalMonsterOrbRunner : MonoBehaviour
    {
        private Vector3 _start;
        private Vector3 _target;
        private float _travelTime;
        private float _elapsed;
        private float _arcHeight;
        private bool _heavy;
        private bool _impacted;
        private float _fadeTimer;
        private MonsterSpellVfxAndTelegraphController.ElementSpellPalette _palette;
        private Transform _core;
        private Transform _corona;
        private TrailRenderer _trail;
        private Material _coreMat;
        private Material _coronaMat;
        private Material _trailMat;

        public void Initialize(
            Vector3 startPos,
            Vector3 targetPos,
            MonsterSpellVfxAndTelegraphController.ElementSpellPalette palette,
            bool isHeavy,
            Mesh sphereMesh,
            Mesh quadMesh,
            Shader orbShader,
            Shader particleShader)
        {
            _start = startPos;
            _target = targetPos;
            _palette = palette;
            _heavy = isHeavy;
            float dist = Vector3.Distance(_start, _target);
            _travelTime = Mathf.Clamp(dist / 18.0f, 0.16f, 1.15f);
            _arcHeight = Mathf.Clamp(dist * 0.08f, 0.12f, 0.85f);

            float scale = isHeavy ? 0.34f : 0.24f;
            _coreMat = new Material(orbShader) { name = "PD_MonsterOrbCoreInst" };
            MonsterSpellVfxAndTelegraphController.ApplyOrbProps(_coreMat, palette, 0f, 0.25f, 0.65f, 0.14f);
            _coronaMat = new Material(orbShader) { name = "PD_MonsterOrbCoronaInst" };
            MonsterSpellVfxAndTelegraphController.ApplyOrbProps(_coronaMat, palette, 1f, 0.96f, 1.10f, 0.22f);
            _trailMat = new Material(particleShader) { name = "PD_MonsterOrbTrailInst" };
            MonsterSpellVfxAndTelegraphController.ApplyElementProps(_trailMat, palette, 3f, 0.92f, 0f, 1.35f);

            var coreGo = new GameObject("OrbCore");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = Vector3.one * scale;
            coreGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var cmr = coreGo.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = _coreMat;
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cmr.receiveShadows = false;
            _core = coreGo.transform;

            var corGo = new GameObject("OrbCorona");
            corGo.transform.SetParent(transform, false);
            corGo.transform.localScale = new Vector3(scale * 1.55f, scale * 1.48f, scale * 2.0f);
            corGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var omr = corGo.AddComponent<MeshRenderer>();
            omr.sharedMaterial = _coronaMat;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            omr.receiveShadows = false;
            _corona = corGo.transform;

            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = _trailMat;
            _trail.time = isHeavy ? 0.25f : 0.19f;
            _trail.startWidth = isHeavy ? 0.48f : 0.34f;
            _trail.endWidth = 0.04f;
            _trail.minVertexDistance = 0.08f;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;

            var lGo = new GameObject("OrbLight");
            lGo.transform.SetParent(transform, false);
            var l = lGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = palette.LightColor;
            l.range = isHeavy ? 7.0f : 5.2f;
            l.intensity = isHeavy ? 6.0f : 4.2f;
            l.shadows = LightShadows.None;
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            if (!_impacted)
            {
                _elapsed += dt;
                float t = Mathf.Clamp01(_elapsed / _travelTime);
                Vector3 pos = Vector3.Lerp(_start, _target, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * _arcHeight;
                Vector3 dir = pos - transform.position;
                transform.position = pos;
                if (dir.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                if (_core != null) _core.Rotate(0f, 0f, 240f * dt, Space.Self);
                if (_corona != null) _corona.Rotate(0f, 0f, -180f * dt, Space.Self);

                if (t >= 1f)
                {
                    _impacted = true;
                    _fadeTimer = 0.35f;
                    if (_core != null) _core.gameObject.SetActive(false);
                    if (_corona != null) _corona.gameObject.SetActive(false);
                    if (_trail != null) _trail.emitting = false;
                    MonsterSpellVfxAndTelegraphController.SpawnElementalBurstExplosion(
                        transform.position, _heavy ? 2.4f : 1.7f, _palette, _heavy);
                }
            }
            else
            {
                _fadeTimer -= dt;
                if (_fadeTimer <= 0f)
                    Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            DestroyMat(ref _coreMat);
            DestroyMat(ref _coronaMat);
            DestroyMat(ref _trailMat);
        }

        private static void DestroyMat(ref Material m)
        {
            if (m == null) return;
            if (Application.isPlaying) Destroy(m);
            else DestroyImmediate(m);
            m = null;
        }
    }
}
