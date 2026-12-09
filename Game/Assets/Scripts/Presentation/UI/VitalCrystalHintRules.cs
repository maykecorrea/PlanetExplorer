using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    public enum CrystalHintKind
    {
        Life = 0,
        Mana = 1,
        BaseRest = 2
    }

    /// <summary>
    /// Regras das dicas de Cristal de Vida / Mana e Base no Mapa: limiar, disparo na queda,
    /// tecla atual do rebind e identificação das poções já existentes no catálogo.
    /// Não cria um sistema novo de itens — usa pot_heal* (vida) e pot_mana* (mana).
    /// Quando a vida cai abaixo do limiar, também dispara 1 única vez a revelação da Base no mapa
    /// com aviso + checkbox "Não visualizar mais esta dica".
    /// </summary>
    public static class VitalCrystalHintRules
    {
        public const float HpThreshold = 0.30f;
        public const float MpThreshold = 0.25f;
        public const string LifeVerb = "Usar Cristal de Vida";
        public const string ManaVerb = "Usar Cristal de Mana";
        public const string BaseRestVerb = "Base marcada no mapa — descanse lá para encher sua vida";
        public const string DismissLabel = "Não visualizar mais esta dica";
        public const int CorteSoberanoMpCost = ClassSkillBarAndCooldownSystem.MinBasicMpCost;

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

        public static string VerbOf(CrystalHintKind kind)
        {
            switch (kind)
            {
                case CrystalHintKind.Life: return LifeVerb;
                case CrystalHintKind.Mana: return ManaVerb;
                case CrystalHintKind.BaseRest: return BaseRestVerb;
                default: return LifeVerb;
            }
        }

        public static string FormatMessage(string keycap, CrystalHintKind kind) =>
            InputBindingMap.FormatInteractPrompt(keycap, VerbOf(kind));

        /// <summary>Tecla atual do rebind de Poção (Cristal de Vida). Padrão: R.</summary>
        public static string ResolveLifeKeycap() =>
            GameInputBindings.KeycapOf(GameInputAction.Potion);

        /// <summary>Tecla atual do minimapa (padrão: N) exibida na dica única da Base marcada no mapa.</summary>
        public static string ResolveBaseMapKeycap()
        {
            string bound = GameInputBindings.KeycapOf(GameInputAction.Minimap);
            return !string.IsNullOrEmpty(bound) ? bound : "N";
        }

        /// <summary>
        /// Tecla da poção de mana no dock rápido, alinhada ao slot que ela ocupa.
        /// Sem cristal de vida à frente, a mana cai no slot 0 e usa a tecla da ação Poção
        /// (InputBindingMap, padrão R) — não um literal e não sempre ManaPotion (T).
        /// Sem mana no inventário/barra, convenção do 2º slot (ManaPotion / T).
        /// </summary>
        public static string ResolveManaKeycap(GameSession session, HudConsumableQuickBar bar)
        {
            int slot = ResolveManaSlotIndex(session, bar);
            string cap = HudConsumableQuickBar.KeycapLabel(slot);
            if (!string.IsNullOrEmpty(cap))
                return cap;
            var action = slot == 0 ? GameInputAction.Potion : GameInputAction.ManaPotion;
            string bound = GameInputBindings.KeycapOf(action);
            return !string.IsNullOrEmpty(bound) ? bound : HudConsumableQuickBar.KeycapLabel(1);
        }

        /// <summary>
        /// Índice do dock onde a primeira poção de mana entra (ListUsableConsumables
        /// ou atribuição atual da barra). -1 não é usado: sem mana, retorna 1 (convenção T).
        /// </summary>
        public static int ResolveManaSlotIndex(GameSession session, HudConsumableQuickBar bar)
        {
            if (bar != null)
            {
                for (int i = 0; i < HudConsumableQuickBar.SlotCount; i++)
                {
                    if (IsManaCrystalItem(bar.ItemIdAt(i)))
                        return i;
                }
            }

            if (session != null)
            {
                var ids = HudConsumableQuickBar.ListUsableConsumables(session);
                int limit = Math.Min(ids.Count, HudConsumableQuickBar.SlotCount);
                for (int i = 0; i < limit; i++)
                {
                    if (IsManaCrystalItem(ids[i]))
                        return i;
                }
            }

            return 1;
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
    /// de novo ou quando o item é usado. Respeita a preferência local (HP, MP e Base separados).
    /// Na 1ª queda de vida baixa, também dispara 1 única vez a marcação/revelação da Base no mapa.
    /// </summary>
    public sealed class VitalCrystalHintTracker
    {
        private bool _lifeWasLow;
        private bool _manaWasLow;
        private bool _lifeVisible;
        private bool _manaVisible;
        private bool _baseRestVisible;
        private bool _baseRestTriggeredThisRun;
        private bool _baseMapRevealed;
        private int _prevLifeCount = -1;
        private int _prevManaCount = -1;

        public bool LifeVisible => _lifeVisible;
        public bool ManaVisible => _manaVisible;
        public bool BaseRestVisible => _baseRestVisible;
        public bool BaseMapRevealed => _baseMapRevealed || GameSettingsManager.BaseHealHintTriggeredOnce;

        public event Action OnBaseRevealTriggered;

        public void Reset()
        {
            _lifeWasLow = _manaWasLow = false;
            _lifeVisible = _manaVisible = _baseRestVisible = false;
            _baseRestTriggeredThisRun = false;
            _baseMapRevealed = false;
            _prevLifeCount = _prevManaCount = -1;
        }

        public void DismissBaseRest()
        {
            _baseRestVisible = false;
        }

        public void NotifyRestedAtBase()
        {
            _baseRestVisible = false;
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

            if (!low || !GameSettingsManager.ShowBaseHealHint)
            {
                _baseRestVisible = false;
            }
            else if (!_lifeWasLow && !_baseRestTriggeredThisRun && !GameSettingsManager.BaseHealHintTriggeredOnce)
            {
                _baseRestTriggeredThisRun = true;
                _baseMapRevealed = true;
                GameSettingsManager.MarkBaseHealHintTriggeredOnce();
                if (GameSettingsManager.ShowBaseHealHint)
                    _baseRestVisible = true;
                OnBaseRevealTriggered?.Invoke();
            }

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
