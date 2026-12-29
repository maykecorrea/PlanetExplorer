using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes pure-Core EditMode (compatíveis com <c>run_core_editmode.py</c> e Unity EditMode)
    /// validando a revisão completa do Núcleo Quântico / Propulsão da Nave-Mãe:
    /// - Eliminação de rótulos isolados "ECO"/"Eco" em favor de "ECONÔMICO"/"ECONOMICAL";
    /// - Resumos localizados e concisos de acesso do Escudo Planetário (Tiers 0..5);
    /// - Snapshots Antes/Depois (<see cref="MotherShipEngineControlSystem.BuildUpgradeComparison"/>) para todos os 4 subsistemas;
    /// - Contratos de higiene de código, especificidade USS, ausência de ícones Unicode proibidos e presença dos 6 novos PNGs.
    /// </summary>
    [TestFixture]
    public sealed class MotherShipReactorOverhaulTests
    {
        private static readonly Regex StandaloneEcoCoreRegex = new Regex(
            @"(?i)(?<![A-Za-zÀ-ÿ])eco(?![A-Za-zÀ-ÿ])",
            RegexOptions.Compiled);

        private static readonly Regex StandaloneEcoLiteralRegex = new Regex(
            @"(?i)(?<![A-Za-zÀ-ÿ0-9_\-/])eco(?![A-Za-zÀ-ÿ0-9_\-])",
            RegexOptions.Compiled);

        private static readonly Regex HexEscapeRegex = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

        private static readonly Regex ValidGuidRegex = new Regex(
            @"^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        // =========================================================================
        // 1. ZERO "ECO" / "Eco" ISOLADO NOS RÓTULOS E STATUS DO NÚCLEO
        // =========================================================================

        [Test]
        public void DriveModesAndOperationalStatus_ContainZeroStandaloneEco()
        {
            foreach (MotherShipDriveMode mode in Enum.GetValues(typeof(MotherShipDriveMode)))
            {
                AssertNoStandaloneEco(MotherShipEngineControlSystem.GetDriveModeNamePt(mode), $"GetDriveModeNamePt({mode})");
                AssertNoStandaloneEco(MotherShipEngineControlSystem.GetDriveModeNameEn(mode), $"GetDriveModeNameEn({mode})");
                AssertNoStandaloneEco(MotherShipEngineControlSystem.GetDriveModeSummaryPt(mode), $"GetDriveModeSummaryPt({mode})");
                AssertNoStandaloneEco(MotherShipEngineControlSystem.GetDriveModeSummaryEn(mode), $"GetDriveModeSummaryEn({mode})");
            }

            foreach (ReactorOperationalState state in Enum.GetValues(typeof(ReactorOperationalState)))
            {
                AssertNoStandaloneEco(MotherShipEngineControlSystem.GetOperationalStatusTextPt(state), $"GetOperationalStatusTextPt({state})");
                AssertNoStandaloneEco(MotherShipEngineControlSystem.GetOperationalStatusTextEn(state), $"GetOperationalStatusTextEn({state})");
            }
        }

        // =========================================================================
        // 2. NOME LOCALIZADO EXATO PARA MotherShipDriveMode.Eco
        // =========================================================================

        [Test]
        public void DriveModeEco_ReturnsLocalizedEconomicalNames()
        {
            Assert.AreEqual("ECONÔMICO", MotherShipEngineControlSystem.GetDriveModeNamePt(MotherShipDriveMode.Eco));
            Assert.AreEqual("ECONOMICAL", MotherShipEngineControlSystem.GetDriveModeNameEn(MotherShipDriveMode.Eco));

            foreach (MotherShipDriveMode mode in Enum.GetValues(typeof(MotherShipDriveMode)))
            {
                string pt = MotherShipEngineControlSystem.GetDriveModeNamePt(mode);
                string en = MotherShipEngineControlSystem.GetDriveModeNameEn(mode);
                Assert.IsFalse(string.IsNullOrWhiteSpace(pt), $"Nome PT vazio para modo {mode}.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(en), $"Nome EN vazio para modo {mode}.");
                Assert.AreNotEqual(pt, en, $"Modo {mode} deve diferenciar PT e EN.");
            }
        }

        // =========================================================================
        // 3. RESUMOS DE ACESSO DO ESCUDO PLANETÁRIO (TIERS 0..5)
        // =========================================================================

        [Test]
        public void GetShieldAccessSummary_ReturnsCrispLocalizedTextForTiers0To5()
        {
            for (int tier = 0; tier <= 5; tier++)
            {
                string pt = MotherShipEngineControlSystem.GetShieldAccessSummaryPt(tier);
                string en = MotherShipEngineControlSystem.GetShieldAccessSummaryEn(tier);

                Assert.IsFalse(string.IsNullOrWhiteSpace(pt), $"Resumo PT vazio para tier {tier}.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(en), $"Resumo EN vazio para tier {tier}.");
                Assert.LessOrEqual(pt.Length, 40, $"Resumo PT longo demais para tier {tier}: '{pt}'.");
                Assert.LessOrEqual(en.Length, 40, $"Resumo EN longo demais para tier {tier}: '{en}'.");
                Assert.AreNotEqual(pt, en, $"Resumo PT e EN devem ser distintos para tier {tier}.");
                AssertNoStandaloneEco(pt, $"GetShieldAccessSummaryPt({tier})");
                AssertNoStandaloneEco(en, $"GetShieldAccessSummaryEn({tier})");
            }

            StringAssert.Contains("T0", MotherShipEngineControlSystem.GetShieldAccessSummaryPt(0));
            StringAssert.Contains("T0", MotherShipEngineControlSystem.GetShieldAccessSummaryEn(0));
            StringAssert.Contains("T1", MotherShipEngineControlSystem.GetShieldAccessSummaryPt(1));
            StringAssert.Contains("T1", MotherShipEngineControlSystem.GetShieldAccessSummaryEn(1));
            for (int tier = 2; tier <= 5; tier++)
            {
                StringAssert.Contains("T2", MotherShipEngineControlSystem.GetShieldAccessSummaryPt(tier));
                StringAssert.Contains("T2", MotherShipEngineControlSystem.GetShieldAccessSummaryEn(tier));
            }
        }

        // =========================================================================
        // 4. SNAPSHOT ANTES/DEPOIS (BuildUpgradeComparison) PARA TODOS OS 4 SUBSISTEMAS
        // =========================================================================

        [Test]
        public void BuildUpgradeComparison_ReturnsAccurateStatsForAllFourSubsystems()
        {
            var ship = new StarshipState { Fuel = 12, MaxFuel = 20 };
            var upgrades = new BaseUpgradeManager();
            MotherShipEngineControlSystem.EnsureConfig(ship);

            // Validação estrutural + ausência de "ECO" + null-safety em todos os 4 valores do enum.
            var seen = new HashSet<ShipSubsystemType>();
            foreach (ShipSubsystemType subsystem in Enum.GetValues(typeof(ShipSubsystemType)))
            {
                seen.Add(subsystem);
                int fromLv = subsystem == ShipSubsystemType.PlanetaryShield ? 0 : 1;
                int toLv = fromLv + 1;

                var snap = MotherShipEngineControlSystem.BuildUpgradeComparison(ship, upgrades, subsystem, fromLv, toLv);
                AssertValidComparisonSnapshot(snap, subsystem, fromLv, toLv, expectChangedStats: true);

                var nullSnap = MotherShipEngineControlSystem.BuildUpgradeComparison(null, null, subsystem, fromLv, toLv);
                AssertValidComparisonSnapshot(nullSnap, subsystem, fromLv, toLv, expectChangedStats: true);

                var sameLevelSnap = MotherShipEngineControlSystem.BuildUpgradeComparison(ship, upgrades, subsystem, toLv, toLv);
                AssertValidComparisonSnapshot(sameLevelSnap, subsystem, toLv, toLv, expectChangedStats: false);
            }

            Assert.AreEqual(4, seen.Count, "Esperados exatamente 4 subsistemas em ShipSubsystemType.");

            // WarpDrive: Nv. 1 -> 2 eleva Tier e alcance em anos-luz + velocidade de dobra.
            var warp = MotherShipEngineControlSystem.BuildUpgradeComparison(ship, upgrades, ShipSubsystemType.WarpDrive, 1, 2);
            StringAssert.Contains("Tier 1", warp.BeforeLine1Pt);
            StringAssert.Contains("Tier 2", warp.AfterLine1Pt);
            StringAssert.Contains("Tier 1", warp.BeforeLine1En);
            StringAssert.Contains("Tier 2", warp.AfterLine1En);
            StringAssert.StartsWith("+", warp.DeltaHeadlinePt);
            StringAssert.StartsWith("+", warp.DeltaHeadlineEn);
            Assert.AreNotEqual(warp.BeforeLine2Pt, warp.AfterLine2Pt);
            Assert.AreNotEqual(warp.BeforeLine2En, warp.AfterLine2En);

            // FuelTank: mesmo pós-upgrade (ship.MaxFuel já em 30), deve exibir 20 -> 30 usando GetMaxFuelForTankLevel.
            ship.EngineConfig.FuelTankLevel = 2;
            ship.MaxFuel = MotherShipEngineControlSystem.GetMaxFuelForTankLevel(2);
            var tank = MotherShipEngineControlSystem.BuildUpgradeComparison(ship, upgrades, ShipSubsystemType.FuelTank, 1, 2);
            StringAssert.Contains("20", tank.BeforeLine1Pt);
            StringAssert.Contains("30", tank.AfterLine1Pt);
            StringAssert.Contains("20", tank.BeforeLine1En);
            StringAssert.Contains("30", tank.AfterLine1En);
            StringAssert.Contains("+10", tank.DeltaHeadlinePt);
            StringAssert.Contains("+10", tank.DeltaHeadlineEn);
            Assert.AreNotEqual(tank.BeforeLine2Pt, tank.AfterLine2Pt);
            Assert.AreNotEqual(tank.BeforeLine2En, tank.AfterLine2En);

            // ReactorStabilizer: reduz temperatura (K) e consumo, aumenta recarga.
            var stab = MotherShipEngineControlSystem.BuildUpgradeComparison(ship, upgrades, ShipSubsystemType.ReactorStabilizer, 1, 2);
            int beforeK = ParseKelvin(stab.BeforeLine1Pt);
            int afterK = ParseKelvin(stab.AfterLine1Pt);
            Assert.Greater(beforeK, afterK, "Estabilizador Nv. 1 -> 2 deve reduzir a temperatura do núcleo.");
            Assert.AreEqual(beforeK, ParseKelvin(stab.BeforeLine1En));
            Assert.AreEqual(afterK, ParseKelvin(stab.AfterLine1En));
            Assert.AreNotEqual(stab.BeforeLine2Pt, stab.AfterLine2Pt);
            Assert.AreNotEqual(stab.BeforeLine2En, stab.AfterLine2En);
            StringAssert.Contains($"-{beforeK - afterK}K", stab.DeltaHeadlinePt);
            StringAssert.Contains($"-{beforeK - afterK}K", stab.DeltaHeadlineEn);

            // PlanetaryShield: Nv. 0 -> 1 desbloqueia Tier 1; Nv. 2 -> 3 desbloqueia Tier 2.
            var shield1 = MotherShipEngineControlSystem.BuildUpgradeComparison(ship, upgrades, ShipSubsystemType.PlanetaryShield, 0, 1);
            StringAssert.Contains("Tier 0", shield1.BeforeLine1Pt);
            StringAssert.Contains("Tier 1", shield1.AfterLine1Pt);
            Assert.AreEqual(MotherShipEngineControlSystem.GetShieldAccessSummaryPt(0), shield1.BeforeLine2Pt);
            Assert.AreEqual(MotherShipEngineControlSystem.GetShieldAccessSummaryPt(1), shield1.AfterLine2Pt);
            Assert.AreEqual(MotherShipEngineControlSystem.GetShieldAccessSummaryEn(0), shield1.BeforeLine2En);
            Assert.AreEqual(MotherShipEngineControlSystem.GetShieldAccessSummaryEn(1), shield1.AfterLine2En);
            StringAssert.Contains("TIER 1", shield1.DeltaHeadlinePt);
            StringAssert.Contains("TIER 1", shield1.DeltaHeadlineEn);

            var shield2 = MotherShipEngineControlSystem.BuildUpgradeComparison(ship, upgrades, ShipSubsystemType.PlanetaryShield, 2, 3);
            StringAssert.Contains("Tier 1", shield2.BeforeLine1Pt);
            StringAssert.Contains("Tier 2", shield2.AfterLine1Pt);
            StringAssert.Contains("TIER 2", shield2.DeltaHeadlinePt);
            StringAssert.Contains("TIER 2", shield2.DeltaHeadlineEn);
        }

        // =========================================================================
        // 5. HIGIENE DE CÓDIGO, CONTRATOS, USS, UNICODE & ASSETS PNG
        // =========================================================================

        [Test]
        public void ReactorUiSources_ContainZeroStandaloneEcoStringLiterals()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] targetFiles =
            {
                "Scripts/Presentation/UI/MotherShipQuantumAndCommsModal.cs",
                "Scripts/Presentation/MotherShipInteriorRuntimeController.cs",
                "Scripts/Presentation/UI/MotherShipPropulsionTutorialOverlay.cs",
                "Scripts/Presentation/UI/PlanetaryConquest/PlanetaryConquestBriefingModalView.cs"
            };

            var violations = new List<string>();
            foreach (string rel in targetFiles)
            {
                string full = Path.Combine(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Arquivo esperado não encontrado: {rel}");
                string src = File.ReadAllText(full);

                foreach (var lit in ExtractCSharpStringLiterals(src))
                {
                    if (StandaloneEcoLiteralRegex.IsMatch(lit.Value))
                    {
                        violations.Add($"{Path.GetFileName(rel)}:{lit.Line} \"{lit.Value}\"");
                    }
                }
            }

            Assert.IsEmpty(violations,
                "Encontrados literais de UI contendo 'ECO'/'Eco' isolado (use 'ECONÔMICO'/'ECONOMICAL'):\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void MotherShipQuantumAndCommsModal_RemovesFooterAndOrbitCard_PreservesContracts()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string modalPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "MotherShipQuantumAndCommsModal.cs");
            Assert.IsTrue(File.Exists(modalPath), $"Modal não encontrado: {modalPath}");

            string raw = File.ReadAllText(modalPath);
            string codeOnly = StripCSharpComments(raw);

            // Removidos permanentemente
            Assert.IsFalse(codeOnly.Contains("BuildFooter("),
                "Rodapé antigo BuildFooter() deve permanecer removido.");
            Assert.IsFalse(Regex.IsMatch(codeOnly, @"\borbitCard\b"),
                "Cartão inferior esquerdo orbitCard deve permanecer removido.");

            // Contratos preservados
            string[] requiredSymbols =
            {
                "RepairFlagshipStructuralDamage",
                "RepairEntireFleetInHangar",
                "TryEmergencyWarpRecovery",
                "LocalizationCatalog.T(",
                "ReactorCorePainter2D",
                "ReactorPlasmaFuelGauge",
                "ReactorHoloFuelLabel",
                "ReactorHoloModePill",
                "ship_ouros_emblem"
            };
            foreach (string token in requiredSymbols)
            {
                Assert.IsTrue(raw.Contains(token),
                    $"Contrato obrigatório ausente em MotherShipQuantumAndCommsModal.cs: {token}");
            }

            // CalVal_Thrusters pode ser literal ou construído dinamicamente via BuildChannelRow("Thrusters", ...) + $"CalVal_{key}"
            bool hasCalValThrusters = raw.Contains("CalVal_Thrusters")
                || (codeOnly.Contains("BuildChannelRow(\"Thrusters\"") && codeOnly.Contains("name = $\"CalVal_{key}\""));
            Assert.IsTrue(hasCalValThrusters,
                "Contrato obrigatório ausente em MotherShipQuantumAndCommsModal.cs: CalVal_Thrusters (literal ou via BuildChannelRow(\"Thrusters\", ...) + $\"CalVal_{key}\").");

            // Integrações da nova revisão
            Assert.IsTrue(codeOnly.Contains("MotherShipPropulsionTutorialOverlay"),
                "Modal deve integrar o tutorial obrigatório MotherShipPropulsionTutorialOverlay.");
            Assert.IsTrue(codeOnly.Contains("HasSeenMotherShipPropulsionTutorial"),
                "Modal deve persistir/ler GameSettingsManager.HasSeenMotherShipPropulsionTutorial.");
            Assert.IsTrue(codeOnly.Contains("TryRequestClose("),
                "Modal deve expor TryRequestClose() para respeitar o tutorial obrigatório no ESC.");
            Assert.IsTrue(codeOnly.Contains("BuildUpgradeComparison("),
                "Modal deve usar MotherShipEngineControlSystem.BuildUpgradeComparison.");
            Assert.IsTrue(codeOnly.Contains("GetShieldAccessSummaryEn("),
                "Modal deve usar GetShieldAccessSummaryEn no idioma inglês.");
        }

        [Test]
        public void MotherShipQuantumAndCommsModal_UsesDramaticSpinSpeeds_AndRemovesOldHexagon()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string modalPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "MotherShipQuantumAndCommsModal.cs");
            Assert.IsTrue(File.Exists(modalPath), $"Modal não encontrado: {modalPath}");

            string codeOnly = StripCSharpComments(File.ReadAllText(modalPath));

            float ecoSpeed = ExtractFloatConstant(codeOnly, "EcoInnerSpinDegPerSec");
            float balancedSpeed = ExtractFloatConstant(codeOnly, "BalancedInnerSpinDegPerSec");
            float overdriveSpeed = ExtractFloatConstant(codeOnly, "OverdriveInnerSpinDegPerSec");

            Assert.Greater(ecoSpeed, 0f, "EcoInnerSpinDegPerSec deve ser positivo.");
            Assert.GreaterOrEqual(balancedSpeed / ecoSpeed, 3.0f,
                $"Separação entre Equilibrado ({balancedSpeed}) e Econômico ({ecoSpeed}) deve ser >= 3x.");
            Assert.GreaterOrEqual(overdriveSpeed / balancedSpeed, 3.0f,
                $"Separação entre Sobrecarga ({overdriveSpeed}) e Equilibrado ({balancedSpeed}) deve ser >= 3x.");

            // Antigo hexágono/triângulo em Painter2D removido
            Assert.IsFalse(Regex.IsMatch(codeOnly, @"DrawPolygon\s*\([^;]*,\s*6\s*,"),
                "O antigo hexágono DrawPolygon(..., 6, ...) deve permanecer removido.");
            Assert.IsFalse(Regex.IsMatch(codeOnly, @"\bDrawPolygon\s*\("),
                "A rotina antiga DrawPolygon deve permanecer removida do renderizador do núcleo.");
        }

        [Test]
        public void MotherShipReactorControlUss_ScopesCriticalSelectorsUnderBackdrop()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string ussPath = Path.Combine(assetsRoot, "Resources", "UI", "MotherShipReactorControl.uss");
            Assert.IsTrue(File.Exists(ussPath), $"USS não encontrado: {ussPath}");

            string ussNoComments = StripBlockComments(File.ReadAllText(ussPath));
            var selectorBlocks = ExtractUssSelectors(ussNoComments);
            Assert.IsNotEmpty(selectorBlocks, "Nenhum seletor USS encontrado em MotherShipReactorControl.uss.");

            string[] requiredScopedTokens =
            {
                ".pd-rc-pip--filled-thrust",
                ".pd-rc-pip--filled-eff",
                ".pd-rc-pip--filled-cool",
                ".pd-rc-mode-card",
                ".pd-rc-upg-stat-row"
            };

            var foundCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string token in requiredScopedTokens)
                foundCounts[token] = 0;

            var unscoped = new List<string>();
            foreach (string selector in selectorBlocks)
            {
                string trimmed = selector.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("@", StringComparison.Ordinal))
                    continue;

                bool isRootBackdrop = trimmed == ".pd-rc-backdrop"
                    || trimmed.StartsWith(".pd-rc-backdrop:", StringComparison.Ordinal)
                    || trimmed.StartsWith(".pd-rc-backdrop.", StringComparison.Ordinal);
                bool isScopedUnderBackdrop = isRootBackdrop
                    || trimmed.StartsWith(".pd-rc-backdrop ", StringComparison.Ordinal)
                    || trimmed.StartsWith(".pd-root .pd-rc-backdrop", StringComparison.Ordinal);

                if (!isScopedUnderBackdrop)
                    unscoped.Add(trimmed);

                foreach (string token in requiredScopedTokens)
                {
                    if (ContainsCssClassToken(trimmed, token))
                    {
                        Assert.IsTrue(isScopedUnderBackdrop,
                            $"Seletor crítico '{trimmed}' precisa estar escopado sob '.pd-rc-backdrop' para vencer '.pd-root Button'/'.pd-root Label'.");
                        foundCounts[token]++;
                    }
                }
            }

            foreach (string token in requiredScopedTokens)
                Assert.Greater(foundCounts[token], 0, $"Seletor obrigatório ausente em MotherShipReactorControl.uss: {token}");

            Assert.IsEmpty(unscoped,
                "Encontrados seletores USS sem escopo sob '.pd-rc-backdrop':\n" + string.Join("\n", unscoped));

            // Propriedades não suportadas pelo Unity UI Toolkit
            StringAssert.DoesNotContain("linear-gradient", ussNoComments);
            StringAssert.DoesNotContain("radial-gradient", ussNoComments);
            StringAssert.DoesNotContain("box-shadow", ussNoComments);
        }

        [Test]
        public void ReactorOverhaulFiles_ContainZeroForbiddenUnicodeIconsOrEmojis()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] csFiles =
            {
                "Scripts/Core/Cosmos/MotherShipEngineControlSystem.cs",
                "Scripts/Presentation/GameSettingsManager.cs",
                "Scripts/Presentation/MotherShipInteriorRuntimeController.cs",
                "Scripts/Presentation/UI/MotherShipQuantumAndCommsModal.cs",
                "Scripts/Presentation/UI/MotherShipPropulsionTutorialOverlay.cs",
                "Scripts/Presentation/UI/PlanetaryConquest/PlanetaryConquestBriefingModalView.cs"
            };
            string[] ussFiles =
            {
                "Resources/UI/MotherShipReactorControl.uss",
                "Resources/UI/MotherShipPropulsionTutorial.uss"
            };

            var violations = new List<string>();

            foreach (string rel in csFiles)
            {
                string full = Path.Combine(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Arquivo .cs não encontrado: {rel}");
                string src = File.ReadAllText(full);

                foreach (var lit in ExtractCSharpStringLiterals(src))
                {
                    int badCp = FindForbiddenCodePoint(lit.Value);
                    if (badCp >= 0)
                        violations.Add($"{Path.GetFileName(rel)}:{lit.Line} U+{badCp:X4}");
                }

                string codeOnly = StripCSharpComments(src);
                string[] lines = codeOnly.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (Match m in HexEscapeRegex.Matches(lines[i]))
                    {
                        string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                        int cp = Convert.ToInt32(hex, 16);
                        if (IsForbiddenIconCodePoint(cp))
                            violations.Add($"{Path.GetFileName(rel)}:{i + 1} escape U+{cp:X4}");
                    }
                }
            }

            foreach (string rel in ussFiles)
            {
                string full = Path.Combine(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Arquivo .uss não encontrado: {rel}");
                string stripped = StripBlockComments(File.ReadAllText(full));
                string[] lines = stripped.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    int badCp = FindForbiddenCodePoint(lines[i]);
                    if (badCp >= 0)
                        violations.Add($"{Path.GetFileName(rel)}:{i + 1} U+{badCp:X4}");
                }
            }

            Assert.IsEmpty(violations,
                "Encontrados emojis/glifos-ícone Unicode proibidos nos arquivos da revisão do Reator:\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void MotherShipReactorAssets_AllSixNewPngsAndMetasExistAndAreValid()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string dir = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "MotherShipReactor");
            Assert.IsTrue(Directory.Exists(dir), $"Pasta de texturas do Reator ausente: {dir}");

            string[] requiredPngs =
            {
                "anu_orb_halo_soft.png",
                "anu_orb_ring_outer.png",
                "anu_orb_ring_inner.png",
                "anu_orb_core_glow.png",
                "anu_upgrade_crest_glow.png",
                "icon_reactor_help.png"
            };

            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in requiredPngs)
            {
                string pngPath = Path.Combine(dir, name);
                string metaPath = pngPath + ".meta";

                Assert.IsTrue(File.Exists(pngPath), $"PNG obrigatório ausente: MotherShipReactor/{name}");
                Assert.IsTrue(File.Exists(metaPath), $"Meta obrigatório ausente: MotherShipReactor/{name}.meta");

                var fi = new FileInfo(pngPath);
                Assert.Greater(fi.Length, 1024, $"PNG suspeitamente pequeno ({fi.Length} bytes): {name}");

                byte[] header = new byte[PngSignature.Length];
                using (var fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(PngSignature.Length, read, $"Cabeçalho PNG truncado: {name}");
                }
                CollectionAssert.AreEqual(PngSignature, header, $"Assinatura PNG inválida: {name}");

                string meta = File.ReadAllText(metaPath);
                Match guidMatch = ValidGuidRegex.Match(meta);
                Assert.IsTrue(guidMatch.Success, $"GUID inválido ou ausente em {name}.meta");
                Assert.IsTrue(seenGuids.Add(guidMatch.Groups[1].Value), $"GUID duplicado em {name}.meta: {guidMatch.Groups[1].Value}");
                StringAssert.Contains("textureType: 8", meta, $"Textura de UI deve ser Sprite (textureType: 8): {name}.meta");
            }
        }

        // =========================================================================
        // HELPERS PUROS
        // =========================================================================

        private static void AssertValidComparisonSnapshot(
            SubsystemUpgradeComparisonSnapshot snap,
            ShipSubsystemType expectedSubsystem,
            int expectedFromLv,
            int expectedToLv,
            bool expectChangedStats)
        {
            Assert.IsNotNull(snap, $"Snapshot nulo para {expectedSubsystem}.");
            Assert.AreEqual(expectedSubsystem, snap.Subsystem);
            Assert.AreEqual(expectedFromLv, snap.FromTier);
            Assert.AreEqual(expectedToLv, snap.ToTier);

            var fields = new[]
            {
                ("TitlePt", snap.TitlePt),
                ("TitleEn", snap.TitleEn),
                ("BeforeLine1Pt", snap.BeforeLine1Pt),
                ("AfterLine1Pt", snap.AfterLine1Pt),
                ("BeforeLine1En", snap.BeforeLine1En),
                ("AfterLine1En", snap.AfterLine1En),
                ("BeforeLine2Pt", snap.BeforeLine2Pt),
                ("AfterLine2Pt", snap.AfterLine2Pt),
                ("BeforeLine2En", snap.BeforeLine2En),
                ("AfterLine2En", snap.AfterLine2En),
                ("DeltaHeadlinePt", snap.DeltaHeadlinePt),
                ("DeltaHeadlineEn", snap.DeltaHeadlineEn)
            };

            foreach (var (fieldName, value) in fields)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"{expectedSubsystem}.{fieldName} está vazio.");
                AssertNoStandaloneEco(value, $"{expectedSubsystem}.{fieldName}");
            }

            Assert.AreNotEqual(snap.TitlePt, snap.TitleEn, $"{expectedSubsystem} deve localizar título PT vs EN.");
            if (expectChangedStats)
            {
                Assert.AreNotEqual(snap.BeforeLine1Pt, snap.AfterLine1Pt, $"{expectedSubsystem} deve evoluir Line1 PT.");
                Assert.AreNotEqual(snap.BeforeLine1En, snap.AfterLine1En, $"{expectedSubsystem} deve evoluir Line1 EN.");
            }
        }

        private static void AssertNoStandaloneEco(string text, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text), $"Texto vazio em {context}.");
            Assert.IsFalse(StandaloneEcoCoreRegex.IsMatch(text),
                $"Texto isolado 'ECO'/'Eco' encontrado em {context}: '{text}'.");
        }

        private static int ParseKelvin(string text)
        {
            Match m = Regex.Match(text, @"(\d+)K\b");
            Assert.IsTrue(m.Success, $"Valor Kelvin não encontrado em '{text}'.");
            return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static float ExtractFloatConstant(string code, string constName)
        {
            Match m = Regex.Match(code, @"\b" + Regex.Escape(constName) + @"\s*=\s*(-?\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(m.Success, $"Constante numérica '{constName}' não encontrada em MotherShipQuantumAndCommsModal.cs.");
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(candidate)) return candidate;
                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static int FindForbiddenCodePoint(string text)
        {
            for (int k = 0; k < text.Length; k++)
            {
                int cp = char.IsHighSurrogate(text, k) && k + 1 < text.Length && char.IsLowSurrogate(text, k + 1)
                    ? char.ConvertToUtf32(text, k++)
                    : text[k];
                if (IsForbiddenIconCodePoint(cp))
                    return cp;
            }
            return -1;
        }

        private static string StripBlockComments(string css)
        {
            return Regex.Replace(css, @"/\*[\s\S]*?\*/", match =>
            {
                int newlines = 0;
                foreach (char ch in match.Value)
                    if (ch == '\n') newlines++;
                return new string('\n', newlines);
            });
        }

        private static List<string> ExtractUssSelectors(string cssNoComments)
        {
            var result = new List<string>();
            var current = new StringBuilder();
            int depth = 0;

            for (int i = 0; i < cssNoComments.Length; i++)
            {
                char ch = cssNoComments[i];
                if (ch == '{')
                {
                    if (depth == 0)
                    {
                        string header = current.ToString();
                        foreach (string part in header.Split(','))
                        {
                            string s = part.Trim();
                            if (!string.IsNullOrEmpty(s))
                                result.Add(s);
                        }
                        current.Clear();
                    }
                    depth++;
                }
                else if (ch == '}')
                {
                    if (depth > 0) depth--;
                }
                else if (depth == 0)
                {
                    current.Append(ch);
                }
            }

            return result;
        }

        private static bool ContainsCssClassToken(string selector, string classToken)
        {
            int idx = 0;
            while ((idx = selector.IndexOf(classToken, idx, StringComparison.Ordinal)) >= 0)
            {
                int end = idx + classToken.Length;
                bool boundaryAfter = end >= selector.Length
                    || (!char.IsLetterOrDigit(selector[end]) && selector[end] != '-' && selector[end] != '_');
                if (boundaryAfter)
                    return true;
                idx = end;
            }
            return false;
        }

        private readonly struct StringLiteralInfo
        {
            public readonly int Line;
            public readonly string Value;

            public StringLiteralInfo(int line, string value)
            {
                Line = line;
                Value = value;
            }
        }

        private static List<StringLiteralInfo> ExtractCSharpStringLiterals(string src)
        {
            var result = new List<StringLiteralInfo>();
            int line = 1;
            int i = 0;
            int n = src.Length;

            while (i < n)
            {
                char c = src[i];
                if (c == '\n') { line++; i++; continue; }

                // Line comment
                if (c == '/' && i + 1 < n && src[i + 1] == '/')
                {
                    i += 2;
                    while (i < n && src[i] != '\n') i++;
                    continue;
                }

                // Block comment
                if (c == '/' && i + 1 < n && src[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') line++;
                        i++;
                    }
                    i += 2;
                    continue;
                }

                // Char literal
                if (c == '\'')
                {
                    i++;
                    if (i < n && src[i] == '\\') i += 2;
                    else i++;
                    if (i < n && src[i] == '\'') i++;
                    continue;
                }

                // String literal (normal, interpolated, verbatim, interpolated verbatim)
                if (c == '"')
                {
                    int startLine = line;
                    bool isVerbatim = (i >= 1 && src[i - 1] == '@')
                        || (i >= 2 && ((src[i - 2] == '@' && src[i - 1] == '$') || (src[i - 2] == '$' && src[i - 1] == '@')));
                    i++;
                    var sb = new StringBuilder();
                    while (i < n)
                    {
                        char sc = src[i];
                        if (sc == '\n') line++;
                        if (isVerbatim)
                        {
                            if (sc == '"' && i + 1 < n && src[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                            if (sc == '"') { i++; break; }
                            sb.Append(sc);
                            i++;
                        }
                        else
                        {
                            if (sc == '\\' && i + 1 < n)
                            {
                                sb.Append(sc);
                                sb.Append(src[i + 1]);
                                if (src[i + 1] == '\n') line++;
                                i += 2;
                                continue;
                            }
                            if (sc == '"') { i++; break; }
                            sb.Append(sc);
                            i++;
                        }
                    }
                    result.Add(new StringLiteralInfo(startLine, sb.ToString()));
                    continue;
                }

                i++;
            }

            return result;
        }

        private static string StripCSharpComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0;
            int n = src.Length;

            while (i < n)
            {
                char c = src[i];

                // Preserve strings verbatim so // or /* inside strings are untouched
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && src[i - 1] == '@')
                        || (i >= 2 && ((src[i - 2] == '@' && src[i - 1] == '$') || (src[i - 2] == '$' && src[i - 1] == '@')));
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = src[i];
                        sb.Append(sc);
                        i++;
                        if (isVerbatim)
                        {
                            if (sc == '"' && i < n && src[i] == '"') { sb.Append(src[i]); i++; continue; }
                            if (sc == '"') break;
                        }
                        else
                        {
                            if (sc == '\\' && i < n) { sb.Append(src[i]); i++; continue; }
                            if (sc == '"') break;
                        }
                    }
                    continue;
                }

                // Preserve char literals
                if (c == '\'')
                {
                    sb.Append(c);
                    i++;
                    if (i < n && src[i] == '\\')
                    {
                        sb.Append(src[i]);
                        i++;
                    }
                    if (i < n) { sb.Append(src[i]); i++; }
                    if (i < n && src[i] == '\'') { sb.Append(src[i]); i++; }
                    continue;
                }

                // Line comment
                if (c == '/' && i + 1 < n && src[i + 1] == '/')
                {
                    i += 2;
                    while (i < n && src[i] != '\n') i++;
                    continue;
                }

                // Block comment
                if (c == '/' && i + 1 < n && src[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }
    }
}
