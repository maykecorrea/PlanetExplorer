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

        public bool IsCurrencyLike => Kind != LootFeedEntryKind.Item;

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
                DisplayName = "Soberanos",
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
    /// Lista do feed: ordem por raridade, moedas no fim, append, merge de XP/moeda e o relógio
    /// (13 s visível, depois cada linha sai a cada 0,6 s com fade lento de 1,6 s; antes era 0,5 s / 0,2 s / 0,2 s,
    /// rápido demais — o Mayke não conseguia ler). Mouse em cima segura tudo (SetHoverHold).
    /// Tempo sempre em unscaled (o chamador passa delta unscaled). Sem alocação por frame.
    /// </summary>
    public sealed class LootFeedModel
    {
        public const float HoldSeconds = 13f;
        public const float StaggerSeconds = 0.6f;
        public const float FadeSeconds = 1.6f;
        /// <summary>Ao tirar o mouse de cima, o feed ainda fica pelo menos isto antes de começar a sair.</summary>
        public const float ResumeHoldSeconds = 4f;
        private const float TimeEpsilon = 1e-4f;

        public enum Phase
        {
            Idle = 0,
            Holding = 1,
            Dismissing = 2
        }

        private readonly List<LootFeedEntry> _rows = new List<LootFeedEntry>(16);
        private readonly List<LootFeedEntry> _incomingItems = new List<LootFeedEntry>(8);
        private float _holdLeft;
        private float _nextFadeIn;
        private Phase _phase;
        private bool _hoverHold;

        public Phase CurrentPhase => _phase;
        public bool HoverHold => _hoverHold;
        public float HoldLeft => _holdLeft;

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
                }
                if (_phase == Phase.Dismissing) _holdLeft = 0f;
                _phase = Phase.Holding;
                _nextFadeIn = 0f;
            }
            else
            {
                _phase = Phase.Holding;
                if (_holdLeft < ResumeHoldSeconds) _holdLeft = ResumeHoldSeconds;
                _nextFadeIn = 0f;
            }
        }
        public int Count => _rows.Count;
        public IReadOnlyList<LootFeedEntry> Rows => _rows;
        public LootFeedEntry this[int index] => _rows[index];

        public void Clear()
        {
            _rows.Clear();
            _incomingItems.Clear();
            _holdLeft = 0f;
            _nextFadeIn = 0f;
            _phase = Phase.Idle;
            _hoverHold = false;
        }

        public void Push(IList<LootFeedEntry> incoming)
        {
            if (incoming == null || incoming.Count == 0) return;

            _incomingItems.Clear();
            bool addedVisible = false;

            for (int i = 0; i < incoming.Count; i++)
            {
                var e = incoming[i];
                if (e == null || e.Amount == 0f && e.Kind != LootFeedEntryKind.Item) continue;

                if (e.IsCurrencyLike)
                {
                    if (TryMergeCurrency(e))
                    {
                        addedVisible = true;
                        continue;
                    }
                    if (e.Amount == 0f) continue;
                    InsertCurrencyCanonical(CloneFresh(e));
                    addedVisible = true;
                    continue;
                }

                _incomingItems.Add(e);
            }

            if (_incomingItems.Count > 0)
            {
                SortItemsByRarityDesc(_incomingItems);
                int insertAt = FirstCurrencyIndex();
                for (int i = 0; i < _incomingItems.Count; i++)
                {
                    var fresh = CloneFresh(_incomingItems[i]);
                    if (fresh.Amount < 1f) fresh.Amount = 1f;
                    _rows.Insert(insertAt + i, fresh);
                }
                addedVisible = true;
            }

            _incomingItems.Clear();
            if (!addedVisible) return;

            if (_phase == Phase.Idle || _phase == Phase.Holding)
            {
                _phase = Phase.Holding;
                _holdLeft = HoldSeconds;
                _nextFadeIn = 0f;
            }
        }

        public void Tick(float unscaledDeltaTime)
        {
            if (_rows.Count == 0)
            {
                _phase = Phase.Idle;
                _holdLeft = 0f;
                _nextFadeIn = 0f;
                return;
            }

            if (_hoverHold) return; // mouse em cima: nada sai
            float dt = unscaledDeltaTime < 0f ? 0f : unscaledDeltaTime;

            if (_phase == Phase.Holding)
            {
                _holdLeft -= dt;
                if (_holdLeft > TimeEpsilon * 10f) return; // 12,95 + 0,05 em float não zera exatamente

                _holdLeft = 0f;
                _phase = Phase.Dismissing;
                _nextFadeIn = 0f;
            }

            if (_phase != Phase.Dismissing) return;

            // Primeiro avança o fade de quem já começou (sem aplicar dt no frame em que a linha entra).
            for (int i = _rows.Count - 1; i >= 0; i--)
            {
                var row = _rows[i];
                if (!row.IsFading) continue;
                row.Fade01 += dt / FadeSeconds;
                if (row.Fade01 >= 1f - TimeEpsilon)
                    _rows.RemoveAt(i);
            }

            if (_rows.Count == 0)
            {
                _phase = Phase.Idle;
                _nextFadeIn = 0f;
                return;
            }

            _nextFadeIn -= dt;
            while (_nextFadeIn <= TimeEpsilon)
            {
                int idx = FirstUnfadedIndex();
                if (idx < 0)
                {
                    _nextFadeIn = 0f;
                    break;
                }
                _rows[idx].IsFading = true;
                _rows[idx].Fade01 = 0f;
                _nextFadeIn += StaggerSeconds;
            }
        }

        private bool TryMergeCurrency(LootFeedEntry incoming)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                if (!row.IsCurrencyLike) continue;
                if (!string.Equals(row.Key, incoming.Key, StringComparison.Ordinal)) continue;
                row.Amount += incoming.Amount;
                row.WantsPulse = true;
                return true;
            }
            return false;
        }

        private void InsertCurrencyCanonical(LootFeedEntry entry)
        {
            int rank = CurrencyRank(entry.Key);
            int i = FirstCurrencyIndex();
            while (i < _rows.Count && CurrencyRank(_rows[i].Key) <= rank)
                i++;
            _rows.Insert(i, entry);
        }

        private int FirstCurrencyIndex()
        {
            for (int i = 0; i < _rows.Count; i++)
                if (_rows[i].IsCurrencyLike) return i;
            return _rows.Count;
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
                Fade01 = 0f
            };
        }
    }
}
