using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente (Core EditMode): proíbe emojis e glifos-ícone Unicode que quebram em quadrado (□ tofu)
    /// na fonte SDF do Unity UI Toolkit em TODOS os scripts de runtime (<c>Game/Assets/Scripts</c>, exceto <c>Editor/</c>).
    /// Regra obrigatória do projeto: quando quiser ícone em botão/alerta/aba, usar imagem PNG real em
    /// <c>Resources/Textures/UI/</c> via <c>CosmicUi.SetButtonIconAndText</c> ou <c>CosmicUi.CreateInlineImageIcon</c>.
    /// Também valida a presença das artes PNG oficiais e a remoção do botão <c>ShipBtnGoToForge</c> de <c>ShipEquipmentModalView</c>.
    /// </summary>
    public sealed class NoBrokenUnicodeIconsInUiTests
    {
        private static bool IsForbiddenIconCodePoint(int cp)
        {
            // Todos os emojis do plano suplementar (🔥 🚀 🔒 🛡 🔑 🧪 💥 💎 📜 👑 🗺 💧 🎯 👁 🌊 📖 💀 etc.)
            if (cp >= 0x1F000) return true;
            // Seletor de variação emoji
            if (cp == 0xFE0F) return true;
            // Símbolos técnicos (⏱ ⎋ ⏳ ⏪ ⏩ ⌂)
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            // Símbolos diversos (⚠ ⚡ ⚔ ⚙ ⚖ ☀ ⚒ ☠ ⚑ ⛈ ☉ ☾ ♪ ♥) — mantém ★ (0x2605)
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            // Dingbats (❖ ✉ ✈ ✚ ✨ ❚ ✧ ✖ ❄ ✗) — mantém ✓ (0x2713), ✕ (0x2715), ✦ (0x2726)
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            // Setas/símbolos suplementares (⤢ ⤡ ⬢ ⬇ ⬆ ⭐ ⟳ ⟲)
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            // Glifos-ícone que viram quadrado □ na fonte SDF do Unity
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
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

        [Test]
        public void RuntimeScripts_ContainZeroBrokenUnicodeEmojiOrTofuIconGlyphs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");
            Assert.IsTrue(Directory.Exists(scriptsRoot), $"Pasta de scripts não encontrada em '{scriptsRoot}'.");

            var violations = new List<string>();
            foreach (string file in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string norm = file.Replace('\\', '/');
                if (norm.Contains("/Editor/")) continue;

                string[] lines = File.ReadAllLines(file);
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;

                    int i = 0;
                    int len = line.Length;
                    while (i < len)
                    {
                        if (i + 1 < len && line[i] == '/' && line[i + 1] == '/') break;
                        if (line[i] == '\'')
                        {
                            i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                            continue;
                        }
                        if (line[i] == '"')
                        {
                            bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                                || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                            int j = i + 1;
                            while (j < len)
                            {
                                if (isVerbatim)
                                {
                                    if (j + 1 < len && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                    if (line[j] == '"') { j++; break; }
                                }
                                else
                                {
                                    if (line[j] == '\\') { j += 2; continue; }
                                    if (line[j] == '"') { j++; break; }
                                }
                                j++;
                            }
                            string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : "";
                            for (int k = 0; k < body.Length; k++)
                            {
                                int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                    ? char.ConvertToUtf32(body, k++)
                                    : body[k];
                                if (IsForbiddenIconCodePoint(cp))
                                {
                                    violations.Add($"{Path.GetFileName(file)}:{lineIdx + 1} U+{cp:X4}");
                                    break;
                                }
                            }
                            i = j;
                            continue;
                        }
                        i++;
                    }
                }
            }

            Assert.IsEmpty(violations,
                $"Encontrados {violations.Count} script(s) com emoji/glifo-ícone Unicode que vira quadrado □ na UI. Use PNG real em Resources/Textures/UI/:\n"
                + string.Join("\n", violations.GetRange(0, Math.Min(30, violations.Count))));
        }

        [Test]
        public void OfficialPngUiIconsExist_AndShipEquipmentModalHasNoForgeShortcutButton()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] requiredIcons =
            {
                "Resources/Textures/UI/Icons/icon_ui_fullscreen_expand.png",
                "Resources/Textures/UI/Icons/icon_ui_fullscreen_collapse.png",
                "Resources/Textures/UI/Icons/icon_ui_warning_overload.png",
                "Resources/Textures/UI/Icons/icon_ui_key_recover.png",
                "Resources/Textures/UI/ShipForge/icon_ship_forge_emblem.png",
                "Resources/Textures/UI/Login/icon_login_lock.png",
                "Resources/Textures/UI/SpaceCombat/Tutorial/icon_space_tut_settings_gear.png",
                "Resources/Textures/UI/SpaceCombat/Tutorial/icon_space_tut_launch_thruster.png",
                "Resources/Textures/UI/SpaceCombat/Tutorial/icon_space_tut_flight6dof.png"
            };
            foreach (string rel in requiredIcons)
            {
                string full = Path.Combine(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Ícone PNG real obrigatório ausente: {rel}");
                Assert.IsTrue(File.Exists(full + ".meta"), $"Arquivo .meta obrigatório ausente: {rel}.meta");
            }

            string shipEquipPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "ShipEquipmentModalView.cs");
            string shipEquipSrc = File.ReadAllText(shipEquipPath);
            StringAssert.DoesNotContain("ShipBtnGoToForge", shipEquipSrc,
                "ShipEquipmentModalView não deve exibir o botão 'FABRICAR NA FORJA' (a Forja fica exclusivamente do outro lado do Hangar).");
            StringAssert.DoesNotContain("FABRICAR NA FORJA", shipEquipSrc,
                "ShipEquipmentModalView não deve conter o rótulo 'FABRICAR NA FORJA'.");
        }

        [Test]
        public void ShipEquipmentModal_HasNoStaticFooterBars_AndExpandsInventoryAndSkillInspectorToBottom()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string csPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "ShipEquipmentModalView.cs");
            string ussPath = Path.Combine(assetsRoot, "Resources", "UI", "ShipEquipmentModal.uss");

            string cs = File.ReadAllText(csPath);
            string uss = File.ReadAllText(ussPath);

            StringAssert.DoesNotContain("shipmenu-footer", cs,
                "ShipEquipmentModalView não deve criar barra fixa de rodapé no final da tela.");
            StringAssert.DoesNotContain("_footerLeftLbl", cs,
                "ShipEquipmentModalView não deve manter textos fixos de rodapé.");
            StringAssert.DoesNotContain("_footerRightLbl", cs,
                "ShipEquipmentModalView não deve manter textos fixos de rodapé.");
            StringAssert.DoesNotContain("\"shipmenu-feedback\"", cs,
                "ShipEquipmentModalView não deve manter barra estática de feedback consumindo altura inferior.");
            StringAssert.Contains("shipmenu-feedback-toast", cs,
                "ShipEquipmentModalView deve usar toast flutuante transitório (zero espaço fixo no rodapé).");
            StringAssert.Contains("shipmenu-skill-inspector", cs,
                "ShipEquipmentModalView deve usar o card expandido .shipmenu-skill-inspector para detalhes da skill.");

            StringAssert.DoesNotContain(".shipmenu-footer", uss,
                "ShipEquipmentModal.uss não deve declarar barra fixa .shipmenu-footer.");
            StringAssert.DoesNotContain(".shipmenu-feedback {", uss,
                "ShipEquipmentModal.uss não deve declarar barra fixa .shipmenu-feedback.");
            StringAssert.Contains(".shipmenu-feedback-toast", uss,
                "ShipEquipmentModal.uss deve estilizar o toast flutuante .shipmenu-feedback-toast.");
            StringAssert.Contains(".shipmenu-skill-inspector", uss,
                "ShipEquipmentModal.uss deve estilizar o inspetor expandido .shipmenu-skill-inspector.");
        }

        [Test]
        public void QuantumLiquidMetalButton_HasContrastScrim_AndNeverUsesBlackTextOnSaveLoadAlert()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string slUss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "SaveLoadAlertModal.uss"));
            string qlmCs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "QuantumLiquidMetalButtonFx.cs"));

            StringAssert.DoesNotContain("#0b0b0f", slUss,
                "SaveLoadAlertModal.uss não pode usar texto preto (#0b0b0f) ilegível sobre o botão de metal líquido quântico.");
            StringAssert.Contains("QlmTextScrim", qlmCs,
                "QuantumLiquidMetalButtonFx precisa manter a lente central de contraste QlmTextScrim atrás do texto.");
            StringAssert.Contains("BuildTextScrim", qlmCs,
                "QuantumLiquidMetalButtonFx precisa gerar a textura procedural BuildTextScrim.");
        }

        [Test]
        public void ShipForgeSubModals_UseCalibratedPercentageSafeArea_AndContainedBackdrop()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string sfUss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "ShipForgeModal.uss"));
            string sfCs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "ShipForgeModalView.cs"));

            StringAssert.Contains(".sf-submodal-bg", sfUss,
                "ShipForgeModal.uss precisa conter o fundo escuro .sf-submodal-bg sob a moldura (sem vazamento nos cantos).");
            var subModalFrameBlock = System.Text.RegularExpressions.Regex.Match(sfUss, @"\.sf-submodal-frame\s*\{[^}]*display:\s*none;", System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.IsTrue(subModalFrameBlock.Success,
                "Moldura ornamental .sf-submodal-frame precisa permanecer oculta (display: none) para liberar espaço útil aos sub-modais.");
            var topMatch = System.Text.RegularExpressions.Regex.Match(sfUss, @"\.sf-submodal-content\s*\{[^}]*top:\s*([0-9]+(?:\.[0-9]+)?)%;", System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.IsTrue(topMatch.Success, "Não foi possível extrair top% de .sf-submodal-content.");
            Assert.LessOrEqual(float.Parse(topMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), 5.0f,
                "Safe-area superior de .sf-submodal-content precisa ser <= 5.0% com borda fina.");
            var bottomMatch = System.Text.RegularExpressions.Regex.Match(sfUss, @"\.sf-submodal-content\s*\{[^}]*bottom:\s*([0-9]+(?:\.[0-9]+)?)%;", System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.IsTrue(bottomMatch.Success, "Não foi possível extrair bottom% de .sf-submodal-content.");
            Assert.LessOrEqual(float.Parse(bottomMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), 5.0f,
                "Safe-area inferior de .sf-submodal-content precisa ser <= 5.0% com borda fina.");
            var leftMatch = System.Text.RegularExpressions.Regex.Match(sfUss, @"\.sf-submodal-content\s*\{[^}]*left:\s*([0-9]+(?:\.[0-9]+)?)%;", System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.IsTrue(leftMatch.Success, "Não foi possível extrair left% de .sf-submodal-content.");
            Assert.LessOrEqual(float.Parse(leftMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), 4.0f,
                "Safe-area lateral de .sf-submodal-content precisa ser <= 4.0% com borda fina.");
            var contentPaddingMatch = System.Text.RegularExpressions.Regex.Match(sfUss, @"\.sf-submodal-content\s*\{[^}]*padding:\s*14px\s+18px\s+16px\s+18px;", System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.IsTrue(contentPaddingMatch.Success,
                "Safe-area .sf-submodal-content precisa manter padding: 14px 18px 16px 18px; para respiro interno acessível.");
            void AssertFontSizeAtLeast(string selector, float minPx)
            {
                string pattern = @"#ShipForgeModalBackdrop\s+" + System.Text.RegularExpressions.Regex.Escape(selector) + @"\s*\{[^}]*font-size:\s*([0-9]+(?:\.[0-9]+)?)px\s*;";
                var match = System.Text.RegularExpressions.Regex.Match(sfUss, pattern, System.Text.RegularExpressions.RegexOptions.Singleline);
                Assert.IsTrue(match.Success, $"Não foi possível extrair font-size de {selector} em ShipForgeModal.uss.");
                float fontSize = float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                Assert.GreaterOrEqual(fontSize, minPx,
                    $"Legibilidade baixa visão: {selector} precisa ter font-size >= {minPx.ToString(System.Globalization.CultureInfo.InvariantCulture)}px (atual: {fontSize.ToString(System.Globalization.CultureInfo.InvariantCulture)}px).");
            }
            AssertFontSizeAtLeast("Label.sf-sub-title", 28f);
            AssertFontSizeAtLeast("Label.sf-sub-body", 16f);
            AssertFontSizeAtLeast("Label.sf-guide-name", 16f);
            AssertFontSizeAtLeast("Label.sf-guide-source", 14f);
            AssertFontSizeAtLeast("Label.sf-guide-tier-desc", 14f);
            StringAssert.Contains("sf-submodal-bg", sfCs,
                "ShipForgeModalView deve instanciar o fundo contido sf-submodal-bg dentro do sub-modal.");
            StringAssert.Contains("sf-guide-tier-card--last", sfCs,
                "OpenDropGuideModal deve marcar o 3º cartão com sf-guide-tier-card--last para simetria horizontal.");
            StringAssert.Contains("OpenBlueprintDecodeResultModal", sfCs,
                "ShipForgeModalView deve apresentar modal AAA de sucesso ou falha ao decodificar Blueprints.");
            StringAssert.Contains("ExecuteBlueprintDecode", sfCs,
                "ShipForgeModalView deve rotear a decodificação via ExecuteBlueprintDecode para exibir resultado de sucesso/falha.");
            StringAssert.Contains(".sf-submodal-bg--success", sfUss,
                "ShipForgeModal.uss precisa estilizar o estado de sucesso do modal de decodificação.");
            StringAssert.Contains(".sf-submodal-bg--error", sfUss,
                "ShipForgeModal.uss precisa estilizar o estado de falha do modal de decodificação.");
            StringAssert.Contains("padding: 26px 24px;", sfUss,
                "Vitrine .sf-showcase-inner precisa manter padding calibrado (26px 24px) com .sf-showcase-frame oculto.");
            var frameBlock = System.Text.RegularExpressions.Regex.Match(sfUss, @"\.sf-showcase-frame\s*\{[^}]*display:\s*none;", System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.IsTrue(frameBlock.Success,
                "Moldura lateral .sf-showcase-frame precisa permanecer oculta (display: none) para o padding compacto de .sf-showcase-inner.");
        }

        [Test]
        public void SaveSlotsModal_RendersBorderlessPortrait_AndInlineLevelBesidePortrait()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string cs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SaveSlotsModalPanel.cs"));
            string uss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "SaveSlotsModal.uss"));

            StringAssert.DoesNotContain("pd-save-portrait-medallion", cs,
                "Retrato dos Slots de Save não deve aplicar moldura/borda por cima da imagem do personagem.");
            StringAssert.DoesNotContain("pd-save-level-badge", cs,
                "Badge de nível não deve ficar sobreposto (position: absolute) em cima do retrato.");
            StringAssert.Contains("pd-save-level-pill", cs,
                "Badge de nível NV.X deve ficar ao lado (inline na linha do nome/informações), nunca em cima do retrato.");
            StringAssert.Contains(".pd-save-level-pill", uss,
                "SaveSlotsModal.uss precisa estilizar o badge de nível inline .pd-save-level-pill.");
            StringAssert.DoesNotContain(".pd-save-level-badge", uss,
                "Estilo antigo .pd-save-level-badge (position: absolute sobre a imagem) deve permanecer removido.");
        }

        [Test]
        public void PotionActivationAlertModal_AutoDismiss2s_EscClose_NoContinueButton_AndGoldenH1()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string cs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "PotionActivationAlertModal.cs"));
            string uss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "PotionActivationAlertModal.uss"));
            string router = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "Input", "GameplayShortcutRouter.cs"));

            StringAssert.Contains("public const float AutoDismissDurationSeconds = 2.0f;", cs,
                "PotionActivationAlertModal deve fechar automaticamente após 2,0 segundos.");
            StringAssert.DoesNotContain("BtnPotionAlertOk", cs,
                "Botão CONTINUAR deve permanecer removido do modal de poção.");
            StringAssert.DoesNotContain("pd-pa-btn", uss,
                "Estilos do antigo botão CONTINUAR devem permanecer removidos do USS.");
            StringAssert.Contains("kb.escapeKey.wasPressedThisFrame", cs,
                "ESC deve fechar imediatamente o modal de poção mesmo se algum campo de busca teve foco.");
            StringAssert.Contains("UI.PotionActivationAlertModal.IsAnyOpen", router,
                "GameplayShortcutRouter deve consumir ESC quando o modal de poção estiver aberto sem fechar a Ficha atrás.");
            StringAssert.Contains(".pd-pa-medallion-clip", uss,
                "Ícone da poção deve ter máscara circular .pd-pa-medallion-clip para não exibir quadrado preto.");
            StringAssert.DoesNotContain("-unity-text-outline-width:", uss,
                "Título H1 dourado do modal de poção não deve usar contorno oco (-unity-text-outline-width).");
        }

        [Test]
        public void GlobalModernTypography_EnforcesNewModernFontAcrossThemeAndUss_PreservingGoldenH1()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string globalUssPath = Path.Combine(assetsRoot, "Resources", "UI", "PlanetDiscoverGlobalTypography.uss");
            Assert.IsTrue(File.Exists(globalUssPath), "PlanetDiscoverGlobalTypography.uss deve existir em Resources/UI/.");
            string globalUss = File.ReadAllText(globalUssPath);
            StringAssert.Contains("-unity-font-definition: resource(\"Fonts/PlanetDiscoverRunic\");", globalUss,
                "Tipografia global deve aplicar PlanetDiscoverRunic (nova fonte moderna) via -unity-font-definition.");

            string resTss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "UnityDefaultRuntimeTheme.tss"));
            string themeTss = File.ReadAllText(Path.Combine(assetsRoot, "UI Toolkit", "UnityThemes", "UnityDefaultRuntimeTheme.tss"));
            StringAssert.Contains("PlanetDiscoverGlobalTypography.uss", resTss,
                "Resources/UI/UnityDefaultRuntimeTheme.tss deve importar PlanetDiscoverGlobalTypography.uss.");
            StringAssert.Contains("PlanetDiscoverGlobalTypography.uss", themeTss,
                "UI Toolkit/UnityThemes/UnityDefaultRuntimeTheme.tss deve importar PlanetDiscoverGlobalTypography.uss.");

            string runicTtf = Path.Combine(assetsRoot, "Resources", "Fonts", "PlanetDiscoverRunic.ttf");
            string titleTtf = Path.Combine(assetsRoot, "Resources", "Fonts", "PlanetDiscoverCosmicTitle.ttf");
            Assert.IsTrue(File.Exists(runicTtf) && new FileInfo(runicTtf).Length > 200_000,
                "PlanetDiscoverRunic.ttf (Montserrat Medium + 1360 glifos) deve existir e estar íntegra.");
            Assert.IsTrue(File.Exists(titleTtf) && new FileInfo(titleTtf).Length > 100_000,
                "PlanetDiscoverCosmicTitle.ttf (fonte H1 dourada) deve permanecer íntegra.");
        }

        [Test]
        public void ShipEquipmentModal_FullBleed3DStage_CenteredZoomHint_NoLeftTitle_AndDynamicAspect()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string viewCs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "ShipEquipmentModalView.cs"));
            string stageCs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "Ship3DInspectionStage.cs"));
            string uss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "ShipEquipmentModal.uss"));

            StringAssert.DoesNotContain("INSPEÇÃO 3D ·", viewCs,
                "Texto da esquerda ('INSPEÇÃO 3D · ...') deve permanecer removido do palco 3D da nave.");
            StringAssert.DoesNotContain("shipmenu-stage-header", viewCs,
                "Barra superior do palco 3D deve permanecer removida para liberar a altura inteira.");
            StringAssert.DoesNotContain(".shipmenu-stage-header", uss,
                "Estilo antigo .shipmenu-stage-header deve permanecer removido.");
            StringAssert.Contains("scaleMode = ScaleMode.StretchToFill", viewCs,
                "Palco 3D deve usar StretchToFill acoplado ao RenderTexture dinâmico para eliminar paredes laterais que cortavam a nave.");
            StringAssert.Contains("SyncStageViewportResolution", viewCs,
                "ShipEquipmentModalView deve sincronizar o aspecto do RenderTexture no GeometryChangedEvent do viewport.");
            StringAssert.Contains("ResizeToViewport(", stageCs,
                "Ship3DInspectionStage deve suportar redimensionamento dinâmico do RenderTexture ao aspecto real do viewport.");
            StringAssert.Contains("align-self: center;", uss,
                "Dica de rotação/zoom (.shipmenu-stage-hint) deve ficar centralizada no topo do palco 3D.");
        }

        [Test]
        public void Hangar360_UsesModernUnifiedHud_AndObsoleteLegacyUiFilesStayDeleted()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string hangarMain = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "HangarInteriorRuntimeController.cs"));
            string hangarHudPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "HangarInteriorRuntimeController.UnifiedHud.cs");
            Assert.IsTrue(File.Exists(hangarHudPath), "HangarInteriorRuntimeController.UnifiedHud.cs deve existir.");
            string hangarHud = File.ReadAllText(hangarHudPath);

            // Trava contra retorno da barra/botões legados do Hangar
            StringAssert.DoesNotContain("BuildMinimalHangarHud", hangarMain, "Hangar não deve conter o antigo BuildMinimalHangarHud.");
            StringAssert.DoesNotContain("CreateHangarQuickHudButton", hangarMain, "Hangar não deve conter botões legados CreateHangarQuickHudButton.");
            StringAssert.DoesNotContain("HangarBanner", hangarMain, "Hangar não deve criar a faixa antiga HangarBanner.");
            StringAssert.DoesNotContain("HangarBtnFleetBuilder", hangarMain, "Hangar não deve criar o botão legado HangarBtnFleetBuilder.");
            StringAssert.DoesNotContain("HangarBtnCosmicStory", hangarMain, "Hangar não deve criar o botão legado HangarBtnCosmicStory.");
            StringAssert.DoesNotContain("HangarBtnShipSelect", hangarMain, "Hangar não deve criar o botão legado HangarBtnShipSelect.");

            // Confirma HUD Unificado oficial ativo no Hangar
            StringAssert.Contains("CompactSceneVitalsAndClassBarHud", hangarHud, "Hangar deve montar CompactSceneVitalsAndClassBarHud.");
            StringAssert.Contains("KharDunHudMinimap", hangarHud, "Hangar deve montar KharDunHudMinimap.");
            StringAssert.Contains("HudQuestTrackerCard", hangarHud, "Hangar deve montar HudQuestTrackerCard.");
            StringAssert.Contains("HudSideItemsDock", hangarHud, "Hangar deve montar HudSideItemsDock.");
            StringAssert.Contains("GameplayShortcutRouter.Poll", hangarHud, "Hangar deve responder aos atalhos globais do jogo.");

            // Confirma exclusão permanente de arquivos legados obsoletos
            string[] deletedLegacy =
            {
                "Scripts/Presentation/UI/SkillStageAndCombatFlowHud.cs",
                "Resources/UI/SkillStageAndCombatFlow.uss",
                "Resources/UI/MotherShipModals.uss",
                "Scripts/Presentation/UI/UguiPanelTransition.cs",
                "Scripts/Presentation/UI/PanelAnimationModel.cs",
                "Tests/EditMode/HudUguiPanelTransitionTests.cs"
            };
            foreach (string rel in deletedLegacy)
            {
                Assert.IsFalse(File.Exists(Path.Combine(assetsRoot, rel)), $"Arquivo legado obsoleto não deve existir: {rel}");
                Assert.IsFalse(File.Exists(Path.Combine(assetsRoot, rel + ".meta")), $"Meta órfão de arquivo legado não deve existir: {rel}.meta");
            }
        }

        [Test]
        public void HangarShipSelectModal_IsFullyShieldedAgainstPdRoot_HasScrollDossier_AndRealPngButtons()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] newIcons =
            {
                "Resources/Textures/UI/Icons/icon_ui_orbit_spin.png",
                "Resources/Textures/UI/Icons/icon_ui_launch_ship.png"
            };
            foreach (string rel in newIcons)
            {
                string full = Path.Combine(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Ícone PNG real obrigatório ausente: {rel}");
                Assert.IsTrue(File.Exists(full + ".meta"), $"Meta obrigatório ausente: {rel}.meta");
            }

            string cs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "HangarShipSelectModalView.cs"));
            string uss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "HangarShipSelectModal.uss"));

            StringAssert.Contains("CosmicUi.IconUiOrbitSpin", cs,
                "Botão GIRO [R] deve usar o ícone PNG transparente oficial CosmicUi.IconUiOrbitSpin (zero quadrado □).");
            StringAssert.Contains("CosmicUi.IconUiLaunchShip", cs,
                "Botão DECOLAR deve usar o ícone PNG transparente oficial CosmicUi.IconUiLaunchShip (zero quadrado □).");
            StringAssert.Contains("AceDossierScroll", cs,
                "Dossiê técnico à direita deve usar ScrollView (AceDossierScroll) para nunca cortar conteúdo.");
            StringAssert.DoesNotContain("ace-vignette-left", cs,
                "Modal não deve mais empilhar blocos escuros duplicados (.ace-vignette-left) atrás da lista.");

            // Blindagem obrigatória contra .pd-root Button (0,1,1) e .pd-root Label (0,1,1)
            StringAssert.Contains("#AceShipSelectBackdrop Button.ace-cta-launch", uss,
                "Botão dourado DECOLAR deve ter especificidade #AceShipSelectBackdrop Button.ace-cta-launch contra .pd-root Button.");
            StringAssert.Contains("#AceShipSelectBackdrop Button.ace-cta-launch Label", uss,
                "Label interno de DECOLAR precisa de contraste escuro #070B14 blindado contra .pd-root Label.");
            StringAssert.Contains("#AceShipSelectBackdrop Button.ace-cam-btn--active", uss,
                "Botão de câmera ativo precisa de especificidade blindada contra .pd-root Button.");
            StringAssert.Contains("#AceShipSelectBackdrop Button.ace-cam-btn--spin-on", uss,
                "Botão GIRO [R] ativo precisa de destaque ciano-esmeralda blindado contra .pd-root Button.");
            StringAssert.Contains("#AceShipSelectBackdrop Label.ace-cam-telemetry", uss,
                "Telemetria de câmera precisa ser blindada contra .pd-root Label.");
        }

        [Test]
        public void ArmadaShipMeshes_AreWeldedWatertight_WithValidFbxPortraitsPbrAndConquestRouting()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string repoRoot = Path.GetFullPath(Path.Combine(assetsRoot, "..", ".."));

            // 1. Trava no pipeline Blender: solda remove_doubles ANTES do modificador DECIMATE + asserts de qualidade
            string importerPy = File.ReadAllText(Path.Combine(repoRoot, "BlenderSource", "Scripts", "import_drive_naves_armada.py"));
            int weldIdx = importerPy.IndexOf("bmesh.ops.remove_doubles", System.StringComparison.Ordinal);
            int decIdx = importerPy.IndexOf("type=\"DECIMATE\"", System.StringComparison.Ordinal);
            Assert.Greater(weldIdx, 0, "import_drive_naves_armada.py precisa executar bmesh.ops.remove_doubles.");
            Assert.Greater(decIdx, weldIdx, "bmesh.ops.remove_doubles deve rodar ANTES do DECIMATE para nunca esburacar as naves.");
            StringAssert.Contains("assert final_verts < 65000", importerPy, "Pipeline deve travar qualquer nave acima do limite 16-bit (65k vértices).");
            StringAssert.Contains("assert final_bound < 2000", importerPy, "Pipeline deve travar qualquer malha esburacada (boundary edges >= 2000).");

            // 2. Todas as 9 naves PBR da Armada: FBX binário limpo (< 2.5 MB, sem os 114k–292k vértices soltos antigos), .meta, 4 mapas PBR e portrait 512px
            string[] armadaPbrShips =
            {
                "ship_anu_solar_interceptor",
                "ship_anu_astrolabe_frigate",
                "ship_anu_missile_cruiser",
                "ship_anu_ziggurat_battlecruiser",
                "ship_anu_ark_planetary",
                "ship_archon_lightning_lance",
                "ship_archon_siege_dreadnought",
                "ship_archon_singularity_leviathan",
                "ship_archon_world_eater"
            };
            foreach (string id in armadaPbrShips)
            {
                string fbx = Path.Combine(assetsRoot, "Resources", "Models", "Ships", "Armada", id + ".fbx");
                Assert.IsTrue(File.Exists(fbx), $"FBX 3D da Armada ausente: {id}.fbx");
                Assert.IsTrue(File.Exists(fbx + ".meta"), $"Meta ausente: {id}.fbx.meta");
                var fi = new FileInfo(fbx);
                Assert.Greater(fi.Length, 250_000, $"FBX {id}.fbx suspeitamente vazio ({fi.Length} bytes).");
                long maxBytes = id == "ship_anu_ark_planetary" ? 8_000_000L : 2_500_000L;
                Assert.Less(fi.Length, maxBytes, $"FBX {id}.fbx inflado ({fi.Length} bytes, limite {maxBytes}) — risco de regressão de vértices soltos/esburacados.");

                byte[] header = new byte[20];
                using (var fs = File.OpenRead(fbx)) fs.Read(header, 0, header.Length);
                Assert.AreEqual("Kaydara FBX Binary  ", System.Text.Encoding.ASCII.GetString(header), $"Cabeçalho FBX inválido em {id}.fbx");

                foreach (string suffix in new[] { "_albedo.png", "_normal.png", "_metallic.png", "_emissive.png" })
                {
                    string tex = Path.Combine(assetsRoot, "Resources", "Textures", "Ships", "Armada", id + suffix);
                    Assert.IsTrue(File.Exists(tex), $"Textura PBR ausente: {id}{suffix}");
                    Assert.IsTrue(File.Exists(tex + ".meta"), $"Meta ausente: {id}{suffix}.meta");
                }

                string portrait = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "Ships", id + ".png");
                Assert.IsTrue(File.Exists(portrait), $"Portrait UI ausente: {id}.png");
                Assert.IsTrue(File.Exists(portrait + ".meta"), $"Meta de portrait ausente: {id}.png.meta");
            }

            // 3. Roteamento PBR multi-slot no PlayableShipVisualHelper e nas naves voadoras da Conquista Planetária (SquadEntityView)
            string helperCs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "PlayableShipVisualHelper.cs"));
            string squadViewCs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "SquadBattle", "SquadEntityView.cs"));
            StringAssert.Contains("r.sharedMaterials = mats;", helperCs,
                "PlayableShipVisualHelper deve preencher todos os slots de sharedMaterials em naves PBR.");
            StringAssert.Contains("PlayableShipVisualHelper.InstantiateFittedShip", squadViewCs,
                "SquadEntityView deve usar PlayableShipVisualHelper em naves voadoras do catálogo para aplicar os 4 mapas PBR URP e orientação correta.");
        }

        [Test]
        public void GlobalOnlineChat_IsCleanFrameless_HidesToCompactMovableIcon_AndAutoFades()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] icons =
            {
                "Resources/Textures/UI/Icons/icon_ui_chat_toggle.png",
                "Resources/Textures/UI/Icons/icon_ui_chat_hide.png"
            };
            foreach (string rel in icons)
            {
                string full = Path.Combine(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Ícone PNG transparente do chat ausente: {rel}");
                Assert.IsTrue(File.Exists(full + ".meta"), $"Meta de ícone ausente: {rel}.meta");
            }

            string cs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "GlobalOnlineChatOverlay.cs"));
            string uss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "GlobalOnlineChatAndClans.uss"));

            // Ícones PNG reais (zero ▲/▼/●/□ quebrados)
            StringAssert.Contains("CosmicUi.IconUiChatToggle", cs, "Ícone móvel minimizado deve usar CosmicUi.IconUiChatToggle.");
            StringAssert.Contains("CosmicUi.IconUiChatHide", cs, "Botão esconder chat deve usar CosmicUi.IconUiChatHide.");
            StringAssert.Contains("CosmicUi.IconUiFullscreenExpand", cs, "Botão ampliar chat deve usar CosmicUi.IconUiFullscreenExpand.");
            StringAssert.Contains("CosmicUi.IconUiFullscreenCollapse", cs, "Botão restaurar chat deve usar CosmicUi.IconUiFullscreenCollapse.");
            StringAssert.DoesNotContain("\"▲\"", cs, "Chat não deve usar seta Unicode ▲ crua.");
            StringAssert.DoesNotContain("\"▼\"", cs, "Chat não deve usar seta Unicode ▼ crua.");
            StringAssert.DoesNotContain("● LOCAL", cs, "Chat não deve usar caractere Unicode ● cru no selo de status.");

            // Esconder completamente reduzindo a apenas um pequeno ícone móvel 44x44
            StringAssert.Contains("CollapsedDockWidth = 44f", cs, "Chat escondido deve reduzir a largura para 44px.");
            StringAssert.Contains("if (_header != null) _header.style.display = openDisp;", cs, "Cabeçalho inteiro deve sumir quando o chat for escondido.");
            StringAssert.Contains("GlobalChatMiniLauncher", cs, "Pequeno ícone móvel GlobalChatMiniLauncher precisa existir.");
            StringAssert.Contains("ChromeIdleFadeDelaySeconds", cs, "Auto fade-out do chrome precisa existir.");
            StringAssert.Contains("FeedIdleFadeDelaySeconds", cs, "Auto fade-out do feed precisa existir.");
            StringAssert.Contains("TickAutoFade", cs, "Loop de auto fade-out precisa rodar em Update.");

            // Visual clean sem fundo opaco e mini launcher 44x44 no USS
            StringAssert.Contains(".pd-chat-mini-launcher", uss, "Estilo do pequeno ícone móvel .pd-chat-mini-launcher precisa existir.");
            StringAssert.Contains("width: 44px;", uss, "Modo escondido deve ter largura compacta de 44px.");
            StringAssert.Contains("background-color: rgba(0, 0, 0, 0);", uss, "Dock/feed/mensagens do chat devem ser limpos e sem fundo opaco.");
        }

        [Test]
        public void HangarShipCommissioningModal_HasOrganizedPriceVsOwnedLedger_AndRealPngResourceIcons()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] icons =
            {
                "Resources/Textures/UI/SpaceCombat/icon_space_sovereign_coin.png",
                "Resources/Textures/UI/panels/icon_resource_metal.png",
                "Resources/Textures/UI/panels/icon_resource_mineral.png",
                "Resources/Textures/UI/panels/icon_resource_organic.png",
                "Resources/Textures/UI/Login/icon_login_lock.png",
                "Resources/Textures/UI/ShipForge/icon_ship_forge_emblem.png",
                "Resources/Textures/UI/Icons/icon_ui_warning_overload.png"
            };
            foreach (string rel in icons)
            {
                string full = Path.Combine(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), $"Ícone PNG real do modal de comissionamento ausente: {rel}");
                Assert.IsTrue(File.Exists(full + ".meta"), $"Meta obrigatório ausente: {rel}.meta");
            }

            string cs = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "HangarShipSelectModalView.cs"));
            string uss = File.ReadAllText(Path.Combine(assetsRoot, "Resources", "UI", "HangarShipSelectModal.uss"));
            string hangarCtrl = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "HangarInteriorRuntimeController.cs"));

            StringAssert.Contains("AceCommissionModalOverlay", cs, "Modal centralizado AAA #AceCommissionModalOverlay deve existir.");
            StringAssert.Contains("BuildResourceRequirements", cs, "Tabela organizada Preço vs. Você Tem deve existir.");
            StringAssert.Contains("OpenCommissionModal", cs, "Ação para abrir modal de comissionamento deve existir.");
            StringAssert.Contains("TryCloseCommissionModal", cs, "Ação para fechar modal de comissionamento deve existir.");
            StringAssert.Contains("ConfirmCommissionFromModal", cs, "Confirmação de comissionamento no modal deve existir.");
            StringAssert.Contains("VOCÊ TEM", cs, "Coluna 'VOCÊ TEM' ao lado do 'PREÇO' deve existir.");
            StringAssert.Contains("PREÇO", cs, "Coluna 'PREÇO' deve existir.");

            StringAssert.Contains("#AceCommissionModalOverlay", uss, "Estilo do overlay do modal de comissionamento deve existir no USS.");
            StringAssert.Contains(".ace-comm-modal", uss, "Cartão centralizado .ace-comm-modal deve estar estilizado.");
            StringAssert.Contains("Label.ace-comm-row-price", uss, "Coluna de preço do modal deve estar estilizada e blindada.");
            StringAssert.Contains("Label.ace-comm-row-owned", uss, "Coluna 'você tem' do modal deve estar estilizada e blindada.");
            StringAssert.Contains("Label.ace-req-price", uss, "Coluna de preço do dossiê lateral deve estar estilizada e blindada.");
            StringAssert.Contains("Label.ace-req-owned", uss, "Coluna 'você tem' do dossiê lateral deve estar estilizada e blindada.");

            StringAssert.Contains("TryCloseCommissionModal()", hangarCtrl,
                "Tecla ESC no Hangar deve fechar primeiro o modal de comissionamento antes de fechar a seleção de naves.");
        }

        [Test]
        public void UiStylesheetsAndMonsterAreas_ContainZeroBrokenUnicodeEmojiOrTofuIconGlyphs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string uiDir = Path.Combine(assetsRoot, "Resources", "UI");
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");
            Assert.IsTrue(Directory.Exists(uiDir), $"Pasta de USS não encontrada em '{uiDir}'.");
            Assert.IsTrue(Directory.Exists(scriptsRoot), $"Pasta de scripts não encontrada em '{scriptsRoot}'.");

            var violations = new List<string>();

            // 1) Varre todos os arquivos .uss (incluindo PlanetaryMonsterSkillUx.uss, SpaceMonsterSkillUx.uss, PlanetaryConquestModals.uss)
            foreach (string ussFile in Directory.GetFiles(uiDir, "*.uss", SearchOption.AllDirectories))
            {
                string src = System.Text.RegularExpressions.Regex.Replace(
                    File.ReadAllText(ussFile), @"/\*[\s\S]*?\*/", match => new string('\n', match.Value.Split('\n').Length - 1));
                string[] lines = src.Split('\n');
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string line = lines[lineIdx];
                    for (int k = 0; k < line.Length; k++)
                    {
                        int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                            ? char.ConvertToUtf32(line, k++)
                            : line[k];
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            violations.Add($"{Path.GetFileName(ussFile)}:{lineIdx + 1} U+{cp:X4}");
                            break;
                        }
                    }
                }
            }

            // 2) Garante cobertura e ausência de escapes \uXXXX / \UXXXXXXXX proibidos nas áreas críticas
            //    ("SecretPlanet" já cobre tanto SecretPlanet* quanto SecretPlanets/ sem duplicar.)
            string[] requiredAreas =
            {
                "PlanetaryMonster",
                "SpaceMonster",
                "StrategicMiniBoss",
                "SquadBattle",
                "SecretPlanet",
                "ArchonBase",
                "PlanetaryConquest",
                "BaseBuildMode"
            };
            var areaCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string area in requiredAreas) areaCounts[area] = 0;

            var escapeRx = new System.Text.RegularExpressions.Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
                System.Text.RegularExpressions.RegexOptions.Compiled);

            foreach (string file in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string norm = file.Replace('\\', '/');
                if (norm.Contains("/Editor/")) continue;

                bool matchedArea = false;
                foreach (string area in requiredAreas)
                {
                    if (norm.IndexOf(area, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        areaCounts[area]++;
                        matchedArea = true;
                    }
                }
                if (!matchedArea) continue;

                string[] lines = File.ReadAllLines(file);
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    string trimmed = lines[lineIdx].TrimStart();
                    if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                        continue;
                    int commentIdx = lines[lineIdx].IndexOf("//", StringComparison.Ordinal);
                    string codeLine = commentIdx >= 0 ? lines[lineIdx].Substring(0, commentIdx) : lines[lineIdx];

                    foreach (System.Text.RegularExpressions.Match m in escapeRx.Matches(codeLine))
                    {
                        string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                        int cp = Convert.ToInt32(hex, 16);
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            violations.Add($"{Path.GetFileName(file)}:{lineIdx + 1} escape U+{cp:X4}");
                            break;
                        }
                    }
                }
            }

            foreach (string area in requiredAreas)
                Assert.Greater(areaCounts[area], 0, $"Nenhum script de runtime encontrado para área obrigatória '{area}'.");

            Assert.IsEmpty(violations,
                "Encontrados glifos/escapes Unicode proibidos em USS ou áreas de Mini-Boss/Monstros/RTS/Planetas Secretos/ArchonBase/PlanetaryConquest/BaseBuildMode:\n"
                + string.Join("\n", violations.GetRange(0, Math.Min(30, violations.Count))));
        }
    }
}
