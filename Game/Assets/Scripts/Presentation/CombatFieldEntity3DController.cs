using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Renderizador 3D das Entidades Persistentes de Campo (GroundField, FloatingOrb, ElementalHazard)
    /// e Eventos de Sinergia (Sky Strikes, Chain Arcs, Detonações de Orbe) na Arena Livre 360°:
    /// - GroundField: Disco tático com VFX_TacticalGroundField (névoa translúcida + borda dupla rúnica nítida)
    ///   + Point Light sustentada sem sombra + Raios Rastejantes na borda + Speed Streaks na abertura!
    /// - FloatingOrb: Esfera com VFX_RefractionOrb (distorção real do cenário atrás) + vórtice espiral + Point Light!
    /// - Tudo zero-GC reaproveitando VfxObjectPoolAndLibrary, VfxDynamicLightPool e ProceduralFractalLightningRenderer.
    /// </summary>
    public sealed class CombatFieldEntity3DController : MonoBehaviour
    {
        private sealed class ActiveFieldVisual
        {
            public string EntityId;
            public CombatFieldEntityKind Kind;
            public ElementType Element;
            public GameObject Root;
            public VfxObjectPoolAndLibrary.PooledVfxNode MainMesh;
            public VfxObjectPoolAndLibrary.PooledVfxNode SecondaryMesh;
            public VfxDynamicLightPool.SustainedLightHandle LightHandle;
            public float Radius;
            public float Elapsed;
            public float CrawlerTimer;
            public Color PrimaryColor;
            public Color BorderColor;
        }

        private readonly Dictionary<string, ActiveFieldVisual> _visuals = new Dictionary<string, ActiveFieldVisual>();
        private readonly List<string> _pruneIds = new List<string>(8);
        private Transform _root;

        private static Texture2D _customFieldRingTex;
        private static Texture2D _customSwirlTex;
        private static bool _customTexLookupDone;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropBorderColor = Shader.PropertyToID("_BorderColor");
        private static readonly int PropAccentColor = Shader.PropertyToID("_AccentColor");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropExpand = Shader.PropertyToID("_ExpandProgress");
        private static readonly int PropPulseWave = Shader.PropertyToID("_PulseWave");
        private static readonly int PropOverload = Shader.PropertyToID("_OverloadPulse");
        private static readonly int PropEmission = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");

        public int ActiveVisualFieldCount => _visuals.Count;

        public void EnsureRoot(Transform parent)
        {
            if (_root != null) return;
            var go = new GameObject("CombatFieldEntities3DRoot");
            go.transform.SetParent(parent, false);
            _root = go.transform;
        }

        private static void EnsureCustomTextures()
        {
            if (_customTexLookupDone) return;
            _customTexLookupDone = true;
            _customFieldRingTex = Resources.Load<Texture2D>("Textures/VFX/vfx_tactical_field_ring");
            _customSwirlTex = Resources.Load<Texture2D>("Textures/VFX/vfx_vortex_swirl");
        }

        public static bool HasCustomFieldRingTexture
        {
            get { EnsureCustomTextures(); return _customFieldRingTex != null; }
        }

        public static bool HasCustomVortexSwirlTexture
        {
            get { EnsureCustomTextures(); return _customSwirlTex != null; }
        }

        public void SyncWithEngine(
            RealTimeTacticalCombatEngine engine,
            Func<float, float, float, Vector3> arenaToWorldPos,
            Func<string, Vector3?> resolveMuzzleOrUnitWorldPos,
            float dt)
        {
            if (engine == null || engine.FieldEntities == null)
            {
                ClearAll();
                return;
            }
            EnsureRoot(transform);
            EnsureCustomTextures();

            var sys = engine.FieldEntities;

            // 1. Drena eventos visuais instantâneos (Sky Strike, Chain Arc, Combo Reactions)
            for (int i = 0; i < sys.PendingVisualEvents.Count; i++)
            {
                var ev = sys.PendingVisualEvents[i];
                Color col = ResolveElementColor(ev.Element);
                Vector3 fromPos = arenaToWorldPos(ev.FromX, ev.FromZ, ev.FromY);
                Vector3 toPos = arenaToWorldPos(ev.ToX, ev.ToZ, ev.ToY);

                // Se for ChainArc saindo do conjurador, ancora na ponta real da arma/mão (Muzzle)!
                if (ev.Kind == CombatFieldVisualEventKind.ChainArcJump && !string.IsNullOrEmpty(ev.AttackerUnitId))
                {
                    var muzzle = resolveMuzzleOrUnitWorldPos?.Invoke(ev.AttackerUnitId);
                    if (muzzle.HasValue && Vector3.Distance(muzzle.Value, fromPos) < 2.5f)
                        fromPos = muzzle.Value;
                }

                switch (ev.Kind)
                {
                    case CombatFieldVisualEventKind.FieldSpawned:
                        if (ev.Radius >= 4.0f)
                        {
                            ProceduralFractalLightningRenderer.SpawnRadialImpactStreaks(toPos, ev.Radius * PlanetSurfaceRenderer.TileScale, col, 14, 0.36f);
                            ProceduralFractalLightningRenderer.SpawnPerimeterCrawlers(toPos, ev.Radius * PlanetSurfaceRenderer.TileScale, col, 6, 0.34f);
                            VfxDynamicLightPool.SpawnFlashLight(toPos, col, peakIntensity: 13f, range: ev.Radius * 2.1f, duration: 0.35f);
                        }
                        break;

                    case CombatFieldVisualEventKind.SkyStrikeImpact:
                        ProceduralFractalLightningRenderer.SpawnSkyStrike(toPos, col, skyHeight: 16.5f, subBranches: 4, duration: 0.36f);
                        HD2DCameraRig.TriggerGlobalHitStop(0.042f);
                        HD2DCameraRig.TriggerGlobalMicroShake(0.38f, 0.22f);
                        break;

                    case CombatFieldVisualEventKind.ChainArcJump:
                        ProceduralFractalLightningRenderer.SpawnChainArc(fromPos, toPos, col, subBranches: 2, width: 0.22f, duration: 0.26f);
                        break;

                    case CombatFieldVisualEventKind.ComboReactionTriggered:
                        if (ev.Reaction == SkillComboReactionKind.OrbDetonation)
                        {
                            ProceduralFractalLightningRenderer.SpawnSkyStrike(fromPos, col, skyHeight: 12f, subBranches: 4, duration: 0.32f);
                            ProceduralFractalLightningRenderer.SpawnRadialImpactStreaks(fromPos, ev.Radius * PlanetSurfaceRenderer.TileScale, col, 16, 0.40f);
                            AetherMagicArtEffect3DController.PlayMagicBurstEffect(fromPos, ev.Element, ev.Element == ElementType.Lightning);
                        }
                        else if (ev.Reaction == SkillComboReactionKind.FieldEmpowerment)
                        {
                            ProceduralFractalLightningRenderer.SpawnPerimeterCrawlers(fromPos, ev.Radius * PlanetSurfaceRenderer.TileScale, col, 6, 0.32f);
                            ProceduralFractalLightningRenderer.SpawnChainArc(fromPos + Vector3.up * 0.25f, toPos + Vector3.up * 1.0f, col, subBranches: 1, width: 0.16f, duration: 0.24f);
                        }
                        else
                        {
                            AetherMagicArtEffect3DController.PlayMagicBurstEffect(toPos, ev.Element, ev.Element == ElementType.Lightning);
                        }
                        break;
                }
            }
            sys.PendingVisualEvents.Clear();

            // 2. Cria/atualiza visuais 3D para cada entidade viva
            var aliveIds = new HashSet<string>();
            for (int i = 0; i < sys.ActiveEntities.Count; i++)
            {
                var e = sys.ActiveEntities[i];
                if (e.IsExpired) continue;
                aliveIds.Add(e.EntityId);

                Vector3 worldPos = arenaToWorldPos(e.CenterX, e.CenterZ, e.ElevationY);
                float worldRadius = e.Radius * PlanetSurfaceRenderer.TileScale;

                if (!_visuals.TryGetValue(e.EntityId, out var vis))
                {
                    vis = CreateVisualForEntity(e, worldPos, worldRadius);
                    _visuals[e.EntityId] = vis;
                }

                UpdateVisual(vis, e, worldPos, worldRadius, dt);
            }

            // 3. Remove visuais expirados
            _pruneIds.Clear();
            foreach (var kv in _visuals)
                if (!aliveIds.Contains(kv.Key)) _pruneIds.Add(kv.Key);

            for (int i = 0; i < _pruneIds.Count; i++)
            {
                string id = _pruneIds[i];
                if (_visuals.TryGetValue(id, out var vis))
                    ReleaseVisual(vis);
                _visuals.Remove(id);
            }
        }

        private ActiveFieldVisual CreateVisualForEntity(CombatFieldEntity e, Vector3 worldPos, float worldRadius)
        {
            Color col = ResolveElementColor(e.Element);
            Color borderCol = new Color(col.r * 1.8f + 0.8f, col.g * 1.8f + 0.8f, col.b * 2.0f + 1.0f, 1f);

            var root = new GameObject($"Field3D_{e.Kind}_{e.EntityId}");
            root.transform.SetParent(_root, false);
            root.transform.position = worldPos;

            var vis = new ActiveFieldVisual
            {
                EntityId = e.EntityId,
                Kind = e.Kind,
                Element = e.Element,
                Root = root,
                Radius = worldRadius,
                PrimaryColor = col,
                BorderColor = borderCol
            };

            if (e.Kind == CombatFieldEntityKind.GroundField || e.Kind == CombatFieldEntityKind.ElementalHazard)
            {
                // Disco tático de chão com VFX_TacticalGroundField (névoa translúcida + borda dupla rúnica nítida!)
                vis.MainMesh = VfxObjectPoolAndLibrary.AcquireMeshNode(VfxMeshKind.GroundDisc, VfxShaderKind.TacticalGroundField, root.transform);
                vis.MainMesh.Tr.localPosition = new Vector3(0f, 0.08f, 0f);
                vis.MainMesh.Tr.localScale = new Vector3(worldRadius * 2.0f, 1f, worldRadius * 2.0f);

                var ringTex = _customFieldRingTex != null ? _customFieldRingTex : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle);
                var noiseTex = _customSwirlTex != null ? _customSwirlTex : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.FluidWisps);
                if (ringTex != null) vis.MainMesh.Mpb.SetTexture(PropMainTex, ringTex);
                if (noiseTex != null) vis.MainMesh.Mpb.SetTexture(PropNoiseTex, noiseTex);
                vis.MainMesh.Mpb.SetColor(PropColor, new Color(col.r * 0.65f, col.g * 0.45f, col.b * 1.05f, 0.54f));
                vis.MainMesh.Mpb.SetColor(PropBorderColor, borderCol);
                vis.MainMesh.Mpb.SetColor(PropAccentColor, col * 1.6f);
                vis.MainMesh.Mpb.SetFloat(PropEmission, 2.7f);
                vis.MainMesh.Mpb.SetFloat(PropExpand, 0.15f);
                vis.MainMesh.Mpb.SetFloat(PropAlpha, 1f);
                vis.MainMesh.Mr.SetPropertyBlock(vis.MainMesh.Mpb);

                vis.LightHandle = VfxDynamicLightPool.AcquireSustainedLight(worldPos, col, intensity: 6.2f, range: worldRadius * 1.55f, flickerAmp: 0.14f);
            }
            else if (e.Kind == CombatFieldEntityKind.FloatingOrb)
            {
                // Esfera refrativa (VFX_RefractionOrb) + disco espiral vórtice (vfx_vortex_swirl) envolvendo o inimigo!
                vis.MainMesh = VfxObjectPoolAndLibrary.AcquireMeshNode(VfxMeshKind.DomeHemi, VfxShaderKind.RefractionOrb, root.transform);
                vis.MainMesh.Tr.localPosition = new Vector3(0f, 0.20f, 0f);
                float orbScale = Mathf.Clamp(worldRadius * 0.52f, 1.3f, 2.8f);
                vis.MainMesh.Tr.localScale = new Vector3(orbScale, orbScale * 1.18f, orbScale);
                var swirlTex = _customSwirlTex != null ? _customSwirlTex : VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine);
                if (swirlTex != null) vis.MainMesh.Mpb.SetTexture(PropNoiseTex, swirlTex);
                vis.MainMesh.Mpb.SetColor(PropColor, new Color(col.r, col.g, col.b, 0.78f));
                vis.MainMesh.Mpb.SetColor(PropRimColor, borderCol);
                vis.MainMesh.Mpb.SetFloat(PropEmission, 2.8f);
                vis.MainMesh.Mpb.SetFloat(PropAlpha, 0.90f);
                vis.MainMesh.Mr.SetPropertyBlock(vis.MainMesh.Mpb);

                vis.SecondaryMesh = VfxObjectPoolAndLibrary.AcquireMeshNode(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, root.transform);
                vis.SecondaryMesh.Tr.localPosition = new Vector3(0f, 0.72f, 0f);
                vis.SecondaryMesh.Tr.localScale = Vector3.one * (orbScale * 2.15f);
                if (swirlTex != null)
                {
                    vis.SecondaryMesh.Mpb.SetTexture(PropMainTex, swirlTex);
                    vis.SecondaryMesh.Mpb.SetTexture(PropNoiseTex, swirlTex);
                }
                vis.SecondaryMesh.Mpb.SetColor(PropColor, col);
                vis.SecondaryMesh.Mpb.SetColor(PropAccentColor, borderCol);
                vis.SecondaryMesh.Mpb.SetFloat(PropEmission, 2.6f);
                vis.SecondaryMesh.Mpb.SetFloat(PropAlpha, 0.85f);
                vis.SecondaryMesh.Mr.SetPropertyBlock(vis.SecondaryMesh.Mpb);

                vis.LightHandle = VfxDynamicLightPool.AcquireSustainedLight(worldPos + Vector3.up * 0.8f, col, intensity: 7.0f, range: worldRadius * 1.4f, flickerAmp: 0.22f);
            }

            return vis;
        }

        private void UpdateVisual(ActiveFieldVisual vis, CombatFieldEntity e, Vector3 worldPos, float worldRadius, float dt)
        {
            vis.Elapsed += dt;
            vis.Root.transform.position = worldPos;

            float fadeOut = e.RemainingSeconds < 0.8f ? Mathf.Clamp01(e.RemainingSeconds / 0.8f) : 1f;
            float expand = Mathf.Clamp01(vis.Elapsed / 0.32f);
            float easeExpand = 1f - Mathf.Pow(1f - expand, 3f);

            if (vis.MainMesh != null)
            {
                if (vis.Kind == CombatFieldEntityKind.GroundField || vis.Kind == CombatFieldEntityKind.ElementalHazard)
                {
                    vis.MainMesh.Mpb.SetFloat(PropExpand, easeExpand);
                    vis.MainMesh.Mpb.SetFloat(PropPulseWave, Mathf.Clamp01(e.ReactionPulseTimer));
                    vis.MainMesh.Mpb.SetFloat(PropAlpha, fadeOut);
                    vis.MainMesh.Mr.SetPropertyBlock(vis.MainMesh.Mpb);

                    if (e.Element == ElementType.Lightning)
                    {
                        vis.CrawlerTimer += dt;
                        if (vis.CrawlerTimer >= 0.42f)
                        {
                            vis.CrawlerTimer = 0f;
                            ProceduralFractalLightningRenderer.SpawnPerimeterCrawlers(worldPos, worldRadius * easeExpand, vis.PrimaryColor, boltCount: 3, duration: 0.28f);
                        }
                    }
                }
                else if (vis.Kind == CombatFieldEntityKind.FloatingOrb)
                {
                    float pulse = 1f + Mathf.Sin(vis.Elapsed * 4.5f) * 0.05f + e.ReactionPulseTimer * 0.14f;
                    float orbScale = Mathf.Clamp(worldRadius * 0.52f, 1.3f, 2.8f) * easeExpand * pulse;
                    vis.MainMesh.Tr.localScale = new Vector3(orbScale, orbScale * 1.18f, orbScale);
                    vis.MainMesh.Tr.Rotate(0f, 42f * dt, 0f, Space.Self);
                    vis.MainMesh.Mpb.SetFloat(PropOverload, e.Detonatable ? 0.55f + e.ReactionPulseTimer * 0.45f : 0f);
                    vis.MainMesh.Mpb.SetFloat(PropAlpha, 0.90f * fadeOut);
                    vis.MainMesh.Mr.SetPropertyBlock(vis.MainMesh.Mpb);

                    if (vis.SecondaryMesh != null)
                    {
                        vis.SecondaryMesh.Tr.Rotate(0f, -195f * dt, 0f, Space.Self);
                        vis.SecondaryMesh.Mpb.SetFloat(PropAlpha, 0.85f * fadeOut);
                        vis.SecondaryMesh.Mr.SetPropertyBlock(vis.SecondaryMesh.Mpb);
                    }
                }
            }

            VfxDynamicLightPool.UpdateSustainedLight(vis.LightHandle, worldPos, fadeOut * (1f + e.ReactionPulseTimer * 0.55f));
        }

        private static void ReleaseVisual(ActiveFieldVisual vis)
        {
            if (vis == null) return;
            VfxDynamicLightPool.ReleaseSustainedLight(vis.LightHandle);
            if (vis.MainMesh != null) VfxObjectPoolAndLibrary.ReleaseMeshNode(vis.MainMesh);
            if (vis.SecondaryMesh != null) VfxObjectPoolAndLibrary.ReleaseMeshNode(vis.SecondaryMesh);
            if (vis.Root != null)
            {
                if (Application.isPlaying) Destroy(vis.Root);
                else DestroyImmediate(vis.Root);
            }
        }

        public void ClearAll()
        {
            foreach (var kv in _visuals) ReleaseVisual(kv.Value);
            _visuals.Clear();
        }

        public static Color ResolveElementColor(ElementType element)
        {
            switch (element)
            {
                case ElementType.Lightning: return new Color(0.42f, 0.62f, 1.00f, 1f);
                case ElementType.Fire: return new Color(1.00f, 0.40f, 0.12f, 1f);
                case ElementType.Ice: return new Color(0.48f, 0.90f, 1.00f, 1f);
                case ElementType.Water: return new Color(0.24f, 0.72f, 1.00f, 1f);
                case ElementType.Earth: return new Color(0.84f, 0.62f, 0.26f, 1f);
                case ElementType.Dark: return new Color(0.64f, 0.24f, 0.96f, 1f);
                case ElementType.Light: return new Color(1.00f, 0.92f, 0.52f, 1f);
                default: return new Color(0.54f, 0.72f, 1.00f, 1f);
            }
        }
    }
}
