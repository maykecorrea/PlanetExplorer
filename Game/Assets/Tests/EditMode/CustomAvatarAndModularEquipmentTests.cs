using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Characters;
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

            // Início: Avatar escolhido + protagonista oficial (Aelira, escolhida na criação) no Nv. 1; sem Valerius Korr nem Aria!
            Assert.AreEqual(2, session.PlayerSquad.Count, "Campanha nova começa com o Avatar + o protagonista oficial (Kael/Aelira).");
            Assert.AreEqual(0, session.ReserveSquad.Count);
            Assert.AreEqual(2, session.Party.Count, "Party FFXI deve iniciar com Líder + protagonista (sem party_valerius default).");
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, session.PlayerSquad[1].UnitId);
            Assert.AreEqual(1, session.PlayerSquad[1].Level);

            // SyncStoryPartySquadForChapter01 e StartChapter01KharDunCampaign NÃO duplicam o protagonista nem injetam Valerius antes do evento!
            session.SyncStoryPartySquadForChapter01();
            Assert.AreEqual(2, session.PlayerSquad.Count, "SyncStoryPartySquadForChapter01 não pode duplicar o protagonista nem injetar Valerius Korr.");
            session.StartChapter01KharDunCampaign();
            Assert.AreEqual(2, session.PlayerSquad.Count, "Início do Capítulo 1 permanece com Avatar + protagonista até o jogador encontrar o Valerius.");

            // Slot PT 1: Avatar Customizado
            var slot1 = session.PlayerSquad[0];
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, slot1.UnitId);
            Assert.AreEqual("Nyxara", slot1.Name);
            Assert.AreEqual("F04", slot1.BodyPresetId);
            Assert.IsFalse(slot1.IsCanonicalAlly);
            Assert.IsFalse(slot1.IsSeasonalEventMember);
            Assert.AreEqual(AvatarCustomizationData.StarterClassBioAlquimista, slot1.ArcanaClassId);

            // Codex e diálogos "luminoso" preservam o Herdeiro da Crônica (NPC de eventos)
            Assert.IsNotNull(session.MainStory);
            Assert.AreEqual("Aelira", session.MainStory.ProtagonistCustomName);
            Assert.IsTrue(session.MainStory.ProtagonistIsFemale);
            Assert.IsTrue(session.MainStory.ActiveBearerName.Contains("Aelira"));

            // Personagem Principal (Aelira), Lendário (Angelica) e Classe NPC (Vanguarda) entram e saem APENAS por eventos sazonais!
            var eventAelira = session.JoinSeasonalCanonicalAllyForEvent("evt_eclipse_anu", forceFemale: true);
            Assert.IsNotNull(eventAelira);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, eventAelira.UnitId);
            Assert.IsTrue(eventAelira.IsCanonicalAlly);
            Assert.IsTrue(GameSession.IsPermanentProtagonistCompanion(eventAelira), "Aelira já é companheira permanente: o evento não a torna sazonal.");
            Assert.IsFalse(eventAelira.IsSeasonalEventMember);

            var eventAngelica = session.JoinSeasonalLegendaryForEvent("paladina_solar", "evt_eclipse_anu");
            var eventVanguarda = session.JoinSeasonalClassNpcForEvent("vanguarda", "Sentinela Orbital", "evt_eclipse_anu");
            Assert.IsNotNull(eventAngelica);
            Assert.IsNotNull(eventVanguarda);
            Assert.AreEqual(4, session.PlayerSquad.Count, "Avatar + protagonista permanente + 2 aliados sazonais do evento devem estar ativos.");

            // Equipa item do jogador no aliado sazonal e simula TAB para ele antes do evento encerrar
            eventVanguarda.EquippedGlovesId = "luv_t1_luvas_taticas";
            Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(session.PlayerSquad, out _, out _, out _));

            // Fim do evento: todos os aliados sazonais saem, item volta à bolsa e Avatar volta a liderar solo!
            int left = session.LeaveSeasonalEventCompanions("evt_eclipse_anu");
            Assert.AreEqual(2, left, "Só Angelica e a Vanguarda saem; a Aelira permanente fica.");
            Assert.AreEqual(2, session.PlayerSquad.Count, "Ao encerrar o evento, a PT volta a ter Avatar + protagonista.");
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, session.PlayerSquad[0].UnitId);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, session.PlayerSquad[1].UnitId);
            Assert.GreaterOrEqual(session.Inventory.GetCount("luv_t1_luvas_taticas"), 1,
                "Equipamento do jogador no aliado sazonal deve retornar com segurança à bolsa ao sair do evento.");

            // Valerius Korr só entra quando realmente recrutado pelo evento narrativo
            session.Chapter01Trilogy.RecruitValeriusKorrAtEastGate();
            session.SyncStoryPartySquadForChapter01();
            Assert.AreEqual(3, session.PlayerSquad.Count);
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, session.PlayerSquad[0].UnitId);
            Assert.AreEqual("party_valerius", session.PlayerSquad[1].UnitId, "Valerius assume o slot 2 (parceiro de mundo).");
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, session.PlayerSquad[2].UnitId, "O protagonista continua na PT, no slot 3.");
        }

        [Test]
        public void SaveRepository_RoundTripsVersion5Avatar_AndMigratesLegacySavesSafely()
        {
            var repo = new LocalJsonSaveRepository();

            // 1. Round-trip Version 5 completo com Avatar Customizado Solo (sem Kael nem Valerius não-recrutado!)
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
            Assert.AreEqual(2, restored5.PlayerSquad.Count, "Save restaurado: Avatar + Kael permanente (uma vez), sem Valerius Korr.");
            Assert.AreEqual("Caelum", restored5.PlayerSquad[0].Name);
            Assert.IsTrue(GameSession.IsPermanentProtagonistCompanion(restored5.PlayerSquad[1]));

            // 1b. Auto-cura de save antigo afetado pelo bug (tinha Kael fixo não-sazonal + Valerius não recrutado)
            s5.PlayerSquad.RemoveRange(1, s5.PlayerSquad.Count - 1);
            s5.PlayerSquad.Add(new CombatUnitState
            {
                UnitId = AvatarCustomizationData.CanonicalAllyUnitIdKael,
                Name = "Kael",
                IsCanonicalAlly = true,
                IsSeasonalEventMember = false,
                IsPlayerTeam = true
            });
            s5.PlayerSquad.Add(new CombatUnitState
            {
                UnitId = "party_valerius",
                Name = "Valerius Korr",
                ArcanaClassId = PartyCompanionIds.ValeriusLegendaryId,
                IsSeasonalEventMember = false,
                IsPlayerTeam = true
            });
            string buggyJson = repo.SerializeToJson(s5);
            var autoHealed = new GameSession(2222);
            repo.DeserializeFromJson(autoHealed, buggyJson);
            Assert.AreEqual(2, autoHealed.PlayerSquad.Count,
                "Save afetado pelo bug antigo (Kael sem marca + Valerius não recrutado) deve auto-curar para Avatar + um único Kael permanente.");
            Assert.AreEqual("Caelum", autoHealed.PlayerSquad[0].Name);
            Assert.IsTrue(GameSession.IsPermanentProtagonistCompanion(autoHealed.PlayerSquad[1]));
            Assert.IsNull(autoHealed.FindRosterUnit("party_valerius"));

            // 1c. Aliado sazonal de evento ativo sobrevive intacto ao Save/Load
            s5.PlayerSquad.RemoveRange(1, s5.PlayerSquad.Count - 1);
            s5.JoinSeasonalLegendaryForEvent("paladina_solar", "evt_star_conclave");
            string seasonalJson = repo.SerializeToJson(s5);
            var restoredSeasonal = new GameSession(3333);
            repo.DeserializeFromJson(restoredSeasonal, seasonalJson);
            var restoredAngelica = restoredSeasonal.FindRosterUnit("party_paladina_solar");
            Assert.IsNotNull(restoredAngelica, "Aliado sazonal de evento ativo deve persistir no Save/Load.");
            Assert.IsTrue(restoredAngelica.IsSeasonalEventMember);
            Assert.AreEqual("evt_star_conclave", restoredAngelica.SeasonalEventId);
            Assert.AreEqual(3, restoredSeasonal.PlayerSquad.Count, "Avatar + Kael permanente + aliado do evento.");
            Assert.IsTrue(GameSession.IsPermanentProtagonistCompanion(restoredSeasonal.FindRosterUnit(AvatarCustomizationData.CanonicalAllyUnitIdKael)));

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
                EquippedArmorId = "arm_t1_traje_orbital",
                EquippedGlovesId = "luv_t1_luvas_taticas",
                EquippedLegShinKneeId = "cal_t1_calcas_colono",
                EquippedFeetId = "bot_t1_grevas_campo"
            };

            // Peitoral sem manga + luvas NÃO podem encolher ou escurecer os braços (previne braços pretos/palito).
            BodyCoverageMask sleevelessMask = AvatarCoverageRules.ComputeCoverageMask(unit);
            Assert.IsTrue((sleevelessMask & BodyCoverageMask.Torso) != 0);
            Assert.IsFalse((sleevelessMask & BodyCoverageMask.Arms) != 0, "Peitoral sem manga e luvas não devem encolher/escurecer os braços.");
            Assert.IsTrue((sleevelessMask & BodyCoverageMask.Hands) != 0);
            Assert.IsTrue((sleevelessMask & BodyCoverageMask.Legs) != 0);
            Assert.IsTrue((sleevelessMask & BodyCoverageMask.Feet) != 0);
            Assert.IsTrue((sleevelessMask & BodyCoverageMask.HideHair) != 0);
            Assert.IsTrue((sleevelessMask & BodyCoverageMask.HideHead) != 0, "Máscara fechada deve ativar HideHead.");

            // Com slot de Braço/Manga equipado, BodyCoverageMask.Arms passa a ser ativado corretamente
            unit.EquippedArmId = "brac_t1_mangas_taticas";
            BodyCoverageMask fullMask = AvatarCoverageRules.ComputeCoverageMask(unit);
            Assert.IsTrue((fullMask & BodyCoverageMask.Arms) != 0, "Slot Arm explícito deve ativar BodyCoverageMask.Arms.");

            // Coroas e diademas abertos preservam cabelo e rosto visíveis (nunca deixam careca)
            var crownUnit = new CombatUnitState { EquippedHeadpieceId = "elm_t4_coroa_estelar" };
            Assert.AreEqual(BodyCoverageMask.None, AvatarCoverageRules.ComputeCoverageMask(crownUnit),
                "Coroa aberta não deve ocultar cabelo nem cabeça.");
            var diademUnit = new CombatUnitState { EquippedHeadpieceId = "elm_t3_diadema_astral" };
            Assert.AreEqual(BodyCoverageMask.None, AvatarCoverageRules.ComputeCoverageMask(diademUnit),
                "Diadema aberta não deve ocultar cabelo nem cabeça.");

            // Visor aberto oculta apenas cabelo, mantendo cabeça/rosto visíveis
            var visorUnit = new CombatUnitState { EquippedHeadpieceId = "elm_t1_visor_explorador" };
            BodyCoverageMask visorMask = AvatarCoverageRules.ComputeCoverageMask(visorUnit);
            Assert.IsTrue((visorMask & BodyCoverageMask.HideHair) != 0);
            Assert.IsFalse((visorMask & BodyCoverageMask.HideHead) != 0);

            // Capuz & Máscara fechados (ex.: elm_t1_lt_espectro) ocultam cabelo e cabeça (sem cabelo vazando no capuz)
            var hoodMaskUnit = new CombatUnitState { EquippedHeadpieceId = "elm_t1_lt_espectro" };
            BodyCoverageMask hoodMask = AvatarCoverageRules.ComputeCoverageMask(hoodMaskUnit);
            Assert.IsTrue((hoodMask & BodyCoverageMask.HideHair) != 0);
            Assert.IsTrue((hoodMask & BodyCoverageMask.HideHead) != 0);

            // 5 BlendShapes (Shrink_*)
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Torso"), 0.01f);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Arms"), 0.01f);
            Assert.AreEqual(0f, AvatarCoverageRules.GetBlendShapeWeight(sleevelessMask, "Shrink_Arms"), 0.01f);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Hands"), 0.01f);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Legs"), 0.01f);
            Assert.AreEqual(100f, AvatarCoverageRules.GetBlendShapeWeight(fullMask, "Shrink_Feet"), 0.01f);
            Assert.AreEqual(0f, AvatarCoverageRules.GetBlendShapeWeight(BodyCoverageMask.None, "Shrink_Torso"), 0.01f);

            // Máscaras do shader URP PD_ModularBodyPBR
            var covered = AvatarCoverageRules.GetShaderCoveredZones(fullMask);
            Assert.AreEqual(1f, covered.X, 0.01f);
            Assert.AreEqual(1f, covered.Y, 0.01f);
            Assert.AreEqual(1f, covered.Z, 0.01f);
            Assert.AreEqual(0f, AvatarCoverageRules.GetShaderCoveredZones(sleevelessMask).Y, 0.01f,
                "Sem armadura de manga, zona dos braços no shader deve permanecer descoberta (0).");

            var discard = AvatarCoverageRules.GetShaderDiscardMask(fullMask);
            Assert.AreEqual(1f, discard.X, 0.01f); // HideHair (0.35)
            Assert.AreEqual(1f, discard.Y, 0.01f); // Hands (0.70)
            Assert.AreEqual(1f, discard.Z, 0.01f); // Feet (1.00)
            Assert.AreEqual(1f, discard.W, 0.01f); // HideHead

            // Normalização de nomes de ossos Mixamo/Armature e caminhos _M/_F
            Assert.AreEqual("Hips", AvatarCoverageRules.NormalizeBoneName("mixamorig:Hips"));
            Assert.AreEqual("LeftForeArm", AvatarCoverageRules.NormalizeBoneName("Armature|LeftForeArm"));
            Assert.AreEqual("Head", AvatarCoverageRules.NormalizeBoneName("Root/Spine/Neck/Head"));

            Assert.AreEqual("Models/Equipment/arm_t1_traje_orbital_M",
                AvatarCoverageRules.ResolveGenderedModelPath("Models/Equipment/arm_t1_traje_orbital", AvatarGenderArchetype.Male));
            Assert.AreEqual("Models/Equipment/arm_t1_traje_orbital_F",
                AvatarCoverageRules.ResolveGenderedModelPath("Models/Equipment/arm_t1_traje_orbital_M", AvatarGenderArchetype.Female));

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
                "CONFIRMAR PERSONAGEM",
                "CONFIRMAR E INICIAR"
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
                Assert.IsNotNull(root.Q<VisualElement>("cc_stage_3d_layer"), "Camada full-screen do palco 3D deve existir atrás dos modais.");
                Assert.AreEqual("avatar_f03", stage.ActiveProfileId, "Ao selecionar F03 na criação de avatar, o palco deve aplicar o idle natural exclusivo de F03.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void CustomAvatars14_HaveDistinctNaturalGroundedIdles_WithValidClipsAndUprightPosture()
        {
            var seenSignatures = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < AvatarPresetCatalog.AllPresets.Length; i++)
            {
                var preset = AvatarPresetCatalog.AllPresets[i];
                string presetId = preset.PresetId;
                string expectedId = "avatar_" + presetId.ToLowerInvariant();
                string expectedClip = preset.Gender == AvatarGenderArchetype.Female
                    ? PlanetDiscover.Presentation.CharacterIdlePersonalityCatalog.IdleParadoFeminino
                    : PlanetDiscover.Presentation.CharacterIdlePersonalityCatalog.IdleParadoMasculino;

                Assert.AreEqual(expectedId, PlanetDiscover.Presentation.CharacterIdlePersonalityCatalog.ResolveId(presetId), presetId);
                Assert.AreEqual(expectedId, PlanetDiscover.Presentation.CharacterIdlePersonalityCatalog.ResolveId("Avatar_" + presetId), presetId);

                var p = PlanetDiscover.Presentation.CharacterIdlePersonalityCatalog.Get(presetId);
                Assert.IsNotNull(p, $"Personalidade oficial ausente para {presetId}.");
                Assert.IsTrue(p.PureClipIdle, $"{presetId} deve usar PureClipIdle oficial por gênero.");
                Assert.IsFalse(p.AuthoredPose, $"{presetId} não deve usar pose autorada legada.");
                Assert.IsFalse(p.FreeHandHip, $"{presetId} não deve forçar punho rígido na cintura.");
                Assert.AreEqual(expectedClip, p.ClipName, $"{presetId} deve tocar {expectedClip}.");
                Assert.AreEqual(0f, p.LevitateMeters, 1e-6f, $"{presetId} deve ficar firmemente plantado no piso.");
                Assert.GreaterOrEqual(p.BreathPeriod, 3.5f, $"{presetId} respiração natural >= 3.5s.");
                var clip = PlanetDiscover.Presentation.HeroAnimationController.LoadClipByResourceName(p.ClipName);
                Assert.IsNotNull(clip, $"{presetId}: clip oficial ausente '{p.ClipName}'.");
                Assert.IsTrue(clip.humanMotion && clip.isLooping, $"{presetId}: '{p.ClipName}' deve ser Humanoid em loop.");

                Assert.IsTrue(seenSignatures.Add(p.Signature), $"{presetId} duplicou assinatura de fase/idle.");
            }
            Assert.AreEqual(14, seenSignatures.Count);
        }

        [Test]
        public void Hero3DStage_HasFivePointStudioLighting_ContactShadow_AndPedestalFramingCalibration()
        {
            var host = new GameObject("TestHero3DStageLightingAndPedestal");
            try
            {
                var stage = host.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();

                Assert.IsNotNull(stage.StudioKeyLight, "Luz Key frontal obrigatória no palco 3D.");
                Assert.IsNotNull(stage.StudioFillLight, "Luz Fill suave obrigatória no palco 3D.");
                Assert.IsNotNull(stage.StudioRimLight, "Luz Rim ciano obrigatória no palco 3D.");
                Assert.IsNotNull(stage.StudioFaceBeautyLight, "Luz Point Beauty Dish de rosto obrigatória para eliminar silhueta preta.");
                Assert.IsNotNull(stage.StudioPedestalBounceLight, "Luz Point de rebote ciano do pedestal obrigatória.");
                Assert.IsNotNull(stage.ContactShadowDisc, "Disco de sombra de contato sob os pés obrigatório.");
                Assert.GreaterOrEqual(stage.StudioKeyLight.intensity, 2.0f);
                Assert.AreEqual(LightType.Point, stage.StudioFaceBeautyLight.type);
                Assert.AreEqual(LightType.Point, stage.StudioPedestalBounceLight.type);

                // Calibração do pedestal em 16:9 / 4:3 e ultrawide 21:9
                AvatarCreationScreenController.ComputePedestalFramingForViewport(1920f, 1080f, out float head169, out float feet169);
                Assert.That(feet169, Is.InRange(0.74f, 0.79f), "Em 16:9, solas devem pousar no centro do disco luminoso (~75.8%).");
                Assert.That(head169, Is.InRange(0.11f, 0.18f));

                AvatarCreationScreenController.ComputePedestalFramingForViewport(1024f, 754f, out float head43, out float feet43);
                Assert.AreEqual(feet169, feet43, 0.001f, "Aspectos <= 16:9 preservam escala vertical 1:1 com scale-and-crop.");

                AvatarCreationScreenController.ComputePedestalFramingForViewport(2560f, 1080f, out _, out float feet219);
                Assert.Greater(feet219, feet169, "Em ultrawide 21:9, pés acompanham o deslocamento vertical do scale-and-crop.");

                stage.SetViewportFraming(head169, feet169);
                Assert.AreEqual(feet169, stage.ActiveFeetViewportFromTop, 0.001f);
                stage.ResetDefaultViewportFraming();
                Assert.AreEqual(Hero3DInspectionStage.FeetViewportFromTop, stage.ActiveFeetViewportFromTop, 0.001f);

                // Shader PD_ModularBodyPBR deve suportar Forward+ (_CLUSTER_LIGHT_LOOP) e piso natural de pele
                string shaderPath = System.IO.Path.Combine(Application.dataPath, "Resources/Shaders/PD_ModularBodyPBR.shader");
                Assert.IsTrue(System.IO.File.Exists(shaderPath), shaderPath);
                string shaderSrc = System.IO.File.ReadAllText(shaderPath);
                Assert.IsTrue(shaderSrc.Contains("_CLUSTER_LIGHT_LOOP"), "PD_ModularBodyPBR precisa compilar _CLUSTER_LIGHT_LOOP para URP Forward+.");
                Assert.IsTrue(shaderSrc.Contains("_REFLECTION_PROBE_BLENDING"), "PD_ModularBodyPBR precisa suportar Reflection Probes.");
                Assert.IsTrue(shaderSrc.Contains("_SkinAmbientFloor"), "PD_ModularBodyPBR precisa de piso mínimo de GI hemisférico na pele.");
                Assert.IsTrue(shaderSrc.Contains("_SkinSubsurfaceWrap"), "PD_ModularBodyPBR precisa de wrap difuso quente suave na pele.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AvatarCreationScreen_AAARightAndLeftModals_HaveTarotCards_Painter2DBars_CleanAttirePills_AndSymmetrical2x7Grid()
        {
            var host = new GameObject("TestAvatarCreationAAAModals");
            try
            {
                var mgr = host.AddComponent<UIThemeAndPanelManager>();
                mgr.EnsureInitialized();

                var stage = host.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();

                var login = host.AddComponent<LoginAndMainMenuPanel>();
                login.SetHeroInspectionStage(stage);
                login.Initialize(mgr);
                mgr.OpenExclusive(ExclusivePanelId.HeroCreation);

                var ctrl = login.AvatarCreationController;
                Assert.IsNotNull(ctrl);
                var root = ctrl.RootElement;
                Assert.IsNotNull(root);

                // 1. Três novas molduras AAA esculpidas presentes em Resources/UI/CharacterCreation/
                Assert.IsNotNull(Resources.Load<Texture2D>(AvatarCreationScreenController.ResourceDir + "frame_cc_subpanel_cosmic"),
                    "frame_cc_subpanel_cosmic.png ausente em Resources/UI/CharacterCreation/.");
                Assert.IsNotNull(Resources.Load<Texture2D>(AvatarCreationScreenController.ResourceDir + "frame_cc_class_card_idle"),
                    "frame_cc_class_card_idle.png ausente em Resources/UI/CharacterCreation/.");
                Assert.IsNotNull(Resources.Load<Texture2D>(AvatarCreationScreenController.ResourceDir + "frame_cc_class_card_selected"),
                    "frame_cc_class_card_selected.png ausente em Resources/UI/CharacterCreation/.");

                // 2. Cartões Tarô full-bleed com overlays de moldura AAA + blindagem pd-has-art-bg
                var sucCard = root.Q<Button>("cc_starter_class_" + AvatarCustomizationData.StarterClassSucateiro);
                var bioCard = root.Q<Button>("cc_starter_class_" + AvatarCustomizationData.StarterClassBioAlquimista);
                Assert.IsNotNull(sucCard);
                Assert.IsNotNull(bioCard);
                Assert.IsTrue(sucCard.ClassListContains("pd-has-art-bg"));
                Assert.IsNotNull(root.Q<VisualElement>("cc_card_frame_" + AvatarCustomizationData.StarterClassSucateiro));
                Assert.IsNotNull(root.Q<VisualElement>("cc_card_frame_" + AvatarCustomizationData.StarterClassBioAlquimista));

                // 3. 4 Barras de Energia Painter2D + Kit Tático + Trilha G1->G5
                for (int i = 0; i < 4; i++)
                    Assert.IsNotNull(root.Q<VisualElement>("cc_stat_energy_bar_" + i), $"Barra de energia Painter2D #{i} ausente.");

                var weaponLbl = root.Q<Label>("cc_kit_weapon_val");
                var skillLbl = root.Q<Label>("cc_kit_skill_val");
                var evoLbl = root.Q<Label>("cc_evolution_path_strip");
                Assert.IsNotNull(weaponLbl);
                Assert.IsNotNull(skillLbl);
                Assert.IsNotNull(evoLbl);
                Assert.IsFalse(string.IsNullOrWhiteSpace(weaponLbl.text));
                Assert.IsFalse(string.IsNullOrWhiteSpace(skillLbl.text));
                Assert.IsTrue(evoLbl.text.Contains("G1") && evoLbl.text.Contains("G5"), $"Trilha de evolução inválida: {evoLbl.text}");

                string sucateiroEvo = evoLbl.text;
                ctrl.SelectStarterClass(AvatarCustomizationData.StarterClassBioAlquimista);
                Assert.AreNotEqual(sucateiroEvo, evoLbl.text, "Trilha de evolução deve alternar ao trocar para Bio-Alquimista.");

                // 4. Simulador de Armadura 3D removido da interface da Tela de Criação
                Assert.IsNull(root.Q<VisualElement>("cc_attire_simulator_box"),
                    "Caixa 'SIMULADOR DE ARMADURA 3D' deve estar removida do Modal Direito.");
                Assert.IsNull(root.Q<Label>("cc_attire_mode_lbl"));
                Assert.IsNull(root.Q<Button>("cc_attire_pill_0"));
                Assert.IsNull(root.Q<Button>("cc_attire_pill_1"));
                Assert.IsNull(root.Q<Button>("cc_attire_pill_2"));

                // 5. Grade simétrica 2x7 explícita no Modal Esquerdo + ícones vetoriais Painter2D (M/F, Zoom, Dial 360°)
                var bodyGrid = root.Q<VisualElement>("cc_body_grid_2x7");
                Assert.IsNotNull(bodyGrid);
                var pairRows = bodyGrid.Query<VisualElement>(className: "cc-body-pair-row").ToList();
                Assert.AreEqual(7, pairRows.Count, "Grade 2x7 deve ter exatamente 7 linhas explícitas (M01..M07 | F01..F07).");
                for (int r = 0; r < pairRows.Count; r++)
                    Assert.AreEqual(2, pairRows[r].childCount, $"Linha #{r} da grade 2x7 deve conter exatamente 2 slots (M + F).");

                Assert.IsNotNull(root.Q<VisualElement>("cc_gender_icon_male"), "Ícone Painter2D Marte (♂) obrigatório.");
                Assert.IsNotNull(root.Q<VisualElement>("cc_gender_icon_female"), "Ícone Painter2D Vênus (♀) obrigatório.");
                Assert.IsNotNull(root.Q<VisualElement>("cc_zoom_reticle_icon"), "Ícone Painter2D do botão Zoom obrigatório.");
                Assert.IsNotNull(root.Q<VisualElement>("cc_orbit_dial_canvas"), "Dial curvo Painter2D 360° obrigatório.");
                Assert.IsNotNull(root.Q<Label>("cc_orbit_deg_badge"), "Indicador de graus do dial 360° obrigatório.");

                var zoomLbl = root.Q<Label>("cc_zoom_toggle_lbl");
                var hintLbl = root.Q<Label>("cc_controls_hint");
                Assert.IsNotNull(zoomLbl);
                Assert.IsNotNull(hintLbl);
                Assert.IsFalse(zoomLbl.text.Contains("🔍"), "Botão Zoom não deve usar emoji não suportado pela fonte SDF.");
                Assert.IsFalse(hintLbl.text.Contains("↕"), "Barra de controles não deve usar glifo ↕ não suportado pela fonte SDF.");

                // 6. Blindagem de especificidade USS (#AvatarCreationScreenRoot) + pd-has-art-bg + popup sem "pacto"
                var confirmTitle = root.Q<Label>("cc_confirm_title_lbl");
                var confirmAccept = root.Q<Button>("cc_confirm_accept_btn");
                Assert.IsNotNull(confirmTitle);
                Assert.IsNotNull(confirmAccept);
                Assert.IsFalse(confirmTitle.text.IndexOf("pacto", StringComparison.OrdinalIgnoreCase) >= 0, confirmTitle.text);
                Assert.IsFalse(confirmAccept.text.IndexOf("pacto", StringComparison.OrdinalIgnoreCase) >= 0, confirmAccept.text);

                Assert.IsTrue(root.Q<Button>("cc_start_journey_cta").ClassListContains("pd-has-art-bg"));
                Assert.IsNull(root.Q<Button>("cc_open_22_classes_tree_btn"),
                    "Botão '+ VER EVOLUÇÕES: 22 CLASSES' deve estar removido do Modal Direito.");
                Assert.IsNull(root.Q<VisualElement>("cc_22_classes_tree_scrim"),
                    "Modal 'ÁRVORE DAS 22 CLASSES ARCANAS' deve estar removido da Tela de Criação de Avatar.");
                Assert.IsTrue(root.Q<Button>("cc_ally_kael_btn").ClassListContains("pd-has-art-bg"));
                Assert.IsTrue(root.Q<Button>("cc_save_slot_badge").ClassListContains("pd-has-art-bg"));

                string ussPath = System.IO.Path.Combine(Application.dataPath, "Resources/UI/CharacterCreation/AvatarCreationScreen.uss");
                Assert.IsTrue(System.IO.File.Exists(ussPath));
                string ussSrc = System.IO.File.ReadAllText(ussPath);
                Assert.IsTrue(ussSrc.Contains("#AvatarCreationScreenRoot Button.cc-cta-btn"),
                    "USS deve escopar seletores em #AvatarCreationScreenRoot para vencer .pd-root Button.");
                Assert.IsTrue(ussSrc.Contains("#AvatarCreationScreenRoot Label.cc-class-card-title"),
                    "USS deve escopar seletores de Label em #AvatarCreationScreenRoot para vencer .pd-root Label.");

                // 7. Tradução dos novos textos da interface AAA nos 7 idiomas
                GameLanguage[] foreignLangs = { GameLanguage.EN, GameLanguage.FR, GameLanguage.AL, GameLanguage.CH, GameLanguage.AR };
                string[] newKeys = { "ARMA PRINCIPAL", "HABILIDADE INICIAL", "G1 · 0 O LOUCO", "G1 · I O MAGO" };
                foreach (var lang in foreignLangs)
                {
                    foreach (var key in newKeys)
                    {
                        string tr = LocalizationCatalog.TranslateText(key, lang);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(tr), $"Tradução vazia para '{key}' em {lang}.");
                        Assert.AreNotEqual(key, tr, $"Chave '{key}' não traduzida em {lang}.");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Stage3DPresentation_ResolvesPT1AvatarAndPT2CanonicalAlly_IsolatesFog_AndResetsOrbitOnModalTransitions()
        {
            // 1. Resolução canônica unificada PT 1 (Avatar Customizado M01..F07) vs PT 2 (Aliado Canônico Kael/Aelira)
            var session = new GameSession();
            var avatarData = new AvatarCustomizationData
            {
                IsConfigured = true,
                BodyPresetId = "M07",
                GenderArchetype = AvatarGenderArchetype.Male,
                DisplayName = "Kael",
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                CanonicalAllyId = AvatarCustomizationData.CanonicalAllyAelira
            };
            var applyRes = session.ConfigureNewGameAvatar(avatarData);
            Assert.IsTrue(applyRes.Ok, applyRes.Message);
            Assert.GreaterOrEqual(session.PlayerSquad.Count, 2);

            var pt1Avatar = session.PlayerSquad[0];
            var pt2Aelira = session.PlayerSquad[1];
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, pt1Avatar.UnitId);
            Assert.IsTrue(pt2Aelira.IsCanonicalAlly);

            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                pt1Avatar, session.Avatar, isMainHero: true, isFemaleHero: false,
                out string pt1Model, out string pt1Profile);
            Assert.AreEqual("Models/Characters/Avatars/Avatar_M07", pt1Model,
                "PT 1 Avatar Customizado deve resolver o modelo Avatar_M07 em vez de Hero_Male_Base.");
            Assert.AreEqual("sucateiro", pt1Profile);

            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                pt2Aelira, session.Avatar, isMainHero: false, isFemaleHero: false,
                out string pt2Model, out string pt2Profile);
            Assert.AreEqual("Models/Characters/Hero_Female_Base", pt2Model,
                "PT 2 Aliado Canônico Aelira deve resolver Hero_Female_Base mesmo quando PT 1 é masculino.");
            Assert.AreEqual("hero_princess_anu", pt2Profile);

            var pt2Kael = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.CanonicalAllyUnitIdKael,
                Name = "Kael",
                IsCanonicalAlly = true,
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro
            };
            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                pt2Kael, session.Avatar, isMainHero: false, isFemaleHero: true,
                out string kaelModel, out string kaelProfile);
            Assert.AreEqual("Models/Characters/Hero_Male_Base", kaelModel,
                "PT 2 Aliado Canônico Kael deve resolver Hero_Male_Base mesmo quando PT 1 é feminino.");
            Assert.AreEqual("hero_prince_anu", kaelProfile);

            // 2. Ciclo completo: Tela de Criação (zoom no rosto) -> Fecha -> Abre Ficha/Equipamentos -> Sincroniza Avatar M07 + reseta zoom/enquadramento + preserva fog
            var host = new GameObject("TestStage3DPresentationPipeline");
            bool prevFog = RenderSettings.fog;
            try
            {
                RenderSettings.fog = true;
                var mgr = host.AddComponent<UIThemeAndPanelManager>();
                mgr.EnsureInitialized();

                var stage = host.AddComponent<Hero3DInspectionStage>();
                stage.EnsureBuilt();

                var login = host.AddComponent<LoginAndMainMenuPanel>();
                login.SetHeroInspectionStage(stage);
                login.Initialize(mgr);
                mgr.OpenExclusive(ExclusivePanelId.HeroCreation);

                stage.SetFocusBodyOrFace(true);
                Assert.Less(stage.TargetZoomFactor, 0.6f, "Criação deve permitir aproximar no rosto.");

                login.AvatarCreationController.OnPanelClosed();
                Assert.AreEqual(Hero3DInspectionStage.DefaultZoomFactor, stage.ZoomFactor, 0.001f,
                    "Fechar Criação de Avatar deve resetar o zoom da câmera 3D para não vazar para a Ficha.");
                Assert.AreEqual(Hero3DInspectionStage.FeetViewportFromTop, stage.ActiveFeetViewportFromTop, 0.001f);

                var modal = host.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(mgr, stage, null, null, pt1Avatar, session.Inventory, session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);

                Assert.AreEqual("Models/Characters/Avatars/Avatar_M07", stage.ActiveModelResourcePath,
                    "Abrir Ficha/Equipamentos deve sincronizar automaticamente o palco 3D para o Avatar M07 do jogador.");
                Assert.IsNotNull(stage.StageCamera);
                Assert.Greater(stage.StageCamera.transform.localPosition.z, 1.5f,
                    "Câmera do palco 3D deve permanecer com distância segura fora da malha do herói.");
                Assert.IsTrue(RenderSettings.fog, "RenderSingleFrame deve restaurar RenderSettings.fog após isolar o estúdio.");
            }
            finally
            {
                RenderSettings.fog = prevFog;
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Equipment3DPipeline_EquipmentManager_SlotsEvents2HMutualExclusion_AndRollbackSafety()
        {
            Assert.GreaterOrEqual(Array.IndexOf(EquipmentManager.CharacterArmorAndAccessorySlots, EquipmentSlot.Gloves), 0,
                "CharacterArmorAndAccessorySlots deve incluir EquipmentSlot.Gloves.");
            Assert.GreaterOrEqual(Array.IndexOf(EquipmentManager.CharacterArmorAndAccessorySlots, EquipmentSlot.Ring2), 0,
                "CharacterArmorAndAccessorySlots deve incluir EquipmentSlot.Ring2.");

            var unit = new CombatUnitState { UnitId = "hero_avatar", Name = "Orion", IsPlayerTeam = true, Level = 60 };
            var inv = new InventorySystem(200f);
            inv.AddItem("w1m_t1_lamina_titanio", 1);
            inv.AddItem("esc_t1_broquel_titanio", 1);
            inv.AddItem("w2r_t1_arco_composto", 1);
            inv.AddItem("anl_t1_anel_quartzo", 2);
            inv.AddItem("luv_t4_manoplas_ouro_solar", 1);

            int eventCount = 0;
            EquipmentSlot lastSlot = EquipmentSlot.None;
            Action<CombatUnitState, EquipmentSlot> handler = (u, s) =>
            {
                if (ReferenceEquals(u, unit))
                {
                    eventCount++;
                    lastSlot = s;
                }
            };

            EquipmentManager.EquipmentChanged += handler;
            try
            {
                // 1) Equipar 1M + Escudo + 2 Anéis (auto-preenche Ring2) + Luvas 3D
                Assert.IsTrue(EquipmentManager.EquipItem(unit, "w1m_t1_lamina_titanio", inv, out string m1), m1);
                Assert.AreEqual(EquipmentSlot.Weapon, lastSlot);
                Assert.IsTrue(EquipmentManager.EquipItem(unit, "esc_t1_broquel_titanio", inv, out string m2), m2);
                Assert.AreEqual(EquipmentSlot.Shield, lastSlot);
                Assert.IsTrue(EquipmentManager.EquipItem(unit, "anl_t1_anel_quartzo", inv, out string m3), m3);
                Assert.AreEqual(EquipmentSlot.Ring, lastSlot);
                Assert.IsTrue(EquipmentManager.EquipItem(unit, "anl_t1_anel_quartzo", inv, out string m4), m4);
                Assert.AreEqual(EquipmentSlot.Ring2, lastSlot);
                Assert.AreEqual("anl_t1_anel_quartzo", unit.EquippedRingId);
                Assert.AreEqual("anl_t1_anel_quartzo", unit.EquippedRing2Id);
                Assert.IsTrue(EquipmentManager.EquipItem(unit, "luv_t4_manoplas_ouro_solar", inv, out string m5), m5);
                Assert.AreEqual(EquipmentSlot.Gloves, lastSlot);

                // Visual bindings devem incluir Gloves bilateral (R+L) e Ring2
                var bindings = EquipmentVisualResolver.ResolveBindings(unit);
                Assert.IsTrue(bindings.Exists(b => b.BindingKey == "Glove_R_luv_t4_manoplas_ouro_solar"), "Binding de luva direita ausente.");
                Assert.IsTrue(bindings.Exists(b => b.BindingKey == "Glove_L_luv_t4_manoplas_ouro_solar"), "Binding de luva esquerda ausente.");
                Assert.IsTrue(bindings.Exists(b => b.BindingKey == "Ring2_anl_t1_anel_quartzo"), "Binding de Anel 2 ausente.");

                // 2) Equipar Arma 2M guarda automaticamente o Escudo no inventário
                Assert.IsTrue(EquipmentManager.EquipItem(unit, "w2r_t1_arco_composto", inv, out string m6), m6);
                Assert.AreEqual("w2r_t1_arco_composto", unit.EquippedWeaponId);
                Assert.IsNull(unit.EquippedShieldOrOffhandId, "Equipar arma 2M deve desequipar o Escudo automaticamente.");
                Assert.AreEqual(1, inv.GetCount("esc_t1_broquel_titanio"), "Escudo desequipado deve retornar ao inventário.");

                // 3) Equipar Escudo com Arma 2M guarda automaticamente a Arma 2M no inventário
                Assert.IsTrue(EquipmentManager.EquipItem(unit, "esc_t1_broquel_titanio", inv, out string m7), m7);
                Assert.AreEqual("esc_t1_broquel_titanio", unit.EquippedShieldOrOffhandId);
                Assert.IsNull(unit.EquippedWeaponId, "Equipar escudo com arma 2M deve guardar a arma 2M.");
                Assert.AreEqual(1, inv.GetCount("w2r_t1_arco_composto"));

                // 4) Desequipar dispara EquipmentChanged e devolve item ao inventário
                int beforeUnequip = eventCount;
                Assert.IsTrue(EquipmentManager.UnequipSlot(unit, EquipmentSlot.Gloves, inv, out string m8), m8);
                Assert.AreEqual(beforeUnequip + 1, eventCount, "UnequipSlot deve disparar EquipmentChanged.");
                Assert.AreEqual(EquipmentSlot.Gloves, lastSlot);
                Assert.AreEqual(1, inv.GetCount("luv_t4_manoplas_ouro_solar"));

                // 5) Segurança transacional com bolsa no limite de peso: se escudo não cabe na bolsa, nada é perdido!
                var tightUnit = new CombatUnitState { UnitId = "tight_hero", Name = "Tight", Level = 60 };
                var tightInv = new InventorySystem(5.0f); // arco pesa 3.2, escudo pesa 3.2 -> não cabem os 2 se tentar trocar com escudo pesado!
                tightUnit.EquippedWeaponId = "w1m_t1_lamina_titanio";
                tightUnit.EquippedShieldOrOffhandId = "esc_t6_baluarte_eterno"; // 5.0kg
                Assert.IsTrue(tightInv.AddItem("w2r_t1_arco_composto", 1)); // 3.2kg
                Assert.IsFalse(EquipmentManager.EquipItem(tightUnit, "w2r_t1_arco_composto", tightInv, out _),
                    "Troca que estoura peso da bolsa deve falhar com rollback limpo.");
                Assert.AreEqual("w1m_t1_lamina_titanio", tightUnit.EquippedWeaponId);
                Assert.AreEqual("esc_t6_baluarte_eterno", tightUnit.EquippedShieldOrOffhandId);
                Assert.AreEqual(1, tightInv.GetCount("w2r_t1_arco_composto"), "Item nunca pode sumir em caso de rollback.");
            }
            finally
            {
                EquipmentManager.EquipmentChanged -= handler;
            }
        }

        [Test]
        public void Equipment3DPipeline_ModularAssembler_NeverDecapitatesWithoutFbx_AndMountsSkinnedAndRigidGauntletsAtRealWorldScale()
        {
            var avatarPrefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_M01");
            Assert.IsNotNull(avatarPrefab, "Avatar_M01.fbx precisa estar em Resources/Models/Characters/Avatars/.");

            var go = UnityEngine.Object.Instantiate(avatarPrefab);
            GameObject syntheticArmorPrefab = null;
            Mesh syntheticArmorMesh = null;
            try
            {
                var wpnCtrl = go.AddComponent<CharacterWeaponAttachmentController>();
                var assembler = go.AddComponent<ModularAvatarEquipmentAssembler>();
                assembler.IndexSkeletonIfNeeded(force: true);
                Assert.IsNotNull(assembler.BaseBodyRenderer, "Avatar_M01 precisa expor BaseBodyRenderer.");
                Assert.Greater(assembler.CachedBoneCount, 20, "Avatar_M01 precisa indexar o esqueleto Mixamo.");

                var unit = new CombatUnitState
                {
                    UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                    BodyPresetId = "M01",
                    EquippedHeadpieceId = "elm_t5_mascara_singularidade",
                    EquippedArmorId = "arm_t1_traje_orbital",
                    EquippedLegShinKneeId = "cal_t1_calcas_colono",
                    EquippedFeetId = "bot_t1_grevas_campo"
                };

                // 1) Sem FBX de armadura em Resources/Models/Equipment/: ZERO decapitação, ZERO amputação, ZERO pés flutuantes!
                assembler.PrefabLoaderOverride = _ => null;
                assembler.ApplyLoadout(unit, AvatarGenderArchetype.Male, force: true);
                Assert.IsTrue((assembler.LogicalCoverageMask & BodyCoverageMask.HideHead) != 0);
                Assert.AreEqual(0, assembler.MountedSlotCount, "Peças sem FBX não devem ser contadas como montadas.");
                Assert.AreEqual(BodyCoverageMask.None, assembler.ActiveCoverageMask,
                    "Sem FBX 3D montado, ActiveCoverageMask DEVE ser None para nunca decapitar/amputar nem escurecer pele nua!");
                Assert.AreEqual(0f, assembler.ActiveSoleThickness, 1e-5f,
                    "Sem bota 3D montada, ActiveSoleThickness DEVE ser 0 para não flutuar os pés descalços.");

                int torsoShapeIdx = assembler.BaseBodyRenderer.sharedMesh != null
                    ? assembler.BaseBodyRenderer.sharedMesh.GetBlendShapeIndex("Shrink_Torso")
                    : -1;
                if (torsoShapeIdx >= 0)
                    Assert.AreEqual(0f, assembler.BaseBodyRenderer.GetBlendShapeWeight(torsoShapeIdx), 0.01f,
                        "Sem armadura 3D montada, Shrink_Torso deve permanecer em 0.");

                // 2) Manoplas 3D reais (luv_t4_manoplas_ouro_solar -> Models/Equipment/luv_t4_manoplas_ouro_solar_M.fbx)
                assembler.PrefabLoaderOverride = path =>
                    path != null && path.IndexOf("luv_t4_manoplas_ouro_solar", StringComparison.OrdinalIgnoreCase) >= 0
                        ? Resources.Load<GameObject>(path)
                        : null;
                unit.EquippedGlovesId = "luv_t4_manoplas_ouro_solar";
                assembler.ApplyLoadout(unit, AvatarGenderArchetype.Male, force: true);
                Assert.AreEqual(1, assembler.MountedSlotCount, "Manoplas de Ouro Solar [3D] devem montar no slot Gloves.");
                var gloveObjs = assembler.GetSpawnedObjectsForSlot(EquipmentSlot.Gloves);
                Assert.GreaterOrEqual(gloveObjs.Count, 1, "Manoplas 3D reais devem montar no avatar.");
                Assert.IsTrue((assembler.ActiveCoverageMask & BodyCoverageMask.Hands) != 0);
                Assert.Greater(assembler.ActiveGloveOuterRadiusOffset, 0.01f);
                Assert.AreEqual(assembler.ActiveGloveOuterRadiusOffset, wpnCtrl.GloveOuterRadiusOffset, 0.0001f,
                    "Espessura da manopla 3D deve propagar imediatamente para CharacterWeaponAttachmentController.");

                // 3) Armadura Skinned Modular sintética com Animator duplicado + osso extra + validação anti-culling localBounds em Armature 0.0094!
                syntheticArmorPrefab = new GameObject("SyntheticArmorPrefab");
                syntheticArmorPrefab.AddComponent<Animator>(); // Animator duplicado que DEVE ser destruído
                var synHips = new GameObject("mixamorig:Hips").transform;
                synHips.SetParent(syntheticArmorPrefab.transform, false);
                var synForearm = new GameObject("mixamorig:LeftForeArm").transform;
                synForearm.SetParent(synHips, false);
                var synTwistLeaf = new GameObject("ExtraSleeveTwistLeaf").transform; // osso desconhecido filho de LeftForeArm -> deve subir até LeftForeArm!
                synTwistLeaf.SetParent(synForearm, false);

                var meshHolder = new GameObject("ArmorChestMesh");
                meshHolder.transform.SetParent(syntheticArmorPrefab.transform, false);
                var synSmr = meshHolder.AddComponent<SkinnedMeshRenderer>();
                syntheticArmorMesh = new Mesh { name = "SyntheticChestMesh" };
                syntheticArmorMesh.vertices = new[] { Vector3.zero, Vector3.up, Vector3.right };
                syntheticArmorMesh.triangles = new[] { 0, 1, 2 };
                syntheticArmorMesh.RecalculateBounds();
                synSmr.sharedMesh = syntheticArmorMesh;
                synSmr.bones = new[] { synHips, synForearm, synTwistLeaf };
                synSmr.rootBone = synHips;

                assembler.PrefabLoaderOverride = path =>
                {
                    if (string.IsNullOrEmpty(path)) return null;
                    if (path.IndexOf("arm_t1_traje_orbital", StringComparison.OrdinalIgnoreCase) >= 0
                        || path.IndexOf("eq_t1_md_explorador", StringComparison.OrdinalIgnoreCase) >= 0)
                        return syntheticArmorPrefab;
                    if (path.IndexOf("luv_t4_manoplas_ouro_solar", StringComparison.OrdinalIgnoreCase) >= 0)
                        return Resources.Load<GameObject>(path);
                    return null;
                };

                assembler.ApplyLoadout(unit, AvatarGenderArchetype.Male, force: true);
                Assert.AreEqual(2, assembler.MountedSlotCount, "Peitoral Skinned + Manoplas 3D devem coexistir montados.");
                Assert.AreEqual(1, go.GetComponentsInChildren<Animator>(true).Length,
                    "Trava inviolável: apenas 1 único Animator mestre no Avatar (zero Animator duplicado da peça).");

                var chestObjs = assembler.GetSpawnedObjectsForSlot(EquipmentSlot.Armor);
                Assert.AreEqual(1, chestObjs.Count);
                Assert.AreEqual(assembler.EquippedRoot, chestObjs[0].transform.parent,
                    "SkinnedMeshRenderer modular deve morar diretamente em EquippedMeshesRoot.");
                var mountedSmr = chestObjs[0].GetComponent<SkinnedMeshRenderer>();
                Assert.IsNotNull(mountedSmr);
                Assert.AreEqual(assembler.ResolveBone("Hips"), mountedSmr.rootBone);
                Assert.AreEqual(assembler.ResolveBone("Hips"), mountedSmr.bones[0]);
                Assert.AreEqual(assembler.ResolveBone("LeftForeArm"), mountedSmr.bones[1]);
                Assert.AreEqual(assembler.ResolveBone("LeftForeArm"), mountedSmr.bones[2],
                    "Osso desconhecido deve caminhar pela cadeia pai até LeftForeArm em vez de colapsar no Hips!");

                float worldBoundsHeight = mountedSmr.localBounds.size.y * Mathf.Abs(mountedSmr.rootBone.lossyScale.y);
                Assert.GreaterOrEqual(worldBoundsHeight, 2.5f,
                    $"localBounds anti-culling deve resultar em ~3m em mundo mesmo com Armature ~0.0094 (atual={worldBoundsHeight:F3}m).");

                Assert.IsTrue((assembler.ActiveCoverageMask & BodyCoverageMask.Torso) != 0);
                if (torsoShapeIdx >= 0)
                    Assert.AreEqual(100f, assembler.BaseBodyRenderer.GetBlendShapeWeight(torsoShapeIdx), 0.01f,
                        "Com peitoral 3D montado, Shrink_Torso deve ir para 100.");

                // 4) Desequipar tudo limpa peças, zera BlendShapes, zera ActiveCoverageMask e zera GloveOuterRadiusOffset
                assembler.PrefabLoaderOverride = null;
                unit.EquippedHeadpieceId = null;
                unit.EquippedArmorId = null;
                unit.EquippedGlovesId = null;
                unit.EquippedLegShinKneeId = null;
                unit.EquippedFeetId = null;
                assembler.ApplyLoadout(unit, AvatarGenderArchetype.Male, force: true);

                Assert.AreEqual(0, assembler.MountedSlotCount);
                Assert.AreEqual(BodyCoverageMask.None, assembler.ActiveCoverageMask);
                Assert.AreEqual(0f, assembler.ActiveGloveOuterRadiusOffset, 1e-5f);
                Assert.AreEqual(0f, wpnCtrl.GloveOuterRadiusOffset, 1e-5f);
                if (torsoShapeIdx >= 0)
                    Assert.AreEqual(0f, assembler.BaseBodyRenderer.GetBlendShapeWeight(torsoShapeIdx), 0.01f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                if (syntheticArmorPrefab != null) UnityEngine.Object.DestroyImmediate(syntheticArmorPrefab);
                if (syntheticArmorMesh != null) UnityEngine.Object.DestroyImmediate(syntheticArmorMesh);
            }
        }

        [Test]
        public void Equipment3DPipeline_WeaponsAndShields_ZeroGhostOnPT1PT2_LiveGloveShieldOffset_FemaleAvatarScale_AndClassicFallback()
        {
            // 1) PT1 Avatar e PT2 Kael/Aelira reconhecidos em IsProtagonistProfile -> zero arma ou escudo fantasma quando desequipados
            Assert.IsTrue(CharacterWeaponAttachmentController.IsProtagonistProfile("hero_avatar"));
            Assert.IsTrue(CharacterWeaponAttachmentController.IsProtagonistProfile("ally_kael_anu"));
            Assert.IsTrue(CharacterWeaponAttachmentController.IsProtagonistProfile("ally_aelira_anu"));
            Assert.IsTrue(CharacterWeaponAttachmentController.IsProtagonistProfile("avatar_f01"));

            var unarmedPt1 = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                BodyPresetId = "F01",
                ArcanaClassId = "vanguarda",
                EquippedWeaponId = null,
                EquippedShieldOrOffhandId = null
            };
            CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                unarmedPt1, "vanguarda", null, out _, out string mainUnarmed, out string offUnarmed, out bool dualUnarmed, out _);
            Assert.IsNull(mainUnarmed, "PT1 com arma desequipada não pode exibir espada fantasma da classe.");
            Assert.IsNull(offUnarmed, "PT1 com escudo desequipado não pode exibir escudo fantasma da classe Vanguarda.");
            Assert.IsFalse(dualUnarmed);

            // 2) Arma 2M bloqueia escudo residual mesmo se EquippedShieldOrOffhandId vier preenchido de save antigo
            var staleTwoHandUnit = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                BodyPresetId = "F01",
                EquippedWeaponId = "w2r_t2_cajado_eter",
                EquippedShieldOrOffhandId = "esc_t1_broquel_titanio"
            };
            CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                staleTwoHandUnit, "bio_alquimista", null, out _, out string staffPath, out string blockedShieldPath, out _, out _);
            Assert.AreEqual("Models/Weapons/w2r_t2_cajado_eter", staffPath);
            Assert.IsNull(blockedShieldPath, "Arma de 2 mãos deve sempre bloquear escudo offhand em 3D.");

            // 3) Armas clássicas (eq_*) resolvem fallback calibrado real em Resources/Models/Weapons/
            string[] classicWeaponIds =
            {
                "eq_sword_iron", "eq_plasmablade", "eq_axe_plasma", "eq_aetherstaff",
                "eq_bow_cosmic", "eq_rifle_pulse", "eq_dual_pistols", "eq_spellbook_void", "eq_antimatter_orb"
            };
            for (int i = 0; i < classicWeaponIds.Length; i++)
            {
                var def = ItemCatalog.Get(classicWeaponIds[i]);
                Assert.IsNotNull(def, classicWeaponIds[i]);
                string fallbackModel = CharacterWeaponAttachmentController.ResolveFallbackModelPathForWeaponKind(def);
                Assert.IsFalse(string.IsNullOrEmpty(fallbackModel), $"Arma clássica sem fallback 3D: {classicWeaponIds[i]}");
                Assert.IsNotNull(Resources.Load<GameObject>(fallbackModel), $"Prefab 3D ausente para {classicWeaponIds[i]} -> {fallbackModel}");
            }

            // 4) Avatar Feminino F01: detecção de frame feminino, reposicionamento AO VIVO do escudo com manopla e troca limpa no mesmo frame
            var f01Prefab = Resources.Load<GameObject>("Models/Characters/Avatars/Avatar_F01");
            Assert.IsNotNull(f01Prefab, "Avatar_F01.fbx precisa estar em Resources/Models/Characters/Avatars/.");
            var go = UnityEngine.Object.Instantiate(f01Prefab);
            try
            {
                go.name = "StageHero3D"; // nome genérico sem "Female" — testa detecção real via malha/perfil!
                var ctrl = go.AddComponent<CharacterWeaponAttachmentController>();
                var unit = new CombatUnitState
                {
                    UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                    BodyPresetId = "F01",
                    EquippedWeaponId = "w1m_t1_lamina_titanio",
                    EquippedShieldOrOffhandId = "esc_t1_broquel_titanio"
                };

                ctrl.ApplyLoadoutForUnit(unit, "sucateiro");
                Assert.IsTrue(ctrl.IsFemaleProtagonistFrame(),
                    "Avatar_F01 instanciado como StageHero3D com perfil 'sucateiro' DEVE ser detectado como frame feminino!");
                Assert.IsNotNull(ctrl.RightHandWeapon);
                Assert.IsNotNull(ctrl.LeftHandWeaponOrShield);

                var shieldBefore = ctrl.LeftHandWeaponOrShield;
                float zBefore = shieldBefore.transform.localPosition.z;
                ctrl.SetGloveOuterRadiusOffset(0.035f);
                var shieldAfter = ctrl.LeftHandWeaponOrShield;
                float zAfter = shieldAfter.transform.localPosition.z;

                Assert.IsTrue(ReferenceEquals(shieldBefore, shieldAfter),
                    "SetGloveOuterRadiusOffset deve reposicionar o escudo ao vivo sem destruir/reinstanciar.");
                Assert.Greater(Mathf.Abs(zAfter), Mathf.Abs(zBefore) + 0.001f,
                    $"Escudo deve afastar-se para fora (-Z) ao equipar manopla grossa (antes={zBefore:F3}, depois={zAfter:F3}).");

                // Troca para arma 2M: arma antiga é desativada e desvinculada no mesmo frame e escudo some
                var oldSword = ctrl.RightHandWeapon;
                unit.EquippedWeaponId = "w2r_t1_arco_composto";
                unit.EquippedShieldOrOffhandId = null;
                ctrl.ApplyLoadoutForUnit(unit, "sucateiro");
                Assert.IsTrue(oldSword == null || (!oldSword.activeSelf && oldSword.transform.parent == null),
                    "Arma anterior deve ser desativada e desvinculada imediatamente na troca.");
                Assert.IsNull(ctrl.LeftHandWeaponOrShield, "Ao trocar para Arco 2M, o escudo deve sumir da mão esquerda.");
                Assert.IsNotNull(ctrl.RightBowstringVfx, "Arco 2M deve montar com WeaponEnergyBowstringVfx ativo.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Equipment3DPipeline_PreviewCatalogIds_AndUiStageSync_AllValidAndConsistent()
        {
            // 1) Todos os IDs de armadura de preview G1 e G5 em AvatarPresetCatalog DEVEM existir no ItemCatalog
            for (int i = 0; i < AvatarPresetCatalog.StarterClasses.Length; i++)
            {
                var sc = AvatarPresetCatalog.StarterClasses[i];
                string[] previewIds =
                {
                    sc.PreviewG1ArmorId, sc.PreviewG1LegsId, sc.PreviewG1GlovesId, sc.PreviewG1BootsId,
                    sc.PreviewG5HeadId, sc.PreviewG5ArmorId, sc.PreviewG5LegsId, sc.PreviewG5GlovesId, sc.PreviewG5BootsId
                };
                for (int j = 0; j < previewIds.Length; j++)
                    Assert.IsNotNull(ItemCatalog.Get(previewIds[j]),
                        $"ID de preview inexistente no ItemCatalog em {sc.ClassId}: '{previewIds[j]}'.");
            }

            // 2) Equipar Manoplas 3D reais pela Ficha reflete imediatamente no Hero3DInspectionStage e PartyFormation3DStage (mantendo vitrine desarmada)
            var session = new GameSession(5512);
            var avatar = new AvatarCustomizationData
            {
                IsConfigured = true,
                BodyPresetId = "M01",
                GenderArchetype = AvatarGenderArchetype.Male,
                DisplayName = "Altair",
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael
            };
            Assert.IsTrue(session.ConfigureNewGameAvatar(avatar).Ok);
            var pt1 = session.PlayerSquad[0];
            session.Inventory.AddItem("luv_t4_manoplas_ouro_solar", 1);

            var host = new GameObject("TestUiEquipment3DSyncHost");
            try
            {
                var uiMgr = host.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();

                var heroStage = host.AddComponent<Hero3DInspectionStage>();
                heroStage.EnsureBuilt();

                var modal = host.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr, heroStage, null, null, pt1, session.Inventory, session.MedicalBackpack);
                modal.SetSession(session);
                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);

                Assert.IsFalse(Hero3DInspectionStage.ShowWeaponsOnStage, "Vitrine UI deve permanecer desarmada.");
                Assert.IsNotNull(heroStage.ModularAssembler);
                Assert.AreEqual(0, heroStage.ModularAssembler.MountedSlotCount);

                Assert.IsTrue(EquipmentManager.EquipItem(pt1, "luv_t4_manoplas_ouro_solar", session.Inventory, out string eqMsg), eqMsg);
                heroStage.RefreshEquippedLoadout(pt1);

                Assert.AreEqual(1, heroStage.ModularAssembler.MountedSlotCount,
                    "RefreshEquippedLoadout deve montar as Manoplas 3D equipadas no Hero3DInspectionStage.");
                Assert.GreaterOrEqual(heroStage.ModularAssembler.GetSpawnedObjectsForSlot(EquipmentSlot.Gloves).Count, 1);
                Assert.IsNull(heroStage.WeaponController.RightHandWeapon,
                    "Mesmo montando equipamentos modulares 3D, a vitrine continua desarmada (ShowWeaponsOnStage = false).");

                // PartyFormation3DStage: RefreshSlotEquipment atualiza ao vivo sem destruir o boneco
                var partyStage = host.AddComponent<PartyFormation3DStage>();
                partyStage.EnsureBuilt();
                partyStage.SyncSquad(session.PlayerSquad, PartyFormationKind.VanguardWedge, pt1.UnitId, false, session.Avatar);
                Assert.IsTrue(EquipmentManager.UnequipSlot(pt1, EquipmentSlot.Gloves, session.Inventory, out _));
                partyStage.RefreshSlotEquipment(pt1);
                heroStage.RefreshEquippedLoadout(pt1);
                Assert.AreEqual(0, heroStage.ModularAssembler.MountedSlotCount,
                    "Ao desequipar, as Manoplas 3D devem ser removidas da vitrine imediatamente.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                PlanetDiscover.Presentation.HudSafeArea.ResetForTests();
                PlanetDiscover.Presentation.GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void CustomAvatarIdentity_3DModelAnd2DPortraitCutout_NeverFallBackToAeliraOrKael_AcrossStageHudPartyAndSaveRestore()
        {
            CharacterPortraitCatalog.ResetActiveHeroForTests();
            try
            {
                // 1) Todos os 14 presets (M01..M07, F01..F07) precisam ter retrato + recorte transparente (*_cut) carregáveis via CharacterPortraitView e HudPartyFrame
                for (int i = 0; i < AvatarPresetCatalog.AllPresets.Length; i++)
                {
                    var spec = AvatarPresetCatalog.AllPresets[i];
                    string expectedId = "portrait_" + spec.PresetId;
                    Assert.AreEqual(expectedId, spec.FallbackPortraitId, $"Preset {spec.PresetId} não pode usar hex morto ou fallback de Aelira/Kael.");
                    Assert.AreEqual(expectedId, CharacterPortraitCatalog.SanitizePortraitId(expectedId, spec.Gender == AvatarGenderArchetype.Female));
                    Assert.AreEqual(expectedId, CharacterPortraitCatalog.AssetNameForPortraitId(expectedId));

                    var cut = CharacterPortraitView.LoadCutout(expectedId);
                    Assert.IsNotNull(cut, $"Faltou recorte transparente (Cutout) para o avatar {spec.PresetId} em Textures/UI/Avatars/Cutout/{expectedId}_cut.");
                    StringAssert.EndsWith("_cut", cut.name);

                    var preferred = CharacterPortraitView.LoadPreferred(expectedId);
                    Assert.AreSame(cut, preferred, $"LoadPreferred({expectedId}) deve priorizar o busto recortado (*_cut).");

                    var hudCut = PlanetDiscover.Presentation.Party.HudPartyFrame.LoadCutout(expectedId);
                    Assert.IsNotNull(hudCut, $"HudPartyFrame.LoadCutout({expectedId}) precisa carregar a silhueta do Avatar escolhido.");
                }

                // 2) Reproduz exatamente o cenário real de produção: GameSession começa com PlayerSquad[0].BaseLineageId == ProtagonistClassId
                var session = new GameSession(9911);
                Assert.AreEqual(ClassSkillBarAndCooldownSystem.ProtagonistClassId, session.PlayerSquad[0].BaseLineageId,
                    "Pré-condição real: novo GameSession nasce com BaseLineageId = ProtagonistClassId.");

                var chosenAvatar = new AvatarCustomizationData
                {
                    IsConfigured = true,
                    BodyPresetId = "M04",
                    GenderArchetype = AvatarGenderArchetype.Male,
                    DisplayName = "CABELO O GRANDE",
                    ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                    CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael,
                    PreferredSaveSlot = 1
                };
                Assert.IsTrue(session.ConfigureNewGameAvatar(chosenAvatar).Ok);
                Assert.AreEqual(2, session.PlayerSquad.Count, "Novo jogo com Avatar inicia com o Avatar + o protagonista oficial (Kael).");

                // Simula evento trazendo Kael (sazonal) + evento de história recrutando Valerius Korr
                var pt2Kael = session.JoinSeasonalCanonicalAllyForEvent("evt_verify_identity", forceFemale: false);
                session.Chapter01Trilogy.RecruitValeriusKorrAtEastGate();
                session.SyncStoryPartySquadForChapter01();

                var pt1Avatar = session.PlayerSquad[0];
                var pt3Valerius = session.FindRosterUnit("party_valerius");
                Assert.IsNotNull(pt2Kael);
                Assert.IsNotNull(pt3Valerius);

                // 2a) Identidade 3D: PT1 (mesmo mantendo BaseLineageId = ProtagonistClassId) SEMPRE resolve para Avatar_M04 (NUNCA Hero_Female_Base / Hero_Male_Base!)
                Assert.IsFalse(CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(pt1Avatar),
                    "hero_avatar nunca pode ser rejeitado por BaseLineageId == ProtagonistClassId.");
                Assert.IsTrue(CharacterActionProfileCatalog.IsCustomAvatarUnit(pt1Avatar, session.Avatar, isMainHero: true));
                CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                    pt1Avatar, session.Avatar, isMainHero: true, isFemaleHero: session.Journey.HeroIsFemale,
                    out string pt1Model, out _);
                Assert.AreEqual("Models/Characters/Avatars/Avatar_M04", pt1Model,
                    "PT1 deve resolver estritamente para o corpo 3D escolhido (Avatar_M04).");

                // PT2 Kael resolve para Hero_Male_Base (próprio), PT3 Valerius para Legendary_02_ValeriusKorr
                Assert.IsTrue(CharacterActionProfileCatalog.HasDistinctNonAvatarIdentity(pt2Kael));
                Assert.IsFalse(CharacterActionProfileCatalog.IsCustomAvatarUnit(pt2Kael, session.Avatar, isMainHero: false));
                CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                    pt2Kael, session.Avatar, isMainHero: false, isFemaleHero: session.Journey.HeroIsFemale,
                    out string pt2Model, out _);
                Assert.AreEqual("Models/Characters/Hero_Male_Base", pt2Model);

                CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                    pt3Valerius, session.Avatar, isMainHero: false, isFemaleHero: session.Journey.HeroIsFemale,
                    out string pt3Model, out _);
                StringAssert.Contains("ValeriusKorr", pt3Model);

                // 2b) Identidade 2D (Silhueta/Retrato): PT1 = portrait_M04, PT2 = Kael (bb900844), PT3 = Valerius (18b24b36)
                Assert.AreEqual("portrait_M04", session.HeroPortraitId);
                Assert.AreEqual("portrait_M04", CharacterPortraitCatalog.ResolveAssetName("hero"));
                Assert.AreEqual("portrait_M04",
                    PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(pt1Avatar, session.HeroPortraitId, session.Journey.HeroIsFemale));
                Assert.AreEqual("char_portrait_" + CharacterPortraitCatalog.DefaultMalePortraitId,
                    PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(pt2Kael, session.HeroPortraitId, session.Journey.HeroIsFemale));
                StringAssert.Contains(CharacterPortraitCatalog.ValeriusPortraitId,
                    PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(pt3Valerius, session.HeroPortraitId, session.Journey.HeroIsFemale));

                // 2c) Equipamentos Modal 3D Stage: ao abrir a ficha em Equipamentos, exibe Avatar_M04 (NUNCA Aelira/Kael!)
                var host = new GameObject("TestAvatarStageIdentityHost");
                try
                {
                    var uiMgr = host.AddComponent<UIThemeAndPanelManager>();
                    uiMgr.EnsureInitialized();
                    var heroStage = host.AddComponent<Hero3DInspectionStage>();
                    heroStage.EnsureBuilt();
                    var modal = host.AddComponent<SplitCharacterModalPanel>();
                    modal.Initialize(uiMgr, heroStage, null, null, pt1Avatar, session.Inventory, session.MedicalBackpack);
                    modal.SetSession(session);
                    modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);

                    Assert.AreEqual("Models/Characters/Avatars/Avatar_M04", heroStage.ActiveModelResourcePath,
                        "Palco 3D de Equipamentos deve renderizar o Avatar escolhido (Avatar_M04), nunca Hero_Female_Base / Hero_Male_Base.");

                    // Selecionar Kael no switcher troca o palco 3D para Hero_Male_Base; voltar para Avatar volta para Avatar_M04
                    Assert.IsTrue(modal.SelectRosterUnit(pt2Kael));
                    Assert.AreEqual("Models/Characters/Hero_Male_Base", heroStage.ActiveModelResourcePath);
                    Assert.IsTrue(modal.SelectRosterUnit(pt1Avatar));
                    Assert.AreEqual("Models/Characters/Avatars/Avatar_M04", heroStage.ActiveModelResourcePath);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(host);
                    PlanetDiscover.Presentation.HudSafeArea.ResetForTests();
                    PlanetDiscover.Presentation.GameCursorTheme.ResetUiPointerForTests();
                }

                // 3) Troca de líder via [TAB] alterna retratos: Avatar (M04) -> Valerius (slot 2) -> Kael (slot 3) -> Avatar (M04)
                Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(session.PlayerSquad, out _, out var ledVal, out _));
                Assert.AreSame(pt3Valerius, ledVal);
                StringAssert.Contains(CharacterPortraitCatalog.ValeriusPortraitId,
                    PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(session.PlayerSquad[0], session.HeroPortraitId, session.Journey.HeroIsFemale));

                Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(session.PlayerSquad, out _, out var ledKael, out _));
                Assert.AreSame(pt2Kael, ledKael);
                Assert.AreEqual("char_portrait_" + CharacterPortraitCatalog.DefaultMalePortraitId,
                    PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(session.PlayerSquad[0], session.HeroPortraitId, session.Journey.HeroIsFemale));

                Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(session.PlayerSquad, out _, out var backToAvatar, out _));
                Assert.AreSame(pt1Avatar, backToAvatar);
                Assert.AreEqual("portrait_M04",
                    PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(session.PlayerSquad[0], session.HeroPortraitId, session.Journey.HeroIsFemale));

                // 4) Auto-cura de save V5 antigo cujo HeroPortraitId tinha caído no fallback de Aelira (e2557c69)
                var repo = new LocalJsonSaveRepository();
                string corruptedJson = repo.SerializeToJson(session)
                    .Replace("\"HeroPortraitId\": \"portrait_M04\"", "\"HeroPortraitId\": \"e2557c69\"")
                    .Replace("\"HeroPortraitId\":\"portrait_M04\"", "\"HeroPortraitId\":\"e2557c69\"");
                var healed = new GameSession(9912);
                repo.DeserializeFromJson(healed, corruptedJson);
                Assert.AreEqual("portrait_M04", healed.HeroPortraitId,
                    "RestoreAvatarCustomization deve curar automaticamente saves antigos com HeroPortraitId preso em Aelira/Kael.");
                Assert.AreEqual("portrait_M04",
                    PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(healed.PlayerSquad[0], healed.HeroPortraitId, healed.Journey.HeroIsFemale));
                CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                    healed.PlayerSquad[0], healed.Avatar, isMainHero: true, isFemaleHero: healed.Journey.HeroIsFemale,
                    out string healedModel, out _);
                Assert.AreEqual("Models/Characters/Avatars/Avatar_M04", healedModel);
            }
            finally
            {
                CharacterPortraitCatalog.ResetActiveHeroForTests();
            }
        }

        [Test]
        public void EquippingModularArmorWeaponsAndBoots_NeverFloatsHeroOffGround_OrDriftsVisualRoot()
        {
            foreach (var spec in new[]
            {
                ("Models/Characters/Avatars/Avatar_F01", "F01", AvatarGenderArchetype.Female),
                ("Models/Characters/Avatars/Avatar_M01", "M01", AvatarGenderArchetype.Male)
            })
            {
                var prefab = Resources.Load<GameObject>(spec.Item1);
                Assert.IsNotNull(prefab, $"Prefab ausente: {spec.Item1}");

                var go = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    go.transform.position = Vector3.zero;
                    go.transform.rotation = Quaternion.identity;
                    go.transform.localScale = Vector3.one;
                    HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);

                    float groundY = 0f;
                    float baseFootOffset = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
                    go.transform.position = new Vector3(0f, groundY + baseFootOffset, 0f);
                    Assert.IsTrue(HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds baseBounds));

                    var unit = new CombatUnitState
                    {
                        UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                        BodyPresetId = spec.Item2,
                        EquippedHeadpieceId = "elm_t4_coroa_estelar",
                        EquippedArmorId = "eq_t4_hv_tita_solar",
                        EquippedGlovesId = "luv_t4_manoplas_ouro_solar",
                        EquippedLegShinKneeId = "cal_t4_grevas_guardiao",
                        EquippedFeetId = null,
                        EquippedWeaponId = "w1m_t1_lamina_titanio",
                        EquippedShieldOrOffhandId = "esc_t1_broquel_titanio"
                    };

                    // 1) Equipa armadura Skinned (com localBounds 3x3x3m anti-culling em EquippedMeshesRoot) + espada + escudo
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(go, unit);
                    var wpn = go.AddComponent<CharacterWeaponAttachmentController>();
                    wpn.ApplyLoadoutForUnit(unit, spec.Item2);

                    var assembler = go.GetComponent<ModularAvatarEquipmentAssembler>();
                    Assert.IsNotNull(assembler);
                    Assert.GreaterOrEqual(assembler.MountedSlotCount, 3, $"Peças modulares devem montar em {spec.Item2}.");

                    // Todo renderer montado (armadura/socket/arma/escudo) DEVE ser excluído dos bounds físicos do corpo
                    Assert.IsFalse(HeroRuntimeSpawnAndLocomotion.ShouldExcludeFromCharacterBounds(assembler.BaseBodyRenderer, go.transform));
                    var eqRenderers = assembler.EquippedRoot.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(eqRenderers.Length, 0);
                    for (int i = 0; i < eqRenderers.Length; i++)
                        Assert.IsTrue(HeroRuntimeSpawnAndLocomotion.ShouldExcludeFromCharacterBounds(eqRenderers[i], go.transform),
                            $"Renderer modular '{eqRenderers[i].name}' com localBounds 3x3x3m não pode entrar nos bounds de aterramento.");
                    if (wpn.RightHandWeapon != null)
                    {
                        foreach (var wr in wpn.RightHandWeapon.GetComponentsInChildren<Renderer>(true))
                            Assert.IsTrue(HeroRuntimeSpawnAndLocomotion.ShouldExcludeFromCharacterBounds(wr, go.transform));
                    }

                    // Bounds do corpo e altura de aterramento NÃO podem disparar/levitar (+0,6m..+1,5m) após equipar!
                    Assert.IsTrue(HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds equippedBounds));
                    Assert.Less(Mathf.Abs(equippedBounds.size.y - baseBounds.size.y), 0.10f,
                        $"TryComputeCharacterBounds em {spec.Item2} foi poluído por armadura/arma (base={baseBounds.size.y:F3}m vs equip={equippedBounds.size.y:F3}m).");

                    float afterEquipOffset = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                        go.transform, null, baseFootOffset, groundY, 0f);
                    Assert.Less(Mathf.Abs(afterEquipOffset - baseFootOffset), 0.03f,
                        $"Equipar armadura/arma em {spec.Item2} fez o herói flutuar! base={baseFootOffset:F3}m -> equip={afterEquipOffset:F3}m.");
                    Assert.Less(Mathf.Abs(HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(go.transform, groundY)), 0.03f,
                        $"Pés de {spec.Item2} devem permanecer assentados no piso (delta ~= 0m) após equipar.");

                    // 2) Equipar botas aplica somente a espessura real da sola (~1,2cm..1,5cm), nunca levitação
                    unit.EquippedFeetId = "bot_t4_passos_estrela";
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(go, unit);
                    float withBootsOffset = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                        go.transform, null, afterEquipOffset, groundY, 0f);
                    Assert.Less(Mathf.Abs(withBootsOffset - (baseFootOffset + assembler.ActiveSoleThickness)), 0.03f,
                        $"Com botas 3D em {spec.Item2}, offset deve subir apenas soleThickness (~{assembler.ActiveSoleThickness:F3}m).");

                    // 3) SetVisualRoot repetido com visualRoot filho separado NÃO pode acumular drift vertical!
                    var visualChild = new GameObject("VisualRootChild").transform;
                    visualChild.SetParent(go.transform, false);
                    visualChild.localPosition = new Vector3(0f, 0.25f, 0f);
                    for (int pass = 0; pass < 5; pass++)
                        HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(go, unit, avatar: null, visualRoot: visualChild);
                    Assert.AreEqual(0.25f + assembler.ActiveSoleThickness, visualChild.localPosition.y, 0.002f,
                        "Chamadas repetidas de SyncModularAvatarEquipment não podem acumular soleThickness em visualRoot.localPosition.y.");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void HeadClipY_StaysAboveClosedHelmetNapeRim_PerGender()
        {
            // Borda traseira (nuca) dos elmos fechados/máscaras medida no Blender: M >= 1.531m, F >= 1.412m.
            // O clip precisa ficar acima dela (pescoço preenche a borda), mas abaixo do topo do crânio.
            Assert.Greater(AvatarCoverageRules.GetHeadClipY(AvatarGenderArchetype.Male), 1.531f + 0.01f);
            Assert.Greater(AvatarCoverageRules.GetHeadClipY(AvatarGenderArchetype.Female), 1.412f + 0.01f);
            Assert.Less(AvatarCoverageRules.GetHeadClipY(AvatarGenderArchetype.Male), 1.70f);
            Assert.Less(AvatarCoverageRules.GetHeadClipY(AvatarGenderArchetype.Female), 1.60f);
            Assert.Greater(AvatarCoverageRules.GetHeadClipY(AvatarGenderArchetype.Male), AvatarCoverageRules.GetHeadClipY(AvatarGenderArchetype.Female));
        }

        [Test]
        public void CelestialEyeFlameVfx_ResolvesKaelAndValeriusKorr_HasShaderAndEmissives_AndExcludesBounds()
        {
            // 1. Resolução pura de arquétipos: Kael -> SolarGold, Valerius Korr -> Azure, demais -> None
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.KaelSolarGold,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "Hero_Male_Base(Clone)", "Models/Characters/Hero_Male_Base", "Mat_Hero_Male_V2"));
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.KaelSolarGold,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "PartySlot_1", "ally_kael", ""));
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.ValeriusKorrAzure,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "Runtime_Partner_ValeriusKorr", "Models/Characters/Legendaries/Legendary_02_ValeriusKorr", ""));
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.ValeriusKorrAzure,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "NPC_ValeriusKorr_Leste", "", "Legendary_02_ValeriusKorr_Mat"));

            // Exclusões explícitas: avatares customizáveis, Aelira, classes e o Anão ferreiro de Koor
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.None,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "Avatar_M01(Clone)", "Models/Characters/Avatars/Avatar_M01", "AvatarBody_M01"));
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.None,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "Avatar_F03(Clone)", "Models/Characters/Avatars/Avatar_F03", "AvatarBody_F03"));
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.None,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "Hero_Female_Base(Clone)", "Models/Characters/Hero_Female_Base", "Mat_Hero_Female_V2"));
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.None,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "NPC_Anao_Koor", "npc_koor_dwarf_merchant", ""));
            Assert.AreEqual(
                PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.None,
                PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.ResolveArchetypeFromNames(
                    "Class_00_Sucateiro(Clone)", "Models/Characters/Classes/Class_00_Sucateiro", ""));

            // 2. Shader procedural URP e mapas emissivos HDR presentes em Resources/
            string shaderPath = System.IO.Path.Combine(Application.dataPath, "Resources/Shaders/VFX/VFX_CelestialEyeFlame.shader");
            Assert.IsTrue(System.IO.File.Exists(shaderPath), shaderPath);
            string kaelEmPath = System.IO.Path.Combine(Application.dataPath, "Resources/Textures/HeroPBR_V2/hero_male_v2_emissive.png");
            Assert.IsTrue(System.IO.File.Exists(kaelEmPath), kaelEmPath);
            string korrEmPath = System.IO.Path.Combine(Application.dataPath, "Resources/Models/Characters/Legendaries/Textures/Legendary_02_ValeriusKorr_emissive.png");
            Assert.IsTrue(System.IO.File.Exists(korrEmPath), korrEmPath);

            // 3. Instanciação real em Kael e Valerius Korr + exclusão dos bounds de aterramento
            var targets = new[]
            {
                ("Models/Characters/Hero_Male_Base", PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.KaelSolarGold, 7),
                ("Models/Characters/Legendaries/Legendary_02_ValeriusKorr", PlanetDiscover.Presentation.Characters.CelestialEyeFlameArchetype.ValeriusKorrAzure, 6),
            };
            foreach (var (resPath, expectedArchetype, expectedQuads) in targets)
            {
                var prefab = Resources.Load<GameObject>(resPath);
                Assert.IsNotNull(prefab, resPath);
                var go = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    var vfx = PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.AttachIfEligible(go, resPath);
                    Assert.IsNotNull(vfx, resPath);
                    Assert.AreEqual(expectedArchetype, vfx.Archetype, resPath);
                    Assert.IsTrue(vfx.IsBuilt, resPath);
                    Assert.AreEqual(expectedQuads, vfx.ActiveFlameRendererCount, resPath);
                    Assert.IsFalse(vfx.HasBrowPointLight, $"Não pode existir PointLight estourando o rosto em {resPath}.");
                    Assert.AreEqual(2, vfx.EyeParticleStreamCount, $"Cada olho deve emitir partículas leves próprias em {resPath}.");
                    Assert.LessOrEqual(vfx.CorneaIntensity, 0.25f, $"Intensidade da córnea deve permanecer sutil em {resPath}.");
                    Assert.LessOrEqual(vfx.WispIntensity, 0.22f, $"Intensidade do filamento ocular deve permanecer sutil em {resPath}.");

                    var vfxRoot = go.GetComponentsInChildren<Transform>(true);
                    Transform flameRoot = null;
                    for (int i = 0; i < vfxRoot.Length; i++)
                    {
                        if (vfxRoot[i].name == PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.RootObjectName)
                        {
                            flameRoot = vfxRoot[i];
                            break;
                        }
                    }
                    Assert.IsNotNull(flameRoot, $"Raiz {PlanetDiscover.Presentation.Characters.CharacterCelestialEyeFlameVfx.RootObjectName} ausente em {resPath}.");
                    foreach (var r in flameRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        Assert.IsTrue(HeroRuntimeSpawnAndLocomotion.ShouldExcludeFromCharacterBounds(r, go.transform),
                            $"Renderer ocular '{r.name}' deve ser excluído dos bounds de aterramento.");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void DualWieldOffhand_SameFamilyWeapons_AndPistolPlusShield_EndToEndLoadoutAndPreview()
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero_kael_test",
                Name = "Kael",
                Level = 40,
                BaseAtk = 20,
                BaseMag = 10,
                BaseDef = 10,
                BaseMaxHp = 300,
                CurrentHp = 300,
                BaseSpeed = 10
            };
            var inv = new InventorySystem { MaxWeight = 500f };
            inv.AddItem("w1m_t1_adaga_obsidiana", 2);
            inv.AddItem("w1m_t2_adaga_veneno", 1);
            inv.AddItem("w1m_t1_lamina_titanio", 1);
            inv.AddItem("w1m_t2_sabre_foton", 1);
            inv.AddItem("w1r_t1_pistola_pulso", 1);
            inv.AddItem("w1r_t1_pistola_caracol_acido", 1);
            inv.AddItem("esc_t1_broquel_titanio", 1);

            // 1. 2 Adagas permitidas (incluindo cópias idênticas e distintas) + preview de Mão Esquerda somando ATQ
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "w1m_t1_adaga_obsidiana", EquipmentSlot.Weapon, inv, out _));
            var previewLines = SplitCharacterModalPanel.ComputeEquipPreviewStatLines(
                unit, ItemCatalog.Get("w1m_t1_adaga_obsidiana"), out _, EquipmentSlot.Shield);
            var atkPreview = previewLines.Find(l => l.Label == "ATQ");
            Assert.IsNotNull(atkPreview);
            Assert.Greater(atkPreview.Delta, 0, "Preview de 2ª Adaga na Mão Esquerda deve mostrar ganho positivo de ATQ.");

            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "w1m_t2_adaga_veneno", EquipmentSlot.Shield, inv, out _));
            Assert.AreEqual("w1m_t1_adaga_obsidiana", unit.EquippedWeaponId);
            Assert.AreEqual("w1m_t2_adaga_veneno", unit.EquippedShieldOrOffhandId);

            // 3D Loadout deve acoplar a 2ª Adaga como arma (offIsShield = false) e não como escudo!
            CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                unit, "hero_kael_base", null,
                out _, out string mainPath, out string offPath, out bool dualTwin, out _,
                out bool offIsShield, out _);
            Assert.IsFalse(string.IsNullOrEmpty(mainPath));
            Assert.IsFalse(string.IsNullOrEmpty(offPath));
            Assert.IsFalse(dualTwin);
            Assert.IsFalse(offIsShield, "2ª Adaga na Mão Esquerda deve resolver offIsShield = false.");
            Assert.AreNotEqual(WeaponMotionStyle.SwordAndShield,
                CharacterWeaponAttachmentController.PredictMotionStyle(unit, "hero_kael_base"));

            // 2. Combinações 1M Corpo a Corpo são permitidas (ex.: Adaga + Lâmina 1M / Machadinha / Maça),
            //    enquanto combinações de estilos incompatíveis (Adaga + Pistola, Adaga + Grimório) permanecem bloqueadas!
            Assert.IsFalse(EquipmentManager.EquipItemInSlot(unit, "w1r_t1_pistola_pulso", EquipmentSlot.Shield, inv, out _),
                "Adaga + Pistola deve continuar bloqueado.");
            inv.AddItem("w1r_t1_grimorio_mumia", 1);
            Assert.IsFalse(EquipmentManager.EquipItemInSlot(unit, "w1r_t1_grimorio_mumia", EquipmentSlot.Shield, inv, out _),
                "Adaga + Grimório deve continuar bloqueado.");
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "w1m_t1_lamina_titanio", EquipmentSlot.Shield, inv, out string meleeMixMsg),
                meleeMixMsg);
            Assert.AreEqual("w1m_t1_adaga_obsidiana", unit.EquippedWeaponId);
            Assert.AreEqual("w1m_t1_lamina_titanio", unit.EquippedShieldOrOffhandId);

            // 3. Pistola + Escudo permitido + offIsShield = true
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "w1r_t1_pistola_pulso", EquipmentSlot.Weapon, inv, out _));
            Assert.IsTrue(string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId), "Trocar Mão Direita para Pistola deve guardar arma corpo a corpo da Mão Esquerda.");
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "esc_t1_broquel_titanio", EquipmentSlot.Shield, inv, out _));
            CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                unit, "hero_kael_base", null,
                out _, out mainPath, out offPath, out _, out _,
                out offIsShield, out _);
            Assert.IsTrue(offIsShield, "Pistola + Escudo deve resolver offIsShield = true.");
            Assert.AreEqual(WeaponMotionStyle.RangedRifleOrBow,
                CharacterWeaponAttachmentController.PredictMotionStyle(unit, "hero_kael_base"));

            // 4. 2 Pistolas e 2 Espadas 1M permitidos com offIsShield = false
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "w1r_t1_pistola_caracol_acido", EquipmentSlot.Shield, inv, out _));
            CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                unit, "hero_kael_base", null,
                out _, out mainPath, out offPath, out _, out _,
                out offIsShield, out _);
            Assert.IsFalse(offIsShield, "2 Pistolas devem resolver offIsShield = false.");

            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "w1m_t1_lamina_titanio", EquipmentSlot.Weapon, inv, out _));
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "w1m_t2_sabre_foton", EquipmentSlot.Shield, inv, out _));
            CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                unit, "hero_kael_base", null,
                out _, out mainPath, out offPath, out _, out _,
                out offIsShield, out _);
            Assert.IsFalse(offIsShield, "2 Espadas 1M devem resolver offIsShield = false.");
        }

        [Test]
        public void EveryOneHandWeapon_EquipsInBothHands_AndDoubleClickRoutesToLeftHandWhenRightHandOccupied()
        {
            int testedOneHandCount = 0;
            foreach (var def in ItemCatalog.All)
            {
                if (!EquipmentManager.IsOneHandWeapon(def)) continue;
                testedOneHandCount++;

                var unit = new CombatUnitState
                {
                    UnitId = "dw_hero_" + def.Id,
                    Name = "Kael",
                    Level = 60,
                    BaseAtk = 20,
                    BaseMaxHp = 300,
                    CurrentHp = 300
                };
                var inv = new InventorySystem { MaxWeight = 500f };
                inv.AddItem(def.Id, 2);

                // 1º duplo-clique (Mão Direita vazia) -> vai para Mão Direita (Weapon)
                Assert.AreEqual(EquipmentSlot.Weapon, EquipmentManager.ResolveQuickEquipTargetSlot(unit, def),
                    $"1º duplo-clique de {def.Id} deve ir para Mão Direita.");
                Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, def.Id, EquipmentManager.ResolveQuickEquipTargetSlot(unit, def), inv, out string r1), r1);
                Assert.AreEqual(def.Id, unit.EquippedWeaponId);
                Assert.IsTrue(string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId));

                // 2º duplo-clique (Mão Direita já com arma 1M) -> vai automaticamente para Mão Esquerda (Shield)!
                Assert.AreEqual(EquipmentSlot.Shield, EquipmentManager.ResolveQuickEquipTargetSlot(unit, def),
                    $"2º duplo-clique de {def.Id} com Mão Direita ocupada deve ir automaticamente para Mão Esquerda.");
                Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, def.Id, EquipmentManager.ResolveQuickEquipTargetSlot(unit, def), inv, out string r2), r2);
                Assert.AreEqual(def.Id, unit.EquippedWeaponId, $"Mão Direita deve continuar com {def.Id}.");
                Assert.AreEqual(def.Id, unit.EquippedShieldOrOffhandId, $"Mão Esquerda deve receber {def.Id}.");
            }
            Assert.GreaterOrEqual(testedOneHandCount, 20, "Catálogo deve possuir >= 20 armas de 1 mão elegíveis.");

            // Mesmo se a Mão Esquerda tiver um Escudo, dar duplo-clique em arma 1M compatível com Mão Direita ocupada
            // envia para a Mão Esquerda (guardando o escudo na bolsa)!
            var shieldUnit = new CombatUnitState { UnitId = "dw_shield_swap", Name = "Kael", Level = 20, BaseMaxHp = 300, CurrentHp = 300 };
            var shieldInv = new InventorySystem { MaxWeight = 500f };
            shieldInv.AddItem("wpn_espada_do_destino", 1);
            shieldInv.AddItem("eq_escudo_do_destino", 1);
            shieldInv.AddItem("w1m_t1_lamina_titanio", 1);
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(shieldUnit, "wpn_espada_do_destino", EquipmentSlot.Weapon, shieldInv, out _));
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(shieldUnit, "eq_escudo_do_destino", EquipmentSlot.Shield, shieldInv, out _));

            var laminaDef = ItemCatalog.Get("w1m_t1_lamina_titanio");
            EquipmentSlot quickTarget = EquipmentManager.ResolveQuickEquipTargetSlot(shieldUnit, laminaDef);
            Assert.AreEqual(EquipmentSlot.Shield, quickTarget);
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(shieldUnit, laminaDef.Id, quickTarget, shieldInv, out string swapMsg), swapMsg);
            Assert.AreEqual("wpn_espada_do_destino", shieldUnit.EquippedWeaponId);
            Assert.AreEqual("w1m_t1_lamina_titanio", shieldUnit.EquippedShieldOrOffhandId);
            Assert.AreEqual(1, shieldInv.GetCount("eq_escudo_do_destino"), "Escudo anterior deve voltar à bolsa.");
        }
    }
}
