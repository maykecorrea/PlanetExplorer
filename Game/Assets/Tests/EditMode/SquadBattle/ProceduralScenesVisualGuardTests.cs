using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.ArchonBase;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda permanente pure-Core das 8 cenas procedurais (onde interagiveis, estacoes,
    /// predios, portais, altares, guardioes, relés e landmarks sao criados em runtime e nao
    /// ficam serializados no YAML do arquivo .unity):
    /// 1) Scene_ArchonBase
    /// 2) Scene_PlanetaryConquest
    /// 3) Scene_Secret_SantuarioEter
    /// 4) Scene_Secret_OrbeObsidiana
    /// 5) Scene_Secret_NebulaDraconis
    /// 6) Scene_Secret_TalassaGelada
    /// 7) Scene_Secret_ForjaEter
    /// 8) Scene_Secret_TronoEstrelas
    /// Regras: docs/INTERACTABLE_VISUAL_GUARD.md. Zero dependencias de engine grafica.
    /// </summary>
    public sealed class ProceduralScenesVisualGuardTests
    {
        private const string ArchonBaseSceneName = "Scene_ArchonBase";
        private const string PlanetaryConquestSceneName = "Scene_PlanetaryConquest";

        private static readonly string[] ExpectedProceduralScenes =
        {
            ArchonBaseSceneName,
            PlanetaryConquestSceneName,
            SecretPlanetSceneCatalog.SanctuarySceneName,
            SecretPlanetSceneCatalog.ObsidianOrbSceneName,
            SecretPlanetSceneCatalog.NebulaDraconisSceneName,
            SecretPlanetSceneCatalog.TalassaGeladaSceneName,
            SecretPlanetSceneCatalog.EtherForgeSceneName,
            SecretPlanetSceneCatalog.ThroneOfStarsSceneName
        };

        private static readonly string[] ModelExtensions = { ".fbx", ".prefab", ".obj" };
        private static readonly string[] TextureExtensions = { ".png", ".jpg", ".jpeg", ".tga" };
        private static readonly Regex MetaGuidRegex = new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex ConstModelPathRegex = new Regex(@"const\s+string\s+(\w+)\s*=\s*""(Models/[^""]+)""", RegexOptions.Compiled);
        private static readonly Regex ModelLiteralRegex = new Regex(@"""(Models/[^""]+)""", RegexOptions.Compiled);
        private static readonly Regex BuildSettingEntryRegex = new Regex(@"-\s*enabled:\s*([01])\s*\r?\n\s*path:\s*([^\r\n]+)", RegexOptions.Multiline);

        private sealed class SceneVisualAuditStats
        {
            public string SceneName;
            public int InteractablesInspected;
            public int BuildingsOrStationsInspected;
            public int LandmarksOrPropsInspected;
            public int UnitsOrActorsInspected;
            public int AssetsInspected;
            public int FallbackResolutions;

            public int TotalInspected =>
                InteractablesInspected +
                BuildingsOrStationsInspected +
                LandmarksOrPropsInspected +
                UnitsOrActorsInspected;
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static string ResolveProjectSettingsPath(string assetsRoot, string fileName)
        {
            string gameDir = Directory.GetParent(assetsRoot)?.FullName ?? assetsRoot;
            return Path.Combine(gameDir, "ProjectSettings", fileName);
        }

        private static bool TryExtractMetaGuid(string metaPath, out string guid)
        {
            guid = null;
            if (!File.Exists(metaPath)) return false;
            string text = File.ReadAllText(metaPath);
            var m = MetaGuidRegex.Match(text);
            if (!m.Success) return false;
            guid = m.Groups[1].Value.ToLowerInvariant();
            return true;
        }

        private static string ReadRequiredMetaGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), $"Arquivo .meta ausente: {metaPath}");
            Assert.IsTrue(TryExtractMetaGuid(metaPath, out string guid), $"GUID 32-hex invalido ou ausente em: {metaPath}");
            return guid;
        }

        private static bool TryFindValidResourceAsset(
            string resourcesRoot,
            string resourcePathNoExt,
            string[] extensions,
            out string resolvedFullPath,
            out string failureReason)
        {
            resolvedFullPath = null;
            failureReason = null;

            if (string.IsNullOrWhiteSpace(resourcePathNoExt))
            {
                failureReason = "caminho vazio";
                return false;
            }

            string rel = resourcePathNoExt.Trim().Replace('/', Path.DirectorySeparatorChar);
            foreach (string ext in extensions)
            {
                string full = Path.Combine(resourcesRoot, rel + ext);
                if (!File.Exists(full)) continue;

                var info = new FileInfo(full);
                if (info.Length <= 0)
                {
                    failureReason = $"arquivo vazio (0 bytes): {resourcePathNoExt}{ext}";
                    return false;
                }

                string metaPath = full + ".meta";
                if (!TryExtractMetaGuid(metaPath, out _))
                {
                    failureReason = $"arquivo .meta ausente ou sem GUID 32-hex valido: {resourcePathNoExt}{ext}.meta";
                    return false;
                }

                resolvedFullPath = full;
                return true;
            }

            failureReason = $"nenhum arquivo encontrado em Resources para '{resourcePathNoExt}' ({string.Join("/", extensions)})";
            return false;
        }

        private static bool ValidateModelOrFallback(
            string resourcesRoot,
            string sceneName,
            string label,
            string primaryPath,
            string fallbackPath,
            SceneVisualAuditStats stats,
            List<string> failures,
            string secondaryFallbackPath = null)
        {
            stats.AssetsInspected++;

            if (TryFindValidResourceAsset(resourcesRoot, primaryPath, ModelExtensions, out _, out string primaryErr))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(fallbackPath)
                && TryFindValidResourceAsset(resourcesRoot, fallbackPath, ModelExtensions, out _, out _))
            {
                stats.FallbackResolutions++;
                return true;
            }

            if (!string.IsNullOrWhiteSpace(secondaryFallbackPath)
                && TryFindValidResourceAsset(resourcesRoot, secondaryFallbackPath, ModelExtensions, out _, out _))
            {
                stats.FallbackResolutions++;
                return true;
            }

            string fbDesc = string.IsNullOrWhiteSpace(fallbackPath) ? "(sem fallback)" : fallbackPath;
            if (!string.IsNullOrWhiteSpace(secondaryFallbackPath))
                fbDesc += $" | {secondaryFallbackPath}";
            failures.Add($"[{sceneName}] {label}: primario='{primaryPath}' ({primaryErr}) e fallback='{fbDesc}' ausentes/invalidos.");
            return false;
        }

        private static bool ValidateRequiredAsset(
            string resourcesRoot,
            string sceneName,
            string label,
            string resourcePathNoExt,
            string[] extensions,
            SceneVisualAuditStats stats,
            List<string> failures)
        {
            stats.AssetsInspected++;
            if (TryFindValidResourceAsset(resourcesRoot, resourcePathNoExt, extensions, out _, out string err))
                return true;
            failures.Add($"[{sceneName}] {label}: {err}");
            return false;
        }

        private static string ResolvePresentationFile(string assetsRoot, params string[] relativeParts)
        {
            var parts = new string[relativeParts.Length + 2];
            parts[0] = assetsRoot;
            parts[1] = "Scripts";
            for (int i = 0; i < relativeParts.Length; i++)
                parts[i + 2] = relativeParts[i];
            return Path.Combine(parts);
        }

        private static List<(string Name, string Path)> ExtractConstModelPaths(string sourceFilePath)
        {
            var list = new List<(string, string)>();
            if (!File.Exists(sourceFilePath)) return list;
            string src = File.ReadAllText(sourceFilePath);
            foreach (Match m in ConstModelPathRegex.Matches(src))
                list.Add((m.Groups[1].Value, m.Groups[2].Value));
            return list;
        }

        private static List<string> ExtractUniqueModelLiterals(string sourceFilePath)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(sourceFilePath)) return new List<string>();
            string src = File.ReadAllText(sourceFilePath);
            foreach (Match m in ModelLiteralRegex.Matches(src))
            {
                string val = m.Groups[1].Value;
                if (val.EndsWith("/", StringComparison.Ordinal)) continue;
                set.Add(val);
            }
            return set.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static SceneVisualAuditStats AuditArchonBase(string assetsRoot, string resourcesRoot, List<string> failures)
        {
            var stats = new SceneVisualAuditStats { SceneName = ArchonBaseSceneName };
            SquadConquestCatalog.EnsureInitialized();

            float maxExtent = ArchonBaseWorldData.MaxInteractableHorizontalExtentMeters;
            if (maxExtent <= 0f || maxExtent >= 24f)
            {
                failures.Add($"[{ArchonBaseSceneName}] MaxInteractableHorizontalExtentMeters fora de (0, 24): {maxExtent}");
            }

            var buildings = ArchonBaseWorldData.GetBuildings();
            if (buildings.Count == 0)
                failures.Add($"[{ArchonBaseSceneName}] ArchonBaseWorldData.GetBuildings() retornou 0 predios.");
            var buildingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var b in buildings)
            {
                buildingKeys.Add(b.AssetKey);
                stats.BuildingsOrStationsInspected++;
                ValidateModelOrFallback(
                    resourcesRoot,
                    ArchonBaseSceneName,
                    $"Building[{b.AssetKey}]",
                    b.PrimaryModelResourcePath,
                    b.FallbackModelResourcePath,
                    stats,
                    failures,
                    b.ArchitecturalFallbackPath);
                if (!string.IsNullOrWhiteSpace(b.ArchitecturalFallbackPath))
                {
                    ValidateRequiredAsset(
                        resourcesRoot,
                        ArchonBaseSceneName,
                        $"Building[{b.AssetKey}].ArchitecturalFallback",
                        b.ArchitecturalFallbackPath,
                        ModelExtensions,
                        stats,
                        failures);
                }
            }

            var interactables = ArchonBaseWorldData.GetInteractables();
            if (interactables.Count == 0)
                failures.Add($"[{ArchonBaseSceneName}] ArchonBaseWorldData.GetInteractables() retornou 0 interagiveis.");
            foreach (var st in interactables)
            {
                stats.InteractablesInspected++;
                if (string.IsNullOrWhiteSpace(st.StationId))
                    failures.Add($"[{ArchonBaseSceneName}] Interactable com StationId vazio.");
                if (st.TargetHeightMeters <= 0f)
                    failures.Add($"[{ArchonBaseSceneName}] Interactable[{st.StationId}] com TargetHeightMeters <= 0.");
                if (st.SearchRadiusMeters <= 0f)
                    failures.Add($"[{ArchonBaseSceneName}] Interactable[{st.StationId}] com SearchRadiusMeters <= 0.");
                if (!string.IsNullOrWhiteSpace(st.AttachToBuildingAssetKey) && !buildingKeys.Contains(st.AttachToBuildingAssetKey))
                    failures.Add($"[{ArchonBaseSceneName}] Interactable[{st.StationId}] referencia building inexistente '{st.AttachToBuildingAssetKey}'.");

                ValidateModelOrFallback(
                    resourcesRoot,
                    ArchonBaseSceneName,
                    $"Interactable[{st.StationId}]",
                    st.PrimaryModelResourcePath,
                    st.FallbackModelResourcePath,
                    stats,
                    failures);
            }

            var generals = ArchonBaseWorldData.GetGenerals();
            if (generals.Count == 0)
                failures.Add($"[{ArchonBaseSceneName}] ArchonBaseWorldData.GetGenerals() retornou 0 generais.");
            foreach (var g in generals)
            {
                stats.UnitsOrActorsInspected++;
                ValidateModelOrFallback(
                    resourcesRoot,
                    ArchonBaseSceneName,
                    $"General[{g.GeneralId}]",
                    g.PrimaryModelResourcePath,
                    g.FallbackModelResourcePath,
                    stats,
                    failures);
                ValidateRequiredAsset(
                    resourcesRoot,
                    ArchonBaseSceneName,
                    $"General[{g.GeneralId}].Portrait",
                    g.PortraitResourcePath,
                    TextureExtensions,
                    stats,
                    failures);
            }

            var props = ArchonBaseWorldData.GetScenicProps();
            if (props.Count == 0)
                failures.Add($"[{ArchonBaseSceneName}] ArchonBaseWorldData.GetScenicProps() retornou 0 props/landmarks.");
            foreach (var p in props)
            {
                stats.LandmarksOrPropsInspected++;
                ValidateRequiredAsset(
                    resourcesRoot,
                    ArchonBaseSceneName,
                    $"ScenicProp[{p.SlotId}]",
                    p.ResourcePath,
                    ModelExtensions,
                    stats,
                    failures);
            }

            string ctrlPath = ResolvePresentationFile(assetsRoot, "Pre" + "sentation", "ArchonBase", "ArchonBaseRuntimeController.cs");
            if (!File.Exists(ctrlPath))
            {
                failures.Add($"[{ArchonBaseSceneName}] Controlador ausente: {ctrlPath}");
            }
            else
            {
                string ctrlSrc = File.ReadAllText(ctrlPath);
                if (!ctrlSrc.Contains("IWorldInteractable"))
                    failures.Add($"[{ArchonBaseSceneName}] ArchonBaseRuntimeController nao implementa/usa IWorldInteractable.");
                if (!ctrlSrc.Contains("VerifyRuntimeScene"))
                    failures.Add($"[{ArchonBaseSceneName}] ArchonBaseRuntimeController nao chama VerifyRuntimeScene.");
            }

            return stats;
        }

        private static SquadHeroDef CreateProbeHero(string id, SquadFaction faction)
        {
            return new SquadHeroDef
            {
                HeroId = id,
                NamePt = id,
                Faction = faction,
                Body = new SquadUnitDef
                {
                    Id = id,
                    NamePt = id,
                    Faction = faction,
                    Role = SquadUnitRole.Melee,
                    MaxHp = 800,
                    MaxMana = 200,
                    Armor = 2,
                    ArmorType = SquadArmorType.Hero,
                    Damage = 25,
                    AttackRange = 2.0f,
                    AttackCooldown = 1.0f,
                    MoveSpeed = 4.5f,
                    SightRange = 12f,
                    Radius = 0.65f,
                    ModelPath = "Models/Characters/Classes/Class_04_Vanguarda"
                }
            };
        }

        private static SceneVisualAuditStats AuditPlanetaryConquest(string assetsRoot, string resourcesRoot, List<string> failures)
        {
            var stats = new SceneVisualAuditStats { SceneName = PlanetaryConquestSceneName };
            SquadConquestCatalog.EnsureInitialized();

            var buildings = SquadCatalog.AllBuildings.ToList();
            if (buildings.Count < 18)
                failures.Add($"[{PlanetaryConquestSceneName}] Esperados >= 18 predios (ANU+Arconde), encontrados {buildings.Count}.");
            foreach (var b in buildings)
            {
                stats.BuildingsOrStationsInspected++;
                ValidateModelOrFallback(
                    resourcesRoot,
                    PlanetaryConquestSceneName,
                    $"Building[{b.Id}]",
                    b.ModelPath,
                    b.FallbackModelPath,
                    stats,
                    failures);
                if (!string.IsNullOrWhiteSpace(b.ThumbnailPath))
                {
                    ValidateRequiredAsset(
                        resourcesRoot,
                        PlanetaryConquestSceneName,
                        $"Building[{b.Id}].Thumbnail",
                        b.ThumbnailPath,
                        TextureExtensions,
                        stats,
                        failures);
                }
                else
                {
                    failures.Add($"[{PlanetaryConquestSceneName}] Building[{b.Id}] sem ThumbnailPath.");
                }
            }

            var units = SquadCatalog.AllUnits.ToList();
            if (units.Count == 0)
                failures.Add($"[{PlanetaryConquestSceneName}] SquadCatalog.AllUnits retornou 0 unidades.");
            foreach (var u in units)
            {
                stats.UnitsOrActorsInspected++;
                ValidateModelOrFallback(
                    resourcesRoot,
                    PlanetaryConquestSceneName,
                    $"Unit[{u.Id}]",
                    u.ModelPath,
                    u.FallbackModelPath,
                    stats,
                    failures);
            }

            var generals = SquadConquestCatalog.ArchonGenerals;
            if (generals.Count != 6)
                failures.Add($"[{PlanetaryConquestSceneName}] Esperados 6 Generais Arcondes, encontrados {generals.Count}.");
            foreach (var g in generals)
            {
                stats.UnitsOrActorsInspected++;
                ValidateModelOrFallback(
                    resourcesRoot,
                    PlanetaryConquestSceneName,
                    $"General[{g.GeneralId}]",
                    g.ModelPath,
                    g.FallbackModelPath,
                    stats,
                    failures);
                ValidateRequiredAsset(
                    resourcesRoot,
                    PlanetaryConquestSceneName,
                    $"General[{g.GeneralId}].Portrait",
                    g.PortraitPath,
                    TextureExtensions,
                    stats,
                    failures);
            }

            string kitFile = ResolvePresentationFile(assetsRoot, "Pre" + "sentation", "SquadBattle", "SquadVisualKit.cs");
            string ctrlFile = ResolvePresentationFile(assetsRoot, "Pre" + "sentation", "SquadBattle", "SquadBattleController.cs");
            string viewFile = ResolvePresentationFile(assetsRoot, "Pre" + "sentation", "SquadBattle", "SquadEntityView.cs");

            var kitConsts = ExtractConstModelPaths(kitFile);
            if (kitConsts.Count < 40)
                failures.Add($"[{PlanetaryConquestSceneName}] Esperadas >= 40 constantes Models/ em SquadVisualKit.cs, encontradas {kitConsts.Count}.");
            foreach (var kv in kitConsts)
            {
                stats.LandmarksOrPropsInspected++;
                ValidateRequiredAsset(
                    resourcesRoot,
                    PlanetaryConquestSceneName,
                    $"SquadVisualKit.{kv.Name}",
                    kv.Path,
                    ModelExtensions,
                    stats,
                    failures);
            }

            var ctrlModels = ExtractUniqueModelLiterals(ctrlFile);
            if (ctrlModels.Count < 50)
                failures.Add($"[{PlanetaryConquestSceneName}] Esperados >= 50 caminhos Models/ em SquadBattleController.cs, encontrados {ctrlModels.Count}.");
            string[] requiredSharedLandmarks =
            {
                "Models/EnvironmentKit/Phase11_SharedArenas/cq_cosmic_dragon_altar",
                "Models/EnvironmentKit/Phase11_SharedArenas/cq_lane_checkpoint_arch",
                "Models/EnvironmentKit/Phase11_SharedArenas/cq_triple_resource_node"
            };
            foreach (string landmark in requiredSharedLandmarks)
            {
                if (!ctrlModels.Contains(landmark, StringComparer.OrdinalIgnoreCase))
                    failures.Add($"[{PlanetaryConquestSceneName}] Landmark obrigatorio nao referenciado em SquadBattleController.cs: {landmark}");
            }
            foreach (string modelPath in ctrlModels)
            {
                stats.LandmarksOrPropsInspected++;
                ValidateRequiredAsset(
                    resourcesRoot,
                    PlanetaryConquestSceneName,
                    $"SquadBattleController[{modelPath}]",
                    modelPath,
                    ModelExtensions,
                    stats,
                    failures);
            }

            var viewModels = ExtractUniqueModelLiterals(viewFile);
            if (viewModels.Count < 5)
                failures.Add($"[{PlanetaryConquestSceneName}] Esperados >= 5 caminhos Models/ (nos de recurso) em SquadEntityView.cs, encontrados {viewModels.Count}.");
            foreach (string modelPath in viewModels)
            {
                stats.InteractablesInspected++;
                ValidateRequiredAsset(
                    resourcesRoot,
                    PlanetaryConquestSceneName,
                    $"SquadEntityView[{modelPath}]",
                    modelPath,
                    ModelExtensions,
                    stats,
                    failures);
            }

            // Verifica mapa real gerado + relés, acampamentos, recursos e tipos de decoracao
            var auroraLayout = SquadMapCatalog.AuroraRiftLayout();
            var auroraSim = new SquadBattleSim(auroraLayout.WidthTiles, auroraLayout.HeightTiles, 2025);
            SquadMapCatalog.BuildAuroraRift(
                auroraSim,
                auroraLayout,
                new[] { CreateProbeHero("hero_exp", SquadFaction.Expedition) },
                CreateProbeHero("hero_void", SquadFaction.Void));

            var resourceTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int simBuildings = 0;
            foreach (var ent in auroraSim.Entities)
            {
                if (ent == null) continue;
                if (ent.IsBuilding) simBuildings++;
                if (ent.IsResource) resourceTypes.Add(ent.DefId ?? "");
            }
            stats.InteractablesInspected += auroraSim.Relays.Count + resourceTypes.Count;
            if (simBuildings == 0)
                failures.Add($"[{PlanetaryConquestSceneName}] AuroraRift gerou 0 predios.");
            if (auroraSim.Camps.Count == 0)
                failures.Add($"[{PlanetaryConquestSceneName}] AuroraRift gerou 0 acampamentos de creep.");
            if (resourceTypes.Count < 2)
                failures.Add($"[{PlanetaryConquestSceneName}] AuroraRift gerou poucos tipos de recurso: {resourceTypes.Count}.");

            var knownDecorKinds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "tree", "rock", "cliff", "creep_ring", "ruin", "spore_node",
                "wall", "wall_tower", "gate", "bridge", "banner", "brazier",
                "statue", "barricade", "floor_tile", "spire", "shrine"
            };
            var theaterKinds = new HashSet<SquadTheaterLayoutKind>();
            var campaignTheaters = SquadPlanetTheaterCatalog.GetAllMappedCampaignTheaters();
            if (campaignTheaters.Count == 0)
                failures.Add($"[{PlanetaryConquestSceneName}] GetAllMappedCampaignTheaters() retornou 0 teatros.");

            foreach (var spec in campaignTheaters)
            {
                if (!theaterKinds.Add(spec.LayoutKind)) continue;
                var layout = SquadMapCatalog.LayoutForTheater(spec);
                var sim = new SquadBattleSim(layout.WidthTiles, layout.HeightTiles, 2025);
                SquadMapCatalog.BuildForPlanet(sim, spec, new[] { CreateProbeHero("hero_exp", SquadFaction.Expedition) });
                stats.InteractablesInspected += sim.Relays.Count;
                if (sim.Relays.Count == 0)
                    failures.Add($"[{PlanetaryConquestSceneName}] Teatro {spec.LayoutKind} gerou 0 reles taticos.");
                var builtMap = sim.ActiveMap ?? layout;
                if (builtMap.Decor.Count == 0)
                    failures.Add($"[{PlanetaryConquestSceneName}] Teatro {spec.LayoutKind} gerou 0 decoracoes.");
                foreach (var dec in builtMap.Decor)
                {
                    if (!knownDecorKinds.Contains(dec.Kind ?? ""))
                        failures.Add($"[{PlanetaryConquestSceneName}] Teatro {spec.LayoutKind} possui Decor.Kind sem mapeamento visual: '{dec.Kind}'.");
                }
            }

            return stats;
        }

        private static SceneVisualAuditStats AuditSecretPlanet(
            string assetsRoot,
            string resourcesRoot,
            SecretPlanetSceneSpec spec,
            List<string> failures)
        {
            var stats = new SceneVisualAuditStats { SceneName = spec.SceneName };

            // Interactables & key 3D landmarks
            stats.InteractablesInspected++;
            ValidateModelOrFallback(resourcesRoot, spec.SceneName, "Altar", spec.AltarModelPath, spec.AltarFallbackModelPath, stats, failures);
            if (spec.AltarHeightMeters <= 0f)
                failures.Add($"[{spec.SceneName}] AltarHeightMeters <= 0.");

            stats.InteractablesInspected++;
            ValidateModelOrFallback(resourcesRoot, spec.SceneName, "Guardian", spec.GuardianModelPath, spec.GuardianFallbackModelPath, stats, failures);
            if (spec.GuardianHeightMeters <= 0f)
                failures.Add($"[{spec.SceneName}] GuardianHeightMeters <= 0.");

            stats.InteractablesInspected++;
            ValidateModelOrFallback(resourcesRoot, spec.SceneName, "OrbitalPortal", spec.OrbitalPortalModelPath, spec.OrbitalPortalFallbackModelPath, stats, failures);
            if (spec.OrbitalPortalHeightMeters <= 0f)
                failures.Add($"[{spec.SceneName}] OrbitalPortalHeightMeters <= 0.");

            if (spec.SupportsPlanetaryConquestRts)
            {
                stats.InteractablesInspected++;
                ValidateModelOrFallback(resourcesRoot, spec.SceneName, "ConquestGate", spec.ConquestGateModelPath, spec.ConquestGateFallbackModelPath, stats, failures);
                if (spec.ConquestGateHeightMeters <= 0f)
                    failures.Add($"[{spec.SceneName}] ConquestGateHeightMeters <= 0.");
            }

            stats.LandmarksOrPropsInspected++;
            ValidateModelOrFallback(resourcesRoot, spec.SceneName, "ExteriorPlanet", spec.ExteriorPlanetModelPath, spec.ExteriorPlanetFallbackModelPath, stats, failures);

            if (spec.ScenicProps == null || spec.ScenicProps.Count == 0)
            {
                failures.Add($"[{spec.SceneName}] ScenicProps vazio (0 landmarks/props cenicos).");
            }
            else
            {
                foreach (var p in spec.ScenicProps)
                {
                    stats.LandmarksOrPropsInspected++;
                    ValidateModelOrFallback(
                        resourcesRoot,
                        spec.SceneName,
                        $"ScenicProp[{p.PropId}]",
                        p.PrimaryModelPath,
                        p.FallbackModelPath,
                        stats,
                        failures);
                }
            }

            foreach (string tex in spec.SharedTexturePaths ?? Array.Empty<string>())
                ValidateRequiredAsset(resourcesRoot, spec.SceneName, $"SharedTexture[{tex}]", tex, TextureExtensions, stats, failures);

            if (!string.IsNullOrWhiteSpace(spec.ExteriorCavityMaskPath))
                ValidateRequiredAsset(resourcesRoot, spec.SceneName, "ExteriorCavityMask", spec.ExteriorCavityMaskPath, TextureExtensions, stats, failures);

            if (spec.TerrainLayerAlbedoPaths == null || spec.TerrainLayerAlbedoPaths.Length < 6)
                failures.Add($"[{spec.SceneName}] Esperadas >= 6 TerrainLayerAlbedoPaths.");
            else
            {
                foreach (string tex in spec.TerrainLayerAlbedoPaths)
                    ValidateRequiredAsset(resourcesRoot, spec.SceneName, $"TerrainAlbedo[{tex}]", tex, TextureExtensions, stats, failures);
            }

            if (spec.TerrainLayerNormalPaths == null || spec.TerrainLayerNormalPaths.Length < 6)
                failures.Add($"[{spec.SceneName}] Esperadas >= 6 TerrainLayerNormalPaths.");
            else
            {
                foreach (string tex in spec.TerrainLayerNormalPaths)
                    ValidateRequiredAsset(resourcesRoot, spec.SceneName, $"TerrainNormal[{tex}]", tex, TextureExtensions, stats, failures);
            }

            void CheckFiniteFloor(string label, float x, float z)
            {
                float y = SecretPlanetSceneCatalog.SampleFloorY(spec, x, z);
                if (float.IsNaN(y) || float.IsInfinity(y))
                    failures.Add($"[{spec.SceneName}] SampleFloorY invalido em {label} ({x},{z}).");
            }
            CheckFiniteFloor("Spawn", spec.SpawnX, spec.SpawnZ);
            CheckFiniteFloor("Altar", spec.AltarX, spec.AltarZ);
            CheckFiniteFloor("Guardian", spec.GuardianX, spec.GuardianZ);
            CheckFiniteFloor("OrbitalPortal", spec.OrbitalPortalX, spec.OrbitalPortalZ);
            if (spec.SupportsPlanetaryConquestRts)
                CheckFiniteFloor("ConquestGate", spec.ConquestGateX, spec.ConquestGateZ);

            return stats;
        }

        private static (Dictionary<string, SceneVisualAuditStats> Stats, List<string> Failures) AuditAllEightProceduralScenes(string assetsRoot)
        {
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            var statsByScene = new Dictionary<string, SceneVisualAuditStats>(StringComparer.Ordinal);
            var failures = new List<string>();

            statsByScene[ArchonBaseSceneName] = AuditArchonBase(assetsRoot, resourcesRoot, failures);
            statsByScene[PlanetaryConquestSceneName] = AuditPlanetaryConquest(assetsRoot, resourcesRoot, failures);

            var secretSpecs = SecretPlanetSceneCatalog.GetAll();
            if (secretSpecs.Count != 6)
                failures.Add($"Esperadas exatamente 6 cenas secretas em SecretPlanetSceneCatalog, encontradas {secretSpecs.Count}.");

            foreach (var spec in secretSpecs)
                statsByScene[spec.SceneName] = AuditSecretPlanet(assetsRoot, resourcesRoot, spec, failures);

            string secretCtrlPath = ResolvePresentationFile(assetsRoot, "Pre" + "sentation", "SecretPlanets", "SecretPlanetSceneRuntimeController.cs");
            if (!File.Exists(secretCtrlPath))
            {
                failures.Add($"Controlador de planetas secretos ausente: {secretCtrlPath}");
            }
            else
            {
                string src = File.ReadAllText(secretCtrlPath);
                if (!src.Contains("IWorldInteractable"))
                    failures.Add("SecretPlanetSceneRuntimeController nao implementa/usa IWorldInteractable.");
                if (!src.Contains("VerifyRuntimeScene"))
                    failures.Add("SecretPlanetSceneRuntimeController nao chama VerifyRuntimeScene.");
            }

            return (statsByScene, failures);
        }

        [Test]
        public void AllEightProceduralScenes_ExistWithValidYamlUniqueGuids_AndEnabledInBuildSettings()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string buildSettingsPath = ResolveProjectSettingsPath(assetsRoot, "EditorBuildSettings.asset");
            Assert.IsTrue(File.Exists(buildSettingsPath), $"EditorBuildSettings.asset ausente: {buildSettingsPath}");

            string buildSettingsText = File.ReadAllText(buildSettingsPath);
            var enabledScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in BuildSettingEntryRegex.Matches(buildSettingsText))
            {
                if (m.Groups[1].Value == "1")
                    enabledScenes.Add(m.Groups[2].Value.Trim());
            }

            string archonScriptGuid = ReadRequiredMetaGuid(ResolvePresentationFile(assetsRoot, "Pre" + "sentation", "ArchonBase", "ArchonBaseRuntimeController.cs.meta"));
            string conquestScriptGuid = ReadRequiredMetaGuid(ResolvePresentationFile(assetsRoot, "Pre" + "sentation", "SquadBattle", "SquadBattleSceneBootstrap.cs.meta"));
            string secretScriptGuid = ReadRequiredMetaGuid(ResolvePresentationFile(assetsRoot, "Pre" + "sentation", "SecretPlanets", "SecretPlanetSceneRuntimeController.cs.meta"));

            var sceneGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sceneGuidSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var secretByScene = SecretPlanetSceneCatalog.GetAll().ToDictionary(s => s.SceneName, StringComparer.Ordinal);

            foreach (string sceneName in ExpectedProceduralScenes)
            {
                string relAssetPath = $"Assets/Scenes/{sceneName}.unity";
                string fullScenePath = Path.Combine(assetsRoot, "Scenes", sceneName + ".unity");
                Assert.IsTrue(File.Exists(fullScenePath), $"Cena procedural ausente: {fullScenePath}");
                Assert.IsTrue(enabledScenes.Contains(relAssetPath), $"Cena procedural nao esta habilitada em EditorBuildSettings.asset: {relAssetPath}");

                string guid = ReadRequiredMetaGuid(fullScenePath + ".meta");
                Assert.IsTrue(sceneGuidSet.Add(guid), $"GUID duplicado entre as 8 cenas procedurais: {guid} ({sceneName})");
                sceneGuids[sceneName] = guid;

                string yaml = File.ReadAllText(fullScenePath);
                StringAssert.StartsWith("%YAML 1.1", yaml, $"{sceneName}.unity deve ter cabecalho YAML 1.1.");
                StringAssert.Contains("SceneRoots:", yaml, $"{sceneName}.unity deve conter SceneRoots.");

                if (sceneName == ArchonBaseSceneName)
                {
                    StringAssert.Contains(archonScriptGuid, yaml, $"{sceneName}.unity deve apontar para ArchonBaseRuntimeController.cs.meta.");
                }
                else if (sceneName == PlanetaryConquestSceneName)
                {
                    StringAssert.Contains(conquestScriptGuid, yaml, $"{sceneName}.unity deve apontar para SquadBattleSceneBootstrap.cs.meta.");
                }
                else
                {
                    Assert.IsTrue(secretByScene.TryGetValue(sceneName, out var spec), $"Cena secreta ausente no catalogo: {sceneName}");
                    StringAssert.Contains(secretScriptGuid, yaml, $"{sceneName}.unity deve apontar para SecretPlanetSceneRuntimeController.cs.meta.");
                    StringAssert.Contains($"DefaultPlanetId: {spec.PlanetId}", yaml, $"{sceneName}.unity deve declarar DefaultPlanetId: {spec.PlanetId}.");
                }
            }

            // Verifica unicidade global dos 8 GUIDs de cena contra todos os demais .meta em Game/Assets
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int scannedMetas = 0;
            foreach (string meta in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                if (!File.Exists(meta)) continue;
                if (!TryExtractMetaGuid(meta, out string g)) continue;
                scannedMetas++;
                counts[g] = counts.TryGetValue(g, out int c) ? c + 1 : 1;
            }
            Assert.Greater(scannedMetas, 100, "Varredura global de GUIDs nao pode passar vazia.");
            foreach (var kv in sceneGuids)
            {
                Assert.AreEqual(1, counts.TryGetValue(kv.Value, out int c) ? c : 0,
                    $"GUID de {kv.Key}.unity.meta ({kv.Value}) colide ou nao foi encontrado na varredura global.");
            }
        }

        [Test]
        public void Scene_ArchonBase_AllBuildingsInteractablesGeneralsAndProps_ResolveToRealModelOrFallback()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            var failures = new List<string>();
            var stats = AuditArchonBase(assetsRoot, resourcesRoot, failures);

            Assert.Greater(stats.BuildingsOrStationsInspected, 0, "Scene_ArchonBase deve inspecionar predios.");
            Assert.Greater(stats.InteractablesInspected, 0, "Scene_ArchonBase deve inspecionar interagiveis.");
            Assert.Greater(stats.UnitsOrActorsInspected, 0, "Scene_ArchonBase deve inspecionar generais.");
            Assert.Greater(stats.LandmarksOrPropsInspected, 0, "Scene_ArchonBase deve inspecionar props/landmarks.");
            Assert.Greater(stats.TotalInspected, 35, "Scene_ArchonBase deve inspecionar >35 elementos visuais.");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void Scene_PlanetaryConquest_AllBuildingsUnitsGeneralsLandmarksRelaysAndResources_ResolveToRealModelOrFallback()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            var failures = new List<string>();
            var stats = AuditPlanetaryConquest(assetsRoot, resourcesRoot, failures);

            Assert.Greater(stats.BuildingsOrStationsInspected, 17, "Scene_PlanetaryConquest deve inspecionar >=18 predios.");
            Assert.Greater(stats.UnitsOrActorsInspected, 50, "Scene_PlanetaryConquest deve inspecionar elenco completo de unidades e generais.");
            Assert.Greater(stats.LandmarksOrPropsInspected, 80, "Scene_PlanetaryConquest deve inspecionar constantes e landmarks compartilhados.");
            Assert.Greater(stats.InteractablesInspected, 10, "Scene_PlanetaryConquest deve inspecionar nos de recurso e reles.");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void AllSixSecretPlanetScenes_EveryInteractableLandmarkAndAsset_ResolvesToRealModelOrFallback()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            var specs = SecretPlanetSceneCatalog.GetAll();
            Assert.AreEqual(6, specs.Count, "Esperadas exatamente 6 cenas secretas.");

            var failures = new List<string>();
            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var spec in specs)
            {
                Assert.IsTrue(seenNames.Add(spec.SceneName), $"Cena secreta duplicada: {spec.SceneName}");
                var stats = AuditSecretPlanet(assetsRoot, resourcesRoot, spec, failures);
                int minInteractables = spec.SupportsPlanetaryConquestRts ? 4 : 3;
                Assert.GreaterOrEqual(stats.InteractablesInspected, minInteractables,
                    $"{spec.SceneName}: contagem minima de interagiveis nao atingida ({stats.InteractablesInspected} < {minInteractables}).");
                Assert.Greater(stats.LandmarksOrPropsInspected, 10,
                    $"{spec.SceneName}: deve inspecionar >10 props/landmarks cenicos.");
                Assert.Greater(stats.AssetsInspected, 20,
                    $"{spec.SceneName}: deve inspecionar >20 referencias de assets.");
            }

            Assert.IsTrue(seenNames.Contains(SecretPlanetSceneCatalog.TalassaGeladaSceneName),
                "Scene_Secret_TalassaGelada obrigatoria na guarda visual.");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void AllEightProceduralScenes_SummaryGuard_HasNonZeroInspectedInteractablesPerScene()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            var result = AuditAllEightProceduralScenes(assetsRoot);

            Assert.AreEqual(8, result.Stats.Count, "A guarda visual deve inspecionar exatamente as 8 cenas procedurais.");
            foreach (string expectedScene in ExpectedProceduralScenes)
            {
                Assert.IsTrue(result.Stats.TryGetValue(expectedScene, out var s), $"Cena procedural nao auditada: {expectedScene}");
                Assert.Greater(s.InteractablesInspected, 0, $"{expectedScene}: nunca pode passar com 0 interagiveis inspecionados.");
                Assert.Greater(s.AssetsInspected, 0, $"{expectedScene}: nunca pode passar com 0 assets inspecionados.");
                Assert.Greater(s.TotalInspected, 0, $"{expectedScene}: total inspecionado deve ser > 0.");
            }

            Assert.IsEmpty(result.Failures, "Falhas na guarda visual das 8 cenas procedurais:\n" + string.Join("\n", result.Failures));
        }

        [Test]
        public void GuardHelper_RejectsMissingPrimaryAndFallback_AndRejectsMissingMetaOrZeroByteAsset()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "pd_visual_guard_selftest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempRoot);
                var stats = new SceneVisualAuditStats { SceneName = "SelfTest" };
                var failures = new List<string>();

                // 1. Ambos ausentes -> deve reprovar
                Assert.IsFalse(ValidateModelOrFallback(tempRoot, "SelfTest", "Empty", "Models/Missing/a", "Models/Missing/b", stats, failures));
                Assert.AreEqual(1, failures.Count);

                // 2. Arquivo 0 bytes com .meta valido -> deve reprovar
                string zeroModel = Path.Combine(tempRoot, "Models", "Zero");
                Directory.CreateDirectory(zeroModel);
                File.WriteAllBytes(Path.Combine(zeroModel, "zero.fbx"), Array.Empty<byte>());
                File.WriteAllText(Path.Combine(zeroModel, "zero.fbx.meta"), "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n");
                Assert.IsFalse(ValidateModelOrFallback(tempRoot, "SelfTest", "ZeroByte", "Models/Zero/zero", null, stats, failures));
                Assert.AreEqual(2, failures.Count);

                // 3. Arquivo valido sem .meta -> deve reprovar
                File.WriteAllBytes(Path.Combine(zeroModel, "nometa.fbx"), new byte[] { 1, 2, 3 });
                Assert.IsFalse(ValidateModelOrFallback(tempRoot, "SelfTest", "NoMeta", "Models/Zero/nometa", null, stats, failures));
                Assert.AreEqual(3, failures.Count);

                // 4. Primario ausente com fallback valido -> deve aprovar e contabilizar fallback
                File.WriteAllBytes(Path.Combine(zeroModel, "ok.fbx"), new byte[] { 1, 2, 3, 4 });
                File.WriteAllText(Path.Combine(zeroModel, "ok.fbx.meta"), "fileFormatVersion: 2\nguid: fedcba9876543210fedcba9876543210\n");
                Assert.IsTrue(ValidateModelOrFallback(tempRoot, "SelfTest", "FallbackOk", "Models/Missing/primary", "Models/Zero/ok", stats, failures));
                Assert.AreEqual(1, stats.FallbackResolutions);
                Assert.AreEqual(3, failures.Count);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
