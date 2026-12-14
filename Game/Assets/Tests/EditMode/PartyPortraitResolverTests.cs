using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>O retrato 2D do líder precisa vir do mesmo corpo/preset que o palco 3D mostra (nunca do Kael padrão).</summary>
    public class PartyPortraitResolverTests
    {
        [Test]
        public void AvatarLeader_PortraitKey_FollowsChosenBodyPreset_EvenWhenHeroPortraitIdIsDefaultKael()
        {
            var avatar = new AvatarCustomizationData { IsConfigured = true, BodyPresetId = "M03", GenderArchetype = AvatarGenderArchetype.Male };
            var leader = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                Name = "Viajante",
                BodyPresetId = "M03",
                IsPlayerTeam = true,
                Level = 1
            };

            string key = PartyPortraitResolver.ResolveKey(leader, CharacterPortraitCatalog.DefaultMalePortraitId, false, avatar, 0);
            Assert.AreEqual("portrait_M03", key);
        }

        [Test]
        public void AvatarLeader_WithoutUnitPreset_UsesSessionAvatarPreset()
        {
            var avatar = new AvatarCustomizationData { IsConfigured = true, BodyPresetId = "M05", GenderArchetype = AvatarGenderArchetype.Male };
            var leader = new CombatUnitState { UnitId = AvatarCustomizationData.AvatarLeaderUnitId, Name = "Viajante", IsPlayerTeam = true, Level = 1 };

            Assert.AreEqual("portrait_M05", PartyPortraitResolver.ResolveKey(leader, null, false, avatar, 0));
        }

        [Test]
        public void CanonicalAlly_KeepsOwnPortrait_NeverTheAvatarOne()
        {
            var avatar = new AvatarCustomizationData { IsConfigured = true, BodyPresetId = "M03", GenderArchetype = AvatarGenderArchetype.Male };
            var kael = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.CanonicalAllyUnitIdKael,
                Name = "Kael",
                IsCanonicalAlly = true,
                IsPlayerTeam = true,
                Level = 1
            };

            Assert.AreEqual("char_portrait_" + CharacterPortraitCatalog.DefaultMalePortraitId,
                PartyPortraitResolver.ResolveKey(kael, "portrait_M03", false, avatar, 1));
        }
    }
}
