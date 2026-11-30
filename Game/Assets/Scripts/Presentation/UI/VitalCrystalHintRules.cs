using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    public enum CrystalHintKind
    {
        Life = 0,
        Mana = 1
    }

    /// <summary>
    /// Regras das dicas de Cristal de Vida / Mana: limiar, disparo na queda,
    /// tecla atual do rebind e identificação das poções já existentes no catálogo.
    /// Não cria um sistema novo de itens — usa pot_heal* (vida) e pot_mana* (mana).
    /// Não há atalho dedicado de mana no rebind: só GameInputAction.Potion (vida, padrão R).
    /// A poção de mana usa o slot da barra de consumíveis (T/G/V, ou R se for o único item).
    /// </summary>
    public static class VitalCrystalHintRules
    {
        public const float HpThreshold = 0.30f;
        public const float MpThreshold = 0.25f;
        public const string LifeVerb = "Usar Cristal de Vida";
        public const string ManaVerb = "Usar Cristal de Mana";
        public const string DismissLabel = "Não visualizar mais esta dica";
        public const int CorteSoberanoMpCost = 1;

        public static bool IsLowHp(int hp, int maxHp) =>
            maxHp > 0 && (float)hp / maxHp <= HpThreshold + 0.0001f;

        public static bool IsLowMp(int mp, int maxMp) =>
            maxMp > 0 && (float)mp / maxMp <= MpThreshold + 0.0001f;

        public static bool IsLifeCrystalItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            return itemId.StartsWith("pot_heal", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsManaCrystalItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            return itemId.StartsWith("pot_mana", StringComparison.OrdinalIgnoreCase);
        }

        public static string VerbOf(CrystalHintKind kind) =>
            kind == CrystalHintKind.Life ? LifeVerb : ManaVerb;

        public static string FormatMessage(string keycap, CrystalHintKind kind) =>
            InputBindingMap.FormatInteractPrompt(keycap, VerbOf(kind));

        /// <summary>Tecla atual do rebind de Poção (Cristal de Vida). Padrão: R.</summary>
        public static string ResolveLifeKeycap() =>
            GameInputBindings.KeycapOf(GameInputAction.Potion);

        /// <summary>
        /// Tecla do slot da barra de consumíveis que está com poção/cristal de mana.
        /// Se a barra ainda não atribuiu, prevê pela ordem de AutoFill (vida primeiro, mana depois).
        /// Sem item e sem sessão, usa o 2º slot (T) — convenção do jogo, pois R é a poção de vida.
        /// </summary>
        public static string ResolveManaKeycap(GameSession session, HudConsumableQuickBar bar)
        {
            if (bar != null)
            {
                for (int i = 0; i < HudConsumableQuickBar.SlotCount; i++)
                {
                    if (IsManaCrystalItem(bar.ItemIdAt(i)))
                        return HudConsumableQuickBar.KeycapLabel(i);
                }
            }

            if (session != null)
            {
                var ids = HudConsumableQuickBar.ListUsableConsumables(session);
                for (int i = 0; i < ids.Count && i < HudConsumableQuickBar.SlotCount; i++)
                {
                    if (IsManaCrystalItem(ids[i]))
                        return HudConsumableQuickBar.KeycapLabel(i);
                }
            }

            return HudConsumableQuickBar.KeycapLabel(1);
        }

        public static int CountLifeCrystals(GameSession session) => CountBy(session, IsLifeCrystalItem);
        public static int CountManaCrystals(GameSession session) => CountBy(session, IsManaCrystalItem);

        private static int CountBy(GameSession session, Func<string, bool> match)
        {
            if (session == null) return 0;
            int n = 0;
            n += CountInInventory(session.Inventory, match);
            if (session.MedicalBackpack != null && session.MedicalBackpack.StoredItems != null)
            {
                for (int i = 0; i < session.MedicalBackpack.StoredItems.Count; i++)
                {
                    var s = session.MedicalBackpack.StoredItems[i];
                    if (s == null || s.Quantity <= 0 || !match(s.ItemId)) continue;
                    n += s.Quantity;
                }
            }
            return n;
        }

        private static int CountInInventory(InventorySystem inv, Func<string, bool> match)
        {
            if (inv == null || inv.Stacks == null) return 0;
            int n = 0;
            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var s = inv.Stacks[i];
                if (s == null || s.Quantity <= 0 || !match(s.ItemId)) continue;
                n += s.Quantity;
            }
            return n;
        }
    }

    /// <summary>
    /// Dispara a dica uma vez por queda abaixo do limiar. Esconde quando o vital sobe
    /// de novo ou quando o item é usado. Respeita a preferência local (HP e MP separados).
    /// </summary>
    public sealed class VitalCrystalHintTracker
    {
        private bool _lifeWasLow;
        private bool _manaWasLow;
        private bool _lifeVisible;
        private bool _manaVisible;
        private int _prevLifeCount = -1;
        private int _prevManaCount = -1;

        public bool LifeVisible => _lifeVisible;
        public bool ManaVisible => _manaVisible;

        public void Reset()
        {
            _lifeWasLow = _manaWasLow = false;
            _lifeVisible = _manaVisible = false;
            _prevLifeCount = _prevManaCount = -1;
        }

        public void Tick(int hp, int maxHp, int mp, int maxMp, bool usedLifeItem, bool usedManaItem)
        {
            TickLife(VitalCrystalHintRules.IsLowHp(hp, maxHp), usedLifeItem);
            TickMana(VitalCrystalHintRules.IsLowMp(mp, maxMp), usedManaItem);
        }

        /// <summary>Detecta uso do cristal pela queda na pilha do inventário.</summary>
        public void TickWithInventory(int hp, int maxHp, int mp, int maxMp, GameSession session)
        {
            int lifeCount = VitalCrystalHintRules.CountLifeCrystals(session);
            int manaCount = VitalCrystalHintRules.CountManaCrystals(session);
            bool usedLife = _prevLifeCount >= 0 && lifeCount < _prevLifeCount;
            bool usedMana = _prevManaCount >= 0 && manaCount < _prevManaCount;
            _prevLifeCount = lifeCount;
            _prevManaCount = manaCount;
            Tick(hp, maxHp, mp, maxMp, usedLife, usedMana);
        }

        private void TickLife(bool low, bool usedItem)
        {
            if (usedItem || !low || !GameSettingsManager.ShowLifeCrystalHint)
                _lifeVisible = false;
            else if (!_lifeWasLow)
                _lifeVisible = true;
            _lifeWasLow = low;
        }

        private void TickMana(bool low, bool usedItem)
        {
            if (usedItem || !low || !GameSettingsManager.ShowManaCrystalHint)
                _manaVisible = false;
            else if (!_manaWasLow)
                _manaVisible = true;
            _manaWasLow = low;
        }
    }
}
