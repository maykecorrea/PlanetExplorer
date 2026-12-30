using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador AAA de VFX &amp; UI-UX de Magias para TODOS os Monstros 3D do Bestiário:
    /// - Reutiliza os shaders URP HDR procedurais (`VFX_LavaWolfFireball` e `VFX_FireballParticleAndRibbon`, 100% em Resources/)
    ///   com materiais compartilhados em cache e tint por instância via `MaterialPropertyBlock` para todos os 8 Elementos + Cósmico + Físico.
    /// - Em `IsTelegraphStart`: projeta **Anel de Alerta ARPG no Solo** (ou **Cone/Cunha Direcional** alinhado ao alvo em `FrontalCone`)
    ///   com preenchimento progressivo `0 -> 1`, pulso/flash de aviso nos `0.25s` finais e **Aviso Flutuante com o Nome da Magia** acima do monstro.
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

        internal enum CachedMaterialVariant
        {
            Telegraph = 0,
            Scorch = 1,
            OrbCore = 2,
            OrbCorona = 3,
            OrbTrail = 4
        }

        internal readonly struct MaterialCacheKey : IEquatable<MaterialCacheKey>
        {
            public readonly Shader Shader;
            public readonly CachedMaterialVariant Variant;

            public MaterialCacheKey(Shader shader, CachedMaterialVariant variant)
            {
                Shader = shader;
                Variant = variant;
            }

            public bool Equals(MaterialCacheKey other) => Shader == other.Shader && Variant == other.Variant;
            public override bool Equals(object obj) => obj is MaterialCacheKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((Shader != null ? Unity67IdCompat.LegacyInstanceId(Shader) : 0) * 397) ^ (int)Variant;
                }
            }
        }

        private sealed class CachedMaterialEntry
        {
            public Material Material;
            public int RefCount;
        }

        // Match RealTimeTacticalCombatEngine.cs (dot >= 0.35f -> acos(0.35) ~= 69.5 deg half-angle, ~140 deg cone).
        private const float FrontalConeHalfAngleDeg = 69.5f;
        private const int FrontalConeArcSegments = 28;
        internal const float PreImpactFlashWindowSeconds = 0.25f;

        private static Mesh _sphereMesh;
        private static Mesh _quadMesh;
        private static Mesh _coneMesh;
        private static Shader _fireballShader;
        private static Shader _particleShader;
        private static bool _sceneUnloadHooked;
        private static MaterialPropertyBlock _scratchMpb;

        private static readonly Dictionary<MaterialCacheKey, CachedMaterialEntry> _materialCache
            = new Dictionary<MaterialCacheKey, CachedMaterialEntry>(8);

        internal static readonly int PropHotColor = Shader.PropertyToID("_HotColor");
        internal static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
        internal static readonly int PropCoolColor = Shader.PropertyToID("_CoolColor");
        internal static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        internal static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropAdditive = Shader.PropertyToID("_Additive");
        private static readonly int PropScorchMode = Shader.PropertyToID("_ScorchMode");
        internal static readonly int PropFillProgress = Shader.PropertyToID("_FillProgress");
        internal static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        internal static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropLayerMode = Shader.PropertyToID("_LayerMode");
        private static readonly int PropTailStretch = Shader.PropertyToID("_TailStretch");
        private static readonly int PropDisplaceAmp = Shader.PropertyToID("_DisplaceAmp");
        internal static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        internal static readonly int PropColor = Shader.PropertyToID("_Color");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            if (_sceneUnloadHooked)
            {
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                _sceneUnloadHooked = false;
            }
            DestroyAllCachedAssets();
            _sphereMesh = null;
            _quadMesh = null;
            _fireballShader = null;
            _particleShader = null;
            _scratchMpb = null;
        }

        private static void EnsureSceneUnloadHook()
        {
            if (_sceneUnloadHooked) return;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            _sceneUnloadHooked = true;
        }

        private static void OnSceneUnloaded(Scene scene)
        {
            ReleaseUnusedCachedAssets();
        }

        /// <summary>Libera materiais e malha procedural de cone em cache que não estejam em uso.</summary>
        public static void ReleaseUnusedCachedAssets()
        {
            List<MaterialCacheKey> toRemove = null;
            foreach (var kvp in _materialCache)
            {
                if (kvp.Value.RefCount <= 0 || kvp.Value.Material == null)
                {
                    if (toRemove == null) toRemove = new List<MaterialCacheKey>();
                    toRemove.Add(kvp.Key);
                }
            }
            if (toRemove != null)
            {
                for (int i = 0; i < toRemove.Count; i++)
                {
                    var k = toRemove[i];
                    if (_materialCache.TryGetValue(k, out var entry))
                    {
                        DestroyOwnedObject(entry.Material);
                        _materialCache.Remove(k);
                    }
                }
            }
            if (_materialCache.Count == 0 && _coneMesh != null)
            {
                DestroyOwnedObject(_coneMesh);
                _coneMesh = null;
            }
        }

        private static void DestroyAllCachedAssets()
        {
            foreach (var kvp in _materialCache)
                DestroyOwnedObject(kvp.Value.Material);
            _materialCache.Clear();
            if (_coneMesh != null)
            {
                DestroyOwnedObject(_coneMesh);
                _coneMesh = null;
            }
        }

        private static void DestroyOwnedObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        internal static MaterialPropertyBlock GetScratchPropertyBlock()
        {
            if (_scratchMpb == null)
                _scratchMpb = new MaterialPropertyBlock();
            _scratchMpb.Clear();
            return _scratchMpb;
        }

        internal static Material AcquireSharedMaterial(CachedMaterialVariant variant, Shader shader, out MaterialCacheKey key)
        {
            key = new MaterialCacheKey(shader, variant);
            if (shader == null) return null;

            EnsureSceneUnloadHook();
            if (_materialCache.TryGetValue(key, out var existing) && existing.Material != null)
            {
                existing.RefCount++;
                return existing.Material;
            }

            var mat = new Material(shader)
            {
                name = GetCachedMaterialName(variant),
                hideFlags = HideFlags.HideAndDontSave
            };
            ConfigureSharedMaterialDefaults(mat, variant);
            _materialCache[key] = new CachedMaterialEntry { Material = mat, RefCount = 1 };
            return mat;
        }

        internal static void ReleaseSharedMaterial(MaterialCacheKey key)
        {
            if (!_materialCache.TryGetValue(key, out var entry)) return;
            entry.RefCount = Mathf.Max(0, entry.RefCount - 1);
            if (entry.RefCount == 0 && !Application.isPlaying)
            {
                DestroyOwnedObject(entry.Material);
                _materialCache.Remove(key);
                if (_materialCache.Count == 0 && _coneMesh != null)
                {
                    DestroyOwnedObject(_coneMesh);
                    _coneMesh = null;
                }
            }
        }

        private static string GetCachedMaterialName(CachedMaterialVariant variant)
        {
            switch (variant)
            {
                case CachedMaterialVariant.Telegraph: return "PD_MonsterTelegraphShared";
                case CachedMaterialVariant.Scorch: return "PD_MonsterScorchShared";
                case CachedMaterialVariant.OrbCore: return "PD_MonsterOrbCoreShared";
                case CachedMaterialVariant.OrbCorona: return "PD_MonsterOrbCoronaShared";
                case CachedMaterialVariant.OrbTrail: return "PD_MonsterOrbTrailShared";
                default: return "PD_MonsterSpellShared";
            }
        }

        private static void ConfigureSharedMaterialDefaults(Material m, CachedMaterialVariant variant)
        {
            var neutral = new ElementSpellPalette
            {
                Hot = Color.white,
                Mid = Color.white,
                Cool = Color.white,
                LightColor = Color.white,
                PopupKind = DamagePopupKind.Physical
            };
            switch (variant)
            {
                case CachedMaterialVariant.Telegraph:
                    ApplyElementProps(m, neutral, 4f, 0.88f, 0f, 1.35f);
                    if (m.HasProperty(PropFillProgress)) m.SetFloat(PropFillProgress, 0.06f);
                    break;
                case CachedMaterialVariant.Scorch:
                    ApplyElementProps(m, neutral, 4f, 0.88f, 1f, 1.75f);
                    if (m.HasProperty(PropFillProgress)) m.SetFloat(PropFillProgress, 1f);
                    break;
                case CachedMaterialVariant.OrbCore:
                    ApplyOrbProps(m, neutral, 0f, 0.25f, 0.65f, 0.14f);
                    break;
                case CachedMaterialVariant.OrbCorona:
                    ApplyOrbProps(m, neutral, 1f, 0.96f, 1.10f, 0.22f);
                    break;
                case CachedMaterialVariant.OrbTrail:
                    ApplyElementProps(m, neutral, 3f, 0.92f, 0f, 1.35f);
                    if (m.HasProperty(PropAlpha)) m.SetFloat(PropAlpha, 0.95f);
                    break;
            }
        }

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
                bool isConeSkill = skill != null && skill.TargetKind == MonsterSkillTargetKind.FrontalCone;
                bool isSelfSkill = skill != null && (skill.TargetKind == MonsterSkillTargetKind.RadialAroundSelf || skill.TargetKind == MonsterSkillTargetKind.SelfBuff);
                bool skipTargetRing = !isSelfSkill && !isConeSkill
                    && (Vector3.Distance(casterPos, targetPos) > 25f || Mathf.Abs(casterPos.y - targetPos.y) > 6f);
                if (isConeSkill)
                {
                    Vector3 dir = ResolveHorizontalDirection(casterPos, targetPos, owner);
                    SpawnElementalGroundCone(casterPos, dir, radius, teleSec, pal, scorchMode: false, owner: owner);
                }
                else if (!skipTargetRing)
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
            else if (skill != null && skill.TargetKind == MonsterSkillTargetKind.FrontalCone)
            {
                float rad = ResolveFrontalConeRadius(skill);
                Vector3 dir = ResolveHorizontalDirection(casterPos, targetPos, owner);
                Vector3 center = Vector3.Lerp(casterPos, targetPos, 0.55f);
                SpawnElementalConeBurstExplosion(casterPos, dir, center, rad, pal, heavy: skill.DamageMultiplier >= 1.75f);
            }
            else if (skill != null && skill.TargetKind == MonsterSkillTargetKind.RadialAroundSelf)
            {
                float rad = Mathf.Clamp(skill.AoeRadiusMeters > 0.5f ? skill.AoeRadiusMeters : 3.6f, 2.0f, 7.5f);
                SpawnElementalBurstExplosion(casterPos, rad, pal, heavy: skill.DamageMultiplier >= 1.75f);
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

        public static GameObject SpawnElementalGroundCone(
            Vector3 casterPos,
            Vector3 forwardDir,
            float radiusMeters,
            float durationSeconds,
            ElementSpellPalette palette,
            bool scorchMode,
            Transform owner = null)
        {
            EnsureAssets();
            EnsureConeMesh();
            var go = new GameObject(scorchMode ? "MonsterSpellConeScorchDecal" : "MonsterSpellTelegraphCone");
            var runner = go.AddComponent<ElementalMonsterGroundEffectRunner>();
            runner.InitializeCone(casterPos, forwardDir, radiusMeters, durationSeconds, palette, scorchMode, _coneMesh, _particleShader, owner);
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

        public static void SpawnElementalConeBurstExplosion(
            Vector3 casterPos,
            Vector3 forwardDir,
            Vector3 impactCenter,
            float radiusMeters,
            ElementSpellPalette palette,
            bool heavy)
        {
            EnsureAssets();
            SpawnElementalGroundCone(casterPos, forwardDir, radiusMeters, heavy ? 1.15f : 0.75f, palette, scorchMode: true);
            VfxDynamicLightPool.SpawnFlashLight(impactCenter + Vector3.up * 0.8f, palette.LightColor, heavy ? 11.5f : 7.5f, radiusMeters + 3.5f, 0.36f);
            if (heavy)
                HD2DCameraRig.TriggerGlobalMicroShake(0.22f, 0.16f);
        }

        private static Vector3 ResolveHorizontalDirection(Vector3 casterPos, Vector3 targetPos, Transform owner)
        {
            Vector3 dir = targetPos - casterPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f && owner != null)
            {
                dir = owner.forward;
                dir.y = 0f;
            }
            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector3.forward;
            return dir.normalized;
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

        private static float ResolveFrontalConeRadius(MonsterSkillDefinition skill)
        {
            if (skill == null) return 3.8f;
            float raw = Mathf.Max(skill.RangeMeters, skill.AoeRadiusMeters);
            if (raw < 1.5f) return 3.8f;
            return Mathf.Clamp(raw, 2.5f, 12.5f);
        }

        private static float ResolveTelegraphRadius(MonsterSkillDefinition skill)
        {
            if (skill == null) return 2.4f;
            if (skill.TargetKind == MonsterSkillTargetKind.FrontalCone)
                return ResolveFrontalConeRadius(skill);
            if (skill.AoeRadiusMeters >= 1.5f) return Mathf.Clamp(skill.AoeRadiusMeters, 2.0f, 7.5f);
            return 2.3f;
        }

        private static void EnsureConeMesh()
        {
            if (_coneMesh != null) return;

            float halfRad = FrontalConeHalfAngleDeg * Mathf.Deg2Rad;
            // Fan apex (1) + arc verts (segments + 1) + 2 side-border strips (4 verts each = 8).
            int arcVertCount = FrontalConeArcSegments + 1;
            int totalVerts = 1 + arcVertCount + 8;
            int totalTris = (FrontalConeArcSegments + 4) * 3;

            var verts = new Vector3[totalVerts];
            var norms = new Vector3[totalVerts];
            var uvs = new Vector2[totalVerts];
            var tris = new int[totalTris];

            // Apex at origin -> shader centered=(0,0), r=0 so fill wave radiates from caster forward along +Z.
            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);

            const float arcUvRadius = 0.49f;
            for (int i = 0; i <= FrontalConeArcSegments; i++)
            {
                float t = i / (float)FrontalConeArcSegments;
                float ang = Mathf.Lerp(-halfRad, halfRad, t);
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);
                int vi = 1 + i;
                verts[vi] = new Vector3(sx, 0f, cz);
                norms[vi] = Vector3.up;
                uvs[vi] = new Vector2(0.5f + sx * arcUvRadius, 0.5f + cz * arcUvRadius);
            }

            int ti = 0;
            for (int i = 0; i < FrontalConeArcSegments; i++)
            {
                tris[ti++] = 0;
                tris[ti++] = 1 + i;
                tris[ti++] = 2 + i;
            }

            // Left and right straight glowing border ribbons mapped to shader outerRing band (r = 0.80..0.98).
            const float borderWidth = 0.085f;
            const float borderEndDist = 0.93f;
            const float borderY = 0.002f;
            float miterZ = borderWidth / Mathf.Max(0.2f, Mathf.Sin(halfRad));
            int baseV = 1 + arcVertCount;

            for (int s = 0; s < 2; s++)
            {
                float sign = s == 0 ? -1f : 1f;
                float ang = sign * halfRad;
                Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                Vector3 inward = new Vector3(-sign * Mathf.Cos(ang), 0f, sign * Mathf.Sin(ang));

                int v0 = baseV + s * 4;
                verts[v0 + 0] = new Vector3(0f, borderY, 0f);
                verts[v0 + 1] = new Vector3(0f, borderY, miterZ);
                verts[v0 + 2] = new Vector3(dir.x * borderEndDist, borderY, dir.z * borderEndDist);
                verts[v0 + 3] = new Vector3(dir.x * borderEndDist + inward.x * borderWidth, borderY, dir.z * borderEndDist + inward.z * borderWidth);

                for (int k = 0; k < 4; k++)
                    norms[v0 + k] = Vector3.up;

                // uv.x=0.99 -> r=0.98 (outer edge fade), uv.x=0.90 -> r=0.80 (inner edge fade).
                uvs[v0 + 0] = new Vector2(0.99f, 0.5f);
                uvs[v0 + 1] = new Vector2(0.90f, 0.5f);
                uvs[v0 + 2] = new Vector2(0.99f, 0.5f);
                uvs[v0 + 3] = new Vector2(0.90f, 0.5f);

                if (sign > 0f)
                {
                    tris[ti++] = v0 + 0;
                    tris[ti++] = v0 + 1;
                    tris[ti++] = v0 + 2;
                    tris[ti++] = v0 + 1;
                    tris[ti++] = v0 + 3;
                    tris[ti++] = v0 + 2;
                }
                else
                {
                    tris[ti++] = v0 + 0;
                    tris[ti++] = v0 + 2;
                    tris[ti++] = v0 + 1;
                    tris[ti++] = v0 + 1;
                    tris[ti++] = v0 + 2;
                    tris[ti++] = v0 + 3;
                }
            }

            _coneMesh = new Mesh
            {
                name = "PD_MonsterFrontalConeWedge",
                hideFlags = HideFlags.HideAndDontSave
            };
            _coneMesh.vertices = verts;
            _coneMesh.normals = norms;
            _coneMesh.uv = uvs;
            _coneMesh.triangles = tris;
            _coneMesh.RecalculateBounds();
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
        // Tuned so blended palette * peak intensity (1.60) stays <= ~4.7 linear (< Bloom clamp 5.0, avoiding cone white-out).
        private static readonly Color PreImpactFlashHot = new Color(2.5f, 2.35f, 1.95f, 1f);
        private static readonly Color PreImpactFlashMid = new Color(1.95f, 1.50f, 0.95f, 1f);
        private static readonly List<ElementalMonsterGroundEffectRunner> _activeTelegraphs
            = new List<ElementalMonsterGroundEffectRunner>();

        /// <summary>Telegraphs ativos de magia em área de monstros (usado pela IA de parceiros para sair da área).</summary>
        public static IReadOnlyList<ElementalMonsterGroundEffectRunner> ActiveTelegraphs => _activeTelegraphs;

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

        private MeshRenderer _renderer;
        private MaterialPropertyBlock _mpb;
        private MonsterSpellVfxAndTelegraphController.MaterialCacheKey _sharedMatKey;
        private bool _hasSharedMatKey;
        private bool _hasProceduralColors;
        private bool _hasBaseColor;
        private bool _hasColor;
        private MonsterSpellVfxAndTelegraphController.ElementSpellPalette _palette;
        private float _baseIntensity;
        private float _currentAlpha;
        private Vector3 _baseScale;
        private bool _isCone;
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
            InitializeCore(worldPos, Vector3.forward, isCone: false, radiusMeters, durationSeconds, palette, scorchMode, quadMesh, shader, owner);
        }

        public void InitializeCone(
            Vector3 casterPos,
            Vector3 forwardDir,
            float radiusMeters,
            float durationSeconds,
            MonsterSpellVfxAndTelegraphController.ElementSpellPalette palette,
            bool scorchMode,
            Mesh coneMesh,
            Shader shader,
            Transform owner = null)
        {
            InitializeCore(casterPos, forwardDir, isCone: true, radiusMeters, durationSeconds, palette, scorchMode, coneMesh, shader, owner);
        }

        private void InitializeCore(
            Vector3 worldPos,
            Vector3 forwardDir,
            bool isCone,
            float radiusMeters,
            float durationSeconds,
            MonsterSpellVfxAndTelegraphController.ElementSpellPalette palette,
            bool scorchMode,
            Mesh mesh,
            Shader shader,
            Transform owner)
        {
            ReleaseSharedMaterialIfHeld();

            _duration = Mathf.Max(0.20f, durationSeconds);
            _elapsed = 0f;
            _scorchMode = scorchMode;
            _isCone = isCone;
            _palette = palette;
            _baseIntensity = scorchMode ? 1.75f : 1.35f;
            _currentAlpha = scorchMode ? 1f : 0.92f;
            _owner = owner;
            _hasOwner = owner != null;
            _cancelled = false;
            _cancelElapsed = 0f;
            _cancelStartAlpha = _currentAlpha;
            RadiusMeters = Mathf.Max(0.7f, radiusMeters);

            Vector3 flatDir = forwardDir;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.0001f)
                flatDir = Vector3.forward;
            flatDir.Normalize();

            WorldCenter = isCone ? worldPos + flatDir * (RadiusMeters * 0.55f) : worldPos;
            if (!scorchMode && !_activeTelegraphs.Contains(this))
                _activeTelegraphs.Add(this);

            Vector3 grounded = worldPos;
            if (Physics.Raycast(worldPos + Vector3.up * 2.0f, Vector3.down, out RaycastHit hit, 6.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                grounded = hit.point;

            transform.position = grounded + Vector3.up * 0.06f;
            if (isCone)
            {
                transform.rotation = Quaternion.LookRotation(flatDir, Vector3.up);
                _baseScale = new Vector3(RadiusMeters, 1f, RadiusMeters);
            }
            else
            {
                transform.rotation = Quaternion.Euler(90f, scorchMode ? UnityEngine.Random.Range(0f, 360f) : 0f, 0f);
                float dia = Mathf.Max(1.4f, radiusMeters * 2f);
                _baseScale = new Vector3(dia, dia, 1f);
            }
            transform.localScale = _baseScale;

            var mf = GetComponent<MeshFilter>();
            if (mf == null) mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null) _renderer = gameObject.AddComponent<MeshRenderer>();

            var variant = scorchMode
                ? MonsterSpellVfxAndTelegraphController.CachedMaterialVariant.Scorch
                : MonsterSpellVfxAndTelegraphController.CachedMaterialVariant.Telegraph;
            var sharedMat = MonsterSpellVfxAndTelegraphController.AcquireSharedMaterial(variant, shader, out _sharedMatKey);
            _hasSharedMatKey = sharedMat != null;
            _hasProceduralColors = sharedMat != null && sharedMat.HasProperty(MonsterSpellVfxAndTelegraphController.PropHotColor);
            _hasBaseColor = sharedMat != null && sharedMat.HasProperty(MonsterSpellVfxAndTelegraphController.PropBaseColor);
            _hasColor = sharedMat != null && sharedMat.HasProperty(MonsterSpellVfxAndTelegraphController.PropColor);

            _renderer.sharedMaterial = sharedMat;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            ApplyGroundMpb(
                palette.Hot,
                palette.Mid,
                palette.Cool,
                scorchMode ? 1f : 0.06f,
                _currentAlpha,
                _baseIntensity);
        }

        private void ApplyGroundMpb(Color hot, Color mid, Color cool, float fillProgress, float alpha, float intensity)
        {
            if (_renderer == null || _mpb == null) return;
            _mpb.Clear();
            if (_hasProceduralColors)
            {
                _mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropHotColor, hot);
                _mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropMidColor, mid);
                _mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropCoolColor, cool);
                _mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropCoreColor, hot);
                _mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropEdgeColor, cool);
                _mpb.SetFloat(MonsterSpellVfxAndTelegraphController.PropFillProgress, fillProgress);
                _mpb.SetFloat(MonsterSpellVfxAndTelegraphController.PropAlpha, alpha);
                _mpb.SetFloat(MonsterSpellVfxAndTelegraphController.PropIntensity, intensity);
            }
            else
            {
                Color tint = new Color(mid.r, mid.g, mid.b, alpha);
                if (_hasBaseColor) _mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropBaseColor, tint);
                if (_hasColor) _mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropColor, tint);
            }
            _renderer.SetPropertyBlock(_mpb);
        }

        private void BeginCancelFadeOut()
        {
            if (_cancelled) return;
            _cancelled = true;
            _cancelElapsed = 0f;
            _cancelStartAlpha = _currentAlpha;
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
                _currentAlpha = Mathf.Lerp(_cancelStartAlpha, 0f, f);
                float cancelFill = _scorchMode
                    ? Mathf.Pow(1f - Mathf.Clamp01(_elapsed / _duration), 1.35f)
                    : Mathf.Lerp(0.06f, 1.0f, Mathf.Clamp01(_elapsed / _duration));
                ApplyGroundMpb(_palette.Hot, _palette.Mid, _palette.Cool, cancelFill, _currentAlpha, _baseIntensity);
                if (_cancelElapsed >= CancelFadeDuration)
                    Destroy(gameObject);
                return;
            }

            _elapsed += Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            float u = Mathf.Clamp01(_elapsed / _duration);
            if (_renderer != null)
            {
                if (_scorchMode)
                {
                    _currentAlpha = Mathf.Clamp01((1f - u) * 1.4f);
                    ApplyGroundMpb(
                        _palette.Hot,
                        _palette.Mid,
                        _palette.Cool,
                        Mathf.Pow(1f - u, 1.35f),
                        _currentAlpha,
                        _baseIntensity);
                }
                else
                {
                    float remaining = Mathf.Max(0f, _duration - _elapsed);
                    float easedFill = Mathf.Lerp(u, Mathf.SmoothStep(0f, 1f, u), 0.35f);
                    float fill = Mathf.Lerp(0.06f, 1.0f, easedFill);

                    float flashWindow = Mathf.Min(MonsterSpellVfxAndTelegraphController.PreImpactFlashWindowSeconds, _duration * 0.45f);
                    float flashSpike = 0f;
                    if (remaining <= flashWindow && flashWindow > 0.001f)
                    {
                        float flashT = 1f - Mathf.Clamp01(remaining / flashWindow);
                        flashSpike = Mathf.Sin(flashT * Mathf.PI);
                        fill = Mathf.Lerp(fill, 1.0f, flashT * 0.65f);
                    }

                    float chargePulse = 0.94f + 0.06f * Mathf.Sin(u * Mathf.PI * 4f);
                    float colorBlend = flashSpike * 0.72f;
                    Color hot = Color.Lerp(_palette.Hot, PreImpactFlashHot, colorBlend);
                    Color mid = Color.Lerp(_palette.Mid, PreImpactFlashMid, colorBlend);
                    Color cool = Color.Lerp(_palette.Cool, _palette.Mid, flashSpike * 0.35f);
                    float intensity = _baseIntensity * chargePulse + flashSpike * 0.25f;

                    float fadeOutWindow = Mathf.Min(0.045f, _duration * 0.08f);
                    float baseAlpha = Mathf.Lerp(0.92f, 1.0f, flashSpike);
                    _currentAlpha = remaining < fadeOutWindow && fadeOutWindow > 0.001f
                        ? Mathf.Lerp(baseAlpha, 0f, 1f - (remaining / fadeOutWindow))
                        : baseAlpha;

                    float scalePunch = 1f + flashSpike * 0.035f;
                    transform.localScale = _isCone
                        ? new Vector3(_baseScale.x * scalePunch, _baseScale.y, _baseScale.z * scalePunch)
                        : new Vector3(_baseScale.x * scalePunch, _baseScale.y * scalePunch, 1f);

                    ApplyGroundMpb(hot, mid, cool, fill, _currentAlpha, intensity);
                }
            }
            if (_elapsed >= _duration)
                Destroy(gameObject);
        }

        private void ReleaseSharedMaterialIfHeld()
        {
            if (!_hasSharedMatKey) return;
            MonsterSpellVfxAndTelegraphController.ReleaseSharedMaterial(_sharedMatKey);
            _hasSharedMatKey = false;
        }

        private void OnDestroy()
        {
            _activeTelegraphs.Remove(this);
            ReleaseSharedMaterialIfHeld();
            _renderer = null;
            _mpb = null;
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
        private MonsterSpellVfxAndTelegraphController.MaterialCacheKey _coreMatKey;
        private MonsterSpellVfxAndTelegraphController.MaterialCacheKey _coronaMatKey;
        private MonsterSpellVfxAndTelegraphController.MaterialCacheKey _trailMatKey;
        private bool _hasCoreMatKey;
        private bool _hasCoronaMatKey;
        private bool _hasTrailMatKey;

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
            ReleaseSharedMaterialsIfHeld();

            _start = startPos;
            _target = targetPos;
            _palette = palette;
            _heavy = isHeavy;
            float dist = Vector3.Distance(_start, _target);
            _travelTime = Mathf.Clamp(dist / 18.0f, 0.16f, 1.15f);
            _arcHeight = Mathf.Clamp(dist * 0.08f, 0.12f, 0.85f);

            float scale = isHeavy ? 0.34f : 0.24f;
            var coreMat = MonsterSpellVfxAndTelegraphController.AcquireSharedMaterial(
                MonsterSpellVfxAndTelegraphController.CachedMaterialVariant.OrbCore, orbShader, out _coreMatKey);
            _hasCoreMatKey = coreMat != null;

            var coronaMat = MonsterSpellVfxAndTelegraphController.AcquireSharedMaterial(
                MonsterSpellVfxAndTelegraphController.CachedMaterialVariant.OrbCorona, orbShader, out _coronaMatKey);
            _hasCoronaMatKey = coronaMat != null;

            var trailMat = MonsterSpellVfxAndTelegraphController.AcquireSharedMaterial(
                MonsterSpellVfxAndTelegraphController.CachedMaterialVariant.OrbTrail, particleShader, out _trailMatKey);
            _hasTrailMatKey = trailMat != null;

            var coreGo = new GameObject("OrbCore");
            coreGo.transform.SetParent(transform, false);
            coreGo.transform.localScale = Vector3.one * scale;
            coreGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var cmr = coreGo.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = coreMat;
            ApplyOrbRendererMpb(cmr, coreMat, palette);
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cmr.receiveShadows = false;
            _core = coreGo.transform;

            var corGo = new GameObject("OrbCorona");
            corGo.transform.SetParent(transform, false);
            corGo.transform.localScale = new Vector3(scale * 1.55f, scale * 1.48f, scale * 2.0f);
            corGo.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var omr = corGo.AddComponent<MeshRenderer>();
            omr.sharedMaterial = coronaMat;
            ApplyOrbRendererMpb(omr, coronaMat, palette);
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            omr.receiveShadows = false;
            _corona = corGo.transform;

            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = trailMat;
            ApplyTrailRendererMpb(_trail, trailMat, palette);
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

        private static void ApplyOrbRendererMpb(Renderer renderer, Material mat, MonsterSpellVfxAndTelegraphController.ElementSpellPalette palette)
        {
            if (renderer == null || mat == null) return;
            var mpb = MonsterSpellVfxAndTelegraphController.GetScratchPropertyBlock();
            if (mat.HasProperty(MonsterSpellVfxAndTelegraphController.PropCoreColor))
            {
                mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropCoreColor, palette.Hot);
                mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropMidColor, palette.Mid);
                mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropEdgeColor, palette.Cool);
                mpb.SetFloat(MonsterSpellVfxAndTelegraphController.PropIntensity, 1.35f);
                mpb.SetFloat(MonsterSpellVfxAndTelegraphController.PropAlpha, 0.95f);
            }
            else
            {
                Color tint = new Color(palette.Mid.r, palette.Mid.g, palette.Mid.b, 0.95f);
                if (mat.HasProperty(MonsterSpellVfxAndTelegraphController.PropBaseColor))
                    mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropBaseColor, tint);
                if (mat.HasProperty(MonsterSpellVfxAndTelegraphController.PropColor))
                    mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropColor, tint);
            }
            renderer.SetPropertyBlock(mpb);
        }

        private static void ApplyTrailRendererMpb(TrailRenderer trail, Material mat, MonsterSpellVfxAndTelegraphController.ElementSpellPalette palette)
        {
            if (trail == null || mat == null) return;
            var mpb = MonsterSpellVfxAndTelegraphController.GetScratchPropertyBlock();
            if (mat.HasProperty(MonsterSpellVfxAndTelegraphController.PropHotColor))
            {
                mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropHotColor, palette.Hot);
                mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropMidColor, palette.Mid);
                mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropCoolColor, palette.Cool);
                mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropCoreColor, palette.Hot);
                mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropEdgeColor, palette.Cool);
                mpb.SetFloat(MonsterSpellVfxAndTelegraphController.PropIntensity, 1.35f);
                mpb.SetFloat(MonsterSpellVfxAndTelegraphController.PropAlpha, 0.95f);
            }
            else
            {
                Color tint = new Color(palette.Mid.r, palette.Mid.g, palette.Mid.b, 0.95f);
                if (mat.HasProperty(MonsterSpellVfxAndTelegraphController.PropBaseColor))
                    mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropBaseColor, tint);
                if (mat.HasProperty(MonsterSpellVfxAndTelegraphController.PropColor))
                    mpb.SetColor(MonsterSpellVfxAndTelegraphController.PropColor, tint);
            }
            trail.SetPropertyBlock(mpb);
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

        private void ReleaseSharedMaterialsIfHeld()
        {
            if (_hasCoreMatKey)
            {
                MonsterSpellVfxAndTelegraphController.ReleaseSharedMaterial(_coreMatKey);
                _hasCoreMatKey = false;
            }
            if (_hasCoronaMatKey)
            {
                MonsterSpellVfxAndTelegraphController.ReleaseSharedMaterial(_coronaMatKey);
                _hasCoronaMatKey = false;
            }
            if (_hasTrailMatKey)
            {
                MonsterSpellVfxAndTelegraphController.ReleaseSharedMaterial(_trailMatKey);
                _hasTrailMatKey = false;
            }
        }

        private void OnDestroy()
        {
            ReleaseSharedMaterialsIfHeld();
        }
    }
}
