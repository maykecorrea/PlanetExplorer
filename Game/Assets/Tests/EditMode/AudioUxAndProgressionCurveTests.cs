using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    public class AudioUxAndProgressionCurveTests
    {
        [Test]
        public void GameAudioManager_SynthesizesAll6BgmAnd14SfxClips_AndSyncsVolumes()
        {
            var go = new GameObject("TestAudioMgr");
            var mgr = go.AddComponent<GameAudioManager>();
            try
            {
                mgr.EnsureInitialized();
                Assert.IsTrue(mgr.IsInitialized);

                foreach (GameBgmTrack track in Enum.GetValues(typeof(GameBgmTrack)))
                {
                    if (track == GameBgmTrack.None) continue;
                    var clip = mgr.GetOrCreateBgmClip(track);
                    Assert.IsNotNull(clip, $"BGM ausente para {track}");
                    Assert.Greater(clip.length, 1f);
                }

                foreach (GameSfxKind sfx in Enum.GetValues(typeof(GameSfxKind)))
                {
                    var clip = mgr.GetOrCreateSfxClip(sfx);
                    Assert.IsNotNull(clip, $"SFX ausente para {sfx}");
                    Assert.Greater(clip.samples, 100);
                }

                mgr.PlayBgm(GameBgmTrack.DarkCavernAbyss, immediate: true);
                Assert.AreEqual(GameBgmTrack.DarkCavernAbyss, mgr.CurrentBgm);
                mgr.PlaySfx(GameSfxKind.BlacksmithForgeHit);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GameAudioManager_EnsuresSingleActiveAudioListener_AndAllScreenBgmPathsAreDefaultActive()
        {
            float prevMusic = GameSettingsManager.MusicVolume;
            float prevSfx = GameSettingsManager.SfxVolume;
            float prevVoice = GameSettingsManager.VoiceVolume;
            var camGo = new GameObject("TestBgmCamera");
            var extraGo = new GameObject("TestDuplicateListener");
            var mgrGo = new GameObject("TestGlobalBgmMgr");
            try
            {
                // Remove quaisquer AudioListeners pré-existentes no teste para validar autocriação
                var existing = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < existing.Length; i++)
                    if (existing[i] != null) existing[i].enabled = false;

                var cam = camGo.AddComponent<Camera>();
                var listener = GameAudioManager.EnsureAudioListener(cam);
                Assert.IsNotNull(listener, "EnsureAudioListener precisa garantir 1 AudioListener ativo na câmera.");
                Assert.IsTrue(listener.enabled);

                // Se houver duplicata, mantém exatamente 1 ativo
                var dup = extraGo.AddComponent<AudioListener>();
                dup.enabled = true;
                var kept = GameAudioManager.EnsureAudioListener(cam);
                Assert.IsNotNull(kept);
                var allAfter = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int enabledCount = 0;
                for (int i = 0; i < allAfter.Length; i++)
                    if (allAfter[i] != null && allAfter[i].enabled) enabledCount++;
                Assert.AreEqual(1, enabledCount, "Deve existir exatamente 1 AudioListener ativo na cena.");

                // Caminhos de todas as telas com música (Prólogo é somente vídeo, sem BGM)
                Assert.AreEqual("Audio/BGM/bgm_mainmenu", GameAudioManager.GetBgmResourcePath(GameBgmTrack.MainMenu));
                Assert.AreEqual("Audio/BGM/bgm_khardundesert", GameAudioManager.GetBgmResourcePath(GameBgmTrack.KharDunDesert));
                Assert.AreEqual("Audio/BGM/bgm_darkcavernabyss", GameAudioManager.GetBgmResourcePath(GameBgmTrack.DarkCavernAbyss));
                Assert.AreEqual("Audio/BGM/bgm_tacticalcombat", GameAudioManager.GetBgmResourcePath(GameBgmTrack.TacticalCombat));
                Assert.AreEqual("Audio/BGM/bgm_bossbattle", GameAudioManager.GetBgmResourcePath(GameBgmTrack.BossBattle));
                Assert.AreEqual("Audio/BGM/bgm_mothership", GameAudioManager.GetBgmResourcePath(GameBgmTrack.MotherShip));
                Assert.AreEqual("Audio/BGM/bgm_cosmicstarmap", GameAudioManager.GetBgmResourcePath(GameBgmTrack.CosmicStarMap));
                Assert.AreEqual("Audio/BGM/bgm_terranovabase", GameAudioManager.GetBgmResourcePath(GameBgmTrack.TerraNovaBase));

                // Default ativo (ResetToDefaults mantém MusicVolume = 0.80f e AudioListener.volume = 1f)
                GameSettingsManager.ResetToDefaults();
                Assert.GreaterOrEqual(GameSettingsManager.MusicVolume, 0.75f, "Música deve vir ativa por padrão.");
                Assert.AreEqual(1f, AudioListener.volume, 0.001f, "AudioListener.volume não deve aplicar atenuação quadrática.");

                var mgr = mgrGo.AddComponent<GameAudioManager>();
                mgr.EnsureInitialized();
                mgr.PlayBgm(GameBgmTrack.MainMenu, immediate: true);
                Assert.IsNotNull(mgr.ActiveBgmSource);
                Assert.AreEqual(GameSettingsManager.MusicVolume, mgr.ActiveBgmSource.volume, 0.001f);

                // Sem atenuação dupla ao baixar volume para 50%
                GameSettingsManager.SetMusicVolume(0.50f);
                GameSettingsManager.SetSfxVolume(0.50f);
                GameSettingsManager.SetVoiceVolume(0.50f);
                Assert.AreEqual(1f, AudioListener.volume, 0.001f);
                Assert.AreEqual(0.50f, mgr.ActiveBgmSource.volume, 0.001f);

                // Tudo em 0 silencia o Listener
                GameSettingsManager.SetMusicVolume(0f);
                GameSettingsManager.SetSfxVolume(0f);
                GameSettingsManager.SetVoiceVolume(0f);
                Assert.AreEqual(0f, AudioListener.volume, 0.001f);
            }
            finally
            {
                GameSettingsManager.SetMusicVolume(prevMusic);
                GameSettingsManager.SetSfxVolume(prevSfx);
                GameSettingsManager.SetVoiceVolume(prevVoice);
                UnityEngine.Object.DestroyImmediate(mgrGo);
                UnityEngine.Object.DestroyImmediate(extraGo);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void GameAudioManager_PlayerCanOverrideBgmAnytime_AndReturnToAutoEnvironmentMode_WithOverlaySync()
        {
            var go = new GameObject("TestMusicPlayerHost");
            try
            {
                var mgr = go.AddComponent<GameAudioManager>();
                mgr.EnsureInitialized();
                var overlay = BgmMusicPlayerOverlay.Ensure(mgr);
                Assert.IsNotNull(overlay);

                var playlist = mgr.GetAvailablePlaylist();
                Assert.GreaterOrEqual(playlist.Count, 45, "Rádio Cósmica precisa listar as 18 trilhas padrão oficiais (OGG) + 27 trilhas extras (MP4).");
                Assert.GreaterOrEqual(mgr.GetAvailablePlaylist(BgmRadioCategory.Combat).Count, 12, "Estação Combate deve listar as trilhas padrão de combate/chefe/espacial + extras.");
                Assert.GreaterOrEqual(mgr.GetAvailablePlaylist(BgmRadioCategory.Dark).Count, 8, "Estação Caverna deve listar dungeon/Ferrum/Nó-Zero + caverna1/DARK/DARK2/gothic/gothic2.");

                // Cada ambiente oficial possui arquivo de áudio real em Resources/Audio/BGM/*.ogg
                foreach (GameBgmTrack zone in Enum.GetValues(typeof(GameBgmTrack)))
                {
                    if (zone == GameBgmTrack.None) continue;
                    Assert.IsTrue(GameAudioManager.HasOfficialAudioAsset(zone),
                        $"Ambiente {zone} deve carregar um AudioClip oficial (.ogg) em Resources/Audio/BGM.");
                }

                // 1. Modo ambiente automático (default)
                mgr.PlayBgm(GameBgmTrack.KharDunDesert, immediate: true);
                Assert.IsFalse(mgr.IsManualTrackOverrideActive);
                Assert.AreEqual(GameBgmTrack.KharDunDesert, mgr.CurrentBgm);
                Assert.AreEqual(GameAudioManager.GetTrackTitle(GameBgmTrack.KharDunDesert), overlay.DisplayedTitle);
                Assert.IsTrue(overlay.IsExpanded, "Ao iniciar nova faixa, o card Tocando Agora deve abrir automaticamente.");

                // 2. Jogador troca manualmente de música (a qualquer momento) — BossBattle sorteia entre as 2 versões oficiais
                mgr.SelectPlayerTrack(GameBgmTrack.BossBattle);
                Assert.IsTrue(mgr.IsManualTrackOverrideActive);
                Assert.AreEqual(GameBgmTrack.BossBattle, mgr.CurrentBgm);
                Assert.IsTrue(
                    overlay.DisplayedTitle == "Fúria do Colosso I" || overlay.DisplayedTitle == "Fúria do Colosso II",
                    $"Título de BossBattle deve ser uma das 2 versões oficiais (atual: '{overlay.DisplayedTitle}').");

                // 3. Mudar de ambiente NÃO sobrescreve a música escolhida pelo jogador, mas guarda a zona atual
                mgr.PlayBgm(GameBgmTrack.MotherShip, immediate: true);
                Assert.AreEqual(GameBgmTrack.BossBattle, mgr.CurrentBgm, "Override manual deve ser mantido ao trocar de zona.");
                Assert.AreEqual(GameBgmTrack.MotherShip, mgr.RequestedZoneTrack);

                // 4. Next / Previous percorrem a playlist e Shuffle alterna limpo
                string beforeNext = mgr.CurrentEntryId;
                mgr.NextPlayerTrack();
                Assert.AreNotEqual(beforeNext, mgr.CurrentEntryId);
                mgr.PreviousPlayerTrack();
                Assert.AreEqual(beforeNext, mgr.CurrentEntryId);
                mgr.ToggleShuffle();
                Assert.IsTrue(mgr.IsShuffleEnabled);
                mgr.ToggleShuffle();
                Assert.IsFalse(mgr.IsShuffleEnabled);

                // 5. Voltar para AUTO retorna imediatamente à música do ambiente atual (MotherShip)
                mgr.SetAutoEnvironmentMode();
                Assert.IsFalse(mgr.IsManualTrackOverrideActive);
                Assert.AreEqual(GameBgmTrack.MotherShip, mgr.CurrentBgm);

                // 6. Toggle da gaveta e filtro de estação no overlay + 11 artes Flow da Rádio em Resources/Textures/UI/Radio/
                string[] radioArts =
                {
                    "radio_card_frame", "radio_album_frame", "radio_pill_frame", "radio_drawer_frame",
                    "radio_icon_prev", "radio_icon_play", "radio_icon_pause", "radio_icon_next",
                    "radio_icon_auto", "radio_icon_shuffle", "radio_icon_list"
                };
                for (int i = 0; i < radioArts.Length; i++)
                    Assert.IsNotNull(BgmMusicPlayerOverlay.LoadRadioArt(radioArts[i]), $"Arte Flow da Rádio ausente: {radioArts[i]}");

                overlay.TogglePlaylistDrawer();
                Assert.IsTrue(overlay.IsPlaylistOpen);
                overlay.SelectStationCategory(BgmRadioCategory.Combat);
                Assert.AreEqual(BgmRadioCategory.Combat, overlay.SelectedCategory);
                overlay.CollapseToPill();
                Assert.IsFalse(overlay.IsExpanded);
                Assert.IsFalse(overlay.IsPlaylistOpen);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GameAudioManager_All18DefaultOggTracksExist_AndMultiVersionPoolsRandomizeWithoutRepeating()
        {
            string[] expectedStems =
            {
                "bgm_login_v1", "bgm_mainmenu", "bgm_khardun", "bgm_tension_dungeon_v3",
                "bgm_mothership", "bgm_ground_hangar_v2", "bgm_tactical_combat",
                "bgm_boss_battle_v1", "bgm_boss_battle_v3",
                "bgm_space_exploration_v1", "bgm_space_exploration_v2", "bgm_space_exploration_v3",
                "bgm_space_combat_v4", "bgm_space_combat_v5",
                "bgm_vaelmora", "bgm_ferrum_ix", "bgm_miragem_vidro", "bgm_no_zero"
            };
            for (int i = 0; i < expectedStems.Length; i++)
            {
                var clip = Resources.Load<AudioClip>("Audio/BGM/" + expectedStems[i]);
                Assert.IsNotNull(clip, $"Trilha padrão oficial ausente em Resources/Audio/BGM: {expectedStems[i]}.ogg");
            }

            // Verifica mapeamento dos pools multi-versão
            Assert.AreEqual(2, GameAudioManager.GetZonePoolStems(GameBgmTrack.BossBattle).Length);
            Assert.AreEqual(3, GameAudioManager.GetZonePoolStems(GameBgmTrack.CosmicStarMap).Length);
            Assert.AreEqual(2, GameAudioManager.GetZonePoolStems(GameBgmTrack.SpaceCombat).Length);

            var go = new GameObject("TestShuffleBagHost");
            try
            {
                var mgr = go.AddComponent<GameAudioManager>();
                mgr.EnsureInitialized();

                // Verifica que os 3 contextos multi-versão percorrem TODAS as versões e NUNCA repetem duas vezes seguidas
                GameBgmTrack[] multiZones = { GameBgmTrack.BossBattle, GameBgmTrack.CosmicStarMap, GameBgmTrack.SpaceCombat };
                for (int z = 0; z < multiZones.Length; z++)
                {
                    var zone = multiZones[z];
                    var pool = GameAudioManager.GetZonePoolStems(zone);
                    var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    mgr.PlayBgm(zone, immediate: true);
                    string prevStem = mgr.CurrentFileStem;
                    Assert.IsFalse(string.IsNullOrEmpty(prevStem));
                    seen.Add(prevStem);

                    for (int step = 0; step < pool.Length * 3; step++)
                    {
                        Assert.IsTrue(mgr.TryAdvanceZonePoolTrack(zone), $"TryAdvanceZonePoolTrack deve avançar no pool de {zone}.");
                        string nextStem = mgr.CurrentFileStem;
                        Assert.AreNotEqual(prevStem, nextStem, $"Shuffle-Bag de {zone} não pode repetir a mesma versão consecutivamente ({nextStem}).");
                        seen.Add(nextStem);
                        prevStem = nextStem;
                    }

                    Assert.AreEqual(pool.Length, seen.Count, $"Shuffle-Bag de {zone} precisa tocar TODAS as {pool.Length} versões disponíveis.");
                }

                // Verifica roteamento de planetas em GameBootstrapController
                Assert.AreEqual(GameBgmTrack.FerrumIX, GameBootstrapController.ResolvePlanetSurfaceBgmTrack("planet_ferrum"));
                Assert.AreEqual(GameBgmTrack.MiragemDeVidro, GameBootstrapController.ResolvePlanetSurfaceBgmTrack("planet_duna"));
                Assert.AreEqual(GameBgmTrack.MiragemDeVidro, GameBootstrapController.ResolvePlanetSurfaceBgmTrack("planet_miragem_vidro"));
                Assert.AreEqual(GameBgmTrack.NoZero, GameBootstrapController.ResolvePlanetSurfaceBgmTrack("planet_no_zero"));
                Assert.AreEqual(GameBgmTrack.VaelMora, GameBootstrapController.ResolvePlanetSurfaceBgmTrack("planet_vaelmora"));
                Assert.AreEqual(GameBgmTrack.KharDunDesert, GameBootstrapController.ResolvePlanetSurfaceBgmTrack("planet_khardun"));
                Assert.AreEqual(GameBgmTrack.TerraNovaBase, GameBootstrapController.ResolvePlanetSurfaceBgmTrack("planet_terra_verde"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ProgressionBalanceCurve_IsStrictlyMonotonicFromLv1ToLv100_AndTiersAlign()
        {
            int prevXp = 0;
            int prevHp = 0;
            for (int lv = 1; lv <= 100; lv++)
            {
                int xp = ProgressionBalanceCurve.XpRequiredForLevel(lv);
                Assert.Greater(xp, prevXp, $"XP deve crescer estritamente no nível {lv}");
                prevXp = xp;

                var normal = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, isBoss: false, isElite: false);
                var elite = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, isBoss: false, isElite: true);
                var boss = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, isBoss: true, isElite: false);

                Assert.Greater(normal.MaxHp, prevHp);
                prevHp = normal.MaxHp;
                Assert.Greater(elite.MaxHp, normal.MaxHp);
                Assert.Greater(boss.MaxHp, elite.MaxHp);
                Assert.Greater(boss.SovereignsReward, normal.SovereignsReward);
                Assert.GreaterOrEqual(ProgressionBalanceCurve.EvaluateBalancedSkillMpCost(5, lv),
                    ProgressionBalanceCurve.EvaluateBalancedSkillMpCost(1, lv));
            }

            Assert.AreEqual(1, ProgressionBalanceCurve.GetRecommendedGearTierForLevel(10));
            Assert.AreEqual(3, ProgressionBalanceCurve.GetRecommendedGearTierForLevel(45));
            Assert.AreEqual(6, ProgressionBalanceCurve.GetRecommendedGearTierForLevel(95));
        }

        [Test]
        public void CombatTargetHeaderHud_DisplaysSquareDebuffBadges_AndLoadsAll18DeliveredSigils()
        {
            foreach (var st in AetherStatusVfx3DController.All18DebuffTypes)
            {
                var tex = CombatTargetHeaderHud.LoadDebuffSigilTexture(st);
                Assert.IsNotNull(tex, $"Sigilo 2D ausente em Resources/Textures/VFX/Debuffs/ para {st}");
            }

            var canvasGo = new GameObject("TestDebuffBadgesCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var targetHud = canvasGo.AddComponent<CombatTargetHeaderHud>();
                targetHud.Initialize(canvasGo.transform, null);

                var arena = new RealTimeTacticalCombatEngine(new System.Random(22));
                var hero = new FFXICombatant { UnitId = "p1", Name = "Kael", IsPlayerTeam = true, MaxHp = 2000, CurrentHp = 2000, EngagedTargetId = "e1" };
                var enemy = new FFXICombatant { UnitId = "e1", Name = "Colosso", IsPlayerTeam = false, Level = 50, MaxHp = 15000, CurrentHp = 14000 };
                enemy.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 6f });
                enemy.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 4f });
                enemy.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Stop, RemainingSeconds = 3f });
                arena.AddCombatant(hero);
                arena.AddCombatant(enemy);

                targetHud.RefreshForArena(arena, "p1");
                Assert.AreEqual(3, targetHud.ActiveDebuffBadgeCount, "Deve exibir os 3 quadradinhos de debuff abaixo da vida do monstro.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
