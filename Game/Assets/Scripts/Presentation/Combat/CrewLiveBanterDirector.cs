using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Eventos de combate e exploração que disparam banter vivo não-bloqueante da tripulação.
    /// </summary>
    public enum CrewLiveBanterEvent
    {
        CombatStart = 0,
        BrutalHordeStart = 1,
        PotionUsed = 2,
        CritHit = 3,
        LowHp = 4,
        Victory = 5,
        Exploration = 6
    }

    /// <summary>
    /// Resultado estruturado de um banter selecionado e formatado para exibição discreta em toast/HUD.
    /// </summary>
    public sealed class CrewLiveBanterLineResult
    {
        public string BanterId;
        public string Title;
        public CrewBanterCategory Category;
        public string Speaker;
        public string Text;
        public string FormattedLine;
        public float DurationSeconds;
        public bool UsedProtagonistFallback;
    }

    /// <summary>
    /// Diretor de banter vivo da tripulação em tempo real (não-bloqueante):
    /// - Seleciona trocas oficiais de <see cref="CrewDialogueAndBanterCatalog"/> filtrando apenas heróis
    ///   efetivamente recrutados em <see cref="GameSession.MainStory"/> (com fallback seguro para o protagonista).
    /// - Substitui <c>[Portador]</c> / <c>[Nome]</c> pelo nome real do portador ativo
    ///   (Protagonista customizado ou Angelica Solis após a troca cosmética do Cap. II).
    /// - Aplica fila anti-repetição por categoria + cooldown por categoria e espaçamento global mínimo
    ///   (evitando spam em acertos críticos consecutivos).
    /// - Exibe feedback discreto via <see cref="IWorldCombatHost.ShowCombatToast"/> sem pausar gameplay.
    /// </summary>
    public sealed class CrewLiveBanterDirector
    {
        public const float LowHpThresholdRatio = 0.35f;
        public const float DefaultGlobalMinGapSeconds = 4.5f;
        public const int DefaultAntiRepeatHistorySize = 6;
        public const int MaxCombinedToastChars = 148;

        private sealed class CategoryState
        {
            public float LastTriggerTime = -9999f;
            public readonly Queue<string> RecentOrder = new Queue<string>();
            public readonly HashSet<string> RecentSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly CrewLiveBanterDirector SharedInstance = new CrewLiveBanterDirector();

        private readonly Dictionary<CrewBanterCategory, CategoryState> _categoryStates =
            new Dictionary<CrewBanterCategory, CategoryState>();
        private readonly Dictionary<CrewBanterCategory, float> _cooldownOverrides =
            new Dictionary<CrewBanterCategory, float>();
        private float _lastGlobalTriggerTime = -9999f;
        private int _sequenceSeed = 1;

        /// <summary>Evento opcional disparado sempre que um banter vivo é emitido com sucesso.</summary>
        public static event Action<CrewLiveBanterLineResult> OnBanterDispatched;

        public static CrewLiveBanterDirector Default => SharedInstance;

        public float GlobalMinGapSeconds { get; set; } = DefaultGlobalMinGapSeconds;
        public int AntiRepeatHistorySize { get; set; } = DefaultAntiRepeatHistorySize;

        public static CrewBanterCategory ToCatalogCategory(CrewLiveBanterEvent evt)
        {
            switch (evt)
            {
                case CrewLiveBanterEvent.CombatStart:      return CrewBanterCategory.CombatStart;
                case CrewLiveBanterEvent.BrutalHordeStart: return CrewBanterCategory.BrutalHorde;
                case CrewLiveBanterEvent.PotionUsed:       return CrewBanterCategory.PotionUse;
                case CrewLiveBanterEvent.CritHit:          return CrewBanterCategory.CriticalHit;
                case CrewLiveBanterEvent.LowHp:            return CrewBanterCategory.LowHp;
                case CrewLiveBanterEvent.Victory:          return CrewBanterCategory.Victory;
                case CrewLiveBanterEvent.Exploration:      return CrewBanterCategory.Exploration;
                default:                                   return CrewBanterCategory.CombatStart;
            }
        }

        public static float GetDefaultCooldownSeconds(CrewLiveBanterEvent evt)
        {
            switch (evt)
            {
                case CrewLiveBanterEvent.CombatStart:      return 22f;
                case CrewLiveBanterEvent.BrutalHordeStart: return 20f;
                case CrewLiveBanterEvent.PotionUsed:       return 14f;
                case CrewLiveBanterEvent.CritHit:          return 18f;
                case CrewLiveBanterEvent.LowHp:            return 20f;
                case CrewLiveBanterEvent.Victory:          return 12f;
                case CrewLiveBanterEvent.Exploration:      return 35f;
                default:                                   return 18f;
            }
        }

        public static bool IsLowHp(float currentHp, float maxHp)
        {
            if (maxHp <= 0f || currentHp <= 0f) return false;
            return (currentHp / maxHp) < LowHpThresholdRatio;
        }

        public static string ResolveBearerShortName(GameSession session)
        {
            if (session?.MainStory != null)
            {
                string shortName = session.MainStory.GetBearerShortName();
                if (!string.IsNullOrWhiteSpace(shortName))
                    return shortName.Trim();
            }

            if (session?.PlayerSquad != null && session.PlayerSquad.Count > 0)
            {
                var leader = session.PlayerSquad[0];
                if (leader != null && !string.IsNullOrWhiteSpace(leader.Name))
                    return leader.Name.Trim();
            }

            return "Kael";
        }

        public static HashSet<string> CollectRecruitedLegendaryIds(GameSession session)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = session?.MainStory?.RecruitedLegendaryIds;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(list[i]))
                        result.Add(list[i].Trim());
                }
            }
            return result;
        }

        public static string FormatSpeakerLine(string speaker, string rawText, string bearerShortName)
        {
            string safeBearer = string.IsNullOrWhiteSpace(bearerShortName) ? "Kael" : bearerShortName.Trim();
            string resolvedSpeaker = CrewDialogueAndBanterCatalog.FormatLineForBearer(speaker, safeBearer);
            string resolvedText = CrewDialogueAndBanterCatalog.FormatLineForBearer(rawText, safeBearer);
            if (string.IsNullOrWhiteSpace(resolvedText)) return string.Empty;
            if (string.IsNullOrWhiteSpace(resolvedSpeaker)) return resolvedText;
            return $"{resolvedSpeaker}: {resolvedText}";
        }

        public static CrewBanterExchange BuildProtagonistFallback(CrewLiveBanterEvent evt)
        {
            switch (evt)
            {
                case CrewLiveBanterEvent.CombatStart:
                    return new CrewBanterExchange
                    {
                        BanterId = "b_fallback_cs",
                        Category = CrewBanterCategory.CombatStart,
                        Title = "Pronto Para o Combate",
                        RequiredLegendaryIds = Array.Empty<string>(),
                        Lines = new List<CrewDialogueLine>
                        {
                            new CrewDialogueLine("[Portador]", "Guarda alta. Hora de encerrar isso rápido.")
                        }
                    };
                case CrewLiveBanterEvent.BrutalHordeStart:
                    return new CrewBanterExchange
                    {
                        BanterId = "b_fallback_bh",
                        Category = CrewBanterCategory.BrutalHorde,
                        Title = "Juramento de Compaixão",
                        RequiredLegendaryIds = Array.Empty<string>(),
                        Lines = new List<CrewDialogueLine>
                        {
                            new CrewDialogueLine("[Portador]", "Podem vir todos de uma vez! Ninguém fica para trás hoje.")
                        }
                    };
                case CrewLiveBanterEvent.PotionUsed:
                    return new CrewBanterExchange
                    {
                        BanterId = "b_fallback_pt",
                        Category = CrewBanterCategory.PotionUse,
                        Title = "Pulso de Éter",
                        RequiredLegendaryIds = Array.Empty<string>(),
                        Lines = new List<CrewDialogueLine>
                        {
                            new CrewDialogueLine("[Portador]", "O Éter corre limpo de novo. Agora é a nossa vez.")
                        }
                    };
                case CrewLiveBanterEvent.CritHit:
                    return new CrewBanterExchange
                    {
                        BanterId = "b_fallback_cr",
                        Category = CrewBanterCategory.CriticalHit,
                        Title = "Golpe Preciso",
                        RequiredLegendaryIds = Array.Empty<string>(),
                        Lines = new List<CrewDialogueLine>
                        {
                            new CrewDialogueLine("[Portador]", "Abertura limpa! Esse golpe acertou em cheio.")
                        }
                    };
                case CrewLiveBanterEvent.LowHp:
                    return new CrewBanterExchange
                    {
                        BanterId = "b_fallback_lh",
                        Category = CrewBanterCategory.LowHp,
                        Title = "Hora de Recuperar o Fôlego",
                        RequiredLegendaryIds = Array.Empty<string>(),
                        Lines = new List<CrewDialogueLine>
                        {
                            new CrewDialogueLine("[Portador]", "Fôlego no limite — hora de recuar ou usar uma poção!")
                        }
                    };
                case CrewLiveBanterEvent.Victory:
                    return new CrewBanterExchange
                    {
                        BanterId = "b_fallback_vc",
                        Category = CrewBanterCategory.Victory,
                        Title = "Caminho Livre",
                        RequiredLegendaryIds = Array.Empty<string>(),
                        Lines = new List<CrewDialogueLine>
                        {
                            new CrewDialogueLine("[Portador]", "Área limpa. Seguimos em frente.")
                        }
                    };
                default:
                    return new CrewBanterExchange
                    {
                        BanterId = "b_fallback_ex",
                        Category = CrewBanterCategory.Exploration,
                        Title = "Olhos Abertos",
                        RequiredLegendaryIds = Array.Empty<string>(),
                        Lines = new List<CrewDialogueLine>
                        {
                            new CrewDialogueLine("[Portador]", "Nenhum sinal de emboscada por aqui. Vamos avançar com calma.")
                        }
                    };
            }
        }

        /// <summary>
        /// Seleciona um banter elegível do catálogo oficial para o evento informado, filtrando
        /// pelos heróis recrutados e evitando itens presentes em <paramref name="recentlyPlayedIds"/>.
        /// Sempre retorna fallback seguro do protagonista caso nenhum banter de grupo seja elegível.
        /// </summary>
        public static CrewBanterExchange SelectBanter(
            CrewLiveBanterEvent evt,
            ICollection<string> recruitedLegendaryIds,
            ICollection<string> recentlyPlayedIds = null,
            int seed = 0)
        {
            CrewBanterCategory cat = ToCatalogCategory(evt);
            CrewBanterExchange picked = CrewDialogueAndBanterCatalog.PickBanter(
                cat,
                recruitedLegendaryIds,
                recentlyPlayedIds,
                seed);
            if (picked != null && picked.Lines != null && picked.Lines.Count > 0)
                return picked;
            return BuildProtagonistFallback(evt);
        }

        public static CrewLiveBanterLineResult BuildDisplayLine(
            CrewBanterExchange exchange,
            string bearerShortName,
            float durationSeconds = 4.0f)
        {
            if (exchange == null || exchange.Lines == null || exchange.Lines.Count == 0)
                return null;

            string safeBearer = string.IsNullOrWhiteSpace(bearerShortName) ? "Kael" : bearerShortName.Trim();
            var first = exchange.Lines[0];
            string firstSpeaker = CrewDialogueAndBanterCatalog.FormatLineForBearer(first.Speaker, safeBearer);
            string firstText = CrewDialogueAndBanterCatalog.FormatLineForBearer(first.Text, safeBearer);
            string formatted = FormatSpeakerLine(first.Speaker, first.Text, safeBearer);

            if (exchange.Lines.Count > 1)
            {
                var second = exchange.Lines[1];
                string secondFormatted = FormatSpeakerLine(second.Speaker, second.Text, safeBearer);
                if (!string.IsNullOrWhiteSpace(secondFormatted)
                    && formatted.Length + secondFormatted.Length + 3 <= MaxCombinedToastChars)
                {
                    formatted = $"{formatted} | {secondFormatted}";
                    durationSeconds = Math.Max(durationSeconds, 4.6f);
                }
            }

            return new CrewLiveBanterLineResult
            {
                BanterId = exchange.BanterId ?? string.Empty,
                Title = exchange.Title ?? string.Empty,
                Category = exchange.Category,
                Speaker = firstSpeaker,
                Text = firstText,
                FormattedLine = formatted,
                DurationSeconds = durationSeconds,
                UsedProtagonistFallback = (exchange.BanterId ?? string.Empty).StartsWith("b_fallback_", StringComparison.OrdinalIgnoreCase)
            };
        }

        public static void ResetGlobalState()
        {
            SharedInstance.Reset();
        }

        public static CrewLiveBanterLineResult NotifyEvent(
            CrewLiveBanterEvent evt,
            IWorldCombatHost host,
            float? nowSecondsOverride = null,
            int? seedOverride = null)
        {
            if (host == null) return null;
            return NotifyEvent(evt, host.Session, host, nowSecondsOverride, seedOverride);
        }

        public static CrewLiveBanterLineResult NotifyEvent(
            CrewLiveBanterEvent evt,
            GameSession session,
            IWorldCombatHost host = null,
            float? nowSecondsOverride = null,
            int? seedOverride = null)
        {
            Action<string, float> sink = host != null ? (Action<string, float>)host.ShowCombatToast : null;
            return SharedInstance.TryTrigger(evt, session, sink, nowSecondsOverride, seedOverride);
        }

        public void SetCategoryCooldown(CrewLiveBanterEvent evt, float cooldownSeconds)
        {
            _cooldownOverrides[ToCatalogCategory(evt)] = Math.Max(0f, cooldownSeconds);
        }

        public float GetCooldownSeconds(CrewLiveBanterEvent evt)
        {
            var cat = ToCatalogCategory(evt);
            if (_cooldownOverrides.TryGetValue(cat, out float value))
                return value;
            return GetDefaultCooldownSeconds(evt);
        }

        public void Reset()
        {
            _categoryStates.Clear();
            _lastGlobalTriggerTime = -9999f;
            _sequenceSeed = 1;
        }

        public bool CanTrigger(CrewLiveBanterEvent evt, float nowSeconds)
        {
            if (nowSeconds - _lastGlobalTriggerTime < GlobalMinGapSeconds)
                return false;

            var cat = ToCatalogCategory(evt);
            if (_categoryStates.TryGetValue(cat, out var state))
            {
                if (nowSeconds - state.LastTriggerTime < GetCooldownSeconds(evt))
                    return false;
            }
            return true;
        }

        public CrewLiveBanterLineResult TryTrigger(
            CrewLiveBanterEvent evt,
            IWorldCombatHost host,
            float? nowSecondsOverride = null,
            int? seedOverride = null)
        {
            if (host == null) return null;
            return TryTrigger(evt, host.Session, host.ShowCombatToast, nowSecondsOverride, seedOverride);
        }

        public CrewLiveBanterLineResult TryTrigger(
            CrewLiveBanterEvent evt,
            GameSession session,
            Action<string, float> toastSink = null,
            float? nowSecondsOverride = null,
            int? seedOverride = null)
        {
            float now = nowSecondsOverride ?? ResolveRuntimeClockSeconds();
            if (!CanTrigger(evt, now)) return null;

            var cat = ToCatalogCategory(evt);
            var state = GetOrCreateState(cat);
            var recruited = CollectRecruitedLegendaryIds(session);
            int seed = seedOverride ?? (_sequenceSeed++ * 31 + (int)evt * 17);

            var exchange = SelectBanter(evt, recruited, state.RecentSet, seed);
            if (exchange == null) return null;

            string bearer = ResolveBearerShortName(session);
            var result = BuildDisplayLine(exchange, bearer);
            if (result == null || string.IsNullOrWhiteSpace(result.FormattedLine))
                return null;

            RecordPlayed(state, result.BanterId);
            state.LastTriggerTime = now;
            _lastGlobalTriggerTime = now;

            toastSink?.Invoke(result.FormattedLine, result.DurationSeconds);
            OnBanterDispatched?.Invoke(result);
            return result;
        }

        public CrewLiveBanterLineResult TryTriggerForHeroHp(
            CombatUnitState hero,
            GameSession session,
            IWorldCombatHost host = null,
            float? nowSecondsOverride = null)
        {
            if (hero == null || !IsLowHp(hero.CurrentHp, hero.MaxHp)) return null;
            Action<string, float> sink = host != null ? (Action<string, float>)host.ShowCombatToast : null;
            return TryTrigger(CrewLiveBanterEvent.LowHp, session, sink, nowSecondsOverride);
        }

        private CategoryState GetOrCreateState(CrewBanterCategory cat)
        {
            if (!_categoryStates.TryGetValue(cat, out var state))
            {
                state = new CategoryState();
                _categoryStates[cat] = state;
            }
            return state;
        }

        private void RecordPlayed(CategoryState state, string banterId)
        {
            if (string.IsNullOrWhiteSpace(banterId)) return;
            int maxHistory = Math.Max(1, AntiRepeatHistorySize);
            if (state.RecentSet.Contains(banterId)) return;

            while (state.RecentOrder.Count >= maxHistory)
            {
                string removed = state.RecentOrder.Dequeue();
                state.RecentSet.Remove(removed);
            }
            state.RecentOrder.Enqueue(banterId);
            state.RecentSet.Add(banterId);
        }

        private static float ResolveRuntimeClockSeconds()
        {
            return UnityEngine.Time.unscaledTime;
        }
    }
}
