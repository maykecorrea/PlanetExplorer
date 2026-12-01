using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Tests.EditMode
{
    public class CharacterPortraitCatalogTests
    {
        [SetUp]
        public void SetUp()
        {
            CharacterPortraitCatalog.ResetActiveHeroForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CharacterPortraitCatalog.ResetActiveHeroForTests();
        }

        [Test]
        public void Catalog_Has32UniquePortraitIds_AndValidNamedAssignments()
        {
            Assert.AreEqual(32, CharacterPortraitCatalog.AllPortraitIds.Length);
            var seen = new HashSet<string>();
            foreach (var id in CharacterPortraitCatalog.AllPortraitIds)
            {
                Assert.IsTrue(CharacterPortraitCatalog.IsKnownPortraitId(id), id);
                Assert.IsTrue(seen.Add(id), "id duplicado na lista: " + id);
            }
            Assert.DoesNotThrow(CharacterPortraitCatalog.ValidateAssignmentsOrThrow);
        }

        [Test]
        public void Valerius_UsesOfficialArmoredPortrait_NotLotusMask()
        {
            Assert.AreEqual("18b24b36", CharacterPortraitCatalog.ValeriusPortraitId);
            Assert.AreEqual("char_portrait_18b24b36", CharacterPortraitCatalog.ResolveAssetName("valerius_korr"));
            Assert.AreEqual("char_portrait_18b24b36", CharacterPortraitCatalog.ResolveAssetName("party_valerius"));
            Assert.AreEqual("char_portrait_18b24b36", CharacterPortraitCatalog.ResolveAssetName("Valerius Korr"));
            Assert.AreEqual("grao_arquiteto_lamina", CharacterPortraitCatalog.ResolveAssetName("grao_arquiteto_lamina"),
                "A arte de classe deve continuar intacta.");
        }

        [Test]
        public void KoorDwarf_UsesOfficialPortrait_NotIcones()
        {
            string asset = CharacterPortraitCatalog.ResolveAssetName("koor_dwarf");
            Assert.AreEqual("portrait_npc_koor_dwarf", asset);
            Assert.IsTrue(CharacterPortraitCatalog.IsDwarfAsset(asset));
            Assert.IsFalse(asset.StartsWith("char_portrait_"));
            Assert.AreEqual("portrait_npc_koor_dwarf", CharacterPortraitCatalog.ResolveAssetName("portrait_npc_anao_koor"));
            Assert.AreEqual("portrait_npc_koor_dwarf", CharacterPortraitCatalog.ResolveAssetName("O Anão"));
        }

        [Test]
        public void NamedCharacters_DoNotSharePortraits_AndPlayerDefaultsAreReserved()
        {
            var used = new Dictionary<string, string>();
            foreach (var kv in CharacterPortraitCatalog.NamedCharacterAssignments)
            {
                if (kv.Key == "koor_dwarf")
                {
                    Assert.IsTrue(CharacterPortraitCatalog.IsDwarfAsset(kv.Value));
                    continue;
                }
                Assert.IsTrue(kv.Value.StartsWith("char_portrait_"), kv.Key);
                string id = kv.Value.Substring("char_portrait_".Length);
                if (used.TryGetValue(id, out string other))
                    Assert.Fail("Retrato " + id + " em " + other + " e " + kv.Key);
                used[id] = kv.Key;
            }
            Assert.IsFalse(used.ContainsKey(CharacterPortraitCatalog.DefaultMalePortraitId)
                           && used[CharacterPortraitCatalog.DefaultMalePortraitId] != "player_male_default");
            Assert.IsFalse(used.ContainsKey(CharacterPortraitCatalog.DefaultFemalePortraitId)
                           && used[CharacterPortraitCatalog.DefaultFemalePortraitId] != "player_female_default");
        }

        [Test]
        public void PlayerPortrait_DefaultsByGender_AndFollowsSavedChoice()
        {
            Assert.AreEqual("char_portrait_bb900844", CharacterPortraitCatalog.ResolveAssetName("hero", null, false));
            Assert.AreEqual("char_portrait_e2557c69", CharacterPortraitCatalog.ResolveAssetName("hero", null, true));
            Assert.AreEqual("char_portrait_57d3329a", CharacterPortraitCatalog.ResolveAssetName("hero_male", "57d3329a", false));
            CharacterPortraitCatalog.BindActiveHero("49147482", true);
            Assert.AreEqual("char_portrait_49147482", CharacterPortraitCatalog.ResolveAssetName("kael"));
            Assert.IsTrue(CharacterPortraitCatalog.IsHeroDependentKey("hero_male"));
            Assert.IsFalse(CharacterPortraitCatalog.IsHeroDependentKey("valerius_korr"));
        }

        [Test]
        public void ConfigureNewGameHero_PersistsPortrait_OnJourneyAndAfterRestore()
        {
            var session = new GameSession(7742);
            var res = session.ConfigureNewGameHero("Lyra Solis", isFemale: true, portraitId: "8f9d1436");
            Assert.IsTrue(res.Ok);
            Assert.AreEqual("8f9d1436", session.Journey.HeroPortraitId);
            Assert.AreEqual("8f9d1436", session.HeroPortraitId);
            Assert.AreEqual("char_portrait_8f9d1436", CharacterPortraitCatalog.ResolveAssetName("hero"));

            session.SetHeroPortrait("0ee45017");
            Assert.AreEqual("0ee45017", session.HeroPortraitId);

            var snap = new PlayerJourneyProgressState
            {
                HeroCreated = true,
                HeroName = "Lyra Solis",
                HeroIsFemale = true,
                HeroPortraitId = "0ee45017"
            };
            var loaded = new GameSession(8801);
            loaded.RestoreJourneyState(snap);
            Assert.AreEqual("0ee45017", loaded.HeroPortraitId);
            Assert.AreEqual("char_portrait_0ee45017", CharacterPortraitCatalog.ResolveAssetName("hero"));
        }

        [Test]
        public void InvalidPortraitId_FallsBackToGenderDefault()
        {
            Assert.AreEqual("bb900844", CharacterPortraitCatalog.SanitizePortraitId("nexiste", false));
            Assert.AreEqual("e2557c69", CharacterPortraitCatalog.SanitizePortraitId("", true));
            Assert.AreEqual("ae48e026", CharacterPortraitCatalog.SanitizePortraitId("char_portrait_ae48e026", false));
        }

        [Test]
        public void Resources_LoadAll32Portraits_AndOfficialDwarf()
        {
            for (int i = 0; i < CharacterPortraitCatalog.AllPortraitIds.Length; i++)
            {
                string id = CharacterPortraitCatalog.AllPortraitIds[i];
                var tex = CharacterPortraitView.LoadPlayerTexture(id, false);
                Assert.IsNotNull(tex, "Faltou carregar char_portrait_" + id);
                Assert.AreEqual(tex.width, tex.height, "Retrato não é quadrado: " + id);
            }
            var dwarf = CharacterPortraitView.LoadForCharacter("koor_dwarf");
            Assert.IsNotNull(dwarf, "Retrato oficial do Anão de Koor deve existir.");
            Assert.AreEqual(dwarf.width, dwarf.height);
        }

        [Test]
        public void UnstretchedUv_OnSquareDestination_IsFullRect()
        {
            var go = new GameObject("PortraitUvTest");
            try
            {
                var raw = go.AddComponent<RawImage>();
                var rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(64f, 64f);
                var tex = Texture2D.whiteTexture;
                CharacterPortraitView.ApplyUnstretched(raw, tex);
                Assert.AreEqual(0f, raw.uvRect.x, 0.01f);
                Assert.AreEqual(0f, raw.uvRect.y, 0.01f);
                Assert.AreEqual(1f, raw.uvRect.width, 0.01f);
                Assert.AreEqual(1f, raw.uvRect.height, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
  
        [Test]
        public void DisplayName_ForDefaultsAndNamedCharacters()
        {
            Assert.AreEqual("Kael", CharacterPortraitCatalog.DisplayNameForPortraitId(CharacterPortraitCatalog.DefaultMalePortraitId));
            Assert.AreEqual("Aelira", CharacterPortraitCatalog.DisplayNameForPortraitId(CharacterPortraitCatalog.DefaultFemalePortraitId));
            Assert.AreEqual("Valerius Korr", CharacterPortraitCatalog.DisplayNameForPortraitId(CharacterPortraitCatalog.ValeriusPortraitId));
            Assert.AreEqual("Retrato", CharacterPortraitCatalog.DisplayNameForPortraitId("nexiste"));
        }
    }
}
