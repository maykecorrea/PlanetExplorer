using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;
using CharacterModalTab = PlanetDiscover.Presentation.UI.CharacterModalTab;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>t509u/t510u/t511u: resumo completo do atributo, "+" persistente, placa de Poder de Combate e rádio escondida em menus.</summary>
    public sealed class HeroStatsCombatPowerAndRadioTests
    {
        private static CombatUnitState NewHero(int unspent = 10) => new CombatUnitState
        {
            UnitId = "hero_stats_test",
            Name = "Kael",
            Level = 7,
            IsPlayerTeam = true,
            BaseMaxHp = 150,
            CurrentHp = 150,
            BaseMaxMp = 60,
            CurrentMp = 60,
            UnspentAttributePoints = unspent
        };

        // ───────────────────────── resumo de atributos ─────────────────────────

        [Test]
        public void Summary_Intelligence_ListsEveryEffect_AggregatedAcrossDraftPoints()
        {
            var u = NewHero();
            int mpBefore = u.MaxMp, magBefore = u.EffectiveMag;
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Intelligence, out _));

            var s = AttributeChangeSummary.Build(u, CoreAttributeType.Intelligence);
            Assert.AreEqual(13, s.CurrentValue);
            Assert.AreEqual(10, s.CommittedValue);
            Assert.AreEqual(3, s.DraftPoints);
            Assert.IsTrue(s.HasDraft);
            Assert.AreEqual(2, s.Lines.Count, "Resumo COMPLETO: lista todos os efeitos do atributo (MP Máx. e Dano Mágico).");

            var mp = s.Lines.Find(l => l.Kind == AttributeStatKind.MaxMp);
            var mag = s.Lines.Find(l => l.Kind == AttributeStatKind.MagicDamage);
            Assert.IsNotNull(mp); Assert.IsNotNull(mag);
            Assert.AreEqual(mpBefore, mp.Before, 0.001f);
            Assert.AreEqual(mpBefore + 12, mp.After, 0.001f, "3 pontos x +4 MP agregados.");
            Assert.AreEqual(12f, mp.Delta, 0.001f);
            Assert.AreEqual(12f, mp.InvestedBonus, 0.001f);
            Assert.AreEqual(magBefore, mag.Before, 0.001f);
            Assert.AreEqual(u.EffectiveMag, mag.After, 0.001f);
            Assert.Greater(mag.Delta, 0f);
        }

        [Test]
        public void Summary_Dexterity_AttackSpeedInAttacksPerSecond_ChangesEveryPoint()
        {
            var u = NewHero();
            float before = AttackSpeedRules.AttacksPerSecond(u);
            Assert.AreEqual((CombatTuning.BaseAttackSpeedMultiplier * CombatTuning.PlayerAttackSpeedMultiplier) / 2.2f, before, 0.001f, "Herói base: (1,5 * 0,75) / 2,2 ≈ 0,51 ataques/s.");
            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Dexterity, out _));
            var s = AttributeChangeSummary.Build(u, CoreAttributeType.Dexterity);
            var aps = s.Lines.Find(l => l.Kind == AttributeStatKind.AttackSpeed);
            Assert.IsTrue(aps.Changed, "Cada ponto de Destreza muda a Velocidade de Ataque.");
            Assert.AreEqual(1, aps.StepEvery);
            Assert.Greater(AttackSpeedRules.AttacksPerSecond(u), before);
            Assert.AreEqual("0,51/s", AttributeChangeSummary.FormatValue(AttributeStatKind.AttackSpeed, before, PlanetDiscover.Core.GameLanguage.BR));
        }

        [Test]
        public void Summary_Dexterity_ShowsStepwiseEffectsEvenWhenOddPointDoesNotChangeSpeed()
        {
            var u = NewHero();
            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Dexterity, out _));
            var s = AttributeChangeSummary.Build(u, CoreAttributeType.Dexterity);
            Assert.AreEqual(3, s.Lines.Count, "Velocidade de Ataque, Crítico e Acerto sempre listados.");
            var crit = s.Lines.Find(l => l.Kind == AttributeStatKind.CritChance);
            Assert.IsFalse(crit.Changed, "1 ponto de Destreza ainda não completa o degrau de +1% Crítico (a cada 2 pts).");
            Assert.AreEqual(2, crit.StepEvery);

            Assert.IsTrue(ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Dexterity, out _));
            s = AttributeChangeSummary.Build(u, CoreAttributeType.Dexterity);
            Assert.IsTrue(s.Lines.Find(l => l.Kind == AttributeStatKind.CritChance).Changed);
            Assert.AreEqual(1f, s.Lines.Find(l => l.Kind == AttributeStatKind.CritChance).Delta, 0.001f);
        }

        [Test]
        public void Summary_Strength_WeightUsesRealRate_2_5kgPerPoint()
        {
            var u = NewHero();
            ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Strength, out _);
            ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Strength, out _);
            var w = AttributeChangeSummary.Build(u, CoreAttributeType.Strength).Lines.Find(l => l.Kind == AttributeStatKind.MaxWeight);
            Assert.AreEqual(5f, w.Delta, 0.001f);
            Assert.AreEqual(2.5f, w.PerPoint, 0.001f);
        }

        [Test]
        public void Summary_PlusValues_SurviveSave_BadgeBonusAndCombatBonusStayVisible()
        {
            var u = NewHero();
            for (int i = 0; i < 4; i++) ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Intelligence, out _);
            int maxMpWithDraft = u.MaxMp;
            Assert.IsTrue(u.HasPendingAttributeDraft);

            Assert.IsTrue(ExperienceSystem.CommitAllocatedAttributes(u, GameLanguage.BR, out _, out _));
            Assert.IsFalse(u.HasPendingAttributeDraft);

            var s = AttributeChangeSummary.Build(u, CoreAttributeType.Intelligence);
            Assert.AreEqual(0, s.DraftPoints);
            Assert.AreEqual(4, s.SavedPoints, "O '+4' do cartão continua depois de salvar.");
            var mp = s.Lines.Find(l => l.Kind == AttributeStatKind.MaxMp);
            Assert.AreEqual(16f, mp.InvestedBonus, 0.001f, "O bônus total (+16 MP) continua depois de salvar.");
            Assert.AreEqual(maxMpWithDraft, u.MaxMp);

            var totals = AttributeChangeSummary.AttributeBonusTotals(u);
            Assert.AreEqual(16, totals.MaxMp, "O '(+16)' ao lado do MP Máximo continua depois de salvar.");
            Assert.Greater(totals.Mag, 0);
        }

        [Test]
        public void Summary_ComputationDoesNotMutateTheHero()
        {
            var u = NewHero();
            ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Stamina, out _);
            ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Wisdom, out _);
            int sta = u.Stamina, wis = u.Wisdom, str = u.Strength, hp = u.MaxHp;
            AttributeChangeSummary.Build(u, CoreAttributeType.Stamina);
            AttributeChangeSummary.AttributeBonusTotals(u);
            AttributeChangeSummary.NextPointDelta(u, CoreAttributeType.Wisdom);
            Assert.AreEqual(sta, u.Stamina); Assert.AreEqual(wis, u.Wisdom); Assert.AreEqual(str, u.Strength); Assert.AreEqual(hp, u.MaxHp);
        }

        [Test]
        public void NextPointDelta_IsExact_AndDraftChipsAggregatePerAttribute()
        {
            var u = NewHero();
            var d = AttributeChangeSummary.NextPointDelta(u, CoreAttributeType.Stamina);
            Assert.AreEqual(8, d.MaxHp);
            Assert.AreEqual(1, d.Def);
            Assert.AreEqual(1.5f, d.WeightBonus, 0.001f);

            ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Intelligence, out _);
            ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Intelligence, out _);
            ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Dexterity, out _);
            var chips = AttributeChangeSummary.DraftPointsByAttribute(u);
            Assert.AreEqual(2, chips.Count);
            Assert.AreEqual(CoreAttributeType.Intelligence, chips[0].Key); Assert.AreEqual(2, chips[0].Value);
            Assert.AreEqual(CoreAttributeType.Dexterity, chips[1].Key); Assert.AreEqual(1, chips[1].Value);
        }

        [Test]
        public void Summary_Resistance_ListsRolledElementsWithHalfPercentSteps()
        {
            var u = NewHero();
            var rng = new System.Random(7);
            for (int i = 0; i < 4; i++)
                ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Resistance, GameLanguage.BR, out _, rng);
            var s = AttributeChangeSummary.Build(u, CoreAttributeType.Resistance);
            float sum = 0f;
            foreach (var l in s.Lines) { Assert.AreEqual(AttributeStatKind.Resistance, l.Kind); sum += l.Delta; }
            Assert.AreEqual(2f, sum, 0.001f, "4 pontos x 0,5% agregados nos elementos sorteados.");
        }

        [Test]
        public void Summary_Texts_AreBilingual()
        {
            Assert.AreEqual("Dano Mágico", AttributeChangeSummary.KindLabel(AttributeStatKind.MagicDamage, GameLanguage.BR));
            Assert.AreEqual("Magic Damage", AttributeChangeSummary.KindLabel(AttributeStatKind.MagicDamage, GameLanguage.EN));
            Assert.AreEqual("+0,5%", AttributeChangeSummary.FormatDelta(AttributeStatKind.DropBonus, 0.5f, GameLanguage.BR).Replace("0,5%", "0,5%"));
            Assert.AreEqual("+0.5%", AttributeChangeSummary.FormatDelta(AttributeStatKind.CritChance, 0.5f, GameLanguage.EN).Replace("+0.5%", "+0.5%"));
            Assert.AreEqual("+4", AttributeChangeSummary.FormatDelta(AttributeStatKind.MaxMp, 4f, GameLanguage.EN));
            Assert.AreEqual("INT", AttributeChangeSummary.AttributeShort(CoreAttributeType.Intelligence, GameLanguage.EN));
            Assert.AreEqual("VIT", AttributeChangeSummary.AttributeShort(CoreAttributeType.Stamina, GameLanguage.BR));
        }

        // ───────────────────────── Poder de Combate ─────────────────────────

        [Test]
        public void CombatPower_Formula_MatchesLegacyAttributesScreenFormula()
        {
            // maxHp*0.65 + maxMp*0.55 + atk*4.5 + mag*4.5 + def*3.2 + spd*2.5 + crit%*6 + regen*18 + sumRes*2
            int cp = CombatPowerCalculator.Compute(135, 139, 20, 15, 10, 12, 5f, 0f, 0f);
            Assert.AreEqual((int)System.Math.Round(135 * 0.65f + 139 * 0.55f + 20 * 4.5f + 15 * 4.5f + 10 * 3.2f + 12 * 2.5f + 5f * 6f), cp);
            var u = NewHero();
            int before = CombatPowerCalculator.Compute(u);
            Assert.Greater(before, 0);
            ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Strength, out _);
            Assert.Greater(CombatPowerCalculator.Compute(u), before, "Subir um atributo sobe o Poder de Combate.");
            Assert.AreEqual(0, CombatPowerCalculator.Compute(null));
        }

        [Test]
        public void CombatPower_Format_CountUp_AndGain()
        {
            Assert.AreEqual("1.819", CombatPowerCalculator.Format(1819, true));
            Assert.AreEqual("1,819", CombatPowerCalculator.Format(1819, false));
            Assert.AreEqual(0, CombatPowerCalculator.CountUpValue(0, 1819, 0f));
            Assert.AreEqual(1819, CombatPowerCalculator.CountUpValue(0, 1819, 1f));
            int prev = -1;
            for (float t = 0f; t <= 1.0001f; t += 0.1f)
            {
                int v = CombatPowerCalculator.CountUpValue(0, 1819, t);
                Assert.GreaterOrEqual(v, prev);
                prev = v;
            }
            Assert.AreEqual("+120", CombatPowerCalculator.FormatGain(1700, 1820, true));
            Assert.AreEqual(string.Empty, CombatPowerCalculator.FormatGain(1820, 1700, true));
            Assert.AreEqual(0f, CombatPowerCalculator.CountUpDuration(5, 5));
            Assert.LessOrEqual(CombatPowerCalculator.CountUpDuration(0, 99999), 1.1f);
        }

        [Test]
        public void CombatPowerPlaque_CountsUpOnOpen_AndSparksFlashesAndShowsGainWhenPowerRises()
        {
            int power = 1000;
            var plaque = new CombatPowerPlaque(() => NewHero(), () => power);
            float t = 100f;
            plaque.PlayOpen(t);
            Assert.AreEqual(0, plaque.DisplayedPower, "Abre contando a partir de 0.");
            Assert.IsTrue(plaque.IsCounting);
            Assert.IsFalse(plaque.SparkActiveAt(t), "Abrir a ficha não dispara faísca.");

            plaque.Tick(t + 0.4f);
            Assert.Greater(plaque.DisplayedPower, 0);
            Assert.Less(plaque.DisplayedPower, 1000);
            plaque.Tick(t + CombatPowerPlaque.OpenCountSeconds + 0.1f);
            Assert.AreEqual(1000, plaque.DisplayedPower);
            Assert.AreEqual("1.000", plaque.ValueText.Replace(",", "."));
            Assert.IsFalse(plaque.IsCounting);

            // poder sobe 120 → faísca no anel + flash + "+120" subindo
            power = 1120;
            float t2 = t + 5f;
            plaque.Tick(t2 + 0.3f); // o poll (0,2 s) enxerga a mudança
            Assert.IsTrue(plaque.SparkActiveAt(t2 + 0.3f + 0.1f) || plaque.SparkProgressAt(t2 + 0.3f) >= 0f);
            Assert.Greater(plaque.FlashAlphaAt(t2 + 0.31f), 0.5f);
            Assert.AreEqual(120, plaque.LastGainValue);
            Assert.AreEqual("+120", plaque.GainText);
            Assert.IsTrue(plaque.GainVisibleAt(t2 + 0.5f));

            plaque.Tick(t2 + 3f);
            Assert.AreEqual(1120, plaque.DisplayedPower);
            Assert.IsFalse(plaque.SparkActiveAt(t2 + 3f));
            Assert.IsFalse(plaque.GainVisibleAt(t2 + 3f));

            // poder desce: só reconta, sem nova faísca
            power = 1050;
            float t3 = t2 + 10f;
            plaque.Tick(t3);
            plaque.Tick(t3 + 2f);
            Assert.AreEqual(1050, plaque.DisplayedPower);
            Assert.IsFalse(plaque.SparkActiveAt(t3 + 0.2f));
            Assert.AreEqual(120, plaque.LastGainValue, "Queda não gera ganho.");
        }

        [Test]
        public void CombatPowerPlaque_LabelIsBilingual_AndGeometryIsReadableAtSmallAndLargeStages()
        {
            var plaque = new CombatPowerPlaque(() => NewHero(), () => 1819);
            var prev = GameSettingsManager.CurrentLanguage;
            try
            {
                GameSettingsManager.SetLanguage(GameLanguage.BR);
                plaque.Tick(1000f);
                Assert.AreEqual("PODER DE COMBATE", plaque.KickerText);
                GameSettingsManager.SetLanguage(GameLanguage.EN);
                plaque.Tick(1001f);
                Assert.AreEqual("COMBAT POWER", plaque.KickerText);
            }
            finally { GameSettingsManager.SetLanguage(prev); }

            var stage = new VisualElement();
            stage.style.width = 240; stage.style.height = 240;
            plaque.AttachTo(stage);
            plaque.ApplyStageGeometry();
            Assert.GreaterOrEqual(plaque.style.height.value.value, 52f, "Legível no menor palco.");
            Assert.LessOrEqual(plaque.style.top.value.value + plaque.style.height.value.value, 240f, "Nunca vaza do palco.");
        }

        [Test]
        public void CombatPowerPlaque_IsOnHeroPedestal_AttributesScreenKeepsNoOldBox_AndSummaryAppears()
        {
            var holder = new GameObject("CpPlaqueUiTest");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);
                modal.CurrentUnit.UnspentAttributePoints = 5;
                modal.Open(CharacterModalTab.Attributes);
                var panel = uiMgr.Root.Q("character_sidebar_panel");

                Assert.IsNotNull(panel.Q(CombatPowerPlaque.RootName));
                Assert.IsNotNull(panel.Q("hero_preview_stage").Q(CombatPowerPlaque.RootName), "A placa fica NO palco do pedestal.");
                Assert.IsNull(panel.Q("levelup_combat_power_card"));
                Assert.IsNotNull(panel.Q("levelup_change_summary"));

                Assert.IsTrue(modal.TrySpendAttributePoint(CoreAttributeType.Intelligence));
                panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(panel.Q("attr_draft_int"), "+1 em rascunho aparece no cartão.");
                Assert.IsNotNull(panel.Q("levelup_change_summary_draft"));
                Assert.IsNotNull(panel.Q("levelup_change_row_MaxMp"));
                Assert.IsNotNull(panel.Q("levelup_change_row_MagicDamage"));
                Assert.IsNotNull(panel.Q("stat_attr_bonus"), "O '(+N)' aparece ao lado do status.");

                Assert.IsTrue(modal.ConfirmAndSaveAttributeDistribution());
                panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNull(panel.Q("attr_draft_int"), "Rascunho some ao salvar…");
                Assert.IsNotNull(panel.Q("attr_saved_int"), "…mas o '+1' salvo continua no cartão.");
                Assert.IsNotNull(panel.Q("stat_attr_bonus"), "…e o '(+N)' do status também.");
                Assert.IsNotNull(panel.Q("levelup_change_summary_saved"));
                modal.Close();
            }
            finally
            {
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        // ───────────────────────── rádio (t511u) ─────────────────────────

        [Test]
        public void MenuOpenState_Rule_AnyMenuOrModalOrBigMapCounts_CombatHudDoesNot()
        {
            Assert.IsFalse(MenuOpenState.Evaluate(ExclusivePanelId.None, false, false));
            Assert.IsFalse(MenuOpenState.Evaluate(ExclusivePanelId.FFXICombatHUD, false, false));
            foreach (ExclusivePanelId id in System.Enum.GetValues(typeof(ExclusivePanelId)))
            {
                if (id == ExclusivePanelId.None || id == ExclusivePanelId.FFXICombatHUD) continue;
                Assert.IsTrue(MenuOpenState.Evaluate(id, false, false), id + " é um menu em tela cheia.");
            }
            Assert.IsTrue(MenuOpenState.Evaluate(ExclusivePanelId.None, true, false));
            Assert.IsTrue(MenuOpenState.Evaluate(ExclusivePanelId.None, false, true));
        }

        [Test]
        public void Radio_HidesWhileAnyMenuIsOpen_AndRestoresOnClose()
        {
            var holder = new GameObject("RadioMenuFadeHolder");
            try
            {
                MenuOpenState.ResetForTests();
                var audio = holder.AddComponent<GameAudioManager>();
                var radio = BgmMusicPlayerOverlay.Ensure(audio);
                radio.TickMenuFade(-1f);
                Assert.AreEqual(1f, radio.MenuFadeAlpha, 0.001f);
                Assert.IsFalse(radio.IsHiddenForMenu);

                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);
                modal.Open(CharacterModalTab.SkillTree);
                Assert.IsTrue(MenuOpenState.IsAnyFullMenuOpen, "Menu de habilidades (LEARN) aberto = menu aberto.");
                radio.TickMenuFade(-1f);
                Assert.IsTrue(radio.IsHiddenForMenu, "Com o menu aberto o rádio some.");

                // fade gradual restaura ao fechar
                modal.Close();
                Assert.IsFalse(MenuOpenState.IsAnyFullMenuOpen);
                radio.TickMenuFade(0.05f);
                Assert.Greater(radio.MenuFadeAlpha, 0f);
                Assert.Less(radio.MenuFadeAlpha, 1f);
                radio.TickMenuFade(1f);
                Assert.AreEqual(1f, radio.MenuFadeAlpha, 0.001f);

                // mapa grande e modal de cena também escondem
                MenuOpenState.BigMapOpen = true;
                radio.TickMenuFade(-1f);
                Assert.IsTrue(radio.IsHiddenForMenu);
                MenuOpenState.BigMapOpen = false;
                PlanetDiscover.Presentation.Input.UIInputBlocker.OpenModal("radio_test_modal");
                radio.TickMenuFade(-1f);
                Assert.IsTrue(radio.IsHiddenForMenu);
                PlanetDiscover.Presentation.Input.UIInputBlocker.CloseModal("radio_test_modal");
                radio.TickMenuFade(-1f);
                Assert.IsFalse(radio.IsHiddenForMenu);
            }
            finally
            {
                MenuOpenState.ResetForTests();
                Object.DestroyImmediate(holder);
                HudSafeArea.ResetForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
        }

        [Test]
        public void Radio_TrackNames_AreFullyTranslated_NoHalfTranslatedCatedralDoEmpty()
        {
            var prev = GameSettingsManager.CurrentLanguage;
            try
            {
                GameSettingsManager.SetLanguage(GameLanguage.BR);
                Assert.AreEqual("Catedral do Vazio", BgmMusicPlayerOverlay.LocalizeRadioText("Catedral do Vazio"));
                GameSettingsManager.SetLanguage(GameLanguage.EN);
                Assert.AreEqual("Cathedral of the Void", BgmMusicPlayerOverlay.LocalizeRadioText("Catedral do Vazio"));
                Assert.AreEqual("Gothic Sanctuary I", BgmMusicPlayerOverlay.LocalizeRadioText("Santuário Gótico I"));
                Assert.AreEqual("Throne of the Colossus", BgmMusicPlayerOverlay.LocalizeRadioText("Throne of the Colossus"));
                StringAssert.DoesNotContain("Empty", EnglishTextCatalog.Translate("Catedral do Vazio"));
            }
            finally { GameSettingsManager.SetLanguage(prev); }
        }
    }
}
