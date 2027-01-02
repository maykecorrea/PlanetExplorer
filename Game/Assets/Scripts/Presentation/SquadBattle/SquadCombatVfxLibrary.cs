using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.SquadBattle
{
    public enum SquadWeaponVisualKind
    {
        MeleeSlash,
        RifleTracer,
        LaserBeam,
        PlasmaOrb,
        ArtilleryShell,
        TurretPiercingBeam,
        AirTwinPlasma,
        DragonBreathCone,
        HealWave,
        WorkerMiningBeam
    }

    /// <summary>
    /// Procedural, zero-primitive combat VFX library for Conquest Mode.
    /// Reuses real textures under Resources/Textures/ with template-safe additive/alpha shaders,
    /// cached materials/meshes, MaterialPropertyBlock animation, and pooled-safe TrailRenderer setup.
    /// </summary>
    public static class SquadCombatVfxLibrary
    {
        // Verified texture resource paths under Game/Assets/Resources/Textures/
        public const string TexImpactStar = "Textures/VFX/vfx_07_impact_star";
        public const string TexPierceStreak = "Textures/VFX/vfx_01b_pierce_streak";
        public const string TexLightningArc = "Textures/VFX/vfx_04_lightning_arc";
        public const string TexHexShieldAlpha = "Textures/VFX/vfx_hex_shield_alpha";
        public const string TexShockRing = "Textures/Mounts/Vfx/vfx_shock_ring";
        public const string TexMissileCometFlame = "Textures/VFX/vfx_missile_comet_flame";
        public const string TexBuildSparkStreak = "Textures/VFX/Construction/vfx_build_spark_streak";
        public const string TexBuildSmoke4x4 = "Textures/VFX/Construction/vfx_build_smoke_4x4";
        public const string TexSobrecargaScorch = "Textures/VFX/Skills/vfx_sobrecarga_scorch";
        public const string TexTacticalFieldRing = "Textures/VFX/vfx_tactical_field_ring";
        public const string TexSkillHitSparks = "Textures/VFX/Flipbooks/skill_hit_sparks";

        private const string AdditiveTemplatePath = "VFX/SkillVfxAdditive";
        private const string TransparentTemplatePath = "HD2D_TransparentTemplate";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int CullId = Shader.PropertyToID("_Cull");

        private static readonly Dictionary<string, Texture2D> _textureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Material> _materialCache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _shortKeyMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "vfx_07_impact_star", TexImpactStar },
            { "vfx_01b_pierce_streak", TexPierceStreak },
            { "vfx_04_lightning_arc", TexLightningArc },
            { "vfx_hex_shield_alpha", TexHexShieldAlpha },
            { "vfx_shock_ring", TexShockRing },
            { "vfx_missile_comet_flame", TexMissileCometFlame },
            { "vfx_build_spark_streak", TexBuildSparkStreak },
            { "vfx_build_smoke_4x4", TexBuildSmoke4x4 },
            { "vfx_sobrecarga_scorch", TexSobrecargaScorch },
            { "vfx_tactical_field_ring", TexTacticalFieldRing },
            { "skill_hit_sparks", TexSkillHitSparks }
        };

        private static Material _additiveTemplate;
        private static Material _transparentTemplate;
        private static bool _templatesLoaded;
        private static Shader _fallbackShader;
        private static Mesh _streakQuadMesh;
        private static Mesh _slashArcMesh;
        private static Mesh _coneQuadMesh;
        private static Mesh _smokeFrameQuadMesh;

        /// <summary>
        /// Classifies the visual weapon archetype for an attacker/target pair.
        /// Mirrors SquadRtsAudioRouter.ResolveWeaponSfxKind while separating beams, orbs, cones, and melee arcs.
        /// </summary>
        public static SquadWeaponVisualKind ClassifyWeaponVisual(SquadEntity src, SquadEntity tgt)
        {
            if (src == null) return SquadWeaponVisualKind.RifleTracer;

            if (src.IsWorker || (tgt != null && tgt.IsResource))
                return SquadWeaponVisualKind.WorkerMiningBeam;

            if (src.IsBuilding)
            {
                string bid = !string.IsNullOrEmpty(src.DefId) ? src.DefId : (src.Building != null ? src.Building.Id : string.Empty);
                if (src.Building != null && src.Building.AttackType == SquadAttackType.Siege)
                    return SquadWeaponVisualKind.ArtilleryShell;
                if (EqualsIgnoreCase(bid, SquadCatalog.ExpTower)
                    || EqualsIgnoreCase(bid, SquadCatalog.VoidTower)
                    || (src.Building != null && src.Building.StructureBranch == SquadStructureBranch.Tower)
                    || ContainsIgnoreCase(bid, "torre")
                    || ContainsIgnoreCase(bid, "tower")
                    || ContainsIgnoreCase(bid, "espinho")
                    || ContainsIgnoreCase(bid, "spire"))
                {
                    return SquadWeaponVisualKind.TurretPiercingBeam;
                }
                return SquadWeaponVisualKind.TurretPiercingBeam;
            }

            if (src.Unit != null)
            {
                string uid = !string.IsNullOrEmpty(src.Unit.Id) ? src.Unit.Id : (src.DefId ?? string.Empty);

                // Check dragon breath before short-range melee (creep_dragao has AttackRange = 3.2m).
                if (StartsWithIgnoreCase(uid, "creep_dragao")
                    || ContainsIgnoreCase(uid, "dragao")
                    || ContainsIgnoreCase(uid, "dragon")
                    || ContainsIgnoreCase(uid, "bahamut"))
                {
                    return SquadWeaponVisualKind.DragonBreathCone;
                }

                if (EqualsIgnoreCase(uid, "anu_aa_orbital_flak")
                    || EqualsIgnoreCase(uid, "archon_aa_orbital_flak")
                    || ContainsIgnoreCase(uid, "orbital_flak"))
                {
                    return SquadWeaponVisualKind.LaserBeam;
                }

                // Healers emit a restoration wave toward allies or default classification when target is null.
                if (src.Unit.HealPower > 0 && (tgt == null || tgt.Faction == src.Faction))
                    return SquadWeaponVisualKind.HealWave;

                if (EqualsIgnoreCase(uid, "gen_archon_zephyra")
                    || EqualsIgnoreCase(uid, "arc_inf_templar")
                    || src.Unit.AttackRange <= 3.2f)
                {
                    return SquadWeaponVisualKind.MeleeSlash;
                }

                bool isShipOrFlyer = src.Unit.Branch == SquadTroopBranch.AirShip || src.IsFlying || src.IsEffectivelyFlying;
                bool isArtillery = src.Unit.Role == SquadUnitRole.Siege
                    || src.Unit.AttackType == SquadAttackType.Siege
                    || ContainsIgnoreCase(uid, "bombardier")
                    || ContainsIgnoreCase(uid, "artillery")
                    || ContainsIgnoreCase(uid, "mortar")
                    || ContainsIgnoreCase(uid, "lancador")
                    || (!isShipOrFlyer && src.Unit.SplashRadius > 0f);

                if (isArtillery)
                    return SquadWeaponVisualKind.ArtilleryShell;

                if (isShipOrFlyer)
                    return SquadWeaponVisualKind.AirTwinPlasma;

                if (EqualsIgnoreCase(uid, "arc_inf_marksman")
                    || EqualsIgnoreCase(uid, SquadCatalog.ExpRanged)
                    || EqualsIgnoreCase(uid, SquadCatalog.VoidRanged)
                    || ContainsIgnoreCase(uid, "marksman")
                    || ContainsIgnoreCase(uid, "atirador")
                    || ContainsIgnoreCase(uid, "sniper")
                    || ContainsIgnoreCase(uid, "rifle"))
                {
                    return SquadWeaponVisualKind.RifleTracer;
                }

                if (ContainsIgnoreCase(uid, "laser")
                    || ContainsIgnoreCase(uid, "beam")
                    || ContainsIgnoreCase(uid, "prism")
                    || ContainsIgnoreCase(uid, "pylon"))
                {
                    return SquadWeaponVisualKind.LaserBeam;
                }

                if (src.Unit.Role == SquadUnitRole.Caster
                    || src.Unit.AttackType == SquadAttackType.Magic
                    || src.Unit.AttackType == SquadAttackType.Spell)
                {
                    return SquadWeaponVisualKind.PlasmaOrb;
                }

                if (src.Faction == SquadFaction.Void)
                {
                    if (src.Unit.Branch == SquadTroopBranch.Monster || ContainsIgnoreCase(uid, "webber"))
                        return SquadWeaponVisualKind.PlasmaOrb;
                    return SquadWeaponVisualKind.LaserBeam;
                }

                return SquadWeaponVisualKind.RifleTracer;
            }

            return SquadWeaponVisualKind.RifleTracer;
        }

        /// <summary>Resolves a full resource path or short texture filename key to a verified path under Resources/Textures/.</summary>
        public static string ResolveTexturePath(string texKeyOrPath)
        {
            if (string.IsNullOrEmpty(texKeyOrPath)) return TexImpactStar;
            if (_shortKeyMap.TryGetValue(texKeyOrPath, out string mapped)) return mapped;
            int slash = texKeyOrPath.LastIndexOf('/');
            if (slash >= 0 && slash + 1 < texKeyOrPath.Length)
            {
                string leaf = texKeyOrPath.Substring(slash + 1);
                if (_shortKeyMap.TryGetValue(leaf, out string leafMapped)) return leafMapped;
            }
            return texKeyOrPath;
        }

        /// <summary>Applies the tiled/alpha hexagonal energy shield material to a dome renderer.</summary>
        public static void ApplyHexShieldMaterial(Renderer r, Color col)
        {
            if (r == null) return;
            var mat = GetAdditiveTextureMaterial(TexHexShieldAlpha, col);
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Applies a glowing lightning-web additive material to ensnare web renderers.</summary>
        public static void ApplyEnsnareWebMaterial(Renderer r, Color col)
        {
            if (r == null) return;
            var mat = GetAdditiveTextureMaterial(TexLightningArc, col);
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Returns a cached, double-sided additive material for a texture path and tint color (null-safe fallback).</summary>
        public static Material GetAdditiveTextureMaterial(string textureResourcePath, Color tint)
        {
            return GetCachedVfxMaterial(textureResourcePath, tint, additive: true, queueOffset: 20);
        }

        /// <summary>Returns a cached, double-sided alpha-blended material (suited for smoke sheets like vfx_build_smoke_4x4).</summary>
        public static Material GetAlphaTextureMaterial(string textureResourcePath, Color tint)
        {
            return GetCachedVfxMaterial(textureResourcePath, tint, additive: false, queueOffset: 16);
        }

        /// <summary>Attaches or resets a tapered additive TrailRenderer on a projectile GameObject (safe for pooled bolts).</summary>
        public static void AttachProjectileTrail(GameObject boltGo, Color col, float width, float duration)
        {
            if (boltGo == null) return;
            float safeWidth = Mathf.Max(0.04f, width);
            float safeDuration = Mathf.Max(0.05f, duration);

            var tr = boltGo.GetComponent<TrailRenderer>();
            if (tr == null) tr = boltGo.AddComponent<TrailRenderer>();

            tr.time = safeDuration;
            tr.minVertexDistance = 0.08f;
            tr.numCornerVertices = 2;
            tr.numCapVertices = 2;
            tr.alignment = LineAlignment.View;
            tr.textureMode = LineTextureMode.Stretch;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.autodestruct = false;
            tr.emitting = true;

            var curve = new AnimationCurve(
                new Keyframe(0f, safeWidth),
                new Keyframe(0.35f, safeWidth * 0.62f),
                new Keyframe(1f, 0f));
            tr.widthCurve = curve;

            Color head = Color.Lerp(col, Color.white, 0.45f);
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(head, 0f),
                    new GradientColorKey(col, 0.35f),
                    new GradientColorKey(col * 0.6f, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.55f, 0.45f),
                    new GradientAlphaKey(0f, 1f)
                });
            tr.colorGradient = grad;

            // Keep material color white so the TrailRenderer vertex gradient carries tint and fade.
            var trailMat = GetAdditiveTextureMaterial(TexPierceStreak, Color.white);
            if (trailMat != null) tr.sharedMaterial = trailMat;

            // Clear stale trail positions when reusing pooled projectiles.
            tr.Clear();
        }

        /// <summary>
        /// Spawns a layered impact/muzzle burst using real textures:
        /// camera-facing impact star, expanding shockwave ring, and cross-spark highlight.
        /// </summary>
        public static GameObject CreateLayeredBurst(Transform parent, Vector3 pos, Color col, float scale, float duration, string texKey)
        {
            float safeScale = Mathf.Max(0.15f, scale);
            float safeDuration = Mathf.Max(0.08f, duration);
            string resolved = ResolveTexturePath(string.IsNullOrEmpty(texKey) ? TexImpactStar : texKey);
            bool isSmoke = ContainsIgnoreCase(resolved, "smoke");
            bool isSmokeSheet = ContainsIgnoreCase(resolved, "4x4");

            var root = new GameObject("SquadLayeredBurst");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
                SetLayerRecursive(root, parent.gameObject.layer);
            }
            root.transform.position = pos;

            Color coreTint = Color.Lerp(col, Color.white, 0.48f);
            coreTint.a = Mathf.Clamp01(col.a > 0.01f ? col.a : 0.95f);
            Color outerTint = new Color(col.r, col.g, col.b, Mathf.Clamp01(col.a > 0.01f ? col.a * 0.85f : 0.82f));

            Material primaryMat = isSmoke
                ? GetAlphaTextureMaterial(resolved, coreTint)
                : GetAdditiveTextureMaterial(resolved, coreTint);
            Mesh primaryMesh = isSmokeSheet ? GetSmokeFrameQuadMesh() : SquadVisualKit.SharedUnitQuadMesh;

            var starGo = CreateMeshObject("BurstStar", root.transform, Vector3.zero, Quaternion.identity, Vector3.one * (safeScale * 0.55f), primaryMesh, primaryMat);
            var starMr = starGo.GetComponent<MeshRenderer>();

            var ringMat = GetAdditiveTextureMaterial(TexShockRing, outerTint);
            var ringGo = CreateMeshObject("BurstShockRing", root.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), Vector3.one * (safeScale * 0.35f), SquadVisualKit.SharedUnitQuadMesh, ringMat);
            var ringMr = ringGo.GetComponent<MeshRenderer>();

            var sparkTex = isSmoke ? TexBuildSparkStreak : TexSkillHitSparks;
            Color sparkTint = isSmoke ? outerTint : Color.Lerp(col, Color.white, 0.30f);
            sparkTint.a = isSmoke ? 0.65f : 0.78f;
            var sparkMat = GetAdditiveTextureMaterial(sparkTex, sparkTint);
            var sparkGo = CreateMeshObject("BurstSparks", root.transform, Vector3.zero, Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f)), Vector3.one * (safeScale * 0.5f), SquadVisualKit.SharedUnitQuadMesh, sparkMat);
            var sparkMr = sparkGo.GetComponent<MeshRenderer>();

            if (parent != null) SetLayerRecursive(root, parent.gameObject.layer);

            if (Application.isPlaying)
            {
                var driver = root.AddComponent<TransientVfxDriver>();
                driver.InitBurst(safeDuration, safeScale, starGo.transform, starMr, coreTint, ringGo.transform, ringMr, outerTint, sparkGo.transform, sparkMr, sparkTint, isSmoke);
            }

            return root;
        }

        /// <summary>
        /// Spawns a tilted procedural crescent melee slash arc oriented from attacker origin to target using vfx_01b_pierce_streak.
        /// </summary>
        public static GameObject CreateMeleeSlashArc(Transform parent, Vector3 origin, Vector3 target, Color col, float scale)
        {
            float safeScale = Mathf.Max(0.4f, scale);
            Vector3 dir = target - origin;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            Vector3 fwd = dir.normalized;

            Vector3 mid = Vector3.Lerp(origin, target, 0.62f);
            var root = new GameObject("SquadMeleeSlashArc");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
                SetLayerRecursive(root, parent.gameObject.layer);
            }
            root.transform.position = mid;

            // Tilt slash diagonally across the swing plane so it reads boldly from an elevated RTS camera.
            float roll = UnityEngine.Random.value < 0.5f ? -32f : 32f;
            root.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(52f, 0f, roll);

            Color outerCol = new Color(col.r, col.g, col.b, Mathf.Clamp01(col.a > 0.01f ? col.a : 0.92f));
            Color innerCol = Color.Lerp(col, Color.white, 0.62f);
            innerCol.a = 0.98f;

            var arcMesh = GetSlashArcMesh();
            var outerMat = GetAdditiveTextureMaterial(TexPierceStreak, outerCol);
            var outerGo = CreateMeshObject("SlashHaloArc", root.transform, Vector3.zero, Quaternion.identity, new Vector3(safeScale * 1.45f, safeScale * 1.25f, 1f), arcMesh, outerMat);
            var outerMr = outerGo.GetComponent<MeshRenderer>();

            var innerMat = GetAdditiveTextureMaterial(TexPierceStreak, innerCol);
            var innerGo = CreateMeshObject("SlashCoreArc", root.transform, new Vector3(0f, 0.02f, 0f), Quaternion.identity, new Vector3(safeScale * 1.22f, safeScale * 0.92f, 1f), arcMesh, innerMat);
            var innerMr = innerGo.GetComponent<MeshRenderer>();

            var starMat = GetAdditiveTextureMaterial(TexImpactStar, innerCol);
            var starGo = CreateMeshObject("SlashImpactStar", root.transform, new Vector3(0f, 0.05f, 0.12f * safeScale), Quaternion.identity, Vector3.one * (safeScale * 0.68f), SquadVisualKit.SharedUnitQuadMesh, starMat);
            var starMr = starGo.GetComponent<MeshRenderer>();

            if (parent != null) SetLayerRecursive(root, parent.gameObject.layer);

            if (Application.isPlaying)
            {
                var driver = root.AddComponent<TransientVfxDriver>();
                driver.InitSlash(0.24f, safeScale, outerGo.transform, outerMr, outerCol, innerGo.transform, innerMr, innerCol, starGo.transform, starMr, roll);
            }

            return root;
        }

        /// <summary>
        /// Spawns a crossed-quad core + soft outer halo beam connecting from to to, with muzzle and impact star flares.
        /// Uses horizontal texture mapping along +X so vfx_01b_pierce_streak, vfx_04_lightning_arc, and vfx_missile_comet_flame align cleanly.
        /// </summary>
        public static GameObject CreateBeamVisual(Transform parent, Vector3 from, Vector3 to, Color col, float width, string texKey)
        {
            Vector3 diff = to - from;
            float len = diff.magnitude;
            if (len < 0.05f)
            {
                diff = Vector3.forward * 0.5f;
                len = 0.5f;
            }
            Vector3 dir = diff / len;
            Vector3 mid = (from + to) * 0.5f;

            float safeWidth = Mathf.Max(0.06f, width);
            string resolved = ResolveTexturePath(string.IsNullOrEmpty(texKey) ? TexPierceStreak : texKey);
            bool isCometCone = EqualsIgnoreCase(resolved, TexMissileCometFlame);
            bool isPierceStreak = EqualsIgnoreCase(resolved, TexPierceStreak);

            var root = new GameObject("SquadBeamVisual");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
                SetLayerRecursive(root, parent.gameObject.layer);
            }
            root.transform.position = mid;

            // Map local +X from 'from' toward 'to' so horizontal VFX streaks run directly down the beam.
            Vector3 upHint = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.96f ? Vector3.right : Vector3.up;
            root.transform.rotation = Quaternion.LookRotation(dir, upHint) * Quaternion.Euler(0f, -90f, 0f);

            var body = new GameObject("BeamBody");
            body.transform.SetParent(root.transform, false);

            Color haloCol = new Color(col.r, col.g, col.b, Mathf.Clamp01(col.a > 0.01f ? col.a * 0.62f : 0.60f));
            Color coreCol = Color.Lerp(col, Color.white, 0.58f);
            coreCol.a = Mathf.Clamp01(col.a > 0.01f ? col.a : 0.96f);

            Mesh haloMesh = isCometCone ? GetConeQuadMesh() : (isPierceStreak ? GetStreakQuadMesh() : SquadVisualKit.SharedUnitQuadMesh);
            Mesh coreMesh = isCometCone ? GetConeQuadMesh() : GetStreakQuadMesh();

            var haloMat = GetAdditiveTextureMaterial(resolved, haloCol);
            var coreMat = GetAdditiveTextureMaterial(isCometCone ? resolved : TexPierceStreak, coreCol);

            float haloWidth = safeWidth * (isCometCone ? 2.4f : 1.75f);
            float coreWidth = safeWidth * (isCometCone ? 1.35f : 0.68f);

            var hA = CreateMeshObject("BeamHaloA", body.transform, Vector3.zero, Quaternion.identity, new Vector3(len, haloWidth, 1f), haloMesh, haloMat);
            var hB = CreateMeshObject("BeamHaloB", body.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(len, haloWidth, 1f), haloMesh, haloMat);
            var cA = CreateMeshObject("BeamCoreA", body.transform, Vector3.zero, Quaternion.identity, new Vector3(len, coreWidth, 1f), coreMesh, coreMat);
            var cB = CreateMeshObject("BeamCoreB", body.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(len, coreWidth, 1f), coreMesh, coreMat);

            var flareMat = GetAdditiveTextureMaterial(TexImpactStar, coreCol);
            float flareSize = Mathf.Max(0.32f, safeWidth * 2.2f);
            var muzzleGo = CreateMeshObject("BeamMuzzleFlare", root.transform, new Vector3(-len * 0.5f, 0f, 0f), Quaternion.identity, Vector3.one * flareSize, SquadVisualKit.SharedUnitQuadMesh, flareMat);
            var impactGo = CreateMeshObject("BeamImpactFlare", root.transform, new Vector3(len * 0.5f, 0f, 0f), Quaternion.identity, Vector3.one * (flareSize * (isCometCone ? 1.45f : 1.15f)), SquadVisualKit.SharedUnitQuadMesh, flareMat);

            var haloMrs = new[] { hA.GetComponent<MeshRenderer>(), hB.GetComponent<MeshRenderer>() };
            var coreMrs = new[] { cA.GetComponent<MeshRenderer>(), cB.GetComponent<MeshRenderer>() };
            var flareMrs = new[] { muzzleGo.GetComponent<MeshRenderer>(), impactGo.GetComponent<MeshRenderer>() };

            if (parent != null) SetLayerRecursive(root, parent.gameObject.layer);

            if (Application.isPlaying)
            {
                var driver = root.AddComponent<TransientVfxDriver>();
                driver.InitBeam(isCometCone ? 0.28f : 0.18f, body.transform, haloMrs, haloCol, coreMrs, coreCol, muzzleGo.transform, impactGo.transform, flareMrs, flareSize);
            }

            return root;
        }

        /// <summary>Destroys cached runtime materials and procedural meshes created by this library.</summary>
        public static void ClearCaches()
        {
            foreach (var kv in _materialCache)
            {
                if (kv.Value != null) SquadVisualKit.SafeDestroy(kv.Value);
            }
            _materialCache.Clear();
            _textureCache.Clear();

            if (_streakQuadMesh != null) { SquadVisualKit.SafeDestroy(_streakQuadMesh); _streakQuadMesh = null; }
            if (_slashArcMesh != null) { SquadVisualKit.SafeDestroy(_slashArcMesh); _slashArcMesh = null; }
            if (_coneQuadMesh != null) { SquadVisualKit.SafeDestroy(_coneQuadMesh); _coneQuadMesh = null; }
            if (_smokeFrameQuadMesh != null) { SquadVisualKit.SafeDestroy(_smokeFrameQuadMesh); _smokeFrameQuadMesh = null; }

            _additiveTemplate = null;
            _transparentTemplate = null;
            _templatesLoaded = false;
            _fallbackShader = null;
        }

        private static Material GetCachedVfxMaterial(string textureResourcePath, Color tint, bool additive, int queueOffset)
        {
            string resolvedPath = ResolveTexturePath(textureResourcePath);
            var tex = LoadTextureCached(resolvedPath);
            var c32 = (Color32)tint;
            string key = (additive ? "A|" : "B|") + resolvedPath + "|" + c32.r + "," + c32.g + "," + c32.b + "," + c32.a + "|" + queueOffset;
            if (_materialCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var mat = CreateTemplateSafeMaterial(additive);
            if (mat == null) return null;

            mat.name = (additive ? "SquadVfxAdd_" : "SquadVfxAlpha_") + GetLeafName(resolvedPath);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, tint);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, tint);
            if (tex != null)
            {
                if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, tex);
                mat.mainTexture = tex;
            }

            if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, additive ? 2f : 0f);
            // SrcAlpha + One prevents tinted RGB pixels with alpha=0 (e.g. vfx_shock_ring, vfx_sobrecarga_scorch)
            // from painting solid squares while still letting black-background RGB JPGs (skill_hit_sparks) fade cleanly.
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 0f);
            if (mat.HasProperty(CullId)) mat.SetFloat(CullId, (float)CullMode.Off);

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON")) mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000 + queueOffset;
            mat.enableInstancing = true;

            _materialCache[key] = mat;
            return mat;
        }

        private static Texture2D LoadTextureCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_textureCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null) _textureCache[resourcePath] = loaded;
            return loaded;
        }

        private static Material CreateTemplateSafeMaterial(bool additive)
        {
            if (!_templatesLoaded)
            {
                _additiveTemplate = Resources.Load<Material>(AdditiveTemplatePath);
                _transparentTemplate = Resources.Load<Material>(TransparentTemplatePath);
                _templatesLoaded = true;
            }

            if (additive && _additiveTemplate != null && _additiveTemplate.shader != null && !InteractableVisualGuard.IsErrorShader(_additiveTemplate.shader))
                return new Material(_additiveTemplate);

            if (_transparentTemplate != null && _transparentTemplate.shader != null && !InteractableVisualGuard.IsErrorShader(_transparentTemplate.shader))
                return new Material(_transparentTemplate);

            if (!additive && _additiveTemplate != null && _additiveTemplate.shader != null && !InteractableVisualGuard.IsErrorShader(_additiveTemplate.shader))
                return new Material(_additiveTemplate);

            if (_fallbackShader == null || InteractableVisualGuard.IsErrorShader(_fallbackShader))
            {
                _fallbackShader = FindFirstValidShader(
                    "Universal Render Pipeline/Particles/Unlit",
                    "Particles/Standard Unlit",
                    "Universal Render Pipeline/Unlit",
                    "Sprites/Default",
                    "Unlit/Transparent");
            }

            if (_fallbackShader == null || InteractableVisualGuard.IsErrorShader(_fallbackShader))
                return null;

            return new Material(_fallbackShader);
        }

        private static Shader FindFirstValidShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var sh = Shader.Find(names[i]);
                if (sh != null && !InteractableVisualGuard.IsErrorShader(sh))
                    return sh;
            }
            return null;
        }

        private static GameObject CreateMeshObject(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static Mesh GetStreakQuadMesh()
        {
            if (_streakQuadMesh != null) return _streakQuadMesh;
            // Tightly crop V around the luminous horizontal core of vfx_01b_pierce_streak (bbox y ~= 0.43..0.57).
            var m = new Mesh { name = "SquadVfxStreakQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0.34f),
                new Vector2(0f, 0.66f),
                new Vector2(1f, 0.66f),
                new Vector2(1f, 0.34f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _streakQuadMesh = m;
            return _streakQuadMesh;
        }

        private static Mesh GetConeQuadMesh()
        {
            if (_coneQuadMesh != null) return _coneQuadMesh;
            // Narrow at emitter (-0.5 X), flared at impact (+0.5 X) for dragon breath and flame cones.
            var m = new Mesh { name = "SquadVfxConeQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.11f, 0f),
                new Vector3(-0.5f,  0.11f, 0f),
                new Vector3( 0.5f,  0.56f, 0f),
                new Vector3( 0.5f, -0.56f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _coneQuadMesh = m;
            return _coneQuadMesh;
        }

        private static Mesh GetSmokeFrameQuadMesh()
        {
            if (_smokeFrameQuadMesh != null) return _smokeFrameQuadMesh;
            // First cell of 4x4 smoke flipbook (vfx_build_smoke_4x4).
            var m = new Mesh { name = "SquadVfxSmokeCellQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0.75f),
                new Vector2(0f, 1f),
                new Vector2(0.25f, 1f),
                new Vector2(0.25f, 0.75f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _smokeFrameQuadMesh = m;
            return _smokeFrameQuadMesh;
        }

        private static Mesh GetSlashArcMesh()
        {
            if (_slashArcMesh != null) return _slashArcMesh;
            const int segs = 12;
            const float startDeg = -76f;
            const float endDeg = 76f;
            const float baseRadius = 0.52f;
            const float maxHalfWidth = 0.16f;

            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = Mathf.Deg2Rad * Mathf.Lerp(startDeg, endDeg, u);
                float taper = Mathf.Sin(u * Mathf.PI);
                float halfW = maxHalfWidth * (0.12f + 0.88f * taper);
                Vector3 radial = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang) - 0.55f, 0f);
                Vector3 normalDir = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f).normalized;

                verts[i * 2] = radial * baseRadius - normalDir * halfW;
                verts[i * 2 + 1] = radial * baseRadius + normalDir * halfW;
                uvs[i * 2] = new Vector2(u, 0.34f);
                uvs[i * 2 + 1] = new Vector2(u, 0.66f);

                if (i < segs)
                {
                    int ti = i * 6;
                    int vi = i * 2;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 3;
                    tris[ti + 3] = vi;
                    tris[ti + 4] = vi + 3;
                    tris[ti + 5] = vi + 2;
                }
            }

            var m = new Mesh { name = "SquadVfxSlashArc" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            _slashArcMesh = m;
            return _slashArcMesh;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            var t = go.transform;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }

        private static string GetLeafName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "tex";
            int slash = path.LastIndexOf('/');
            return slash >= 0 && slash + 1 < path.Length ? path.Substring(slash + 1) : path;
        }

        private static bool EqualsIgnoreCase(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static bool StartsWithIgnoreCase(string s, string prefix)
        {
            return !string.IsNullOrEmpty(s) && s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsIgnoreCase(string s, string sub)
        {
            return !string.IsNullOrEmpty(s) && s.IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private sealed class TransientVfxDriver : MonoBehaviour
        {
            private enum Mode { Burst, Slash, Beam }

            private Mode _mode;
            private float _duration;
            private float _elapsed;
            private float _scale;
            private float _baseRoll;
            private bool _isSmoke;
            private Camera _cam;
            private MaterialPropertyBlock _mpb;

            private Transform _t0;
            private Transform _t1;
            private Transform _t2;
            private MeshRenderer _mr0;
            private MeshRenderer _mr1;
            private MeshRenderer _mr2;
            private MeshRenderer[] _mrs0;
            private MeshRenderer[] _mrs1;
            private MeshRenderer[] _mrs2;
            private Color _c0;
            private Color _c1;
            private Color _c2;

            public void InitBurst(float duration, float scale, Transform starT, MeshRenderer starMr, Color starC,
                Transform ringT, MeshRenderer ringMr, Color ringC, Transform sparkT, MeshRenderer sparkMr, Color sparkC, bool isSmoke)
            {
                _mode = Mode.Burst;
                _duration = duration;
                _scale = scale;
                _t0 = starT; _mr0 = starMr; _c0 = starC;
                _t1 = ringT; _mr1 = ringMr; _c1 = ringC;
                _t2 = sparkT; _mr2 = sparkMr; _c2 = sparkC;
                _isSmoke = isSmoke;
                _mpb = new MaterialPropertyBlock();
                _cam = Camera.main;
            }

            public void InitSlash(float duration, float scale, Transform outerT, MeshRenderer outerMr, Color outerC,
                Transform innerT, MeshRenderer innerMr, Color innerC, Transform starT, MeshRenderer starMr, float baseRoll)
            {
                _mode = Mode.Slash;
                _duration = duration;
                _scale = scale;
                _baseRoll = baseRoll;
                _t0 = outerT; _mr0 = outerMr; _c0 = outerC;
                _t1 = innerT; _mr1 = innerMr; _c1 = innerC;
                _t2 = starT; _mr2 = starMr; _c2 = innerC;
                _mpb = new MaterialPropertyBlock();
                _cam = Camera.main;
            }

            public void InitBeam(float duration, Transform bodyT, MeshRenderer[] haloMrs, Color haloC,
                MeshRenderer[] coreMrs, Color coreC, Transform muzzleT, Transform impactT, MeshRenderer[] flareMrs, float flareScale)
            {
                _mode = Mode.Beam;
                _duration = duration;
                _scale = flareScale;
                _t0 = bodyT;
                _t1 = muzzleT;
                _t2 = impactT;
                _mrs0 = haloMrs; _c0 = haloC;
                _mrs1 = coreMrs; _c1 = coreC;
                _mrs2 = flareMrs; _c2 = coreC;
                _mpb = new MaterialPropertyBlock();
                _cam = Camera.main;
            }

            private void Update()
            {
                float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
                if (dt <= 0f) return;
                _elapsed += dt;
                if (_elapsed >= _duration)
                {
                    SquadVisualKit.SafeDestroy(gameObject);
                    return;
                }

                float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.001f, _duration));
                if (_cam == null) _cam = Camera.main;

                if (_mode == Mode.Burst)
                {
                    float easeOut = Mathf.Sqrt(t);
                    if (_t0 != null)
                    {
                        if (_cam != null) _t0.rotation = _cam.transform.rotation;
                        float s = _scale * Mathf.Lerp(_isSmoke ? 0.5f : 0.42f, _isSmoke ? 1.55f : 1.18f, easeOut);
                        _t0.localScale = Vector3.one * s;
                        SetAlpha(_mr0, _c0, (1f - t) * (1f - t * 0.35f));
                    }
                    if (_t1 != null)
                    {
                        float rs = _scale * Mathf.Lerp(0.32f, 1.95f, easeOut);
                        _t1.localScale = Vector3.one * rs;
                        SetAlpha(_mr1, _c1, 1f - t);
                    }
                    if (_t2 != null)
                    {
                        if (_cam != null)
                            _t2.rotation = _cam.transform.rotation * Quaternion.Euler(0f, 0f, t * 75f);
                        float ss = _scale * Mathf.Lerp(0.45f, 1.48f, easeOut);
                        _t2.localScale = Vector3.one * ss;
                        SetAlpha(_mr2, _c2, 1f - t * t);
                    }
                }
                else if (_mode == Mode.Slash)
                {
                    float ease = Mathf.Sqrt(t);
                    float sweep = Mathf.Lerp(-26f, 26f, ease);
                    float alpha = t < 0.3f ? 1f : Mathf.Clamp01(1f - (t - 0.3f) / 0.7f);
                    if (_t0 != null)
                    {
                        _t0.localRotation = Quaternion.Euler(0f, 0f, sweep * (_baseRoll >= 0f ? 1f : -1f));
                        _t0.localScale = new Vector3(_scale * Mathf.Lerp(1.1f, 1.58f, ease), _scale * Mathf.Lerp(1.05f, 1.38f, ease), 1f);
                        SetAlpha(_mr0, _c0, alpha);
                    }
                    if (_t1 != null)
                    {
                        _t1.localRotation = Quaternion.Euler(0f, 0f, sweep * (_baseRoll >= 0f ? 1f : -1f));
                        _t1.localScale = new Vector3(_scale * Mathf.Lerp(0.95f, 1.32f, ease), _scale * Mathf.Lerp(0.82f, 1.02f, ease), 1f);
                        SetAlpha(_mr1, _c1, alpha * 1.05f);
                    }
                    if (_t2 != null)
                    {
                        if (_cam != null) _t2.rotation = _cam.transform.rotation;
                        float fs = _scale * Mathf.Lerp(0.32f, 0.96f, ease);
                        _t2.localScale = Vector3.one * fs;
                        SetAlpha(_mr2, _c2, Mathf.Clamp01(1f - t * 1.25f));
                    }
                }
                else
                {
                    float widthMul = t < 0.30f ? Mathf.Lerp(1.18f, 1f, t / 0.30f) : Mathf.Lerp(1f, 0.14f, (t - 0.30f) / 0.70f);
                    float fade = Mathf.Clamp01(1f - t * t);
                    if (_t0 != null) _t0.localScale = new Vector3(1f, widthMul, widthMul);
                    SetAlphaArray(_mrs0, _c0, fade);
                    SetAlphaArray(_mrs1, _c1, fade);
                    if (_t1 != null)
                    {
                        if (_cam != null) _t1.rotation = _cam.transform.rotation;
                        _t1.localScale = Vector3.one * (_scale * Mathf.Lerp(1.15f, 0.35f, t));
                    }
                    if (_t2 != null)
                    {
                        if (_cam != null) _t2.rotation = _cam.transform.rotation;
                        _t2.localScale = Vector3.one * (_scale * Mathf.Lerp(1.35f, 0.42f, t));
                    }
                    SetAlphaArray(_mrs2, _c2, fade);
                }
            }

            private void SetAlphaArray(MeshRenderer[] arr, Color c, float alphaMul)
            {
                if (arr == null) return;
                for (int i = 0; i < arr.Length; i++)
                    SetAlpha(arr[i], c, alphaMul);
            }

            private void SetAlpha(MeshRenderer mr, Color c, float alphaMul)
            {
                if (mr == null) return;
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                var tinted = new Color(c.r, c.g, c.b, Mathf.Clamp01(c.a * alphaMul));
                mr.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, tinted);
                _mpb.SetColor(ColorId, tinted);
                mr.SetPropertyBlock(_mpb);
            }
        }
    }
}
