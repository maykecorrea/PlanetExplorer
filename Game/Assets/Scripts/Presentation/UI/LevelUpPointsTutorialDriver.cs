using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Gatilho do guia de pontos: vive sozinho (criado após o carregamento da 1ª cena, sem tocar em cenas/prefabs), escuta
    /// <see cref="ExperienceSystem.OnUnitLeveledUp"/> e abre o <see cref="LevelUpPointsTutorial"/> obrigatório na 1ª vez que um herói do jogador
    /// chega ao nível 2. Saves que já passaram do nível 2 sem concluir o guia também o disparam mesmo sem pontos soltos.
    /// Nunca abre durante combate (hero em postura de luta), com outro painel aberto ou com outro tutorial na tela: fica pendente
    /// e abre assim que ficar tranquilo por <see cref="LevelUpPointsTutorialRules.CalmSecondsRequired"/>.
    /// </summary>
    public sealed class LevelUpPointsTutorialDriver : MonoBehaviour
    {
        public const string ObjectName = "LevelUpPointsTutorialDriver";
        private const float PollSeconds = 0.5f;
        private const float SavePollSeconds = 2.0f;

        private static LevelUpPointsTutorialDriver _instance;

        /// <summary>Outros sistemas (ex.: tutorial do chat, IA de parceiros, cutscene) podem devolver true para adiar o guia.</summary>
        public static Func<bool> ExternalBusyProbe = () =>
            GlobalChatTutorial.AnyOpen || PlanetDiscover.Presentation.Party.PartnerAiTutorialOverlay.AnyOpen; // adia enquanto outro tutorial está aberto

        private LevelUpPointsTutorial _tutorial;
        private SplitCharacterModalPanel _modal;
        private UIThemeAndPanelManager _theme;
        private GameplayTutorialOverlay _gameplayTutorial;

        private bool _pending;
        private bool _pendingIsReplay;
        private int _pendingLevel = 2;
        private float _lastBusyTime;
        private float _pendingSince;
        private float _nextPoll;
        private float _nextSavePoll;
        private float _nextRefind;

        public bool IsPending => _pending;
        public bool IsTutorialOpen => _tutorial != null && _tutorial.IsOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<LevelUpPointsTutorialDriver>();
        }

        /// <summary>Reabre o guia pelo menu de Configurações ("Rever guia de pontos"), mesmo que já tenha sido visto (não obrigatório).</summary>
        public static void RequestReplay()
        {
            if (_instance == null) Boot();
            if (_instance == null) return;
            _instance._pending = true;
            _instance._pendingIsReplay = true;
            _instance._pendingLevel = Mathf.Max(LevelUpPointsTutorialRules.MinLevel, _instance.ResolveLeaderLevel());
            _instance._pendingSince = Time.unscaledTime;
        }

        private void OnEnable() => ExperienceSystem.OnUnitLeveledUp += HandleLevelUp;

        private void OnDisable()
        {
            ExperienceSystem.OnUnitLeveledUp -= HandleLevelUp;
            _tutorial?.Close();
            LevelUpPointsTutorial.CancelGuard = false;
        }

        private void OnDestroy()
        {
            _tutorial?.Close();
        }

        private void HandleLevelUp(CombatUnitState unit, int levelsGained)
        {
            if (unit == null) return;
            if (!LevelUpPointsTutorialRules.ShouldQueueOnLevelUp(LevelUpPointsTutorialRules.Seen, unit.IsPlayerTeam, unit.Level, levelsGained))
                return;
            QueueFirstTime(unit.Level);
        }

        private void QueueFirstTime(int level)
        {
            if (_pending) return;
            _pending = true;
            _pendingIsReplay = false;
            _pendingLevel = Mathf.Max(LevelUpPointsTutorialRules.MinLevel, level);
            _pendingSince = Time.unscaledTime;
        }

        private void Update()
        {
            if (_tutorial != null && _tutorial.IsOpen)
            {
                _tutorial.Tick(Time.unscaledDeltaTime, AllowKeys());
                return;
            }
            LevelUpPointsTutorial.CancelGuard = false;

            if (!_pending && LevelUpPointsTutorialRules.Seen) return; // nada a fazer: custo ~zero depois da 1ª vez

            float now = Time.unscaledTime;
            if (now < _nextPoll) return;
            _nextPoll = now + PollSeconds;

            // Save antigo: já passou do nível 2 e nunca viu o guia → pendente mesmo se Auto Level Up já gastou os pontos.
            if (!_pending && now >= _nextSavePoll)
            {
                _nextSavePoll = now + SavePollSeconds;
                var leader = ResolveLeader();
                if (leader != null && LevelUpPointsTutorialRules.ShouldQueueFromSave(LevelUpPointsTutorialRules.Seen, leader.Level, leader.UnspentAttributePoints))
                    QueueFirstTime(leader.Level);
            }

            if (_pending) TryOpen(now);
        }

        private bool AllowKeys()
        {
            var panel = _theme != null && _theme.Root != null ? _theme.Root.panel : null;
            var focused = panel != null && panel.focusController != null ? panel.focusController.focusedElement : null;
            return !(focused is TextField);
        }

        private void TryOpen(float now)
        {
            RefindSceneObjects(now);

            var heroes = FindObjectsByType<HeroAnimationController>(FindObjectsSortMode.None);
            bool combat = false;
            for (int i = 0; i < heroes.Length; i++)
                if (heroes[i] != null && heroes[i].IsInCombatStance) { combat = true; break; }
            if (!combat && ExternalBusyProbe != null)
            {
                try { combat = ExternalBusyProbe(); } catch { combat = false; }
            }
            if (combat) _lastBusyTime = now;

            float calmFrom = Mathf.Max(_lastBusyTime, _pendingSince);
            var ctx = new LevelUpTutorialOpenContext
            {
                HasGameplayHero = heroes.Length > 0,
                HasSheetAndRoot = _modal != null && _theme != null && _theme.Root != null,
                CombatBusy = combat,
                CalmSeconds = now - calmFrom,
                OtherPanelOpen = (_theme != null && _theme.ActivePanel != ExclusivePanelId.None)
                    || IsAnyKoorShopOpen(),
                OtherTutorialOpen = (_gameplayTutorial != null && _gameplayTutorial.IsVisible)
                    || PlanetDiscover.Presentation.Party.PartnerAiTutorialOverlay.AnyOpen,
                FrontendBlocking = _theme != null && _theme.IsBlockingFrontendScreenOpen
            };
            if (!LevelUpPointsTutorialRules.CanOpenNow(ctx)) return;

            if (_tutorial == null) _tutorial = new LevelUpPointsTutorial(_theme, _modal, OnTutorialClosed);
            bool isReplay = _pendingIsReplay;
            _pending = false;
            _pendingIsReplay = false;
            _tutorial.Open(_pendingLevel, isMandatory: !isReplay);
        }

        private static bool IsAnyKoorShopOpen()
        {
            var shops = FindObjectsByType<KoorDwarfShopPanel>(FindObjectsSortMode.None);
            for (int i = 0; i < shops.Length; i++)
                if (shops[i] != null && shops[i].IsOpen) return true;
            return false;
        }

        private void OnTutorialClosed()
        {
            _nextPoll = Time.unscaledTime + PollSeconds;
        }

        private void RefindSceneObjects(float now)
        {
            if (now < _nextRefind && _modal != null && _theme != null) return;
            _nextRefind = now + 2f;
            if (_modal == null) _modal = FindFirstObjectByType<SplitCharacterModalPanel>();
            if (_theme == null)
            {
                _theme = _modal != null ? _modal.GetComponent<UIThemeAndPanelManager>() : null;
                if (_theme == null) _theme = FindFirstObjectByType<UIThemeAndPanelManager>();
            }
            if (_gameplayTutorial == null) _gameplayTutorial = FindFirstObjectByType<GameplayTutorialOverlay>();
            // Se a cena trocou, o guia antigo aponta para UI destruída: recria sob demanda.
            if (_tutorial != null && !_tutorial.IsOpen && (_theme == null || _theme.Root == null)) _tutorial = null;
        }

        private GameSession ResolveSession()
        {
            var boot = FindFirstObjectByType<GameBootstrapController>();
            if (boot != null && boot.Session != null) return boot.Session;
            var kd = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (kd != null && kd.Session != null) return kd.Session;
            return KharDunSceneRuntimeController.SharedPhase1Session;
        }

        private CombatUnitState ResolveLeader()
        {
            var s = ResolveSession();
            return s != null && s.PlayerSquad != null && s.PlayerSquad.Count > 0 ? s.PlayerSquad[0] : null;
        }

        private int ResolveLeaderLevel()
        {
            var u = ResolveLeader();
            return u != null ? u.Level : LevelUpPointsTutorialRules.MinLevel;
        }
    }
}
