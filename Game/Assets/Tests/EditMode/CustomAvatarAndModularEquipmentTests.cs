using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.UI.CharacterCreation;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o Sistema de Avatar Customizável (14 Corpos M01..M07 / F01..F07),
    /// Equipamentos 3D Modulares (BodyCoverageMask, BlendShapes Shrink_*, shader URP),
    /// Separação Protagonista/Avatar na PT (Slot PT 1 Avatar + Slot PT 2 Kael/Aelira),
    /// migração retrocompatível de saves antigos e a tela AAA nos 7 idiomas.
    /// </summary>
    public class CustomAvatarAndModularEquipmentTests
    {
        [Test]
        public void AvatarCustomizationData_Catalog14Bodies_AndUnicodeNameValidation()
        {
            Assert.AreEqual(14, AvatarPresetCatalog.AllPresets.Length, "Catálogo deve expor exatamente 14 corpos base (7M + 7F).");

            int males = 0;
            int females = 0;
            for (int i = 0; i < AvatarPresetCatalog.AllPresets.Length; i++)
            {
                var p = AvatarPresetCatalog.AllPresets[i];
                Assert.IsNotNull(p);
                Assert.IsTrue(AvatarPresetCatalog.Exists(p.PresetId), p.PresetId);
                Assert.AreEqual("Models/Characters/Avatars/Avatar_" + p.PresetId, p.ModelResourcePath);
                if (p.Gender == AvatarGenderArchetype.Male)
                {
                    males++;
                    Assert.AreEqual(1.82f, p.TargetHeightMeters, 0.001f, p.PresetId);
                }
                else
                {
                    females++;
                    Assert.AreEqual(1.72f, p.TargetHeightMeters, 0.001f, p.PresetId);
                }
            }
            Assert.AreEqual(7, males, "Devem existir exatamente 7 corpos masculinos (M01..M07).");
            Assert.AreEqual(7, females, "Devem existir exatamente 7 corpos femininos (F01..F07).");

            Assert.AreEqual(2, AvatarPresetCatalog.StarterClasses.Length, "Avatar deve iniciar nas 2 classes Grau G1.");
            Assert.AreEqual(AvatarCustomizationData.StarterClassSucateiro, AvatarPresetCatalog.StarterClasses[0].ClassId);
            Assert.AreEqual(AvatarCustomizationData.StarterClassBioAlquimista, AvatarPresetCatalog.StarterClasses[1].ClassId);

            // Validação Unicode (PT, FR, DE, ZH, AR) — 3 a 16 caracteres
            string[] validNames = { "Orion", "João-Éter", "Amélie", "Kael'Vyr", "星尘旅者", "نور_السماء" };
            for (int i = 0; i < validNames.Length; i++)
            {
                Assert.IsTrue(AvatarCustomizationData.ValidateDisplayName(validNames[i], out string cleaned, out string err),
                    $"Nome '{validNames[i]}' deveria ser válido (err={err}).");
                Assert.IsFalse(string.IsNullOrWhiteSpace(cleaned));
            }

            // Rejeições obrigatórias: curto (<3), longo (>16), vazio, tags HTML/RichText e barras
            Assert.IsFalse(AvatarCustomizationData.ValidateDisplayName("", out _, out _));
            Assert.IsFalse(AvatarCustomizationData.ValidateDisplayName("Ab", out _, out _));
            Assert.IsFalse(AvatarCustomizationData.ValidateDisplayName("NomeExtremamenteLongoDemais", out _, out _));
            Assert.IsFalse(AvatarCustomizationData.ValidateDisplayName("<color=red>X</color>", out _, out _));
            Assert.IsFalse(AvatarCustomizationData.ValidateDisplayName("Kael/Admin", out _, out _));

            // Sanitize corrige preset e arquétipo coerentes
            var draft = new AvatarCustomizationData
            {
                BodyPresetId = "f06",
                GenderArchetype = AvatarGenderArchetype.Male, // inconsistente de propósito
                DisplayName = "  Lyra  ",
                ArcanaClassId = "BIO_ALQUIMISTA",
                CanonicalAllyId = "aelira",
                PreferredSaveSlot = 99
            };
            draft.Sanitize();
            Assert.AreEqual("F06", draft.BodyPresetId);
            Assert.AreEqual(AvatarGenderArchetype.Female, draft.GenderArchetype);
            Assert.AreEqual("Lyra", draft.DisplayName);
            Assert.AreEqual(AvatarCustomizationData.StarterClassBioAlquimista, draft.ArcanaClassId);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyAelira, draft.CanonicalAllyId);
            Assert.AreEqual(1, draft.PreferredSaveSlot);
        }

        [Test]
        public void GameSession_PTDupla_AvatarSlot1_CanonicalAllySlot2_PreservesCodexAndRelics()
        {
            var session = new GameSession(4201);
            var custom = new AvatarCustomizationData
            {
                IsConfigured = true,
                BodyPresetId = "F04",
                GenderArchetype = AvatarGenderArchetype.Female,
                DisplayName = "Nyxara",
                ArcanaClassId = AvatarCustomizationData.StarterClassBioAlquimista,
                CanonicalAllyId = AvatarCustomizationData.CanonicalAllyAelira,
                PreferredSaveSlot = 2
            };

            var res = session.ConfigureNewGameAvatar(custom);
            Assert.IsTrue(res.Ok, res.Message);
            Assert.IsNotNull(session.Avatar);
            Assert.IsTrue(session.Avatar.IsConfigured);
            Assert.AreEqual("F04", session.Avatar.BodyPresetId);
            Assert.GreaterOrEqual(session.PlayerSquad.Count, 2, "PT deve conter Avatar (Slot 1) + Aliado Canônico (Slot 2).");

            // Slot PT 1: Avatar Customizado
            var slot1 = session.PlayerSquad[0];
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, slot1.UnitId);
            Assert.AreEqual("Nyxara", slot1.Name);
            Assert.AreEqual("F04", slot1.BodyPresetId);
            Assert.IsFalse(slot1.IsCanonicalAlly);
            Assert.AreEqual(AvatarCustomizationData.StarterClassBioAlquimista, slot1.ArcanaClassId);
            Assert.AreNotEqual(DestinyCrystalGems.SwordOfDestinyItemId, slot1.EquippedWeaponId,
                "A Espada do Destino (0/7) pertence ao Protagonista Canônico no Slot PT 2.");

            // Slot PT 2: Protagonista Canônico (Aelira) portando Espada do Destino + Anel Dimensional
            var slot2 = session.PlayerSquad[1];
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, slot2.UnitId);
            Assert.AreEqual("Aelira", slot2.Name);
            Assert.IsTrue(slot2.IsCanonicalAlly);
            Assert.AreEqual(DestinyCrystalGems.SwordOfDestinyItemId, slot2.EquippedWeaponId);
            Assert.AreEqual("key_anel_dimensional", slot2.EquippedRingId);

            // Codex e diálogos "luminoso" preservam o Herdeiro Canônico de ANU
            Assert.IsNotNull(session.MainStory);
            Assert.AreEqual("Aelira", session.MainStory.ProtagonistCustomName);
            Assert.IsTrue(session.MainStory.ProtagonistIsFemale);
            Assert.IsTrue(session.MainStory.ActiveBearerName.Contains("Aelira"));

            // Valerius Korr entra no Slot PT 3 respeitando limite de até 5 heróis sem expulsar PT1/PT2
            var valerius = session.EnsureValeriusKorrInPlayerSquad();
            Assert.IsNotNull(valerius);
            Assert.LessOrEqual(session.PlayerSquad.Count, GameSession.MaxActivePartySize);
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, session.PlayerSquad[0].UnitId);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, session.PlayerSquad[1].UnitId);
        }

        [Test]
        public void SaveRepository_RoundTripsVersion5Avatar_AndMigratesLegacySavesSafely()
        {
            var repo = new LocalJsonSaveRepository();

            // 1. Round-trip Version 5 completo com Avatar Customizado + PT Dupla
            var s5 = new GameSession(9012);
            var custom = new AvatarCustomizationData
            {
                IsConfigured = true,
                BodyPresetId = "M05",
                GenderArchetype = AvatarGenderArchetype.Male,
                DisplayName = "Caelum",
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael,
                PreferredSaveSlot = 3
            };
            Assert.IsTrue(s5.ConfigureNewGameAvatar(custom).Ok);
            string jsonV5 = repo.SerializeToJson(s5);
            Assert.IsTrue(jsonV5.Contains("\"Version\": 5") || jsonV5.Contains("\"Version\":5"), "Save novo deve gravar Version 5.");
            Assert.IsTrue(jsonV5.Contains("M05"));
            Assert.IsTrue(jsonV5.Contains("Caelum"));

            var restored5 = new GameSession(1111);
            repo.DeserializeFromJson(restored5, jsonV5);
            Assert.IsNotNull(restored5.Avatar);
            Assert.IsTrue(restored5.Avatar.IsConfigured);
            Assert.AreEqual("M05", restored5.Avatar.BodyPresetId);
            Assert.AreEqual("Caelum", restored5.Avatar.DisplayName);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyKael, restored5.Avatar.CanonicalAllyId);
            Assert.AreEqual(3, restored5.Avatar.PreferredSaveSlot);
            Assert.GreaterOrEqual(restored5.PlayerSquad.Count, 2);
            Assert.AreEqual("Caelum", restored5.PlayerSquad[0].Name);
            Assert.AreEqual("Kael", restored5.PlayerSquad[1].Name);
            Assert.IsTrue(restored5.PlayerSquad[1].IsCanonicalAlly);

            // 2. Migração retrocompatível de save antigo (sem campo Avatar / Version 4)
            var legacySession = new GameSession(3003);
            legacySession.ConfigureNewGameHero("Lyra Solis", isFemale: true);
            string legacyJson = repo.SerializeToJson(legacySession)
                .Replace("\"Version\": 5", "\"Version\": 4")
                .Replace("\"IsConfigured\": true", "\"IsConfigured\": false");

            var migrated = new GameSession(4004);
            repo.DeserializeFromJson(migrated, legacyJson);
            Assert.IsNotNull(migrated.Avatar, "Save legado deve receber AvatarCustomizationData migrado sem erro.");
            Assert.IsFalse(migrated.Avatar.IsConfigured, "Migração legada não deve sobrescrever destrutivamente a party antiga.");
            Assert.AreEqual("F01", migrated.Avatar.BodyPresetId);
            Assert.AreEqual(AvatarGenderArchetype.Female, migrated.Avatar.GenderArchetype);
            Assert.AreEqual("Lyra Solis", migrated.Avatar.DisplayName);
            Assert.AreEqual("Lyra Solis", migrated.PlayerSquad[0].Name);
        }

        [Test]
        public void AvatarCoverageRules_AggregatesSlots_BlendShapes_ShaderMasks_AndGenderedPaths()
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero_avatar",
                Name = "Orion",
                EquippedHeadpieceId = "elm_t5_mascara_singularidade",
                EquippedArmorId = "arm_t1_colete_colono",
                EquippedGlovesId = "luv_t1_luvas_taticas",
                EquippedLegShinKneeId = "cal_t1_calcas_colono",
                EquippedFeetId = "bot_t1_grevas_campo"
            };

            BodyCoverageMask fullMask = AvatarCoverageRules.ComputeCoverageMask(unit);
            Assert.IsTrue((fullMask & BodyCoverageMask.Torso) != 0);
            Assert.IsTrue((fullMask & BodyCoverageMask.Arms) != 0);
            Assert.IsTrue((fullMask & BodyCoverageMask.Hands) != 0);
            Assert.IsTrue((fullMask & BodyCoverageMask.Legs) != 0);
            Assert.IsTrue((fullMask & BodyCoverageMask.Feet) != 0);
            Assert.IsTrue((fullMask & BodyCoverageMask.HideHair) != 0);
            Assert.IsTrue((fullMask & BodyCoverageMask.HideHead) != 0, "Máscara fechada deve ativar HideHead.");

            // Visor aberto oculta apenas cabelo, mantendo cabeça/rosto visíveis
            var visorUnit = new CombatUnitState { EquippedHeadpieceId = "elm_t1_visor_explorador" };
            BodyCoverageMask visorMask = AvatarCoverageRules.ComputeCoverageMask(visorUnit);
            Assert.IsTrue((visorMask & BodyCoverageMask.HideHair) != 0);
            Assert.IsFalse((visorMask & BodyCoverageMask.HideHead) != 0);

            // 5 BlendShapes (Shrink_*)
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Torso"), 0.01f);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Arms"), 0.01f);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Hands"), 0.01f);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Legs"), 0.01f);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Feet"), 0.01f);
            Assert.AreEqual(0f, AvatarCoverageRules.GetBlendShapeWeight(BodyCoverageMask.None, "Shrink_Torso"), 0.01f);

            // Máscaras do shader URP PD_ModularBodyPBR
            var covered = AvatarCoverageRules.GetShaderCoveredZones(fullMask);
            Assert.AreEqual(1f, covered.X, 0.01f);
            Assert.AreEqual(1f, covered.Y, 0.01f);
            Assert.AreEqual(1f, covered.Z, 0.01f);

            var discard = AvatarCoverageRules.GetShaderDiscardMask(fullMask);
            Assert.AreEqual(1f, discard.X, 0.01f); // HideHair (0.35)
            Assert.AreEqual(1f, discard.Y, 0.01f); // Hands (0.70)
            Assert.AreEqual(1f, discard.Z, 0.01f); // Feet (1.00)
            Assert.AreEqual(1f, discard.W, 0.01f); // HideHead

            // Normalização de nomes de ossos Mixamo/Armature e caminhos _M/_F
            Assert.AreEqual("Hips", AvatarCoverageRules.NormalizeBoneName("mixamorig:Hips"));
            Assert.AreEqual("LeftForeArm", AvatarCoverageRules.NormalizeBoneName("Armature|LeftForeArm"));
            Assert.AreEqual("Head", AvatarCoverageRules.NormalizeBoneName("Root/Spine/Neck/Head"));

            Assert.AreEqual("Models/Equipment/arm_t1_colete_colono_M",
                AvatarCoverageRules.ResolveGenderedModelPath("Models/Equipment/arm_t1_colete_colono", AvatarGenderArchetype.Male));
            Assert.AreEqual("Models/Equipment/arm_t1_colete_colono_F",
                AvatarCoverageRules.ResolveGenderedModelPath("Models/Equipment/arm_t1_colete_colono_M", AvatarGenderArchetype.Female));

            // Metadados visuais de bota (soleThickness) e luva (gloveOuterRadiusOffset)
            var bootSpec = AvatarCoverageRules.ResolveVisualSpec(EquipmentSlot.Feet, "bot_t1_grevas_campo");
            var gloveSpec = AvatarCoverageRules.ResolveVisualSpec(EquipmentSlot.Gloves, "luv_t1_luvas_taticas");
            Assert.IsNotNull(bootSpec);
            Assert.Greater(bootSpec.SoleThicknessMeters, 0f);
            Assert.IsNotNull(gloveSpec);
            Assert.Greater(gloveSpec.GloveOuterRadiusOffsetMeters, 0f);
        }

        [Test]
        public void Localization_AllSevenLanguages_TranslateCharacterCreationKeys()
        {
            GameLanguage[] allLangs =
            {
                GameLanguage.BR, GameLanguage.EN, GameLanguage.PT,
                GameLanguage.FR, GameLanguage.AL, GameLanguage.CH, GameLanguage.AR
            };
            string[] coreKeys =
            {
                "DESPERTAR DO ÉTER — CRIAÇÃO DE AVATAR",
                "IDENTIDADE FÍSICA (14 CORPOS)",
                "CLASSE ARCANA INICIAL (G1)",
                "INICIAR JORNADA",
                "CONFIRMAR PACTO DO ÉTER"
            };

            foreach (var lang in allLangs)
            {
                foreach (var key in coreKeys)
                {
                    string translated = LocalizationCatalog.TranslateText(key, lang);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(translated), $"Tradução vazia para '{key}' em {lang}.");
                    if (lang == GameLanguage.EN || lang == GameLanguage.FR || lang == GameLanguage.AL || lang == GameLanguage.CH || lang == GameLanguage.AR)
                    {
                        Assert.AreNotEqual(key, translated, $"Chave '{key}' não traduzida em {lang}.");
                    }
                }
            }
        }

        [Test]
        public void AvatarCreationScreenController_Builds14BodyUI_AndPreservesUnarmedVitrine()
        {
            var host = new GameObject("TestAvatarCreationScreenHost");
            try
            {
                var mgr = host.AddComponent<UIThemeAndPanelManager>();
                mgr.EnsureInitialized();

                var stage = host.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();
                Assert.IsFalse(Hero3DInspectionStage.ShowWeaponsOnStage, "Trava inviolável: vitrine 3D deve permanecer sempre desarmada.");

                var login = host.AddComponent<LoginAndMainMenuPanel>();
                login.SetHeroInspectionStage(stage);
                login.Initialize(mgr);

                mgr.OpenExclusive(ExclusivePanelId.HeroCreation);
                Assert.AreEqual(ExclusivePanelId.HeroCreation, mgr.ActivePanel);
                Assert.IsNotNull(login.AvatarCreationController);

                var root = login.AvatarCreationController.RootElement;
                Assert.IsNotNull(root);

                // Verifica todos os 14 slots de corpo na grade 2x7
                for (int i = 0; i < AvatarPresetCatalog.AllPresets.Length; i++)
                {
                    string id = AvatarPresetCatalog.AllPresets[i].PresetId;
                    Assert.IsNotNull(root.Q<Button>("cc_body_slot_" + id), $"Botão do corpo {id} ausente na grade 2x7.");
                }

                // Seleções de corpo, classe, aliado, traje e confirmação do pacto
                var ctrl = login.AvatarCreationController;
                ctrl.SelectBodyPreset("F03");
                ctrl.SelectStarterClass(AvatarCustomizationData.StarterClassBioAlquimista);
                ctrl.SelectCanonicalAlly(AvatarCustomizationData.CanonicalAllyAelira);
                ctrl.SetDisplayName("Seraphina");

                Assert.AreEqual(AvatarPreviewAttireMode.BaseUndersuit, ctrl.CurrentAttireMode);
                ctrl.CycleAttirePreview(+1);
                Assert.AreEqual(AvatarPreviewAttireMode.StarterG1Armor, ctrl.CurrentAttireMode);
                ctrl.CycleAttirePreview(+1);
                Assert.AreEqual(AvatarPreviewAttireMode.MasterG5Preview, ctrl.CurrentAttireMode);

                Assert.IsFalse(Hero3DInspectionStage.ShowWeaponsOnStage, "Mesmo após pré-visualizar G5, vitrine 3D continua estritamente desarmada.");

                AvatarCustomizationData confirmed = null;
                login.OnAvatarCustomizationConfirmed += d => confirmed = d;
                ctrl.OpenConfirmationModal();
                Assert.IsTrue(ctrl.IsConfirmPopupOpen);
                ctrl.ConfirmPactAndStart();

                Assert.IsNotNull(confirmed, "Confirmar pacto deve disparar OnAvatarCustomizationConfirmed.");
                Assert.AreEqual("F03", confirmed.BodyPresetId);
                Assert.AreEqual(AvatarGenderArchetype.Female, confirmed.GenderArchetype);
                Assert.AreEqual("Seraphina", confirmed.DisplayName);
                Assert.AreEqual(AvatarCustomizationData.StarterClassBioAlquimista, confirmed.ArcanaClassId);
                Assert.AreEqual(AvatarCustomizationData.CanonicalAllyAelira, confirmed.CanonicalAllyId);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
