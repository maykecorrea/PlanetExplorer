using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class WorldOverheadVitalsAndTargetOverlayTests
    {
        [TearDown]
        public void TearDown()
        {
            WorldOverheadVitalsAndTargetOverlay.ResetStaticStateForTests();
        }

        [Test]
        public void OverheadVitalsAndTargetAssets_ExistAndLoadInResources()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(WorldOverheadVitalsAndTargetOverlay.TargetWingResource),
                "Asa cristalina hud_target_lock_wing.png deve existir em Resources/Textures/UI/Hud/Overhead/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(WorldOverheadVitalsAndTargetOverlay.TargetReticleResource),
                "Retícula hud_target_lock_reticle.png deve existir em Resources/Textures/UI/Hud/Overhead/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(WorldOverheadVitalsAndTargetOverlay.LeaderCrownResource),
                "Coroa de líder hud_hero_leader_crown.png deve existir em Resources/Textures/UI/Hud/Overhead/.");
        }

        [Test]
        public void CompactHud_MountsWorldOverheadOverlay_ShowsHeroHpMpAndSelectedTargetWingsAndReticle()
        {
            var camGo = new GameObject("OverheadTestCam", typeof(Camera));
            var canvasGo = new GameObject("OverheadTestCanvas", typeof(RectTransform), typeof(Canvas));
            var heroGo = new GameObject("LiveHeroActor");
            var enemyGo = new GameObject("SelectedEnemyActor");
            try
            {
                var cam = camGo.GetComponent<Camera>();
                cam.transform.position = new Vector3(0f, 3f, -8f);
                cam.transform.LookAt(Vector3.zero);
                heroGo.transform.position = new Vector3(0f, 0f, 0f);
                enemyGo.transform.position = new Vector3(1.5f, 0f, 4f);

                var canvasRt = (RectTransform)canvasGo.transform;
                canvasRt.sizeDelta = new Vector2(1920f, 1080f);

                var session = new GameSession(9191);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var hero = session.PlayerSquad[0];
                hero.CurrentHp = Mathf.Max(1, hero.MaxHp / 2);
                hero.CurrentMp = Mathf.Max(1, hero.MaxMp / 4);

                var compact = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
                compact.Initialize(canvasGo.transform, session, null, showSkillSlots: true);

                var overlay = compact.OverheadOverlay;
                Assert.IsNotNull(overlay, "CompactSceneVitalsAndClassBarHud deve montar WorldOverheadVitalsAndTargetOverlay.");
                Assert.AreEqual(0, overlay.transform.GetSiblingIndex(),
                    "Overlay aéreo deve ficar no fundo do Canvas (irmão 0), nunca na frente de modais/docks.");

                // 1. Barra de Vida + Mana acima do personagem
                WorldOverheadVitalsAndTargetOverlay.RegisterLiveHero(heroGo.transform, 1.9f);
                overlay.ForceRefreshForTests(cam);

                Assert.IsTrue(overlay.IsHeroOverheadVisible, "Barra aérea de HP/MP do herói deve aparecer quando o herói está no campo de visão.");
                Assert.AreEqual("Kael", overlay.HeroNameText.text);
                Assert.IsNotNull(overlay.HeroCrownImage.texture, "Coroa dourada de líder deve estar carregada.");
                Assert.AreEqual((float)hero.CurrentHp / hero.MaxHp, overlay.HeroHpFill.fillAmount, 0.02f);
                Assert.AreEqual((float)hero.CurrentMp / hero.MaxMp, overlay.HeroMpFill.fillAmount, 0.02f);
                Assert.Greater(overlay.HeroHpFill.transform.parent.localPosition.y,
                    overlay.HeroMpFill.transform.parent.localPosition.y,
                    "Barra de HP deve ficar acima da barra de MP.");

                // 2. Ícone de alvo selecionado acima do monstro + retícula holográfica no corpo
                WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(
                    enemyGo.transform, "Agrint da Raiz", 48, 0.72f, 2.6f, 4.2f, isBossOrElite: true);
                overlay.ForceRefreshForTests(cam);

                Assert.IsTrue(WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(enemyGo.transform));
                Assert.IsTrue(overlay.IsTargetOverheadVisible, "Placa com asas ciano do alvo selecionado deve ficar visível.");
                Assert.AreEqual("Agrint da Raiz", overlay.TargetNameText.text);
                Assert.AreEqual("48", overlay.TargetLevelText.text);
                Assert.AreEqual(0.72f, overlay.TargetHpFill.fillAmount, 0.02f);
                Assert.IsNotNull(overlay.TargetWingLeftImage.texture);
                Assert.IsNotNull(overlay.TargetWingRightImage.texture);
                Assert.Greater(overlay.TargetWingLeftImage.transform.parent.localScale.x, 0f);
                Assert.Less(overlay.TargetWingRightImage.transform.parent.localScale.x, 0f,
                    "Asa direita do ícone de alvo selecionado deve ser espelhada simetricamente.");
                Assert.IsTrue(overlay.IsTargetReticleVisible, "Retícula de trava no centro do alvo selecionado deve ficar visível.");
                Assert.AreEqual("4m", overlay.TargetDistanceText.text);

                // 3. Limpeza ao desmarcar/matar o alvo
                WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
                overlay.ForceRefreshForTests(cam);
                Assert.IsFalse(WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(enemyGo.transform));
                Assert.IsFalse(overlay.IsTargetOverheadVisible);
                Assert.IsFalse(overlay.IsTargetReticleVisible);
            }
            finally
            {
                Object.DestroyImmediate(enemyGo);
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
