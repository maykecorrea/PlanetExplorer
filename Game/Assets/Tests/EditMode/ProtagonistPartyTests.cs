using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Protagonista oficial da história (Kael / Aelira, Príncipe/Princesa de ANU) na PT desde o início, no Nv. 1,
    /// ao lado do herói criado: novo jogo, migração de saves antigos (uma única vez), Valerius e limite de party.
    /// </summary>
    public class ProtagonistPartyTests
    {
        private static AvatarCustomizationData Avatar(string preset, bool female, string name, string ally)
        {
            return new AvatarCustomizationData
            {
                IsConfigured = true,
                BodyPresetId = preset,
                GenderArchetype = female ? AvatarGenderArchetype.Female : AvatarGenderArchetype.Male,
                DisplayName = name,
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                CanonicalAllyId = ally,
                PreferredSaveSlot = 1
            };
        }

        [Test]
        public void NewGame_PartyHasCreatedHeroPlusKaelAtLevel1()
        {
            var session = new GameSession(7101);
            Assert.IsTrue(session.ConfigureNewGameAvatar(Avatar("M03", false, "Orion", AvatarCustomizationData.CanonicalAllyKael)).Ok);

            Assert.AreEqual(2, session.PlayerSquad.Count);
            Assert.AreEqual(0, session.ReserveSquad.Count);
            var hero = session.PlayerSquad[0];
            var kael = session.PlayerSquad[1];
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, hero.UnitId);
            Assert.AreEqual("Orion", hero.Name);
            Assert.AreEqual(1, hero.Level);

            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdKael, kael.UnitId);
            Assert.AreEqual("Kael", kael.Name);
            Assert.AreEqual(1, kael.Level, "O protagonista entra no Nv. 1, como o herói.");
            Assert.IsTrue(kael.IsCanonicalAlly);
            Assert.IsFalse(kael.IsSeasonalEventMember, "É companheiro permanente, não de evento.");
            Assert.IsTrue(GameSession.IsPermanentProtagonistCompanion(kael));
            Assert.Greater(kael.MaxHp, 0);
            Assert.AreEqual(kael.MaxHp, kael.CurrentHp);
            Assert.IsFalse(PartyLeaderSwitchRules.IsProtagonistUnit(kael), "Kael não é o herói criado (slot 1).");

            // Party FFXI espelha o membro
            Assert.AreEqual(2, session.Party.Count);
            Assert.IsTrue(session.Party.Contains(GameSession.ProtagonistPartyMemberIdKael));

            // Retrato oficial, nunca o do Avatar; modelo/perfil próprios
            Assert.AreEqual("char_portrait_" + CharacterPortraitCatalog.DefaultMalePortraitId,
                PartyLeaderSwitchRules.ResolvePortraitKeyForUnit(kael, session.HeroPortraitId, session.Journey.HeroIsFemale));
            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                kael, session.Avatar, isMainHero: false, isFemaleHero: false, out string model, out string profile);
            Assert.AreEqual("Models/Characters/Hero_Male_Base", model);
            Assert.AreEqual("hero_prince_anu", profile);
        }

        [Test]
        public void NewGame_RuleFollowsAvatarChoice_AndAvoidsSameNameAsHero()
        {
            // Escolha da criação (Herdeiro da Crônica) = Aelira, mesmo com herói masculino
            var s1 = new GameSession(7102);
            Assert.IsTrue(s1.ConfigureNewGameAvatar(Avatar("M07", false, "Dorian", AvatarCustomizationData.CanonicalAllyAelira)).Ok);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, s1.PlayerSquad[1].UnitId);
            Assert.AreEqual("Models/Characters/Hero_Female_Base", ResolveModel(s1, s1.PlayerSquad[1]));
            Assert.IsTrue(s1.Party.Contains(GameSession.ProtagonistPartyMemberIdAelira));

            // Herói chamado "Kael" com escolha Kael: usa Aelira para nunca haver dois com o mesmo nome
            var s2 = new GameSession(7103);
            Assert.IsTrue(s2.ConfigureNewGameAvatar(Avatar("M01", false, "Kael", AvatarCustomizationData.CanonicalAllyKael)).Ok);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, s2.PlayerSquad[1].UnitId);

            // Fluxo legado (sem escolha): gênero oposto ao do herói
            var s3 = new GameSession(7104);
            Assert.IsTrue(s3.ConfigureNewGameHero("Lyra Solis", isFemale: true).Ok);
            Assert.AreEqual(2, s3.PlayerSquad.Count);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdKael, s3.PlayerSquad[1].UnitId);
            var s4 = new GameSession(7105);
            Assert.IsTrue(s4.ConfigureNewGameHero("Tarek Voss", isFemale: false).Ok);
            Assert.AreEqual(AvatarCustomizationData.CanonicalAllyUnitIdAelira, s4.PlayerSquad[1].UnitId);
        }

        private static string ResolveModel(GameSession s, CombatUnitState u)
        {
            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                u, s.Avatar, isMainHero: false, isFemaleHero: false, out string model, out _);
            return model;
        }

        [Test]
        public void OldSave_WithoutProtagonist_MigratesAddingHimExactlyOnce()
        {
            var repo = new LocalJsonSaveRepository();
            var session = new GameSession(7106);
            Assert.IsTrue(session.ConfigureNewGameAvatar(Avatar("F02", true, "Selva", AvatarCustomizationData.CanonicalAllyKael)).Ok);

            // Simula um save de antes desta mudança: só o herói, já no Nv. 3
            session.PlayerSquad.RemoveAll(u => u != null && u.UnitId != AvatarCustomizationData.AvatarLeaderUnitId);
            session.Party.TryRemoveMember(GameSession.ProtagonistPartyMemberIdKael, out _);
            session.PlayerSquad[0].Level = 3;
            Assert.AreEqual(1, session.PlayerSquad.Count);
            string oldJson = repo.SerializeToJson(session);

            var loaded = new GameSession(7107);
            repo.DeserializeFromJson(loaded, oldJson);
            Assert.AreEqual(2, loaded.PlayerSquad.Count, "Save antigo recebe Kael/Aelira.");
            var kael = loaded.FindRosterUnit(AvatarCustomizationData.CanonicalAllyUnitIdKael);
            Assert.IsNotNull(kael);
            Assert.IsTrue(GameSession.IsPermanentProtagonistCompanion(kael));
            Assert.AreEqual(3, kael.Level, "Save antigo: entra com o nível do líder.");
            Assert.AreEqual(kael.MaxHp, kael.CurrentHp);
            Assert.AreEqual(1, CountProtagonists(loaded));

            // Salvar e carregar de novo (e sincronizar várias vezes) nunca duplica
            loaded.SyncStoryPartySquadForChapter01();
            loaded.SyncStoryPartySquadForChapter01();
            string json2 = repo.SerializeToJson(loaded);
            var again = new GameSession(7108);
            repo.DeserializeFromJson(again, json2);
            again.SyncStoryPartySquadForChapter01();
            Assert.AreEqual(2, again.PlayerSquad.Count);
            Assert.AreEqual(1, CountProtagonists(again));
            Assert.AreEqual(1, again.Party.Members.FindAll(m => m.MemberId == GameSession.ProtagonistPartyMemberIdKael).Count);
        }

        private static int CountProtagonists(GameSession s)
        {
            int n = 0;
            foreach (var u in s.GetAllRosterUnits())
                if (u != null && PartyLeaderSwitchRules.IsCanonicalAllyUnit(u, out _)) n++;
            return n;
        }

        [Test]
        public void ValeriusJoiningLater_TakesSlot2_ProtagonistStays_AndPartyLimitHolds()
        {
            var session = new GameSession(7109);
            Assert.IsTrue(session.ConfigureNewGameAvatar(Avatar("M05", false, "Caelum", AvatarCustomizationData.CanonicalAllyKael)).Ok);

            session.Chapter01Trilogy.RecruitValeriusKorrAtEastGate();
            session.SyncStoryPartySquadForChapter01();

            Assert.AreEqual(3, session.PlayerSquad.Count);
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, session.PlayerSquad[0].UnitId);
            Assert.AreEqual("party_valerius", session.PlayerSquad[1].UnitId, "Slot 2 = parceiro de mundo/IA.");
            Assert.IsTrue(GameSession.IsPermanentProtagonistCompanion(session.PlayerSquad[2]));
            Assert.LessOrEqual(session.Party.Count, PartyGroupState.MaxPartySize);
            Assert.IsTrue(session.Party.Contains("party_valerius"));
            Assert.IsTrue(session.Party.Contains(GameSession.ProtagonistPartyMemberIdKael));

            // Chamar de novo nunca duplica nem tira ninguém
            session.EnsureValeriusKorrInPlayerSquad();
            session.EnsureProtagonistInParty();
            Assert.AreEqual(3, session.PlayerSquad.Count);
        }

        [Test]
        public void FullActiveParty_SendsProtagonistToReserve_NeverExceedingLimit()
        {
            var session = new GameSession(7110);
            Assert.IsTrue(session.ConfigureNewGameAvatar(Avatar("M02", false, "Brenn", AvatarCustomizationData.CanonicalAllyKael)).Ok);
            session.PlayerSquad.RemoveAt(1);
            session.ReserveSquad.Clear();
            for (int i = 0; i < GameSession.MaxActivePartySize - 1; i++)
                session.PlayerSquad.Add(new CombatUnitState { UnitId = "dummy_" + i, Name = "Dummy" + i, IsPlayerTeam = true, Level = 1 });
            Assert.AreEqual(GameSession.MaxActivePartySize, session.PlayerSquad.Count);

            var kael = session.EnsureProtagonistInParty();
            Assert.IsNotNull(kael);
            Assert.AreEqual(GameSession.MaxActivePartySize, session.PlayerSquad.Count, "Party ativa continua no limite de 5.");
            Assert.IsTrue(session.ReserveSquad.Contains(kael), "Sem vaga na PT ativa, o protagonista fica na Reserva.");
            Assert.LessOrEqual(session.Party.Count, PartyGroupState.MaxPartySize);
        }

        [Test]
        public void SeasonalEvents_DoNotRemoveOrDuplicateTheProtagonist()
        {
            var session = new GameSession(7111);
            Assert.IsTrue(session.ConfigureNewGameAvatar(Avatar("M04", false, "Aldo", AvatarCustomizationData.CanonicalAllyKael)).Ok);

            var ev = session.JoinSeasonalCanonicalAllyForEvent("evt_x", forceFemale: false);
            Assert.AreSame(session.PlayerSquad[1], ev);
            Assert.IsFalse(ev.IsSeasonalEventMember);
            Assert.AreEqual(0, session.LeaveSeasonalEventCompanions("evt_x"));
            Assert.AreEqual(2, session.PlayerSquad.Count);

            session.JoinSeasonalLegendaryForEvent("paladina_solar", "evt_x");
            Assert.AreEqual(1, session.LeaveSeasonalEventCompanions("evt_x"));
            Assert.AreEqual(2, session.PlayerSquad.Count);
            Assert.AreEqual(1, CountProtagonists(session));
        }

        [Test]
        public void ProtagonistCompanion_LevelsLikeOtherMembers()
        {
            var session = new GameSession(7112);
            Assert.IsTrue(session.ConfigureNewGameAvatar(Avatar("M06", false, "Ravi", AvatarCustomizationData.CanonicalAllyKael)).Ok);
            var kael = session.PlayerSquad[1];
            int hpBefore = kael.MaxHp;
            ExperienceSystem.AwardExperience(kael, ExperienceSystem.XpForNextLevel(kael.Level), 0, null);
            Assert.AreEqual(2, kael.Level);
            Assert.GreaterOrEqual(kael.MaxHp, hpBefore);
            Assert.AreEqual(1, session.PlayerSquad[0].Level, "O herói sobe por conta própria.");
        }
    }
}
