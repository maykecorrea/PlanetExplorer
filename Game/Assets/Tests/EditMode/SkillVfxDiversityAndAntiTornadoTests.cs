using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida a diversidade AAA dos 24 arquétipos visuais de combate, a proibição absoluta de cones/tornadinhos
    /// gigantes (VortexFunnel) em skills e status, a cobertura explícita de todas as skills (incluindo as 8 magias
    /// que desafiam a física e as 56 novas skills do M3b1), e os tetos rígidos de altura (<= 3.6 m) e opacidade.
    /// </summary>
    public sealed class SkillVfxDiversityAndAntiTornadoTests
    {
        [SetUp]
        public void SetUp()
        {
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = true;
            VfxQuality.ForceLowSpec = false;
        }

        [TearDown]
        public void TearDown()
        {
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = false;
            VfxQuality.ForceLowSpec = null;
            foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (go != null && go.transform.parent == null &&
                    (go.name.StartsWith("ArtEffect_", StringComparison.Ordinal) ||
                     go.name.StartsWith("ArchetypeVfxTest_", StringComparison.Ordinal) ||
                     go.name.StartsWith("StatusAntiTornado_", StringComparison.Ordinal) ||
                     go.name.StartsWith("Skill", StringComparison.Ordinal) ||
                     go.name.StartsWith("AAA_", StringComparison.Ordinal)))
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void All12Archetypes_Exist_HaveZeroConeFlag_AndRespectHeightRadiusAlphaLimits()
        {
            Assert.AreEqual(24, SkillVfxArchetypeCatalog.ArchetypeCount);
            Assert.AreEqual(24, SkillVfxArchetypeCatalog.AllSpecs.Count);
            Assert.AreEqual(24, Enum.GetValues(typeof(SkillVfxArchetype)).Length);

            // Imutabilidade defensiva de AllSpecs (nunca expõe o array interno mutável)
            Assert.IsFalse(SkillVfxArchetypeCatalog.AllSpecs is SkillVfxArchetypeSpec[],
                "AllSpecs não pode expor diretamente o array interno mutável.");
            var asList = SkillVfxArchetypeCatalog.AllSpecs as IList<SkillVfxArchetypeSpec>;
            if (asList != null)
                Assert.IsTrue(asList.IsReadOnly, "AllSpecs deve ser somente leitura.");

            // Verifica todos os 24 nomes canônicos e ordinais 0..23 verbatim (PROJECT.md § Interface Contracts #3)
            var expectedNames = new[]
            {
                "CrescentSlashArc", "ToxicSporeCloud", "EntropyRiftPulse", "SpectralBladeFlurry",
                "AlchemicalCapsuleBurst", "SolarLanceBeam", "SeismicGroundFissure", "PlasmaArcLightning",
                "ChronoAstrolabeRing", "PsionicMindWave", "OrbitalStrikeReticle", "AetherSanctuaryBloom",
                "GravityInversionDome", "EventHorizonVortex", "WormholePortalSlash", "RefractivePrismBeams",
                "AntimatterMicroStar", "CryoCrystalShatter", "MagmaEruptionGeyser", "TidalWaveCrest",
                "SonicResonanceRings", "HexAegisBarrierWall", "PhantomAfterimageDash", "CelestialWingAscension"
            };
            for (int ord = 0; ord < expectedNames.Length; ord++)
            {
                var arch = (SkillVfxArchetype)ord;
                Assert.AreEqual(expectedNames[ord], arch.ToString(), $"Ordinal {ord} deve corresponder a {expectedNames[ord]}.");
                Assert.AreEqual(arch, SkillVfxArchetypeCatalog.AllSpecs[ord].Archetype);
            }

            var seen = new HashSet<SkillVfxArchetype>();
            foreach (var spec in SkillVfxArchetypeCatalog.AllSpecs)
            {
                Assert.IsTrue(seen.Add(spec.Archetype), $"Arquétipo duplicado no catálogo: {spec.Archetype}");
                Assert.IsFalse(spec.UsesConeOrTornadoFunnel, $"{spec.Archetype} não pode usar cone/tornadinho!");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.DisplayNamePt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.DisplayNameEn));
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.SilhouetteSummary));
                Assert.LessOrEqual(spec.MaxHeightMeters, SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters,
                    $"{spec.Archetype} ultrapassou teto de altura 3.6 m ({spec.MaxHeightMeters:0.00} m).");
                Assert.Greater(spec.MaxHeightMeters, spec.MinHeightMeters);
                Assert.LessOrEqual(spec.MaxHorizontalRadiusMeters, SkillVfxArchetypeCatalog.StandardImpactMaxRadiusMeters);
                Assert.LessOrEqual(spec.MaxPeakAlpha, SkillVfxArchetypeCatalog.MaxSkillMeshAlpha);
                Assert.LessOrEqual(spec.MaxEmissionPower, SkillVfxArchetypeCatalog.MaxControlledEmissionPower);
                Assert.IsTrue(SkillVfxArchetypeCatalog.TryParseHexRgb(spec.PrimaryHex, out _, out _, out _));
                Assert.IsTrue(SkillVfxArchetypeCatalog.TryParseHexRgb(spec.SecondaryHex, out _, out _, out _));
                Assert.IsTrue(SkillVfxArchetypeCatalog.TryParseHexRgb(spec.AccentHex, out _, out _, out _));
            }

            var toxic = SkillVfxArchetypeCatalog.GetSpec(SkillVfxArchetype.ToxicSporeCloud);
            Assert.GreaterOrEqual(toxic.MinHeightMeters, 0.15f);
            Assert.LessOrEqual(toxic.MaxHeightMeters, 1.60f, "ToxicSporeCloud deve ficar rente ao chão (0.2..1.6 m).");
            Assert.LessOrEqual(toxic.MaxPeakAlpha, 0.44f, "ToxicSporeCloud deve manter opacidade máxima <= 0.44.");
        }

        [Test]
        public void ReferenceHotbarFromScreenshot44_MapsTo5DistinctAaaArchetypes()
        {
            // Barra exata do print 44.png: 1 GOLPE, 2 ENTROPIA, 3 ESPECTRO, 4 NÉVOA, 5 CÁPSULA
            var hotbar = new[]
            {
                "skill_basic_strike",
                ClonePathCatalog.VazToqueEntropia,
                ClonePathCatalog.VazInvocarEspectro,
                ClonePathCatalog.VazNevoaVenenosa,
                "alq_nanosoro"
            };

            Assert.AreEqual(SkillVfxArchetype.CrescentSlashArc, SkillVfxArchetypeCatalog.ResolveForSkill(hotbar[0]));
            Assert.AreEqual(SkillVfxArchetype.EntropyRiftPulse, SkillVfxArchetypeCatalog.ResolveForSkill(hotbar[1]));
            Assert.AreEqual(SkillVfxArchetype.SpectralBladeFlurry, SkillVfxArchetypeCatalog.ResolveForSkill(hotbar[2]));
            Assert.AreEqual(SkillVfxArchetype.ToxicSporeCloud, SkillVfxArchetypeCatalog.ResolveForSkill(hotbar[3]));
            Assert.AreEqual(SkillVfxArchetype.AlchemicalCapsuleBurst, SkillVfxArchetypeCatalog.ResolveForSkill(hotbar[4]));

            Assert.IsTrue(SkillVfxArchetypeCatalog.ValidateHotbarDiversity(hotbar, out var duplicates),
                "Hotbar de 5 skills não pode repetir arquétipo: " + string.Join("; ", duplicates));
        }

        [Test]
        public void AllArcanaClasses_Protagonist_SpecialClass_ClonePaths_AndLegendaries_HaveZeroDuplicateArchetypesPerHotbar()
        {
            AetherChroniclesCatalog.EnsureInitialized();

            // 1. Protagonista (Herdeiro de ANU — 8 skills)
            AssertClassHotbarDiverse(ClassSkillBarAndCooldownSystem.ProtagonistClassId);

            // 2. Classe Especial Secreta (Arconte do Éter)
            AssertClassHotbarDiverse(SpecialCosmicMageClassSystem.ClassId);

            // 3. Todas as 22 Classes Arcanas
            foreach (var cls in AetherChroniclesCatalog.AllClasses)
            {
                AssertClassHotbarDiverse(cls.Id);
            }

            // 4. Todos os 9 Heróis Lendários
            foreach (var leg in AetherChroniclesCatalog.AllLegendaries)
            {
                AssertClassHotbarDiverse(leg.Id);
            }

            // 5. Todos os 3 Caminhos do Clone (Sol, Vazio, Eterno) + Golpe Básico
            var clonePaths = new[]
            {
                new[] { "skill_basic_strike", ClonePathCatalog.SolChamaAurora, ClonePathCatalog.SolRaioHelio, ClonePathCatalog.SolBencaoAlvorada, ClonePathCatalog.SolPilaresFogo, ClonePathCatalog.SolMantoSolar, ClonePathCatalog.SolJulgamentoRadiante, ClonePathCatalog.SolSupernovaEterna },
                new[] { "skill_basic_strike", ClonePathCatalog.VazToqueEntropia, ClonePathCatalog.VazNevoaVenenosa, ClonePathCatalog.VazInvocarEspectro, ClonePathCatalog.VazMaldicaoAbissal, ClonePathCatalog.VazChuvaMeteoros, ClonePathCatalog.VazBuracoNegro, ClonePathCatalog.VazColapsoApocalipse },
                new[] { "skill_basic_strike", ClonePathCatalog.EteLaminaCronos, ClonePathCatalog.EtePulsoAceleracao, ClonePathCatalog.EteCampoEstase, ClonePathCatalog.EteDobraRealidade, ClonePathCatalog.EteFraturaEspaco, ClonePathCatalog.EteReversaoQuantica, ClonePathCatalog.EteJuizoEternidade }
            };

            for (int i = 0; i < clonePaths.Length; i++)
            {
                for (int s = 0; s < clonePaths[i].Length; s++)
                    Assert.IsTrue(SkillVfxArchetypeCatalog.HasExplicitMapping(clonePaths[i][s]),
                        $"ClonePath[{i}] skill '{clonePaths[i][s]}' sem mapeamento explícito.");
                Assert.IsTrue(SkillVfxArchetypeCatalog.ValidateHotbarDiversity(clonePaths[i], out var dups),
                    $"ClonePath[{i}] repetiu arquétipo VFX: " + string.Join("; ", dups));
            }
        }

        private static void AssertClassHotbarDiverse(string classId)
        {
            // 1) Valida barra ativa de 8 slots
            var slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(null, overrideClassId: classId);
            var barIds = new List<string>();
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && slots[i].HasSkill && !string.IsNullOrWhiteSpace(slots[i].SkillId))
                {
                    Assert.IsTrue(SkillVfxArchetypeCatalog.HasExplicitMapping(slots[i].SkillId),
                        $"Skill '{slots[i].SkillId}' da classe '{classId}' precisa de mapeamento explícito no catálogo VFX.");
                    barIds.Add(slots[i].SkillId);
                }
            }
            Assert.GreaterOrEqual(barIds.Count, 4, $"Classe {classId} deveria resolver skills na barra.");
            Assert.IsTrue(SkillVfxArchetypeCatalog.ValidateHotbarDiversity(barIds, out var barDuplicates),
                $"Classe '{classId}' repetiu arquétipo visual na hotbar: " + string.Join("; ", barDuplicates));

            // 2) Valida o pool COMPLETO da classe (incluindo skills 8..9 de herdeiro_anu e ultimates Lv.85..92!)
            var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(null, classId, out _, out _);
            var poolIds = new List<string>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && !string.IsNullOrWhiteSpace(pool[i].Id))
                {
                    Assert.IsTrue(SkillVfxArchetypeCatalog.HasExplicitMapping(pool[i].Id),
                        $"Skill de pool '{pool[i].Id}' da classe '{classId}' precisa de mapeamento explícito.");
                    poolIds.Add(pool[i].Id);
                }
            }
            Assert.GreaterOrEqual(poolIds.Count, barIds.Count, $"Pool completo da classe {classId} deve conter toda a barra.");
            Assert.IsTrue(SkillVfxArchetypeCatalog.ValidateHotbarDiversity(poolIds, out var poolDuplicates),
                $"Classe '{classId}' repetiu arquétipo visual no pool completo ({poolIds.Count} skills): " + string.Join("; ", poolDuplicates));
        }

        [Test]
        public void CanonicalEightPhysicsDefyingSpells_AndAll56M3b1Skills_AndAll24Archetypes_HaveExplicitCoverageAndActiveUsage()
        {
            AetherChroniclesCatalog.EnsureInitialized();

            // 1) Todas as 8 magias canônicas que desafiam as leis da física (PROJECT.md § Interface Contracts #1)
            Assert.AreEqual(SkillVfxArchetype.GravityInversionDome, SkillVfxArchetypeCatalog.ResolveForSkill("cro_gravity_inversion"));
            Assert.AreEqual(SkillVfxArchetype.EventHorizonVortex, SkillVfxArchetypeCatalog.ResolveForSkill("cav_singularity_fold"));
            Assert.AreEqual(SkillVfxArchetype.RefractivePrismBeams, SkillVfxArchetypeCatalog.ResolveForSkill("hol_prism_refraction"));
            Assert.AreEqual(SkillVfxArchetype.PhantomAfterimageDash, SkillVfxArchetypeCatalog.ResolveForSkill("ora_chrono_rewind_strike"));
            Assert.AreEqual(SkillVfxArchetype.WormholePortalSlash, SkillVfxArchetypeCatalog.ResolveForSkill("esp_wormhole_ambush"));
            Assert.AreEqual(SkillVfxArchetype.OrbitalStrikeReticle, SkillVfxArchetypeCatalog.ResolveForSkill("ati_orbital_rail_prism"));
            Assert.AreEqual(SkillVfxArchetype.AntimatterMicroStar, SkillVfxArchetypeCatalog.ResolveForSkill("arc_antimatter_collapse"));
            Assert.AreEqual(SkillVfxArchetype.CryoCrystalShatter, SkillVfxArchetypeCatalog.ResolveForSkill("ter_zero_g_crystal_bloom"));

            // 2) Todas as 56 novas skills do M3b1 + GenesisRootsSkill.SkillId possuem mapeamento explícito
            var m3b1Skills = new[]
            {
                "cro_gravity_inversion", "cav_singularity_fold", "hol_prism_refraction", "ora_chrono_rewind_strike",
                "esp_wormhole_ambush", "ati_orbital_rail_prism", "arc_antimatter_collapse", "ter_zero_g_crystal_bloom",
                "anu_convergencia_prismatica", "anu_singularidade_soberana",
                "suc_magnet_barricade", "suc_scrap_nova_burst",
                "alq_cryo_catalyst", "alq_mutagen_geyser",
                "van_aegis_fortress", "van_seismic_cataclysm",
                "ati_ricochet_salvo",
                "saq_mirage_feint", "saq_vault_breaker",
                "psi_resonance_shatter", "psi_astral_singularity",
                "cro_time_barrier", "ter_magma_vent",
                "lan_sonic_dive", "lan_hypervelocity_lance",
                "emi_harmonic_decree", "emi_sovereign_aegis",
                "ron_cryo_iaido", "ron_phantom_zanshin",
                "esp_phase_decoy_slash",
                "sin_sonic_crescendo", "sin_celestial_choir",
                "tec_prism_pirouette", "tec_tidal_veil",
                "hol_hardlight_bulwark", "cav_abyssal_crescent",
                "nuc_celestial_ascension", "nuc_antimatter_orbit",
                "leg_pal_solar_bastion", "leg_pal_seraph_ascension",
                "leg_orl_phantom_iaido", "leg_orl_rift_dominion",
                "leg_mus_sonic_snare", "leg_mus_rail_prism",
                "leg_beo_hex_nullifier", "leg_beo_void_verdict",
                "leg_rei_tidal_surge", "leg_rei_magma_ascent",
                "leg_mel_cryo_fracture", "leg_mel_gravity_crush",
                "leg_cld_sonic_climhazzard", "leg_cld_portal_finisher",
                "leg_gem_prism_harmony", "leg_gem_antimatter_twin",
                "leg_bal_tidal_grapeshot", "leg_bal_sky_broadside",
                GenesisRootsSkill.SkillId
            };
            for (int i = 0; i < m3b1Skills.Length; i++)
            {
                Assert.IsTrue(SkillVfxArchetypeCatalog.HasExplicitMapping(m3b1Skills[i]),
                    $"Skill '{m3b1Skills[i]}' deveria possuir mapeamento explícito em SkillVfxArchetypeCatalog.");
            }
            Assert.GreaterOrEqual(SkillVfxArchetypeCatalog.ExplicitMappedSkillCount, 299);

            // 3) Todos os 24/24 arquétipos são ativamente utilizados pelo elenco jogável
            var usedArchetypes = new HashSet<SkillVfxArchetype>();
            var ownerIds = new List<string>
            {
                ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                SpecialCosmicMageClassSystem.ClassId
            };
            foreach (var cls in AetherChroniclesCatalog.AllClasses) ownerIds.Add(cls.Id);
            foreach (var leg in AetherChroniclesCatalog.AllLegendaries) ownerIds.Add(leg.Id);
            foreach (var ownerId in ownerIds)
            {
                var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(null, ownerId, out _, out _);
                for (int i = 0; i < pool.Count; i++)
                    if (pool[i] != null && !string.IsNullOrWhiteSpace(pool[i].Id))
                        usedArchetypes.Add(SkillVfxArchetypeCatalog.ResolveForSkill(pool[i].Id));
            }
            foreach (SkillVfxArchetype arch in Enum.GetValues(typeof(SkillVfxArchetype)))
            {
                Assert.IsTrue(usedArchetypes.Contains(arch),
                    $"Arquétipo {arch} não está atribuído a nenhuma habilidade do elenco jogável!");
            }
        }

        [Test]
        public void BannedConeMeshGuard_AndScaleClamps_EnforceAntiTornadoPolicy()
        {
            Assert.IsTrue(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("vfx_vortex_funnel"));
            Assert.IsTrue(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("VortexFunnel"));
            Assert.IsTrue(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("GiantConeEffect"));
            Assert.IsTrue(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("InvertedConeMesh"));
            Assert.IsFalse(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("vfx_slash_arc"));
            Assert.IsFalse(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("vfx_ground_disc"));
            Assert.IsFalse(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned("vfx_chrono_rings"));
            Assert.IsFalse(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned(null));

            Assert.LessOrEqual(SkillVfxArchetypeCatalog.ClampEffectHeightMeters(SkillVfxArchetype.ToxicSporeCloud, 8.5f), 1.60f);
            Assert.LessOrEqual(SkillVfxArchetypeCatalog.ClampEffectHeightMeters(SkillVfxArchetype.SolarLanceBeam, 9.0f), 3.60f);
            Assert.LessOrEqual(SkillVfxArchetypeCatalog.ClampEffectRadiusMeters(SkillVfxArchetype.EntropyRiftPulse, 12.0f), 3.40f);
            Assert.LessOrEqual(SkillVfxArchetypeCatalog.ClampEffectAlpha(SkillVfxArchetype.ToxicSporeCloud, 1.0f), 0.44f);
            Assert.LessOrEqual(SkillVfxArchetypeCatalog.ClampEmissionPower(SkillVfxArchetype.OrbitalStrikeReticle, 9.5f), 3.0f);

            // Endurecimento contra NaN, +/-Infinity, negativos e enums fora de faixa em todos os 24 arquétipos
            Assert.IsNotNull(SkillVfxArchetypeCatalog.GetSpec((SkillVfxArchetype)(-1)));
            Assert.IsNotNull(SkillVfxArchetypeCatalog.GetSpec((SkillVfxArchetype)999));
            Assert.IsFalse(SkillVfxArchetypeCatalog.HasExplicitMapping(null));
            Assert.IsTrue(SkillVfxArchetypeCatalog.ValidateHotbarDiversity(null, out var nullReport));
            Assert.AreEqual(0, nullReport.Count);
            Assert.AreEqual(0, SkillVfxArchetypeCatalog.ResolveDistinctHotbarArchetypes(null).Count);

            float[] extremeInputs = { float.NaN, float.NegativeInfinity, float.PositiveInfinity, -100f, 0f, 500f };
            foreach (SkillVfxArchetype arch in Enum.GetValues(typeof(SkillVfxArchetype)))
            {
                for (int i = 0; i < extremeInputs.Length; i++)
                {
                    float v = extremeInputs[i];
                    float h = SkillVfxArchetypeCatalog.ClampEffectHeightMeters(arch, v);
                    float r = SkillVfxArchetypeCatalog.ClampEffectRadiusMeters(arch, v);
                    float a = SkillVfxArchetypeCatalog.ClampEffectAlpha(arch, v);
                    float e = SkillVfxArchetypeCatalog.ClampEmissionPower(arch, v);
                    Assert.IsFalse(float.IsNaN(h) || float.IsInfinity(h));
                    Assert.IsFalse(float.IsNaN(r) || float.IsInfinity(r));
                    Assert.IsFalse(float.IsNaN(a) || float.IsInfinity(a));
                    Assert.IsFalse(float.IsNaN(e) || float.IsInfinity(e));
                    Assert.LessOrEqual(h, SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters);
                    Assert.GreaterOrEqual(h, 0.05f);
                    Assert.LessOrEqual(r, SkillVfxArchetypeCatalog.StandardImpactMaxRadiusMeters);
                    Assert.GreaterOrEqual(r, 0.25f);
                    Assert.LessOrEqual(a, SkillVfxArchetypeCatalog.MaxSkillMeshAlpha);
                    Assert.GreaterOrEqual(a, 0f);
                    Assert.LessOrEqual(e, SkillVfxArchetypeCatalog.MaxControlledEmissionPower);
                    Assert.GreaterOrEqual(e, 0.25f);
                }
            }
        }

        [Test]
        public void ResolveDistinctHotbarArchetypes_GuaranteesUniqueness_ForMixedCustomHotbars()
        {
            var mixed = new[] { "alq_acid_flask", "arc_pois", "ter_spore_mist", "vaz_nevoa_venenosa", "esp_venom_blade" };
            var resolved = SkillVfxArchetypeCatalog.ResolveDistinctHotbarArchetypes(mixed);
            Assert.AreEqual(mixed.Length, resolved.Count);
            var unique = new HashSet<SkillVfxArchetype>(resolved.Values);
            Assert.AreEqual(mixed.Length, unique.Count, "Hotbar mista personalizada deve receber arquétipos distintos.");

            // Resolução de colisão em escala completa de 24 vias
            var synthetic24 = new string[SkillVfxArchetypeCatalog.ArchetypeCount];
            for (int i = 0; i < synthetic24.Length; i++)
                synthetic24[i] = "custom_poison_spore_" + i;
            var resolved24 = SkillVfxArchetypeCatalog.ResolveDistinctHotbarArchetypes(synthetic24);
            Assert.AreEqual(24, resolved24.Count);
            Assert.AreEqual(24, new HashSet<SkillVfxArchetype>(resolved24.Values).Count,
                "ResolveDistinctHotbarArchetypes deve resolver colisões até todos os 24 arquétipos distintos.");
        }

        [Test]
        public void All12Archetypes_BuildCleanlyInMagicArtEffectRunner_WithZeroFunnelAndHeightUnderLimit()
        {
            Vector3 caster = Vector3.zero;
            Vector3 target = new Vector3(0f, 0f, 3.0f);

            foreach (SkillVfxArchetype arch in Enum.GetValues(typeof(SkillVfxArchetype)))
            {
                var spec = SkillVfxArchetypeCatalog.GetSpec(arch);
                SkillVfxArchetypeCatalog.TryParseHexRgb(spec.PrimaryHex, out float r1, out float g1, out float b1);
                SkillVfxArchetypeCatalog.TryParseHexRgb(spec.SecondaryHex, out float r2, out float g2, out float b2);

                var go = new GameObject($"ArchetypeVfxTest_{arch}");
                try
                {
                    var runner = go.AddComponent<MagicArtEffectRunner>();
                    runner.BuildArchetypeSignature(arch, caster, target, new Color(r1, g1, b1, 1f), new Color(r2, g2, b2, 1f), 1.15f);
                    runner.TickForTests(0.15f);

                    Assert.IsFalse(runner.ContainsBannedFunnelMeshForTests(),
                        $"Arquétipo {arch} não pode conter malha banida VortexFunnel!");
                    Assert.LessOrEqual(runner.GetMaxPooledMeshVerticalExtentForTests(), SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters + 0.05f,
                        $"Arquétipo {arch} excedeu altura máxima permitida (3.6 m)!");
                    Assert.LessOrEqual(runner.GetMaxPooledMeshAlphaForTests(), SkillVfxArchetypeCatalog.MaxSkillMeshAlpha + 0.01f,
                        $"Arquétipo {arch} excedeu teto de alfa!");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void CloneVazioAndHighRiskSkills_AfterSanitize_HaveZeroVortexFunnelAndBoundedHeight()
        {
            var skillsToAudit = new[]
            {
                "skill_basic_strike",
                ClonePathCatalog.VazToqueEntropia,
                ClonePathCatalog.VazNevoaVenenosa,
                ClonePathCatalog.VazInvocarEspectro,
                ClonePathCatalog.VazBuracoNegro,
                ClonePathCatalog.VazColapsoApocalipse,
                "alq_nanosoro",
                "alq_acid_flask",
                "arc_pois",
                "ter_spore_mist",
                "lan_orbital_drop",
                "leg_orl_trinity_blade",
                "suc_rush"
            };

            Vector3 caster = Vector3.zero;
            Vector3 target = new Vector3(0f, 0f, 3.2f);

            foreach (var sid in skillsToAudit)
            {
                var spec = CharacterActionProfileCatalog.GetSkillChoreography(sid);
                Assert.IsNotNull(spec, $"Spec ausente para {sid}");
                var fx = AetherMagicArtEffect3DController.SpawnNow(spec, caster, target);
                try
                {
                    Assert.IsNotNull(fx, $"SpawnNow retornou null para {sid}");
                    var runner = fx.GetComponent<MagicArtEffectRunner>();
                    Assert.IsNotNull(runner);
                    runner.SanitizeAntiTornadoAndScaleLimits(sid);
                    runner.TickForTests(0.2f);

                    Assert.IsFalse(runner.ContainsBannedFunnelMeshForTests(),
                        $"Skill '{sid}' ainda continha malha banida VortexFunnel após sanitização!");
                    Assert.LessOrEqual(runner.GetMaxPooledMeshVerticalExtentForTests(), SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters + 0.05f,
                        $"Skill '{sid}' ultrapassou teto vertical de 3.6 m (foi {runner.GetMaxPooledMeshVerticalExtentForTests():0.00} m)!");
                }
                finally
                {
                    if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                }
            }
        }

        [Test]
        public void StatusVfx_PoisonBurnBerserkAndPressagio_UseZeroVortexFunnelMeshes_AndStayTranslucent()
        {
            var host = new GameObject("StatusAntiTornado_Host");
            try
            {
                var ctrl = host.AddComponent<AetherStatusVfx3DController>();
                var unit = new CombatUnitState { UnitId = "status_audit", Name = "Alvo", BaseMaxHp = 300, CurrentHp = 300 };
                var audited = new[] { StatusEffectType.Poison, StatusEffectType.Burn, StatusEffectType.Berserk, StatusEffectType.Pressagio };
                for (int i = 0; i < audited.Length; i++)
                    unit.Statuses.Add(new ActiveStatusEffect { Type = audited[i], RemainingSeconds = 15f });

                ctrl.BindUnit(unit);
                Assert.GreaterOrEqual(ctrl.ActiveVfxCount, audited.Length);

                Mesh banned = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.VortexFunnel);
                foreach (var mf in host.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    Assert.AreNotSame(banned, mf.sharedMesh, $"Status rig '{mf.name}' não pode usar VortexFunnel!");
                    Assert.IsFalse(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned(mf.sharedMesh.name),
                        $"Status rig '{mf.name}' usou malha banida '{mf.sharedMesh.name}'!");
                }

                foreach (var mr in host.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mpb = new MaterialPropertyBlock();
                    mr.GetPropertyBlock(mpb);
                    float a = mpb.GetFloat("_Alpha");
                    if (a > 0f)
                        Assert.LessOrEqual(a, SkillVfxArchetypeCatalog.MaxStatusAuraAlpha + 0.001f,
                            $"Status rig '{mr.name}' excedeu alfa translúcido máximo (0.25)!");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SkillWorldVfx_SpawnArchetypeImpact_And_SkillVfxLayers_ExecuteCleanlyForAll12Archetypes()
        {
            // 12 amostras legadas preservadas + 12 amostras canônicas dos novos arquétipos (incl. as 8 magias que desafiam a física)
            var sampleByArchetype = new (string skillId, SkillVfxArchetype expected)[]
            {
                ("skill_basic_strike", SkillVfxArchetype.CrescentSlashArc),
                (ClonePathCatalog.VazNevoaVenenosa, SkillVfxArchetype.ToxicSporeCloud),
                (ClonePathCatalog.VazToqueEntropia, SkillVfxArchetype.EntropyRiftPulse),
                (ClonePathCatalog.VazInvocarEspectro, SkillVfxArchetype.SpectralBladeFlurry),
                ("alq_nanosoro", SkillVfxArchetype.AlchemicalCapsuleBurst),
                ("lum_holy", SkillVfxArchetype.SolarLanceBeam),
                ("van_titan_slam", SkillVfxArchetype.SeismicGroundFissure),
                ("arc_thun", SkillVfxArchetype.PlasmaArcLightning),
                ("cro_slow", SkillVfxArchetype.ChronoAstrolabeRing),
                ("psi_confuse", SkillVfxArchetype.PsionicMindWave),
                ("lan_orbital_drop", SkillVfxArchetype.OrbitalStrikeReticle),
                ("lum_restore", SkillVfxArchetype.AetherSanctuaryBloom),
                ("cro_gravity_inversion", SkillVfxArchetype.GravityInversionDome),
                ("cav_singularity_fold", SkillVfxArchetype.EventHorizonVortex),
                ("esp_wormhole_ambush", SkillVfxArchetype.WormholePortalSlash),
                ("hol_prism_refraction", SkillVfxArchetype.RefractivePrismBeams),
                ("arc_antimatter_collapse", SkillVfxArchetype.AntimatterMicroStar),
                ("ter_zero_g_crystal_bloom", SkillVfxArchetype.CryoCrystalShatter),
                ("ter_magma_vent", SkillVfxArchetype.MagmaEruptionGeyser),
                ("ter_tidal", SkillVfxArchetype.TidalWaveCrest),
                ("psi_resonance_shatter", SkillVfxArchetype.SonicResonanceRings),
                ("van_aegis_fortress", SkillVfxArchetype.HexAegisBarrierWall),
                ("ora_chrono_rewind_strike", SkillVfxArchetype.PhantomAfterimageDash),
                ("anu_singularidade_soberana", SkillVfxArchetype.CelestialWingAscension)
            };

            // Verifica resolução limpa dos 18 shaders URP customizados (sem material nulo nem shader de erro/magenta)
            foreach (SkillVfxCustomShaderKind customKind in Enum.GetValues(typeof(SkillVfxCustomShaderKind)))
            {
                if (customKind == SkillVfxCustomShaderKind.None) continue;
                Assert.IsFalse(string.IsNullOrWhiteSpace(SkillWorldVfx.GetCustomShaderName(customKind)));
                Assert.IsFalse(string.IsNullOrWhiteSpace(SkillWorldVfx.GetCustomShaderResourcePath(customKind)));
                var mat = SkillWorldVfx.GetCachedCustomMaterial(customKind, VfxShaderKind.EnergyFresnel);
                Assert.IsNotNull(mat, $"GetCachedCustomMaterial({customKind}) não deve retornar null.");
                Assert.IsNotNull(mat.shader, $"Material de {customKind} precisa de shader válido.");
                Assert.IsFalse(mat.shader.name.Contains("Error"), $"Shader de erro detectado em {customKind}: {mat.shader.name}");
            }

            var exercisedNewMeshes = new HashSet<VfxMeshKind>();
            var exercisedArchetypes = new HashSet<SkillVfxArchetype>();
            Mesh bannedFunnel = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.VortexFunnel);

            foreach (var (sid, expected) in sampleByArchetype)
            {
                var arch = SkillWorldVfx.SpawnArchetypeImpact(sid, Vector3.zero, new Vector3(0f, 0.95f, 3f), 0f, Color.cyan, Color.white, 1.0f, 1.5f, 1.0f);
                Assert.AreEqual(expected, arch, $"SpawnArchetypeImpact deveria resolver {expected} para {sid}.");
                exercisedArchetypes.Add(arch);

                SkillVfxLayers.NoteSkillArchetype(sid, arch);
                Assert.AreEqual(expected, SkillVfxLayers.ArchetypeOf(sid));
                Assert.DoesNotThrow(() => SkillVfxLayers.PlayResidue(sid, new Vector3(0f, 0.95f, 3f), 0f, 1.5f, 1.0f));

                var activeMeshes = UnityEngine.Object.FindObjectsByType<SkillVfxArchetypeMesh>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int runningForArch = 0;
                for (int i = 0; i < activeMeshes.Length; i++)
                {
                    var drv = activeMeshes[i];
                    if (drv == null || !drv.IsRunning) continue;
                    runningForArch++;
                    Assert.AreNotEqual(VfxMeshKind.VortexFunnel, drv.ActiveMeshKind,
                        $"Archetype {arch} ({sid}) não pode usar VfxMeshKind.VortexFunnel!");
                    Assert.IsNotNull(drv.ActiveMesh, $"Driver 3D de {arch} precisa de malha ativa.");
                    if (bannedFunnel != null)
                        Assert.AreNotSame(bannedFunnel, drv.ActiveMesh, $"Driver 3D de {arch} não pode referenciar malha banida!");
                    Assert.IsFalse(SkillVfxArchetypeCatalog.IsConeOrTornadoMeshBanned(drv.ActiveMesh.name),
                        $"Malha banida '{drv.ActiveMesh.name}' em {arch}!");
                    Assert.IsNotNull(drv.ActiveMaterial, $"Driver 3D de {arch} precisa de material válido.");
                    Assert.IsFalse(drv.ActiveMaterial.shader != null && drv.ActiveMaterial.shader.name.Contains("Error"),
                        $"Material com Error shader em {arch}!");

                    float maxH = arch == SkillVfxArchetype.ToxicSporeCloud ? 1.60f : SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters;
                    float maxA = arch == SkillVfxArchetype.ToxicSporeCloud ? 0.44f : SkillVfxArchetypeCatalog.MaxSkillMeshAlpha;
                    Assert.LessOrEqual(drv.AppliedPeakHeightMeters, maxH + 0.01f,
                        $"Archetype {arch} excedeu altura máxima ({drv.AppliedPeakHeightMeters:0.00} m > {maxH:0.00} m).");
                    Assert.LessOrEqual(drv.AppliedPeakAlpha, maxA + 0.001f,
                        $"Archetype {arch} excedeu alfa máximo ({drv.AppliedPeakAlpha:0.00} > {maxA:0.00}).");
                    Assert.LessOrEqual(drv.AppliedEmissionPower, SkillVfxArchetypeCatalog.MaxControlledEmissionPower + 0.001f,
                        $"Archetype {arch} excedeu emissão máxima ({drv.AppliedEmissionPower:0.00} > 3.00).");

                    if ((int)drv.ActiveMeshKind >= 10)
                        exercisedNewMeshes.Add(drv.ActiveMeshKind);

                    // Avança o ciclo de vida até expiração e verifica devolução limpa ao pool (0 leaks)
                    drv.Tick(0.15f);
                    drv.Tick(2.0f);
                    Assert.IsFalse(drv.IsRunning, $"Driver 3D de {arch} deveria encerrar e devolver nó ao pool após expirar.");
                }
                Assert.GreaterOrEqual(runningForArch, 1, $"SpawnArchetypeImpact({sid} / {arch}) deve instanciar ao menos 1 malha 3D esculpida do pool.");

                // Libera qualquer decal/efeito ativo restante para validar limpeza sem leaks
                foreach (var p in UnityEngine.Object.FindObjectsByType<PooledVfx>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (p != null && !p.InPool) VfxPool.Release(p);
            }

            Assert.AreEqual(24, exercisedArchetypes.Count, "Todos os 24 arquétipos devem ser exercitados em SpawnArchetypeImpact.");
            for (int kind = 10; kind <= 21; kind++)
            {
                var mk = (VfxMeshKind)kind;
                Assert.IsTrue(exercisedNewMeshes.Contains(mk),
                    $"Nova malha esculpida 3D VfxMeshKind.{mk} ({kind}) precisa ser exercitada nos 24 arquétipos!");
            }
        }

        [Test]
        public void BasePartialEffects_ElementalRealMagic_MagicBurst_AndMonkKnockback_SanitizeToZeroFunnelAndBoundedHeight()
        {
            Vector3 caster = new Vector3(0f, 5f, 0f);
            Vector3 target = new Vector3(0f, 5f, 3.2f);

            var effects = new List<GameObject>
            {
                AetherMagicArtEffect3DController.PlayElementalRealMagicEffect(ElementalMagicSchool.Fire, caster, target),
                AetherMagicArtEffect3DController.PlayElementalRealMagicEffect(ElementalMagicSchool.Poison, caster, target),
                AetherMagicArtEffect3DController.PlayElementalRealMagicEffect(ElementalMagicSchool.Lightning, caster, target),
                AetherMagicArtEffect3DController.PlayMagicBurstEffect(target, ElementType.Lightning, isWaterLightningSynergy: true),
                AetherMagicArtEffect3DController.PlayCriticalKnockbackEffect(target, Vector3.forward, isMonk: true)
            };

            try
            {
                foreach (var fx in effects)
                {
                    Assert.IsNotNull(fx);
                    var runner = fx.GetComponent<MagicArtEffectRunner>();
                    Assert.IsNotNull(runner);
                    runner.SanitizeAntiTornadoAndScaleLimits();
                    runner.TickForTests(0.18f);

                    Assert.IsFalse(runner.ContainsBannedFunnelMeshForTests(),
                        $"{fx.name}: malha banida VortexFunnel deveria ter sido substituída!");
                    Assert.IsFalse(runner.ContainsFunnelHelixForTests(),
                        $"{fx.name}: hélice LineRenderer em formato de funil (RadiusTop > RadiusBottom) deveria ter sido neutralizada!");
                    Assert.LessOrEqual(runner.GetMaxPooledMeshVerticalExtentForTests(), SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters + 0.05f,
                        $"{fx.name}: extensão vertical real no mundo (incluindo BeamTube vertical) excedeu 3.6 m!");
                    Assert.LessOrEqual(runner.GetMaxHelixHeightForTests(), SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters + 0.05f,
                        $"{fx.name}: altura de _helices excedeu 3.6 m!");
                }
            }
            finally
            {
                foreach (var fx in effects)
                    if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
            }
        }

        [Test]
        public void Sanitizer_PreservesVerticalScaleOfZUpRingsAndSlashArcs_WithoutFlattening()
        {
            Vector3 caster = Vector3.zero;
            Vector3 target = new Vector3(0f, 0f, 3.0f);

            var chronoGo = new GameObject("ArchetypeVfxTest_NoFlatten_Chrono");
            var slashGo = new GameObject("ArchetypeVfxTest_NoFlatten_Slash");
            try
            {
                var chronoRunner = chronoGo.AddComponent<MagicArtEffectRunner>();
                chronoRunner.BuildArchetypeSignature(SkillVfxArchetype.ChronoAstrolabeRing, caster, target, Color.cyan, Color.yellow, 1.0f);
                if (chronoRunner.TryGetPooledMeshMidScaleForTests("chrono_rings", out var chronoScale))
                    Assert.GreaterOrEqual(chronoScale.y, 1.0f, $"ChronoRings não deve ser achatado pelo sanitizador (scale.y={chronoScale.y:0.00}).");

                var slashRunner = slashGo.AddComponent<MagicArtEffectRunner>();
                slashRunner.BuildArchetypeSignature(SkillVfxArchetype.CrescentSlashArc, caster, target, Color.white, Color.yellow, 1.0f);
                if (slashRunner.TryGetPooledMeshMidScaleForTests("slash_arc", out var slashScale))
                    Assert.GreaterOrEqual(slashScale.y, 1.0f, $"SlashArc não deve ser achatado pelo sanitizador (scale.y={slashScale.y:0.00}).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(chronoGo);
                UnityEngine.Object.DestroyImmediate(slashGo);
            }
        }

        [Test]
        public void EnergyRibbonShader_ResolvesCleanly_ExposesMpbProperties_AndBindsAtRuntime()
        {
            var shader = SkillWorldVfx.EnergyRibbonShader();
            Assert.IsNotNull(shader, "EnergyRibbonShader deve resolver o shader ou fallback válido.");
            Assert.IsFalse(shader.name.Contains("Error"), $"Shader com erro de compilação: {shader.name}");

            var mat = SkillWorldVfx.EnergyRibbonMaterial();
            Assert.IsNotNull(mat);
            if (mat.shader != null && mat.shader.name == SkillWorldVfx.EnergyRibbonShaderName)
            {
                Assert.IsTrue(mat.HasProperty("_Color"), "VFX_SkillEnergyRibbon precisa expor _Color para MPB padrão.");
                Assert.IsTrue(mat.HasProperty("_RimColor"), "VFX_SkillEnergyRibbon precisa expor _RimColor.");
                Assert.IsTrue(mat.HasProperty("_CoreColor"), "VFX_SkillEnergyRibbon precisa expor _CoreColor.");
                Assert.IsTrue(mat.HasProperty("_Alpha"), "VFX_SkillEnergyRibbon precisa expor _Alpha.");
                Assert.IsTrue(mat.HasProperty("_MaxOpacity"), "VFX_SkillEnergyRibbon precisa expor _MaxOpacity.");
                Assert.IsTrue(mat.HasProperty("_VerticalFade"), "VFX_SkillEnergyRibbon precisa expor _VerticalFade.");

                var go = new GameObject("ArchetypeVfxTest_EnergyRibbonBind");
                try
                {
                    var runner = go.AddComponent<MagicArtEffectRunner>();
                    runner.BuildArchetypeSignature(SkillVfxArchetype.AetherSanctuaryBloom, Vector3.zero, new Vector3(0f, 0f, 2.5f), Color.green, Color.yellow, 1.0f);
                    if (VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.RibbonSpiral) != null)
                        Assert.IsTrue(runner.UsesEnergyRibbonShaderForTests(),
                            "AddTranslucentRibbonCoil / AetherSanctuaryBloom deve ativar PlanetDiscover/VFX/SkillEnergyRibbon em runtime.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }
}
