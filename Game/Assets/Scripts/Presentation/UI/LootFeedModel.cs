using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Presentation.UI
{
    public enum LootFeedEntryKind
    {
        Item = 0,
        Experience = 1,
        Currency = 2
    }

    public static class LootFeedKeys
    {
        public const string Experience = "xp";
        public const string Sovereigns = "sovereigns";
        public const string CrystalDust = "crystal_dust";

        public const string ExperienceIconPath = OrnateUiFrames.ExperienceIconResourcePath;
        public const string SovereignsIconPath = "Textures/UI/panels/loot_screen_04_icon_sovereign_coins";
        public const string CrystalDustIconPath = "Textures/UI/panels/icon_crystal_dust";
    }

    public sealed class LootFeedEntry
    {
        public LootFeedEntryKind Kind;
        public string Key;
        public string DisplayName;
        public float Amount;
        public EquipmentRarityTier Rarity = EquipmentRarityTier.Normal;
        public string IconResourcePath;
        public bool WantsPulse;
        public bool IsFading;
        public float Fade01;
        /// <summary>Progresso do fade-in (0 = invisível, 1 = opaco) ao entrar na lista.</summary>
        public float FadeIn01 = 1f;
        /// <summary>Atraso escalonado (s) para as linhas de um mesmo kill entrarem 1 por 1.</summary>
        public float EnterDelay;

        public bool IsCurrencyLike => Kind != LootFeedEntryKind.Item;

        /// <summary>Opacidade efetiva combinando fade-in na entrada e fade-out na saída.</summary>
        public float EffectiveAlpha
        {
            get
            {
                if (IsFading) return Math.Max(0f, Math.Min(1f, 1f - Fade01));
                return Math.Max(0f, Math.Min(1f, FadeIn01));
            }
        }

        public string FormatAmount()
        {
            if (Kind == LootFeedEntryKind.Item)
            {
                int q = Amount < 1f ? 1 : (int)Math.Round(Amount);
                return "x" + q.ToString();
            }

            string sign = Amount >= 0f ? "+" : "";
            if (Math.Abs(Amount - Math.Round(Amount)) < 0.0005f)
                return sign + Math.Round(Amount).ToString("0");
            return sign + Amount.ToString("0.##");
        }

        /// <summary>Título pequeno acima do valor em linhas de XP/moeda (null para itens, que já mostram o nome).</summary>
        public string RewardTitle()
        {
            if (Kind == LootFeedEntryKind.Experience)
                return PlanetDiscover.Core.LocalizationCatalog.T("EXPERIÊNCIA", "EXPERIENCE");
            if (Kind == LootFeedEntryKind.Currency)
            {
                if (string.Equals(Key, LootFeedKeys.CrystalDust, StringComparison.Ordinal))
                    return PlanetDiscover.Core.LocalizationCatalog.T("PÓ DE CRISTAL", "CRYSTAL DUST");
                return PlanetDiscover.Core.LocalizationCatalog.T("SOBERANOS", "SOVEREIGNS");
            }
            return null;
        }

        /// <summary>Valor exibido: itens "xN"; XP "+80 XP"; moedas "+12 SOB"; pó "+3".</summary>
        public string FormatFeedAmount()
        {
            string a = FormatAmount();
            if (Kind == LootFeedEntryKind.Experience) return a + " XP";
            if (Kind == LootFeedEntryKind.Currency && !string.Equals(Key, LootFeedKeys.CrystalDust, StringComparison.Ordinal))
                return a + " SOB";
            return a;
        }
    }

    /// <summary>
    /// Monta entradas do feed a partir de drops, XP e moedas (sem Unity).
    /// </summary>
    public static class LootFeedFactory
    {
        public static LootFeedEntry FromItem(string itemId, int quantity, EquipmentRarityTier rarity)
        {
            var def = !string.IsNullOrEmpty(itemId) ? ItemCatalog.Get(itemId) : null;
            string name = def != null && !string.IsNullOrWhiteSpace(def.Name) ? def.Name : itemId;
            EquipmentRarityTier tier = rarity;
            if (tier == 0) tier = def != null ? def.RarityTier : EquipmentRarityTier.Normal;
            return new LootFeedEntry
            {
                Kind = LootFeedEntryKind.Item,
                Key = itemId ?? "",
                DisplayName = name ?? "",
                Amount = Math.Max(1, quantity),
                Rarity = tier,
                IconResourcePath = ResolveItemIconPath(itemId, def)
            };
        }

        public static LootFeedEntry FromDrop(RolledDropResult drop)
        {
            if (drop == null) return null;
            return FromItem(drop.ItemId, drop.Quantity, drop.RarityTier);
        }

        public static LootFeedEntry Experience(float amount)
        {
            return new LootFeedEntry
            {
                Kind = LootFeedEntryKind.Experience,
                Key = LootFeedKeys.Experience,
                DisplayName = "XP",
                Amount = amount,
                IconResourcePath = LootFeedKeys.ExperienceIconPath
            };
        }

        public static LootFeedEntry Sovereigns(float amount)
        {
            return new LootFeedEntry
            {
                Kind = LootFeedEntryKind.Currency,
                Key = LootFeedKeys.Sovereigns,
                DisplayName = "SOB",
                Amount = amount,
                IconResourcePath = LootFeedKeys.SovereignsIconPath
            };
        }

        public static LootFeedEntry CrystalDust(float amount)
        {
            return new LootFeedEntry
            {
                Kind = LootFeedEntryKind.Currency,
                Key = LootFeedKeys.CrystalDust,
                DisplayName = "Pó de Cristal",
                Amount = amount,
                IconResourcePath = LootFeedKeys.CrystalDustIconPath
            };
        }

        public static string ResolveItemIconPath(string itemId, ItemDefinition def)
        {
            if (def != null)
            {
                string path = def.GetThumbnailResourcePath();
                if (!string.IsNullOrEmpty(path) && path != ItemDefinition.DefaultWhiteMockPath)
                    return path;
            }
            if (!string.IsNullOrWhiteSpace(itemId))
                return "Textures/UI/Items/" + itemId;
            return ItemDefinition.DefaultWhiteMockPath;
        }

        public static void CollectKillRewards(
            IList<LootFeedEntry> dest,
            IList<RolledDropResult> drops,
            int xp,
            int gold,
            int crystalDust = 0)
        {
            if (dest == null) return;
            dest.Clear();
            if (drops != null)
            {
                for (int i = 0; i < drops.Count; i++)
                {
                    var e = FromDrop(drops[i]);
                    if (e != null) dest.Add(e);
                }
            }
            if (xp != 0) dest.Add(Experience(xp));
            if (gold != 0) dest.Add(Sovereigns(gold));
            if (crystalDust != 0) dest.Add(CrystalDust(crystalDust));
        }

        public static void CollectChestRewards(IList<LootFeedEntry> dest, TreasureChestOpenResult result)
        {
            if (dest == null) return;
            dest.Clear();
            if (result == null) return;
            if (result.DroppedItems != null)
            {
                for (int i = 0; i < result.DroppedItems.Count; i++)
                {
                    var e = FromDrop(result.DroppedItems[i]);
                    if (e != null) dest.Add(e);
                }
            }
            if (result.GoldEarned != 0) dest.Add(Sovereigns(result.GoldEarned));
            if (result.CrystalDustEarned != 0) dest.Add(CrystalDust(result.CrystalDustEarned));
        }
    }

    /// <summary>
    /// Sistema de fila FIFO de kills/saques do feed de loot:
    /// - Todo kill (ou baú) entra na fila sem sobrescrever nem perder o lote atual.
    /// - Cada kill é apresentado 1 por 1 em forma de lista: linhas entram com fade-in escalonado,
    ///   ficam visíveis para leitura (13 s quando não há fila; 2,4 s quando há próximo kill aguardando),
    ///   saem com fade-out em cascata e imediatamente puxam o próximo kill da fila com fade-in.
    /// - Mouse em cima segura tudo (SetHoverHold) sem perder nenhum kill na fila.
    /// - Tempo sempre em unscaled (o chamador passa delta unscaled).
    /// </summary>
    public sealed class LootFeedModel
    {
        public const float HoldSeconds = 13f;
        public const float StaggerSeconds = 0.6f;
        public const float FadeSeconds = 1.6f;
        /// <summary>Duração do fade-in suave de cada linha ao entrar na lista.</summary>
        public const float FadeInSeconds = 0.32f;
        /// <summary>Compasso entre linhas do mesmo kill entrando em cascata.</summary>
        public const float EnterStaggerSeconds = 0.09f;
        /// <summary>Tempo mínimo de leitura do kill atual quando já existe outro kill aguardando na fila.</summary>
        public const float QueuedHoldSeconds = 2.4f;
        /// <summary>Compasso mais ágil de saída quando há próximo kill aguardando na fila.</summary>
        public const float QueuedStaggerSeconds = 0.10f;
        /// <summary>Fade-out suave porém ágil para dar lugar ao próximo kill da fila.</summary>
        public const float QueuedFadeSeconds = 0.38f;
        /// <summary>Ao tirar o mouse de cima, o feed ainda fica pelo menos isto antes de começar a sair.</summary>
        public const float ResumeHoldSeconds = 4f;
        /// <summary>Limite máximo de kills guardados na fila para evitar acúmulo infinito.</summary>
        public const int MaxQueuedBatches = 32;
        private const float TimeEpsilon = 1e-4f;

        public enum Phase
        {
            Idle = 0,
            Holding = 1,
            Dismissing = 2
        }

        private readonly List<LootFeedEntry> _rows = new List<LootFeedEntry>(16);
        private readonly List<LootFeedEntry> _incomingItems = new List<LootFeedEntry>(8);
        private readonly Queue<List<LootFeedEntry>> _pendingBatches = new Queue<List<LootFeedEntry>>(16);
        private float _holdLeft;
        private float _batchElapsed;
        private float _nextFadeOut;
        private Phase _phase;
        private bool _hoverHold;
        private int _batchGeneration;

        public Phase CurrentPhase => _phase;
        public bool HoverHold => _hoverHold;
        public float HoldLeft => _holdLeft;
        /// <summary>Quantos kills/saques estão aguardando na fila para entrar após o atual.</summary>
        public int QueuedCount => _pendingBatches.Count;
        public bool HasQueued => _pendingBatches.Count > 0;
        /// <summary>Incrementa a cada novo kill/lote que entra em exibição (para o overlay reconciliar mesmo se o nº de linhas for igual).</summary>
        public int BatchGeneration => _batchGeneration;

        /// <summary>
        /// Mouse sobre o feed: congela o relógio e devolve a opacidade total a quem já estava saindo.
        /// Ao soltar, volta a segurar por pelo menos <see cref="ResumeHoldSeconds"/>.
        /// </summary>
        public void SetHoverHold(bool hold)
        {
            if (_hoverHold == hold) return;
            _hoverHold = hold;
            if (_rows.Count == 0) return;
            if (hold)
            {
                for (int i = 0; i < _rows.Count; i++)
                {
                    _rows[i].IsFading = false;
                    _rows[i].Fade01 = 0f;
                    _rows[i].FadeIn01 = 1f;
                    _rows[i].EnterDelay = 0f;
                }
                if (_phase == Phase.Dismissing) _holdLeft = 0f;
                _phase = Phase.Holding;
                _nextFadeOut = 0f;
            }
            else
            {
                _phase = Phase.Holding;
                if (_holdLeft < ResumeHoldSeconds) _holdLeft = ResumeHoldSeconds;
                _nextFadeOut = 0f;
            }
        }

        public int Count => _rows.Count;
        public IReadOnlyList<LootFeedEntry> Rows => _rows;
        public LootFeedEntry this[int index] => _rows[index];

        public void Clear()
        {
            _rows.Clear();
            _incomingItems.Clear();
            _pendingBatches.Clear();
            _holdLeft = 0f;
            _batchElapsed = 0f;
            _nextFadeOut = 0f;
            _phase = Phase.Idle;
            _hoverHold = false;
            _batchGeneration++;
        }

        public void Push(IList<LootFeedEntry> incoming)
        {
            if (incoming == null || incoming.Count == 0) return;

            var batch = BuildOrderedBatch(incoming);
            if (batch == null || batch.Count == 0) return;

            // Nenhum saque na tela: entra imediatamente com fade-in escalonado 1 por 1.
            if (_rows.Count == 0)
            {
                ActivateBatch(batch);
                return;
            }

            // Já há um kill sendo exibido: enfileira o novo kill sem atropelar o atual!
            while (_pendingBatches.Count >= MaxQueuedBatches)
                _pendingBatches.Dequeue();
            _pendingBatches.Enqueue(batch);

            // Se o kill atual está parado no hold longo (13s), encurta o restante para o ritmo de fila (~2,4s)
            // para que o jogador veja todos os kills 1 por 1 sem ficar travado.
            if (_phase == Phase.Holding && !_hoverHold)
            {
                float targetLeft = Math.Max(0f, QueuedHoldSeconds - _batchElapsed);
                if (_holdLeft > targetLeft)
                    _holdLeft = targetLeft;
            }
        }

        public void Tick(float unscaledDeltaTime)
        {
            float dt = unscaledDeltaTime < 0f ? 0f : unscaledDeltaTime;

            if (_rows.Count == 0)
            {
                if (_pendingBatches.Count > 0)
                {
                    ActivateBatch(_pendingBatches.Dequeue());
                    AdvanceFadeIn(dt);
                    return;
                }
                _phase = Phase.Idle;
                _holdLeft = 0f;
                _nextFadeOut = 0f;
                return;
            }

            // Fade-in sempre avança (mesmo sob hover), para nenhuma linha ficar invisível ao pousar o mouse.
            AdvanceFadeIn(dt);

            if (_hoverHold) return; // mouse em cima: nada sai nem avança fila
            _batchElapsed += dt;

            bool justEnteredDismiss = false;
            if (_phase == Phase.Holding)
            {
                _holdLeft -= dt;
                if (_holdLeft > TimeEpsilon * 10f) return; // 12,95 + 0,05 em float não zera exatamente

                _holdLeft = 0f;
                _phase = Phase.Dismissing;
                _nextFadeOut = 0f;
                justEnteredDismiss = true;
            }

            if (_phase != Phase.Dismissing) return;

            float fadeDuration = HasQueued ? QueuedFadeSeconds : FadeSeconds;
            float stagger = HasQueued ? QueuedStaggerSeconds : StaggerSeconds;

            // Primeiro avança o fade-out de quem já começou (sem aplicar dt no frame em que a linha entra em saída).
            for (int i = _rows.Count - 1; i >= 0; i--)
            {
                var row = _rows[i];
                if (!row.IsFading) continue;
                row.Fade01 += dt / fadeDuration;
                if (row.Fade01 >= 1f - TimeEpsilon)
                    _rows.RemoveAt(i);
            }

            if (_rows.Count == 0)
            {
                if (_pendingBatches.Count > 0)
                {
                    ActivateBatch(_pendingBatches.Dequeue());
                    return;
                }
                _phase = Phase.Idle;
                _nextFadeOut = 0f;
                return;
            }

            if (!justEnteredDismiss)
                _nextFadeOut -= dt;
            while (_nextFadeOut <= TimeEpsilon)
            {
                int idx = FirstUnfadedIndex();
                if (idx < 0)
                {
                    _nextFadeOut = 0f;
                    break;
                }
                _rows[idx].IsFading = true;
                _rows[idx].Fade01 = 0f;
                _nextFadeOut += stagger;
            }
        }

        private void AdvanceFadeIn(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r.FadeIn01 >= 1f - TimeEpsilon) { r.FadeIn01 = 1f; continue; }
                if (r.EnterDelay > 0f)
                {
                    r.EnterDelay -= dt;
                    if (r.EnterDelay > 0f) continue;
                    float overflow = -r.EnterDelay;
                    r.EnterDelay = 0f;
                    r.FadeIn01 = Math.Min(1f, overflow / FadeInSeconds);
                }
                else
                {
                    r.FadeIn01 = Math.Min(1f, r.FadeIn01 + dt / FadeInSeconds);
                }
            }
        }

        private List<LootFeedEntry> BuildOrderedBatch(IList<LootFeedEntry> incoming)
        {
            var batch = new List<LootFeedEntry>(incoming.Count);
            _incomingItems.Clear();

            for (int i = 0; i < incoming.Count; i++)
            {
                var e = incoming[i];
                if (e == null || (e.Amount == 0f && e.Kind != LootFeedEntryKind.Item)) continue;

                if (e.IsCurrencyLike)
                {
                    if (e.Amount == 0f) continue;
                    InsertCurrencyCanonicalInto(batch, CloneFresh(e));
                    continue;
                }

                _incomingItems.Add(e);
            }

            if (_incomingItems.Count > 0)
            {
                SortItemsByRarityDesc(_incomingItems);
                int insertAt = FirstCurrencyIndexIn(batch);
                for (int i = 0; i < _incomingItems.Count; i++)
                {
                    var fresh = CloneFresh(_incomingItems[i]);
                    if (fresh.Amount < 1f) fresh.Amount = 1f;
                    batch.Insert(insertAt + i, fresh);
                }
            }

            _incomingItems.Clear();
            return batch;
        }

        private void ActivateBatch(List<LootFeedEntry> batch)
        {
            _rows.Clear();
            for (int i = 0; i < batch.Count; i++)
            {
                var entry = batch[i];
                entry.IsFading = false;
                entry.Fade01 = 0f;
                entry.FadeIn01 = 0f;
                entry.EnterDelay = i * EnterStaggerSeconds;
                _rows.Add(entry);
            }

            _batchGeneration++;
            _phase = Phase.Holding;
            _batchElapsed = 0f;
            _holdLeft = HasQueued ? QueuedHoldSeconds : HoldSeconds;
            _nextFadeOut = 0f;
        }

        private static void InsertCurrencyCanonicalInto(List<LootFeedEntry> list, LootFeedEntry entry)
        {
            int rank = CurrencyRank(entry.Key);
            int i = FirstCurrencyIndexIn(list);
            while (i < list.Count && CurrencyRank(list[i].Key) <= rank)
                i++;
            list.Insert(i, entry);
        }

        private static int FirstCurrencyIndexIn(List<LootFeedEntry> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].IsCurrencyLike) return i;
            return list.Count;
        }

        private int FirstUnfadedIndex()
        {
            for (int i = 0; i < _rows.Count; i++)
                if (!_rows[i].IsFading) return i;
            return -1;
        }

        private static int CurrencyRank(string key)
        {
            if (string.Equals(key, LootFeedKeys.Experience, StringComparison.Ordinal)) return 0;
            if (string.Equals(key, LootFeedKeys.Sovereigns, StringComparison.Ordinal)) return 1;
            if (string.Equals(key, LootFeedKeys.CrystalDust, StringComparison.Ordinal)) return 2;
            return 8;
        }

        private static void SortItemsByRarityDesc(List<LootFeedEntry> items)
        {
            // Insertion sort estável, sem alocação.
            for (int i = 1; i < items.Count; i++)
            {
                var cur = items[i];
                int j = i - 1;
                while (j >= 0 && (int)items[j].Rarity < (int)cur.Rarity)
                {
                    items[j + 1] = items[j];
                    j--;
                }
                items[j + 1] = cur;
            }
        }

        private static LootFeedEntry CloneFresh(LootFeedEntry src)
        {
            return new LootFeedEntry
            {
                Kind = src.Kind,
                Key = src.Key,
                DisplayName = src.DisplayName,
                Amount = src.Amount,
                Rarity = src.Rarity,
                IconResourcePath = src.IconResourcePath,
                WantsPulse = false,
                IsFading = false,
                Fade01 = 0f,
                FadeIn01 = 0f,
                EnterDelay = 0f
            };
        }
    }
}
