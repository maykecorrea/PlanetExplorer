using System;
using System.Collections.Generic;
using System.Globalization;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aba PASSIVAS (MATRIZ ASTRAL GALÁCTICA — 9ª aba da Ficha do Personagem).
    /// Layout em tela cheia com identidade visual espacial oficial "Crônicas do Éter Partido":
    /// - 5 Constelações no topo (Anu · Koor · Vael · Aurea · Éter) com desbloqueio por nível;
    /// - Grade simétrica 9x7 (47 nós conectados por tabuleiro · 235 nós no total) com conduítes
    ///   animados em Painter2D, soquetes RGBA forjados por raridade e glifos vetoriais de arquétipo;
    /// - Tooltip flutuante ao passar o mouse + Inspetor direito com 2 sub-abas (Nó | Efeitos com barras de teto);
    /// - Atalho [F] e clique duplo para ativar nós, reembolso seguro de folhas e reset por tabuleiro.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string PassivesTabIconResource = "Textures/UI/Tabs/tab_passives_icon";
        public const string PassivesStylesheetResource = "UI/AstralPassiveBoard";
        public const string PassivesBackdropResource = "Textures/UI/Passives/bg_astral_passive_sanctum";
        public const string PassivesNodeOriginResource = "Textures/UI/Passives/node_socket_origin";
        public const string PassivesNodeCommonResource = "Textures/UI/Passives/node_socket_common";
        public const string PassivesNodeRareResource = "Textures/UI/Passives/node_socket_rare";
        public const string PassivesNodeEpicResource = "Textures/UI/Passives/node_socket_epic";
        public const string PassivesNodeKeystoneResource = "Textures/UI/Passives/node_socket_keystone";
        public const string PassivesBoardIconAnuResource = "Textures/UI/Passives/board_icon_anu";
        public const string PassivesBoardIconKoorResource = "Textures/UI/Passives/board_icon_koor";
        public const string PassivesBoardIconVaelResource = "Textures/UI/Passives/board_icon_vael";
        public const string PassivesBoardIconAureaResource = "Textures/UI/Passives/board_icon_aurea";
        public const string PassivesBoardIconAetherResource = "Textures/UI/Passives/board_icon_aether";
        public const string PassivesBoardLockedIconResource = "Textures/UI/Passives/icon_board_locked";
        public const string PassivesGlyphAtkResource = "Textures/UI/Passives/Icons/glyph_atk";
        public const string PassivesGlyphMagResource = "Textures/UI/Passives/Icons/glyph_mag";
        public const string PassivesGlyphDefResource = "Textures/UI/Passives/Icons/glyph_def";
        public const string PassivesGlyphHpResource = "Textures/UI/Passives/Icons/glyph_hp";
        public const string PassivesGlyphMpResource = "Textures/UI/Passives/Icons/glyph_mp";
        public const string PassivesGlyphCritResource = "Textures/UI/Passives/Icons/glyph_crit";
        public const string PassivesGlyphSpeedResource = "Textures/UI/Passives/Icons/glyph_speed";
        public const string PassivesGlyphAccuracyResource = "Textures/UI/Passives/Icons/glyph_accuracy";
        public const string PassivesGlyphCooldownResource = "Textures/UI/Passives/Icons/glyph_cooldown";
        public const string PassivesGlyphPenetrationResource = "Textures/UI/Passives/Icons/glyph_penetration";
        public const string PassivesGlyphHealWardResource = "Textures/UI/Passives/Icons/glyph_heal_ward";
        public const string PassivesGlyphKeystoneCrownResource = "Textures/UI/Passives/Icons/glyph_keystone_crown";
        public const string PassivesGlyphOriginStarResource = "Textures/UI/Passives/Icons/glyph_origin_star";

        private static StyleSheet _astralPassivesStylesheet;
        private static readonly Dictionary<string, Texture2D> AstralPassivesTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private AstralBoardId _astralActiveBoard = AstralBoardId.AnuStellarForge;
        private string _astralSelectedNodeId = "";
        private int _astralInspectorSubTab; // 0 = Nó, 1 = Efeitos
        private bool _astralEffectsGlobalScope;
        private string _astralToastText = "";
        private bool _astralToastIsError;

        private VisualElement _astralBoardStage;
        private VisualElement _astralConduitLayer;
        private VisualElement _astralNodesLayer;
        private VisualElement _astralHoverTooltip;
        private Label _astralToastLabel;

        private readonly Dictionary<string, Button> _astralNodeButtons =
            new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Vector2> _astralNodeCenters =
            new Dictionary<string, Vector2>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _astralNodeSizes =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        private string _astralHoveredNodeId = "";
        private float _lastAstralNodeClickTime = -10f;
        private string _lastAstralNodeClickedId = "";
        private float _astralNextVfxRepaintTime;
        private string _astralJustUnlockedNodeId = "";
        private float _astralJustUnlockedTime = -10f;

        public AstralBoardId ActiveAstralBoard => _astralActiveBoard;
        public string SelectedAstralNodeId => _astralSelectedNodeId;

        private static void EnsureAstralPassivesStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_astralPassivesStylesheet == null)
                _astralPassivesStylesheet = Resources.Load<StyleSheet>(PassivesStylesheetResource);
            if (_astralPassivesStylesheet != null && !target.styleSheets.Contains(_astralPassivesStylesheet))
                target.styleSheets.Add(_astralPassivesStylesheet);
        }

        private static Texture2D LoadAstralPassivesArt(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (AstralPassivesTexCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) AstralPassivesTexCache[resourcePath] = tex;
            return tex;
        }

        public static string GetBoardIconResource(AstralBoardId boardId)
        {
            switch (boardId)
            {
                case AstralBoardId.KoorRockAegis: return PassivesBoardIconKoorResource;
                case AstralBoardId.VaelTemporalFlow: return PassivesBoardIconVaelResource;
                case AstralBoardId.AureaArcaneNexus: return PassivesBoardIconAureaResource;
                case AstralBoardId.AetherZeroHorizon: return PassivesBoardIconAetherResource;
                default: return PassivesBoardIconAnuResource;
            }
        }

        private static string GetNodeSocketResource(AstralNodeTier tier)
        {
            switch (tier)
            {
                case AstralNodeTier.Origin: return PassivesNodeOriginResource;
                case AstralNodeTier.Rare: return PassivesNodeRareResource;
                case AstralNodeTier.Epic: return PassivesNodeEpicResource;
                case AstralNodeTier.Keystone: return PassivesNodeKeystoneResource;
                default: return PassivesNodeCommonResource;
            }
        }

        /// <summary>
        /// Escala percentual do ícone pintado dentro da abertura oca de cada moldura de tier.
        /// Ajustada contra os recortes RGBA reais para manter respiro limpo nas bordas.
        /// </summary>
        public static float GetNodeIconScalePercent(AstralNodeTier tier)
        {
            switch (tier)
            {
                case AstralNodeTier.Origin: return 40f;
                case AstralNodeTier.Keystone: return 44f;
                case AstralNodeTier.Epic: return 46f;
                case AstralNodeTier.Rare: return 58f;
                default: return 62f;
            }
        }

        /// <summary>
        /// Mapeia cada nó para um dos 13 ícones pintados em Passives/Icons/ com base no
        /// bônus real dominante do nó (evitando símbolos repetidos entre nós distintos).
        /// </summary>
        public static string ResolveNodeIconResource(AstralPassiveNodeDefinition node)
        {
            if (node == null) return PassivesGlyphAtkResource;
            if (node.Tier == AstralNodeTier.Origin) return PassivesGlyphOriginStarResource;

            if (node.Tier == AstralNodeTier.Keystone && !string.IsNullOrEmpty(node.TitleEn))
            {
                if (node.TitleEn.IndexOf("Equilibrium", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    node.TitleEn.IndexOf("Sovereign", StringComparison.OrdinalIgnoreCase) >= 0)
                    return PassivesGlyphKeystoneCrownResource;
            }

            if (node.DefPenetrationPercent > 0f || node.MDefPenetrationPercent > 0f || node.ExecuteBelow50HpBonusPercent > 0f)
                return PassivesGlyphPenetrationResource;

            if (node.CooldownReductionPercent > 0f || node.FastCastBonusPercent > 0f)
                return PassivesGlyphCooldownResource;

            if (node.CritChanceBonus > 0f || node.CritDamageBonusPercent > 0f)
                return PassivesGlyphCritResource;

            if (node.HitChanceBonus > 0f)
                return PassivesGlyphAccuracyResource;

            if (node.BonusSpeed > 0 || node.AttackSpeedBonusPercent > 0f || node.EvasionBonus > 0f)
                return PassivesGlyphSpeedResource;

            if (node.Archetype == AstralNodeArchetype.Defense &&
                (node.PhysicalDamageReductionPercent > 0f || node.AllDamageReductionPercent > 0f || node.ElementalResistPercent > 0f))
            {
                if (node.ReflectMeleePercent > 0f && node.Tier == AstralNodeTier.Keystone)
                    return PassivesGlyphHealWardResource;
                return PassivesGlyphDefResource;
            }

            if (node.HealingBonusPercent > 0f || node.DebuffResistPercent > 0f || node.ReflectMeleePercent > 0f)
                return PassivesGlyphHealWardResource;

            if (node.Archetype == AstralNodeArchetype.Defense && node.BonusDef > 0)
                return PassivesGlyphDefResource;

            if (node.BonusMaxHp > 0 || node.HpRegenPerRoundPercent > 0f)
                return PassivesGlyphHpResource;

            if (node.BonusMaxMp > 0 || node.MpRegenPerRoundPercent > 0f || node.MpCostDiscountPercent > 0f)
                return PassivesGlyphMpResource;

            if (node.BonusAtk > 0 || node.PhysicalDamageBonusPercent > 0f)
                return PassivesGlyphAtkResource;

            if (node.BonusMag > 0 || node.MagicalDamageBonusPercent > 0f)
                return PassivesGlyphMagResource;

            if (node.BonusDef > 0 || node.AllDamageReductionPercent > 0f || node.PhysicalDamageReductionPercent > 0f || node.ElementalResistPercent > 0f)
                return PassivesGlyphDefResource;

            switch (node.Archetype)
            {
                case AstralNodeArchetype.Core: return PassivesGlyphOriginStarResource;
                case AstralNodeArchetype.Keystone: return PassivesGlyphKeystoneCrownResource;
                case AstralNodeArchetype.Offense: return PassivesGlyphAtkResource;
                case AstralNodeArchetype.Defense: return PassivesGlyphDefResource;
                case AstralNodeArchetype.Vitality: return PassivesGlyphHpResource;
                case AstralNodeArchetype.Arcane: return PassivesGlyphMagResource;
                case AstralNodeArchetype.Precision: return PassivesGlyphAccuracyResource;
                case AstralNodeArchetype.Temporal: return PassivesGlyphCooldownResource;
                default: return PassivesGlyphMagResource;
            }
        }

        private static float GetInactiveSocketOpacity(AstralNodeTier tier)
        {
            switch (tier)
            {
                case AstralNodeTier.Origin: return 0.96f;
                case AstralNodeTier.Keystone: return 0.94f;
                case AstralNodeTier.Epic: return 0.89f;
                case AstralNodeTier.Rare: return 0.84f;
                default: return 0.78f;
            }
        }

        private static VisualElement BuildAstralNodeIconElement(
            AstralPassiveNodeDefinition node,
            AstralPassiveBoardDefinition board,
            bool isActive,
            bool canUnlock,
            bool isAdjacent,
            string extraClass = null)
        {
            var iconTex = LoadAstralPassivesArt(ResolveNodeIconResource(node));
            if (iconTex != null)
            {
                var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
                iconEl.AddToClassList(string.IsNullOrEmpty(extraClass) ? "pd-astral-node-icon" : extraClass);
                float pct = GetNodeIconScalePercent(node.Tier);
                iconEl.style.width = Length.Percent(pct);
                iconEl.style.height = Length.Percent(pct);
                iconEl.style.backgroundImage = new StyleBackground(iconTex);
                if (isActive || canUnlock)
                {
                    iconEl.style.opacity = 1.0f;
                    iconEl.style.unityBackgroundImageTintColor = Color.white;
                }
                else if (isAdjacent)
                {
                    iconEl.style.opacity = 0.94f;
                    iconEl.style.unityBackgroundImageTintColor = new Color(0.95f, 0.97f, 1f, 1f);
                }
                else
                {
                    iconEl.style.opacity = GetInactiveSocketOpacity(node.Tier);
                    iconEl.style.unityBackgroundImageTintColor = new Color(0.86f, 0.90f, 0.96f, 1f);
                }
                return iconEl;
            }

            // Fallback vetorial apenas se o PNG não estiver carregado
            var glyph = new VisualElement { pickingMode = PickingMode.Ignore };
            glyph.AddToClassList("pd-astral-node-glyph");
            Color accent = ParseBoardAccentColor(board?.AccentHex, CosmicTheme.Cyan);
            glyph.generateVisualContent += ctx =>
                PaintAstralArchetypeGlyph(ctx, glyph.contentRect, node.Archetype, node.Tier, isActive, canUnlock, accent);
            return glyph;
        }

        private static string GetTierAuraClass(AstralNodeTier tier)
        {
            switch (tier)
            {
                case AstralNodeTier.Origin: return "is-origin";
                case AstralNodeTier.Keystone: return "is-keystone";
                case AstralNodeTier.Epic: return "is-epic";
                case AstralNodeTier.Rare: return "is-rare";
                default: return "";
            }
        }

        private static string LocAstral(string pt, string en)
        {
            var lang = UiLang;
            if (LocalizationCatalog.IsPortuguese(lang)) return pt;
            return LocalizationCatalog.T(pt, en, lang);
        }

        private static bool IsAstralPortuguese => LocalizationCatalog.IsPortuguese(UiLang);

        private static string GetBoardShortName(AstralPassiveBoardDefinition board)
        {
            if (board == null) return "";
            return LocAstral(board.ShortNamePt, board.ShortNameEn);
        }

        private static string GetBoardFullTitle(AstralPassiveBoardDefinition board)
        {
            if (board == null) return "";
            return LocAstral(board.FullTitlePt, board.FullTitleEn);
        }

        private static string GetNodeTitle(AstralPassiveNodeDefinition node)
        {
            if (node == null) return "";
            return LocAstral(node.TitlePt, node.TitleEn);
        }

        private static string GetNodeDescription(AstralPassiveNodeDefinition node)
        {
            if (node == null) return "";
            return LocAstral(node.DescriptionPt, node.DescriptionEn);
        }

        private static string GetTierLabel(AstralNodeTier tier)
        {
            switch (tier)
            {
                case AstralNodeTier.Origin: return LocAstral("Núcleo de Origem", "Origin Core");
                case AstralNodeTier.Rare: return LocAstral("Raro", "Rare");
                case AstralNodeTier.Epic: return LocAstral("Épico", "Epic");
                case AstralNodeTier.Keystone: return LocAstral("Pedra-Chave", "Keystone");
                default: return LocAstral("Comum", "Common");
            }
        }

        private static string GetTierPillClass(AstralNodeTier tier)
        {
            switch (tier)
            {
                case AstralNodeTier.Origin:
                case AstralNodeTier.Keystone:
                    return "is-gold";
                case AstralNodeTier.Epic:
                    return "is-epic";
                case AstralNodeTier.Common:
                    return "is-common";
                default:
                    return "";
            }
        }

        private static string GetArchetypeLabel(AstralNodeArchetype archetype)
        {
            switch (archetype)
            {
                case AstralNodeArchetype.Core: return LocAstral("Núcleo", "Core");
                case AstralNodeArchetype.Offense: return LocAstral("Ofensivo", "Offense");
                case AstralNodeArchetype.Defense: return LocAstral("Defensivo", "Defense");
                case AstralNodeArchetype.Vitality: return LocAstral("Vitalidade", "Vitality");
                case AstralNodeArchetype.Arcane: return LocAstral("Arcano", "Arcane");
                case AstralNodeArchetype.Precision: return LocAstral("Precisão", "Precision");
                case AstralNodeArchetype.Temporal: return LocAstral("Temporal", "Temporal");
                case AstralNodeArchetype.Keystone: return LocAstral("Ápice", "Keystone");
                default: return LocAstral("Astral", "Astral");
            }
        }

        private static Color ParseBoardAccentColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var parsed))
                return parsed;
            return fallback;
        }

        private void ClearAstralPassivesViewRefs()
        {
            _astralBoardStage = null;
            _astralConduitLayer = null;
            _astralNodesLayer = null;
            _astralHoverTooltip = null;
            _astralToastLabel = null;
            _astralHoveredNodeId = "";
            _astralNodeButtons.Clear();
            _astralNodeCenters.Clear();
            _astralNodeSizes.Clear();
        }

        private void UpdateAstralPassivesVfx()
        {
            if (_activeTab != CharacterModalTab.Passives) return;
            if (_astralConduitLayer == null || _astralConduitLayer.panel == null) return;
            float now = Time.unscaledTime;
            if (now < _astralNextVfxRepaintTime) return;
            _astralNextVfxRepaintTime = now + (1f / 30f);
            _astralConduitLayer.MarkDirtyRepaint();
        }

        private void HandleAstralPassivesHotkeyInput(UnityEngine.InputSystem.Keyboard kb)
        {
            if (_activeTab != CharacterModalTab.Passives || kb == null) return;
            if (kb.fKey.wasPressedThisFrame)
                TryUnlockSelectedAstralNode();
        }

        public void SelectAstralBoard(AstralBoardId boardId)
        {
            _astralActiveBoard = boardId;
            var board = AstralPassiveCatalog.GetBoard(boardId);
            _astralSelectedNodeId = board != null ? board.OriginNodeId : "";
            _astralToastText = "";
            _astralToastIsError = false;
            if (IsOpen && _activeTab == CharacterModalTab.Passives)
                RefreshActiveTabContent();
        }

        public void SelectAstralNode(string nodeId)
        {
            var node = AstralPassiveCatalog.GetNode(nodeId);
            if (node == null) return;
            _astralActiveBoard = node.BoardId;
            _astralSelectedNodeId = node.Id;
            _astralInspectorSubTab = 0;
            if (IsOpen && _activeTab == CharacterModalTab.Passives)
                RefreshActiveTabContent();
        }

        public bool TryUnlockSelectedAstralNode()
        {
            if (_unit == null || string.IsNullOrEmpty(_astralSelectedNodeId)) return false;
            var node = AstralPassiveCatalog.GetNode(_astralSelectedNodeId);
            if (node == null) return false;

            if (AstralPassiveEvaluator.TryUnlockNode(_unit, node.Id, out var reason))
            {
                _astralJustUnlockedNodeId = node.Id;
                _astralJustUnlockedTime = Time.unscaledTime;
                string title = GetNodeTitle(node);
                string msg = LocAstral(
                    $"✦ {title} ativado na Matriz Astral!",
                    $"✦ {title} activated in the Astral Matrix!");
                SetAstralToast(msg, isError: false);
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.8f);
                SyncAfterAstralPassiveMutation();
                return true;
            }

            string err = FormatAstralFailureReason(node, reason);
            SetAstralToast(err, isError: true);
            _feedback?.ShowToast(err, CombatFeedbackStyle.NormalDamage, 1.5f);
            return false;
        }

        public bool TryRefundSelectedAstralNode()
        {
            if (_unit == null || string.IsNullOrEmpty(_astralSelectedNodeId)) return false;
            var node = AstralPassiveCatalog.GetNode(_astralSelectedNodeId);
            if (node == null) return false;

            if (AstralPassiveEvaluator.TryRefundNode(_unit, node.Id))
            {
                string title = GetNodeTitle(node);
                string msg = LocAstral(
                    $"{title} desativado (+{node.PointCost} pt).",
                    $"{title} deactivated (+{node.PointCost} pt).");
                SetAstralToast(msg, isError: false);
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.5f);
                SyncAfterAstralPassiveMutation();
                return true;
            }

            string err = LocAstral(
                "Não é possível remover este nó porque outros nós ativos dependem da conexão dele.",
                "Cannot remove this node because other active nodes rely on its connection.");
            SetAstralToast(err, isError: true);
            _feedback?.ShowToast(err, CombatFeedbackStyle.NormalDamage, 1.6f);
            return false;
        }

        public int ResetActiveAstralBoard()
        {
            if (_unit == null) return 0;
            int refunded = AstralPassiveEvaluator.ResetBoard(_unit, _astralActiveBoard);
            var board = AstralPassiveCatalog.GetBoard(_astralActiveBoard);
            if (refunded > 0)
            {
                string msg = LocAstral(
                    $"Tabuleiro {GetBoardShortName(board)} redefinido (+{refunded} Pontos Astrais recuperados).",
                    $"Board {GetBoardShortName(board)} reset (+{refunded} Astral Points refunded).");
                SetAstralToast(msg, isError: false);
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.8f);
                SyncAfterAstralPassiveMutation();
            }
            else
            {
                string msg = LocAstral(
                    "Nenhum ponto investido neste tabuleiro para redefinir.",
                    "No points invested in this board to reset.");
                SetAstralToast(msg, isError: true);
            }
            return refunded;
        }

        public int TryUnlockAllAffordableInActiveBoard()
        {
            if (_unit == null) return 0;
            int unlocked = AstralPassiveEvaluator.TryUnlockAllAffordableInBoard(_unit, _astralActiveBoard);
            var board = AstralPassiveCatalog.GetBoard(_astralActiveBoard);
            if (unlocked > 0)
            {
                string msg = LocAstral(
                    $"✦ {unlocked} nós ativados em {GetBoardShortName(board)}!",
                    $"✦ {unlocked} nodes activated in {GetBoardShortName(board)}!");
                SetAstralToast(msg, isError: false);
                _feedback?.ShowToast(msg, CombatFeedbackStyle.AchievementToast, 1.9f);
                SyncAfterAstralPassiveMutation();
            }
            else
            {
                bool boardUnlocked = AstralPassiveEvaluator.IsBoardUnlocked(_unit, _astralActiveBoard);
                string msg = !boardUnlocked
                    ? LocAstral(
                        $"Alcance o Nv. {board.RequiredLevel} para liberar o tabuleiro {GetBoardShortName(board)}.",
                        $"Reach Lv. {board.RequiredLevel} to unlock the {GetBoardShortName(board)} board.")
                    : LocAstral(
                        "Sem Pontos Astrais suficientes para novos nós neste tabuleiro.",
                        "Not enough Astral Points for new nodes in this board.");
                SetAstralToast(msg, isError: true);
                _feedback?.ShowToast(msg, CombatFeedbackStyle.NormalDamage, 1.5f);
            }
            return unlocked;
        }

        private void SyncAfterAstralPassiveMutation()
        {
            RefreshHeroInfo();
            NotifyUnitEquipmentChanged();
            if (IsOpen && _activeTab == CharacterModalTab.Passives)
                RefreshActiveTabContent();
        }

        private void SetAstralToast(string message, bool isError)
        {
            _astralToastText = message ?? "";
            _astralToastIsError = isError;
            if (_astralToastLabel == null) return;
            if (string.IsNullOrWhiteSpace(_astralToastText))
            {
                _astralToastLabel.style.display = DisplayStyle.None;
                return;
            }
            _astralToastLabel.text = _astralToastText;
            _astralToastLabel.RemoveFromClassList("is-ok");
            _astralToastLabel.RemoveFromClassList("is-err");
            _astralToastLabel.AddToClassList(isError ? "is-err" : "is-ok");
            _astralToastLabel.style.display = DisplayStyle.Flex;
        }

        private string FormatAstralFailureReason(AstralPassiveNodeDefinition node, AstralUnlockFailureReason reason)
        {
            var board = AstralPassiveCatalog.GetBoard(node.BoardId);
            switch (reason)
            {
                case AstralUnlockFailureReason.BoardLevelLocked:
                    return LocAstral(
                        $"Requer Nv. {board.RequiredLevel} para desbloquear {GetBoardShortName(board)}.",
                        $"Requires Lv. {board.RequiredLevel} to unlock {GetBoardShortName(board)}.");
                case AstralUnlockFailureReason.AlreadyUnlocked:
                    return LocAstral("Este nó já está ativo.", "This node is already active.");
                case AstralUnlockFailureReason.NotAdjacentToActiveNode:
                    return LocAstral(
                        "Conecte primeiro um nó adjacente ativo a partir do Núcleo de Origem.",
                        "Activate an adjacent connected node from the Origin Core first.");
                case AstralUnlockFailureReason.InsufficientAstralPoints:
                    return LocAstral(
                        $"Pontos Astrais insuficientes (custo: {node.PointCost}).",
                        $"Insufficient Astral Points (cost: {node.PointCost}).");
                default:
                    return LocAstral("Não foi possível ativar este nó.", "Could not activate this node.");
            }
        }

        private void BuildPassivesView(VisualElement parent)
        {
            ClearAstralPassivesViewRefs();
            var unit = _unit ?? CreateDefaultHeroUnit();
            var board = AstralPassiveCatalog.GetBoard(_astralActiveBoard);
            if (string.IsNullOrEmpty(_astralSelectedNodeId) ||
                AstralPassiveCatalog.GetNode(_astralSelectedNodeId)?.BoardId != board.BoardId)
            {
                _astralSelectedNodeId = board.OriginNodeId;
            }

            var root = new VisualElement { name = "astral_passives_root" };
            root.AddToClassList("pd-astral-root");
            EnsureAstralPassivesStylesheet(root);

            var backdrop = new VisualElement { name = "astral_passives_backdrop", pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("pd-astral-backdrop");
            var bgTex = LoadAstralPassivesArt(PassivesBackdropResource);
            if (bgTex != null) backdrop.style.backgroundImage = new StyleBackground(bgTex);
            root.Add(backdrop);

            var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.AddToClassList("pd-astral-scrim");
            root.Add(scrim);

            var shell = new VisualElement { name = "astral_passives_shell" };
            shell.AddToClassList("pd-astral-shell");
            root.Add(shell);

            // 1. TOP BAR: MATRIZ ASTRAL · 5 CONSTELAÇÕES · RECURSOS
            shell.Add(BuildAstralTopBar(unit, board));

            // 2. CORPO PRINCIPAL: GRADE 9x7 À ESQUERDA + INSPETOR À DIREITA
            var body = new VisualElement { name = "astral_passives_body" };
            body.AddToClassList("pd-astral-body");
            shell.Add(body);

            body.Add(BuildAstralBoardStage(unit, board));
            body.Add(BuildAstralInspectorPanel(unit, board));

            parent.Add(root);
        }

        private VisualElement BuildAstralTopBar(CombatUnitState unit, AstralPassiveBoardDefinition activeBoard)
        {
            var topBar = new VisualElement { name = "astral_passives_topbar" };
            topBar.AddToClassList("pd-astral-topbar");

            var brand = new VisualElement();
            brand.AddToClassList("pd-astral-brand");
            var brandIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            brandIcon.AddToClassList("pd-astral-brand-icon");
            var tabTex = LoadAstralPassivesArt(PassivesTabIconResource);
            if (tabTex != null) brandIcon.style.backgroundImage = new StyleBackground(tabTex);
            brand.Add(brandIcon);

            var brandTitle = new Label(LocAstral("MATRIZ ASTRAL", "ASTRAL MATRIX"));
            brandTitle.AddToClassList("pd-astral-brand-title");
            brand.Add(brandTitle);
            topBar.Add(brand);

            // 5 Constelações no topo (Anu · Koor · Vael · Aurea · Éter) com emblema PNG exclusivo + badge BLOQUEADO
            var boardsRow = new VisualElement { name = "astral_boards_tabs" };
            boardsRow.AddToClassList("pd-astral-boards-row");
            var lockTex = LoadAstralPassivesArt(PassivesBoardLockedIconResource);
            var allBoards = AstralPassiveCatalog.AllBoards;
            for (int i = 0; i < allBoards.Count; i++)
            {
                var b = allBoards[i];
                bool unlocked = AstralPassiveEvaluator.IsBoardUnlocked(unit, b.BoardId);
                bool isActive = b.BoardId == activeBoard.BoardId;
                int activeCount = AstralPassiveEvaluator.GetActiveNodeCountInBoard(unit, b.BoardId);
                int boardTotalNodes = b.Nodes != null ? b.Nodes.Count : 47;

                string shortName = GetBoardShortName(b);
                string tooltipStatus = unlocked
                    ? LocAstral($"Desbloqueado ({activeCount}/{boardTotalNodes} nós)", $"Unlocked ({activeCount}/{boardTotalNodes} nodes)")
                    : LocAstral($"Bloqueado — requer Nv. {b.RequiredLevel} (clique para pré-visualizar)", $"Locked — requires Lv. {b.RequiredLevel} (click to preview)");

                var btn = new Button(() => SelectAstralBoard(b.BoardId))
                {
                    name = $"astral_board_tab_{b.BoardId}",
                    text = "",
                    tooltip = $"{GetBoardFullTitle(b)} ({tooltipStatus}) — {LocAstral(b.PrimaryHighlightsPt, b.PrimaryHighlightsEn)}"
                };
                btn.AddToClassList("pd-astral-board-tab");
                if (!unlocked) btn.AddToClassList("is-locked");
                if (isActive) btn.AddToClassList("is-active");

                // Medalhão visual exclusivo da constelação (+ mini cadeado PNG no canto quando bloqueada)
                var iconWrap = new VisualElement { name = $"astral_board_icon_wrap_{b.BoardId}", pickingMode = PickingMode.Ignore };
                iconWrap.AddToClassList("pd-astral-board-icon-wrap");
                if (isActive && unlocked)
                    iconWrap.style.borderTopColor = iconWrap.style.borderBottomColor =
                        iconWrap.style.borderLeftColor = iconWrap.style.borderRightColor = ParseBoardAccentColor(b.AccentHex, CosmicTheme.Cyan);

                var boardIcon = new VisualElement { name = $"astral_board_icon_{b.BoardId}", pickingMode = PickingMode.Ignore };
                boardIcon.AddToClassList("pd-astral-board-icon");
                var boardTex = LoadAstralPassivesArt(GetBoardIconResource(b.BoardId));
                if (boardTex != null) boardIcon.style.backgroundImage = new StyleBackground(boardTex);
                iconWrap.Add(boardIcon);

                if (!unlocked)
                {
                    var cornerLock = new VisualElement { name = $"astral_board_corner_lock_{b.BoardId}", pickingMode = PickingMode.Ignore };
                    cornerLock.AddToClassList("pd-astral-board-icon-lock-badge");
                    if (lockTex != null) cornerLock.style.backgroundImage = new StyleBackground(lockTex);
                    iconWrap.Add(cornerLock);
                }
                btn.Add(iconWrap);

                // Bloco de título + status explícito à frente do ícone
                var meta = new VisualElement { pickingMode = PickingMode.Ignore };
                meta.AddToClassList("pd-astral-board-meta");

                var headRow = new VisualElement { pickingMode = PickingMode.Ignore };
                headRow.AddToClassList("pd-astral-board-head-row");

                var nameLbl = new Label(shortName) { name = $"astral_board_name_{b.BoardId}", pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("pd-astral-board-name");
                headRow.Add(nameLbl);

                if (unlocked)
                {
                    var cntLbl = new Label($"({activeCount})") { pickingMode = PickingMode.Ignore };
                    cntLbl.AddToClassList("pd-astral-board-count");
                    headRow.Add(cntLbl);
                }
                else
                {
                    var reqLbl = new Label($"Nv.{b.RequiredLevel}") { pickingMode = PickingMode.Ignore };
                    reqLbl.AddToClassList("pd-astral-board-req");
                    headRow.Add(reqLbl);
                }
                meta.Add(headRow);

                if (unlocked)
                {
                    var subLbl = new Label(LocAstral($"{activeCount}/{boardTotalNodes} nós", $"{activeCount}/{boardTotalNodes} nodes"))
                    {
                        pickingMode = PickingMode.Ignore
                    };
                    subLbl.AddToClassList("pd-astral-board-sub-unlocked");
                    meta.Add(subLbl);
                }
                else
                {
                    var lockPill = new VisualElement { name = $"astral_board_lock_pill_{b.BoardId}", pickingMode = PickingMode.Ignore };
                    lockPill.AddToClassList("pd-astral-board-lock-pill");

                    var pillIcon = new VisualElement { name = $"astral_board_lock_icon_{b.BoardId}", pickingMode = PickingMode.Ignore };
                    pillIcon.AddToClassList("pd-astral-board-lock-icon");
                    if (lockTex != null) pillIcon.style.backgroundImage = new StyleBackground(lockTex);
                    lockPill.Add(pillIcon);

                    var pillText = new Label(LocAstral("BLOQUEADO", "LOCKED"))
                    {
                        name = $"astral_board_lock_label_{b.BoardId}",
                        pickingMode = PickingMode.Ignore
                    };
                    pillText.AddToClassList("pd-astral-board-lock-text");
                    lockPill.Add(pillText);
                    meta.Add(lockPill);
                }

                btn.Add(meta);
                boardsRow.Add(btn);
            }
            topBar.Add(boardsRow);

            // Chips de recursos (Nós no tabuleiro · Pontos Astrais disponíveis · Nível)
            var resources = new VisualElement { name = "astral_resources_row" };
            resources.AddToClassList("pd-astral-resources");

            int activeInBoard = AstralPassiveEvaluator.GetActiveNodeCountInBoard(unit, activeBoard.BoardId);
            int totalInBoard = activeBoard.Nodes.Count;
            int availPts = AstralPassiveEvaluator.GetAvailablePoints(unit);
            int totalPts = AstralPassiveEvaluator.GetTotalEarnedPoints(unit);

            resources.Add(BuildAstralResourceChip(
                "astral_nodes_chip",
                LocAstral($"Nós {activeInBoard}/{totalInBoard}", $"Nodes {activeInBoard}/{totalInBoard}"),
                gold: false,
                tooltip: LocAstral(
                    "Nós ativos no tabuleiro atual",
                    "Active nodes in the current board")));

            resources.Add(BuildAstralResourceChip(
                "astral_points_chip",
                LocAstral($"✦ {availPts} Pontos Astrais", $"✦ {availPts} Astral Points"),
                gold: true,
                tooltip: LocAstral(
                    $"Disponíveis: {availPts} · Total acumulado: {totalPts} (ganhos por nível e maestria de classes)",
                    $"Available: {availPts} · Total earned: {totalPts} (earned from hero level and mastered classes)")));

            resources.Add(BuildAstralResourceChip(
                "astral_level_chip",
                $"Nv. {Math.Max(1, unit.Level)}",
                gold: false,
                tooltip: LocAstral("Nível atual do personagem", "Current character level")));

            topBar.Add(resources);
            return topBar;
        }

        private static VisualElement BuildAstralResourceChip(string name, string text, bool gold, string tooltip)
        {
            var chip = new VisualElement { name = name, tooltip = tooltip };
            chip.AddToClassList("pd-astral-res-chip");
            if (gold) chip.AddToClassList("is-gold");
            var val = new Label(text) { pickingMode = PickingMode.Ignore };
            val.AddToClassList("pd-astral-res-val");
            chip.Add(val);
            return chip;
        }

        private VisualElement BuildAstralBoardStage(CombatUnitState unit, AstralPassiveBoardDefinition board)
        {
            var stage = new VisualElement { name = "astral_board_stage" };
            stage.AddToClassList("pd-astral-board-stage");
            _astralBoardStage = stage;

            bool boardUnlocked = AstralPassiveEvaluator.IsBoardUnlocked(unit, board.BoardId);

            // Camada de conduítes e astrolábio em Painter2D (60/30 FPS)
            var conduitLayer = new VisualElement { name = "astral_conduit_canvas", pickingMode = PickingMode.Ignore };
            conduitLayer.AddToClassList("pd-astral-canvas-layer");
            conduitLayer.generateVisualContent += ctx => PaintAstralBoardConduits(ctx, conduitLayer.contentRect, unit, board);
            _astralConduitLayer = conduitLayer;
            stage.Add(conduitLayer);

            // Camada dos 47 nós interativos
            var nodesLayer = new VisualElement { name = "astral_nodes_layer" };
            nodesLayer.AddToClassList("pd-astral-nodes-layer");
            _astralNodesLayer = nodesLayer;
            stage.Add(nodesLayer);

            for (int i = 0; i < board.Nodes.Count; i++)
            {
                var node = board.Nodes[i];
                var btn = CreateAstralNodeButton(unit, board, node);
                _astralNodeButtons[node.Id] = btn;
                nodesLayer.Add(btn);
            }

            // Banner de aviso quando o tabuleiro ainda está bloqueado por nível (mas permite inspecionar todos os nós!)
            if (!boardUnlocked)
            {
                var lockBanner = new VisualElement
                {
                    name = "astral_board_lock_banner",
                    pickingMode = PickingMode.Ignore
                };
                lockBanner.AddToClassList("pd-astral-lock-banner");

                var emblemEl = new VisualElement { pickingMode = PickingMode.Ignore };
                emblemEl.AddToClassList("pd-astral-lock-banner-emblem");
                var boardTex = LoadAstralPassivesArt(GetBoardIconResource(board.BoardId));
                if (boardTex != null) emblemEl.style.backgroundImage = new StyleBackground(boardTex);
                lockBanner.Add(emblemEl);

                var lockIconEl = new VisualElement { pickingMode = PickingMode.Ignore };
                lockIconEl.AddToClassList("pd-astral-lock-banner-lock");
                var lockTex = LoadAstralPassivesArt(PassivesBoardLockedIconResource);
                if (lockTex != null) lockIconEl.style.backgroundImage = new StyleBackground(lockTex);
                lockBanner.Add(lockIconEl);

                var lockTxt = new Label(LocAstral(
                    $"BLOQUEADO · {GetBoardFullTitle(board)} — Desbloqueia no Nv. {board.RequiredLevel} (pré-visualização liberada)",
                    $"LOCKED · {GetBoardFullTitle(board)} — Unlocks at Lv. {board.RequiredLevel} (preview available)"))
                {
                    pickingMode = PickingMode.Ignore
                };
                lockTxt.AddToClassList("pd-astral-lock-banner-text");
                lockBanner.Add(lockTxt);

                stage.Add(lockBanner);
            }

            // Legenda de progressão visual dos 5 tiers no rodapé do palco
            stage.Add(BuildAstralTierLegendStrip());

            // Tooltip flutuante ao passar o mouse sobre qualquer nó
            var tooltip = new VisualElement { name = "astral_hover_tooltip", pickingMode = PickingMode.Ignore };
            tooltip.AddToClassList("pd-astral-tooltip");
            _astralHoverTooltip = tooltip;
            stage.Add(tooltip);

            // Posicionamento responsivo inicial + realinhamento em resize
            LayoutAstralBoardNodes(board, 920f, 580f, boardUnlocked);
            stage.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (evt.newRect.width < 40f || evt.newRect.height < 40f) return;
                LayoutAstralBoardNodes(board, evt.newRect.width, evt.newRect.height, boardUnlocked);
            });
            stage.RegisterCallback<PointerLeaveEvent>(_ => HideAstralHoverTooltip());

            return stage;
        }

        private static VisualElement BuildAstralTierLegendStrip()
        {
            var strip = new VisualElement { name = "astral_tier_legend_strip", pickingMode = PickingMode.Ignore };
            strip.AddToClassList("pd-astral-legend-strip");

            var tiersRow = new VisualElement { pickingMode = PickingMode.Ignore };
            tiersRow.AddToClassList("pd-astral-legend-tiers");

            AddTierLegendItem(tiersRow, AstralNodeTier.Common, PassivesGlyphAtkResource, LocAstral("Comum", "Common"), null);
            AddTierLegendSep(tiersRow);
            AddTierLegendItem(tiersRow, AstralNodeTier.Rare, PassivesGlyphDefResource, LocAstral("Raro", "Rare"), "is-rare");
            AddTierLegendSep(tiersRow);
            AddTierLegendItem(tiersRow, AstralNodeTier.Epic, PassivesGlyphMagResource, LocAstral("Épico", "Epic"), "is-epic");
            AddTierLegendSep(tiersRow);
            AddTierLegendItem(tiersRow, AstralNodeTier.Keystone, PassivesGlyphKeystoneCrownResource, LocAstral("Pedra-Chave", "Keystone"), "is-keystone");
            AddTierLegendSep(tiersRow);
            AddTierLegendItem(tiersRow, AstralNodeTier.Origin, PassivesGlyphOriginStarResource, LocAstral("Origem", "Origin"), "is-origin");

            strip.Add(tiersRow);

            var hint = new Label(LocAstral("[Duplo clique / F] Ativar", "[Double-click / F] Activate"))
            {
                pickingMode = PickingMode.Ignore
            };
            hint.AddToClassList("pd-astral-legend-hint");
            strip.Add(hint);

            return strip;
        }

        private static void AddTierLegendItem(VisualElement host, AstralNodeTier tier, string iconRes, string label, string labelClass)
        {
            var item = new VisualElement { pickingMode = PickingMode.Ignore };
            item.AddToClassList("pd-astral-legend-item");

            var sock = new VisualElement { pickingMode = PickingMode.Ignore };
            sock.AddToClassList("pd-astral-legend-socket");
            var sockTex = LoadAstralPassivesArt(GetNodeSocketResource(tier));
            if (sockTex != null) sock.style.backgroundImage = new StyleBackground(sockTex);

            var iconTex = LoadAstralPassivesArt(iconRes);
            if (iconTex != null)
            {
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("pd-astral-legend-icon");
                float pct = GetNodeIconScalePercent(tier);
                icon.style.width = Length.Percent(pct);
                icon.style.height = Length.Percent(pct);
                icon.style.backgroundImage = new StyleBackground(iconTex);
                sock.Add(icon);
            }
            item.Add(sock);

            var lbl = new Label(label) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("pd-astral-legend-label");
            if (!string.IsNullOrEmpty(labelClass)) lbl.AddToClassList(labelClass);
            item.Add(lbl);

            host.Add(item);
        }

        private static void AddTierLegendSep(VisualElement host)
        {
            var sep = new VisualElement { pickingMode = PickingMode.Ignore };
            sep.AddToClassList("pd-astral-legend-sep");
            host.Add(sep);
        }

        private Button CreateAstralNodeButton(
            CombatUnitState unit,
            AstralPassiveBoardDefinition board,
            AstralPassiveNodeDefinition node)
        {
            bool isActive = AstralPassiveEvaluator.IsNodeActive(unit, node.Id);
            bool canUnlock = !isActive && AstralPassiveEvaluator.CanUnlockNode(unit, node.Id, out _);
            bool isAdjacent = !isActive && AstralPassiveEvaluator.IsBoardUnlocked(unit, board.BoardId) &&
                              AstralPassiveEvaluator.IsAdjacentToActiveNode(unit, node);
            bool isSelected = string.Equals(node.Id, _astralSelectedNodeId, StringComparison.OrdinalIgnoreCase);

            var btn = new Button(() => OnAstralNodeClicked(node))
            {
                name = $"astral_node_{node.Id}"
            };
            btn.AddToClassList("pd-astral-node-btn");
            if (isSelected) btn.AddToClassList("is-selected");

            // Borda escalonada RGBA por tier (preserva cores e detalhes mesmo em pré-visualização!)
            var socket = new VisualElement { pickingMode = PickingMode.Ignore };
            socket.AddToClassList("pd-astral-node-socket");
            var sockTex = LoadAstralPassivesArt(GetNodeSocketResource(node.Tier));
            if (sockTex != null) socket.style.backgroundImage = new StyleBackground(sockTex);
            if (isActive)
            {
                socket.style.opacity = 1.0f;
                socket.style.unityBackgroundImageTintColor = Color.white;
            }
            else if (canUnlock)
            {
                socket.style.opacity = 0.98f;
                socket.style.unityBackgroundImageTintColor = Color.white;
            }
            else if (isAdjacent)
            {
                socket.style.opacity = 0.92f;
                socket.style.unityBackgroundImageTintColor = new Color(0.92f, 0.95f, 1f, 1f);
            }
            else
            {
                socket.style.opacity = GetInactiveSocketOpacity(node.Tier);
                socket.style.unityBackgroundImageTintColor = new Color(0.84f, 0.88f, 0.96f, 1f);
            }
            btn.Add(socket);

            // Ícone pintado intuitivo correspondente ao bônus real dominante do nó (fallback Painter2D)
            btn.Add(BuildAstralNodeIconElement(node, board, isActive, canUnlock, isAdjacent));

            btn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _astralHoveredNodeId = node.Id;
                ShowAstralHoverTooltip(unit, board, node);
            });
            btn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (string.Equals(_astralHoveredNodeId, node.Id, StringComparison.OrdinalIgnoreCase))
                    HideAstralHoverTooltip();
            });

            return btn;
        }

        private void OnAstralNodeClicked(AstralPassiveNodeDefinition node)
        {
            if (node == null) return;
            float now = Time.unscaledTime;
            bool isDoubleClick = string.Equals(_lastAstralNodeClickedId, node.Id, StringComparison.OrdinalIgnoreCase) &&
                                 (now - _lastAstralNodeClickTime) <= 0.36f;
            _lastAstralNodeClickedId = node.Id;
            _lastAstralNodeClickTime = now;

            _astralSelectedNodeId = node.Id;
            _astralInspectorSubTab = 0;

            if (isDoubleClick && _unit != null && !AstralPassiveEvaluator.IsNodeActive(_unit, node.Id))
            {
                if (TryUnlockSelectedAstralNode())
                    return;
            }

            RefreshActiveTabContent();
        }

        private void LayoutAstralBoardNodes(AstralPassiveBoardDefinition board, float stageW, float stageH, bool boardUnlocked)
        {
            if (board == null) return;
            float padX = 36f;
            float topPad = boardUnlocked ? 26f : 56f;
            float bottomPad = 52f;
            float availW = Mathf.Max(180f, stageW - padX * 2f);
            float availH = Mathf.Max(140f, stageH - topPad - bottomPad);

            float cellW = availW / AstralPassiveBoardDefinition.GridColumns;
            float cellH = availH / AstralPassiveBoardDefinition.GridRows;
            float step = Mathf.Clamp(Mathf.Min(cellW, cellH), 42f, 94f);

            float gridW = step * AstralPassiveBoardDefinition.GridColumns;
            float gridH = step * AstralPassiveBoardDefinition.GridRows;
            float originX = (stageW - gridW) * 0.5f;
            float originY = topPad + (availH - gridH) * 0.5f;

            _astralNodeCenters.Clear();
            _astralNodeSizes.Clear();

            for (int i = 0; i < board.Nodes.Count; i++)
            {
                var node = board.Nodes[i];
                float cx = originX + (node.Col + 0.5f) * step;
                float cy = originY + (node.Row + 0.5f) * step;

                float sizeRatio = node.Tier switch
                {
                    AstralNodeTier.Origin => 1.10f,
                    AstralNodeTier.Keystone => 1.08f,
                    AstralNodeTier.Epic => 0.92f,
                    AstralNodeTier.Rare => 0.80f,
                    _ => 0.70f
                };
                float size = step * sizeRatio;

                _astralNodeCenters[node.Id] = new Vector2(cx, cy);
                _astralNodeSizes[node.Id] = size;

                if (_astralNodeButtons.TryGetValue(node.Id, out var btn) && btn != null)
                {
                    btn.style.left = cx - size * 0.5f;
                    btn.style.top = cy - size * 0.5f;
                    btn.style.width = size;
                    btn.style.height = size;
                }
            }

            _astralConduitLayer?.MarkDirtyRepaint();
        }

        private void PaintAstralBoardConduits(
            MeshGenerationContext ctx,
            Rect rect,
            CombatUnitState unit,
            AstralPassiveBoardDefinition board)
        {
            if (rect.width < 20f || rect.height < 20f || board == null) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            float t = Application.isPlaying ? Time.unscaledTime : 0.45f;
            Color accent = ParseBoardAccentColor(board.AccentHex, CosmicTheme.Cyan);
            Color gold = new Color(0.96f, 0.80f, 0.36f, 1f);
            Color violet = new Color(0.72f, 0.42f, 1.0f, 1f);
            Color teal = new Color(0.24f, 0.88f, 0.82f, 1f);

            // 1. Arquitetura celestial de astrolábio centrada no Núcleo de Origem
            Vector2 center = _astralNodeCenters.TryGetValue(board.OriginNodeId, out var oc)
                ? oc
                : new Vector2(rect.width * 0.5f, rect.height * 0.5f);
            float baseRadius = Mathf.Min(rect.width, rect.height) * 0.38f;

            // Raios diagonais sutis ligando a Origem às 4 Pedras-Chave
            p.lineWidth = 1.0f;
            p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.09f);
            for (int i = 0; i < board.Nodes.Count; i++)
            {
                var n = board.Nodes[i];
                if (n.Tier != AstralNodeTier.Keystone) continue;
                if (!_astralNodeCenters.TryGetValue(n.Id, out var kc)) continue;
                p.BeginPath(); p.MoveTo(center); p.LineTo(kc); p.Stroke();
            }

            p.lineWidth = 1.15f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.14f);
            p.BeginPath(); p.Arc(center, baseRadius * 0.46f, 0f, 360f); p.Stroke();
            p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.15f);
            p.BeginPath(); p.Arc(center, baseRadius * 0.78f, 0f, 360f); p.Stroke();
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.11f);
            p.BeginPath(); p.Arc(center, baseRadius * 1.08f, 0f, 360f); p.Stroke();

            // Marcações radiais delicadas no anel celestial
            p.lineWidth = 1.0f;
            p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.18f);
            for (int k = 0; k < 24; k++)
            {
                float ang = (k * 15f) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float inner = (k % 3 == 0) ? baseRadius * 0.73f : baseRadius * 0.755f;
                p.BeginPath(); p.MoveTo(center + dir * inner); p.LineTo(center + dir * (baseRadius * 0.805f)); p.Stroke();
            }

            // Arcos giratórios lentos no anel externo
            float rotDeg = (t * 9f) % 360f;
            p.lineWidth = 2.0f;
            p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.25f);
            for (int k = 0; k < 4; k++)
            {
                float a0 = rotDeg + k * 90f;
                p.BeginPath(); p.Arc(center, baseRadius * 0.78f, a0, a0 + 28f); p.Stroke();
            }

            // Cruzes sutis nos cantos da moldura do palco
            float cOff = 18f, cLen = 10f;
            p.lineWidth = 1.2f;
            p.strokeColor = new Color(gold.r, gold.g, gold.b, 0.22f);
            float rw = rect.width, rh = rect.height;
            p.BeginPath();
            p.MoveTo(new Vector2(cOff, cOff + cLen)); p.LineTo(new Vector2(cOff, cOff)); p.LineTo(new Vector2(cOff + cLen, cOff));
            p.MoveTo(new Vector2(rw - cOff - cLen, cOff)); p.LineTo(new Vector2(rw - cOff, cOff)); p.LineTo(new Vector2(rw - cOff, cOff + cLen));
            p.MoveTo(new Vector2(cOff, rh - 44f - cLen)); p.LineTo(new Vector2(cOff, rh - 44f)); p.LineTo(new Vector2(cOff + cLen, rh - 44f));
            p.MoveTo(new Vector2(rw - cOff - cLen, rh - 44f)); p.LineTo(new Vector2(rw - cOff, rh - 44f)); p.LineTo(new Vector2(rw - cOff, rh - 44f - cLen));
            p.Stroke();

            // 2. Conduítes ortogonais entre todos os pares adjacentes
            bool boardUnlocked = AstralPassiveEvaluator.IsBoardUnlocked(unit, board.BoardId);
            for (int i = 0; i < board.Edges.Count; i++)
            {
                var edge = board.Edges[i];
                if (!_astralNodeCenters.TryGetValue(edge.FromNodeId, out var p1)) continue;
                if (!_astralNodeCenters.TryGetValue(edge.ToNodeId, out var p2)) continue;

                bool aActive = AstralPassiveEvaluator.IsNodeActive(unit, edge.FromNodeId);
                bool bActive = AstralPassiveEvaluator.IsNodeActive(unit, edge.ToNodeId);

                if (aActive && bActive)
                {
                    // Conduíte energizado (dupla passagem: halo + núcleo luminoso + fóton viajante)
                    p.lineWidth = 6.5f;
                    p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.26f);
                    p.BeginPath(); p.MoveTo(p1); p.LineTo(p2); p.Stroke();

                    p.lineWidth = 2.4f;
                    p.strokeColor = Color.Lerp(accent, gold, 0.35f);
                    p.BeginPath(); p.MoveTo(p1); p.LineTo(p2); p.Stroke();

                    float phase = (t * 0.65f + (i * 0.13f)) % 1f;
                    Vector2 photon = Vector2.Lerp(p1, p2, phase);
                    p.fillColor = new Color(1f, 0.97f, 0.85f, 0.90f);
                    p.BeginPath(); p.Arc(photon, 2.4f, 0f, 360f); p.Fill();
                }
                else if (boardUnlocked && (aActive || bActive))
                {
                    // Fronteira alcançável (pulso ciano suave convidando a próxima conexão)
                    float pulse = 0.45f + 0.25f * Mathf.Sin(t * 3.0f + i * 0.5f);
                    p.lineWidth = 4.2f;
                    p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.14f * pulse);
                    p.BeginPath(); p.MoveTo(p1); p.LineTo(p2); p.Stroke();

                    p.lineWidth = 1.8f;
                    p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.52f * pulse);
                    p.BeginPath(); p.MoveTo(p1); p.LineTo(p2); p.Stroke();
                }
                else
                {
                    // Conduíte dormente
                    p.lineWidth = 1.8f;
                    p.strokeColor = new Color(0.36f, 0.50f, 0.70f, 0.28f);
                    p.BeginPath(); p.MoveTo(p1); p.LineTo(p2); p.Stroke();
                }
            }

            // 3. Auras épicas de tier + halos de estado atrás dos nós
            for (int i = 0; i < board.Nodes.Count; i++)
            {
                var node = board.Nodes[i];
                if (!_astralNodeCenters.TryGetValue(node.Id, out var c)) continue;
                float sz = _astralNodeSizes.TryGetValue(node.Id, out var s) ? s : 48f;
                float r = sz * 0.5f;

                bool isActive = AstralPassiveEvaluator.IsNodeActive(unit, node.Id);
                bool canUnlock = !isActive && AstralPassiveEvaluator.CanUnlockNode(unit, node.Id, out _);
                bool isSelected = string.Equals(node.Id, _astralSelectedNodeId, StringComparison.OrdinalIgnoreCase);

                // Auras assinatura etéreas para Épico, Pedra-Chave e Origem (glow em 3 camadas suaves, sem disco duro!)
                if (node.Tier == AstralNodeTier.Epic)
                {
                    float eb = 0.70f + 0.30f * Mathf.Sin(t * 2.4f + i * 0.9f);
                    float ea = (isActive ? 0.11f : 0.055f) * eb;
                    p.fillColor = new Color(violet.r, violet.g, violet.b, ea * 0.45f);
                    p.BeginPath(); p.Arc(c, r * 1.18f, 0f, 360f); p.Fill();
                    p.fillColor = new Color(violet.r, violet.g, violet.b, ea * 0.85f);
                    p.BeginPath(); p.Arc(c, r * 0.96f, 0f, 360f); p.Fill();
                    p.fillColor = new Color(violet.r, violet.g, violet.b, ea * 1.15f);
                    p.BeginPath(); p.Arc(c, r * 0.74f, 0f, 360f); p.Fill();
                    float eRot = (t * 14f + i * 60f) % 360f;
                    p.lineWidth = 1.1f;
                    p.strokeColor = new Color(violet.r, violet.g, violet.b, (isActive ? 0.48f : 0.24f) * eb);
                    p.BeginPath(); p.Arc(c, r * 1.02f, eRot, eRot + 24f); p.Stroke();
                    p.BeginPath(); p.Arc(c, r * 1.02f, eRot + 180f, eRot + 204f); p.Stroke();
                }
                else if (node.Tier == AstralNodeTier.Keystone)
                {
                    float kb = 0.74f + 0.26f * Mathf.Sin(t * 2.8f + i * 1.1f);
                    float ka = (isActive ? 0.13f : 0.07f) * kb;
                    p.fillColor = new Color(gold.r, gold.g * 0.78f, 0.20f, ka * 0.42f);
                    p.BeginPath(); p.Arc(c, r * 1.24f, 0f, 360f); p.Fill();
                    p.fillColor = new Color(gold.r, gold.g * 0.85f, 0.26f, ka * 0.80f);
                    p.BeginPath(); p.Arc(c, r * 1.00f, 0f, 360f); p.Fill();
                    p.fillColor = new Color(1f, 0.90f, 0.52f, ka * 1.10f);
                    p.BeginPath(); p.Arc(c, r * 0.76f, 0f, 360f); p.Fill();
                    float kRot = (t * 20f + i * 45f) % 360f;
                    p.lineWidth = 1.25f;
                    p.strokeColor = new Color(gold.r, gold.g, gold.b, (isActive ? 0.58f : 0.28f) * kb);
                    p.BeginPath(); p.Arc(c, r * 1.08f, kRot, kRot + 34f); p.Stroke();
                    p.BeginPath(); p.Arc(c, r * 1.08f, kRot + 180f, kRot + 214f); p.Stroke();
                }
                else if (node.Tier == AstralNodeTier.Origin)
                {
                    float ob = 0.76f + 0.24f * Mathf.Sin(t * 2.1f);
                    float oa = (isActive ? 0.13f : 0.065f) * ob;
                    p.fillColor = new Color(teal.r, teal.g, teal.b, oa * 0.42f);
                    p.BeginPath(); p.Arc(c, r * 1.22f, 0f, 360f); p.Fill();
                    p.fillColor = new Color(teal.r, teal.g, teal.b, oa * 0.82f);
                    p.BeginPath(); p.Arc(c, r * 0.98f, 0f, 360f); p.Fill();
                    p.fillColor = new Color(gold.r, gold.g, gold.b, oa * 0.75f);
                    p.BeginPath(); p.Arc(c, r * 0.74f, 0f, 360f); p.Fill();
                    float oRot = (-t * 16f) % 360f;
                    p.lineWidth = 1.4f;
                    p.strokeColor = new Color(gold.r, gold.g, gold.b, (isActive ? 0.64f : 0.36f) * ob);
                    p.BeginPath(); p.Arc(c, r * 1.07f, oRot, oRot + 58f); p.Stroke();
                    p.BeginPath(); p.Arc(c, r * 1.07f, oRot + 180f, oRot + 238f); p.Stroke();
                }

                if (isActive)
                {
                    bool isMajor = node.Tier == AstralNodeTier.Keystone || node.Tier == AstralNodeTier.Origin;
                    Color glowCol = isMajor ? gold : accent;

                    // Fogo Cósmico procedural atrás do nó ativo (aura + chamas + brasas + faíscas)
                    int seed = i * 7919 + ((int)board.BoardId + 1) * 104729;
                    PaintAstralCosmicFire(p, c, r, glowCol, isMajor, t, seed);

                    float breathe = 0.10f + 0.05f * Mathf.Sin(t * 2.2f + i * 0.37f);
                    p.fillColor = new Color(glowCol.r, glowCol.g, glowCol.b, breathe);
                    p.BeginPath(); p.Arc(c, r * 1.08f, 0f, 360f); p.Fill();
                }
                else if (canUnlock)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.6f + i * 0.4f);
                    p.lineWidth = 1.7f;
                    p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.35f + 0.40f * pulse);
                    p.BeginPath(); p.Arc(c, r * (1.03f + 0.06f * pulse), 0f, 360f); p.Stroke();
                }

                if (isSelected)
                {
                    p.lineWidth = 2.4f;
                    p.strokeColor = new Color(1f, 0.87f, 0.45f, 0.96f);
                    p.BeginPath(); p.Arc(c, r * 1.14f, 0f, 360f); p.Stroke();

                    float selRot = (t * 48f) % 360f;
                    p.lineWidth = 1.8f;
                    p.strokeColor = new Color(accent.r, accent.g, accent.b, 0.88f);
                    p.BeginPath(); p.Arc(c, r * 1.24f, selRot, selRot + 58f); p.Stroke();
                    p.BeginPath(); p.Arc(c, r * 1.24f, selRot + 180f, selRot + 238f); p.Stroke();
                }

                if (string.Equals(node.Id, _astralJustUnlockedNodeId, StringComparison.OrdinalIgnoreCase))
                {
                    float elapsed = t - _astralJustUnlockedTime;
                    if (elapsed >= 0f && elapsed < 0.75f)
                    {
                        float k = elapsed / 0.75f;
                        p.lineWidth = Mathf.Lerp(3.5f, 0.8f, k);
                        p.strokeColor = new Color(1f, 0.90f, 0.48f, 1f - k);
                        p.BeginPath(); p.Arc(c, r * (1.0f + k * 1.1f), 0f, 360f); p.Stroke();
                    }
                }
            }
        }

        /// <summary>Hash PCG determinístico em [0,1) — pseudo-aleatório estável por nó/partícula, sem alocação.</summary>
        private static float AstralFireHash01(int n)
        {
            unchecked
            {
                uint x = (uint)n * 747796405u + 2891336453u;
                x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFFFu) / 16777216f;
            }
        }

        /// <summary>
        /// Fogo Cósmico AAA atrás de um nó ativo da Matriz Astral (desenhado na camada de conduítes,
        /// que fica ATRÁS dos soquetes). Camadas: aura respirante → línguas de chama externas (franja)
        /// → núcleo incandescente → anel de calor → brasas subindo com balanço → faíscas estelares.
        /// Tudo em Painter2D, 30 FPS (UpdateAstralPassivesVfx), determinístico por <paramref name="seed"/>.
        /// </summary>
        private static void PaintAstralCosmicFire(
            Painter2D p,
            Vector2 c,
            float r,
            Color baseCol,
            bool isMajor,
            float t,
            int seed)
        {
            if (p == null || r < 4f) return;

            Color white = Color.white;
            Color violet = new Color(0.62f, 0.36f, 1.0f, 1f);
            Color fringe = isMajor ? new Color(1.0f, 0.42f, 0.12f, 1f) : Color.Lerp(baseCol, violet, 0.30f);
            Color mid = isMajor ? new Color(0.98f, 0.78f, 0.30f, 1f) : baseCol;
            Color core = isMajor ? new Color(1.0f, 0.96f, 0.82f, 1f) : Color.Lerp(baseCol, white, 0.78f);
            float seedF = (seed % 9973) * 0.0137f;
            Vector2 up = new Vector2(0f, -1f);

            // 1. Aura cósmica respirante (3 discos suaves deslocados para cima, como calor subindo)
            float breath = 0.5f + 0.5f * Mathf.Sin(t * 2.6f + seedF);
            for (int k = 0; k < 3; k++)
            {
                float kr = r * (1.62f - k * 0.18f + 0.05f * breath);
                float ka = (0.06f + k * 0.04f) * (0.75f + 0.25f * breath);
                Vector2 kc = c + up * (r * (0.16f - k * 0.04f));
                p.fillColor = new Color(fringe.r, fringe.g, fringe.b, ka);
                p.BeginPath(); p.Arc(kc, kr, 0f, 360f); p.Fill();
            }

            // 2. Línguas de chama radiais curvando para cima (franja externa → corpo quente → núcleo branco-incandescente)
            int tongues = isMajor ? 11 : 8;
            for (int layer = 0; layer < 3; layer++)
            {
                Color fc = layer == 0 ? fringe : (layer == 1 ? Color.Lerp(mid, core, 0.55f) : core);
                float alpha = layer == 0 ? 0.42f : (layer == 1 ? 0.62f : 0.75f);
                float widthMul = layer == 0 ? 1f : (layer == 1 ? 0.55f : 0.28f);
                float lenMul = layer == 0 ? 1f : (layer == 1 ? 0.66f : 0.38f);

                for (int k = 0; k < tongues; k++)
                {
                    float h1 = AstralFireHash01(seed + k * 131);
                    float h2 = AstralFireHash01(seed + k * 131 + 17);
                    float h3 = AstralFireHash01(seed + k * 131 + 53);

                    float theta = ((k + h1 * 0.35f) / tongues) * Mathf.PI * 2f;
                    Vector2 d = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
                    Vector2 n = new Vector2(-d.y, d.x);
                    float upness = 0.5f - 0.5f * d.y; // 1 no topo, 0 na base

                    float flicker = 0.72f + 0.28f * Mathf.Sin(t * (6.0f + 3.0f * h3) + h1 * 6.283f + seedF)
                                    + 0.30f * (Mathf.PerlinNoise(t * 2.2f + h2 * 10f, seedF + k) - 0.5f);
                    float len = r * (0.55f + 0.60f * h2) * Mathf.Max(0.30f, flicker)
                                * Mathf.Lerp(0.35f, 1.45f, upness) * lenMul;
                    float w = r * 0.30f * widthMul;

                    Vector2 tipDir = (d + up * (0.9f * (0.3f + 0.7f * upness))).normalized;
                    float sway = r * 0.11f * Mathf.Sin(t * 4.3f + h3 * 6.283f + seedF);

                    Vector2 b = c + d * (r * 0.90f);
                    Vector2 bl = b - n * w;
                    Vector2 br = b + n * w;
                    Vector2 tip = b + tipDir * len + n * sway;
                    Vector2 cl = b - n * (w * 0.85f) + tipDir * (len * 0.48f) + n * (sway * 0.35f);
                    Vector2 cr = b + n * (w * 0.85f) + tipDir * (len * 0.56f) + n * (sway * 0.60f);

                    p.fillColor = new Color(fc.r, fc.g, fc.b, alpha * (0.70f + 0.30f * upness));
                    p.BeginPath();
                    p.MoveTo(bl);
                    p.QuadraticCurveTo(cl, tip);
                    p.QuadraticCurveTo(cr, br);
                    p.LineTo(b - d * (r * 0.12f));
                    p.ClosePath();
                    p.Fill();
                }
            }

            // 2b. Pluma central alta (labareda principal subindo do topo do nó)
            {
                float plumeFlick = 0.80f + 0.20f * Mathf.Sin(t * 5.1f + seedF)
                                   + 0.25f * (Mathf.PerlinNoise(t * 1.7f, seedF) - 0.5f);
                float plumeLen = r * (isMajor ? 2.0f : 1.6f) * plumeFlick;
                float plumeW = r * (isMajor ? 0.50f : 0.42f);
                float sway = r * 0.16f * Mathf.Sin(t * 3.1f + seedF * 1.7f);
                Vector2 b = c + up * (r * 0.55f);
                for (int layer = 0; layer < 3; layer++)
                {
                    float m = layer == 0 ? 1f : (layer == 1 ? 0.58f : 0.30f);
                    Color fc = layer == 0 ? fringe : (layer == 1 ? Color.Lerp(mid, core, 0.6f) : core);
                    Vector2 lt = b + up * (plumeLen * m) + new Vector2(sway * m, 0f);
                    p.fillColor = new Color(fc.r, fc.g, fc.b, layer == 0 ? 0.36f : (layer == 1 ? 0.55f : 0.72f));
                    p.BeginPath();
                    p.MoveTo(b + new Vector2(-plumeW * m, 0f));
                    p.QuadraticCurveTo(b + new Vector2(-plumeW * 0.8f * m + sway * 0.4f, -plumeLen * 0.55f * m), lt);
                    p.QuadraticCurveTo(b + new Vector2(plumeW * 0.8f * m + sway * 0.7f, -plumeLen * 0.45f * m), b + new Vector2(plumeW * m, 0f));
                    p.ClosePath();
                    p.Fill();
                }
            }

            // 3. Anel de calor incandescente colado ao soquete
            float heat = 0.5f + 0.5f * Mathf.Sin(t * 7.3f + seedF * 2.1f);
            p.lineWidth = 2.2f;
            p.strokeColor = new Color(core.r, core.g, core.b, 0.30f + 0.25f * heat);
            p.BeginPath(); p.Arc(c, r * 1.00f, 0f, 360f); p.Stroke();
            p.lineWidth = 4.5f;
            p.strokeColor = new Color(mid.r, mid.g, mid.b, 0.14f + 0.10f * heat);
            p.BeginPath(); p.Arc(c, r * 1.04f, 0f, 360f); p.Stroke();

            // 4. Brasas / pingos de fogo subindo com balanço senoidal e esfriando de branco-quente para a cor do tabuleiro
            int embers = isMajor ? 16 : 11;
            for (int k = 0; k < embers; k++)
            {
                float h1 = AstralFireHash01(seed * 3 + k * 977 + 5);
                float h2 = AstralFireHash01(seed * 3 + k * 977 + 41);
                float h3 = AstralFireHash01(seed * 3 + k * 977 + 89);

                float speed = 0.30f + 0.42f * h2;
                float phase = t * speed + h1;
                phase -= Mathf.Floor(phase);

                float x = c.x + (h3 - 0.5f) * r * 1.5f
                          + Mathf.Sin(t * 2.4f + h1 * 6.283f) * r * 0.22f * phase;
                float y = c.y + r * 0.35f - phase * r * (3.0f + 1.0f * h2);
                float fadeIn = Mathf.Clamp01(phase * 6f);
                float life = 1f - phase;
                float a = fadeIn * life * life;
                if (a < 0.02f) continue;

                float size = Mathf.Lerp(3.4f, 1.0f, phase) * (0.70f + 0.60f * h3) * (isMajor ? 1.15f : 1f);
                Color ec = Color.Lerp(core, fringe, Mathf.Clamp01(phase * 1.3f));
                Vector2 ep = new Vector2(x, y);

                p.fillColor = new Color(ec.r, ec.g, ec.b, a * 0.30f);
                p.BeginPath(); p.Arc(ep, size * 2.6f, 0f, 360f); p.Fill();
                p.fillColor = new Color(ec.r, ec.g, ec.b, Mathf.Min(1f, a * 1.1f));
                p.BeginPath(); p.Arc(ep, size, 0f, 360f); p.Fill();
            }

            // 5. Faíscas estelares cintilantes (estrela de 4 pontas) orbitando a chama
            int sparks = isMajor ? 4 : 2;
            p.lineWidth = 1.2f;
            for (int k = 0; k < sparks; k++)
            {
                float h1 = AstralFireHash01(seed * 7 + k * 613 + 3);
                float h2 = AstralFireHash01(seed * 7 + k * 613 + 29);
                float tw = Mathf.Sin(t * (3.2f + 2.5f * h2) + h1 * 20f);
                if (tw <= 0.15f) continue;
                tw = tw * tw * tw;

                float ang = h1 * Mathf.PI * 2f + t * 0.6f * (h2 > 0.5f ? 1f : -1f);
                float dist = r * (1.25f + 0.45f * h2);
                Vector2 sp = c + new Vector2(Mathf.Cos(ang) * dist, Mathf.Sin(ang) * dist * 0.85f - r * 0.25f);
                float arm = (2.5f + 3.5f * h2) * (0.6f + 0.4f * tw);

                p.strokeColor = new Color(core.r, core.g, core.b, 0.85f * tw);
                p.BeginPath(); p.MoveTo(sp + new Vector2(-arm, 0f)); p.LineTo(sp + new Vector2(arm, 0f)); p.Stroke();
                p.BeginPath(); p.MoveTo(sp + new Vector2(0f, -arm)); p.LineTo(sp + new Vector2(0f, arm)); p.Stroke();
                p.fillColor = new Color(white.r, white.g, white.b, 0.9f * tw);
                p.BeginPath(); p.Arc(sp, 1.1f, 0f, 360f); p.Fill();
            }
        }

        private static void PaintAstralArchetypeGlyph(
            MeshGenerationContext ctx,
            Rect rect,
            AstralNodeArchetype archetype,
            AstralNodeTier tier,
            bool isActive,
            bool canUnlock,
            Color boardAccent)
        {
            if (rect.width < 8f || rect.height < 8f) return;
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            Vector2 c = rect.center;
            float r = Mathf.Min(rect.width, rect.height) * 0.25f;

            Color gold = new Color(0.99f, 0.86f, 0.48f, 1f);
            Color fg;
            if (isActive)
                fg = (tier == AstralNodeTier.Keystone || tier == AstralNodeTier.Origin) ? gold : Color.Lerp(boardAccent, Color.white, 0.42f);
            else if (canUnlock)
                fg = new Color(0.74f, 0.92f, 1.0f, 0.92f);
            else
                fg = new Color(0.55f, 0.65f, 0.78f, 0.56f);

            p.strokeColor = fg;
            p.fillColor = new Color(fg.r, fg.g, fg.b, isActive ? 0.30f : 0.14f);
            p.lineWidth = Mathf.Clamp(rect.width * 0.044f, 1.6f, 3.2f);

            switch (archetype)
            {
                case AstralNodeArchetype.Core:
                    // Estrela galáctica de 4 pontas + núcleo brilhante
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x, c.y - r * 1.15f));
                    p.LineTo(new Vector2(c.x + r * 0.32f, c.y - r * 0.32f));
                    p.LineTo(new Vector2(c.x + r * 1.15f, c.y));
                    p.LineTo(new Vector2(c.x + r * 0.32f, c.y + r * 0.32f));
                    p.LineTo(new Vector2(c.x, c.y + r * 1.15f));
                    p.LineTo(new Vector2(c.x - r * 0.32f, c.y + r * 0.32f));
                    p.LineTo(new Vector2(c.x - r * 1.15f, c.y));
                    p.LineTo(new Vector2(c.x - r * 0.32f, c.y - r * 0.32f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();
                    p.fillColor = fg;
                    p.BeginPath(); p.Arc(c, r * 0.24f, 0f, 360f); p.Fill();
                    break;

                case AstralNodeArchetype.Offense:
                    // Lâmina diagonal estelar com guarda
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - r * 0.78f, c.y + r * 0.78f));
                    p.LineTo(new Vector2(c.x + r * 0.82f, c.y - r * 0.82f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - r * 0.62f, c.y + r * 0.18f));
                    p.LineTo(new Vector2(c.x - r * 0.18f, c.y + r * 0.62f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x + r * 0.82f, c.y - r * 0.82f));
                    p.LineTo(new Vector2(c.x + r * 0.25f, c.y - r * 0.72f));
                    p.MoveTo(new Vector2(c.x + r * 0.82f, c.y - r * 0.82f));
                    p.LineTo(new Vector2(c.x + r * 0.72f, c.y - r * 0.25f));
                    p.Stroke();
                    break;

                case AstralNodeArchetype.Defense:
                    // Escudo hexagonal cósmico
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x, c.y - r * 0.95f));
                    p.LineTo(new Vector2(c.x + r * 0.82f, c.y - r * 0.45f));
                    p.LineTo(new Vector2(c.x + r * 0.68f, c.y + r * 0.42f));
                    p.LineTo(new Vector2(c.x, c.y + r * 1.00f));
                    p.LineTo(new Vector2(c.x - r * 0.68f, c.y + r * 0.42f));
                    p.LineTo(new Vector2(c.x - r * 0.82f, c.y - r * 0.45f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();
                    break;

                case AstralNodeArchetype.Vitality:
                    // Cruz vital cristalina / pulso de vida
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x, c.y - r * 0.88f));
                    p.LineTo(new Vector2(c.x, c.y + r * 0.88f));
                    p.MoveTo(new Vector2(c.x - r * 0.88f, c.y));
                    p.LineTo(new Vector2(c.x + r * 0.88f, c.y));
                    p.Stroke();
                    p.BeginPath(); p.Arc(c, r * 0.48f, 0f, 360f); p.Fill(); p.Stroke();
                    break;

                case AstralNodeArchetype.Arcane:
                    // Cristal prismático facetado
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x, c.y - r * 1.05f));
                    p.LineTo(new Vector2(c.x + r * 0.72f, c.y));
                    p.LineTo(new Vector2(c.x, c.y + r * 1.05f));
                    p.LineTo(new Vector2(c.x - r * 0.72f, c.y));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();
                    p.BeginPath(); p.Arc(c, r * 0.24f, 0f, 360f); p.Stroke();
                    break;

                case AstralNodeArchetype.Precision:
                    // Mira orbital com retículo
                    p.BeginPath(); p.Arc(c, r * 0.74f, 0f, 360f); p.Stroke();
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x, c.y - r * 1.08f)); p.LineTo(new Vector2(c.x, c.y - r * 0.45f));
                    p.MoveTo(new Vector2(c.x, c.y + r * 0.45f)); p.LineTo(new Vector2(c.x, c.y + r * 1.08f));
                    p.MoveTo(new Vector2(c.x - r * 1.08f, c.y)); p.LineTo(new Vector2(c.x - r * 0.45f, c.y));
                    p.MoveTo(new Vector2(c.x + r * 0.45f, c.y)); p.LineTo(new Vector2(c.x + r * 1.08f, c.y));
                    p.Stroke();
                    p.fillColor = fg;
                    p.BeginPath(); p.Arc(c, r * 0.22f, 0f, 360f); p.Fill();
                    break;

                case AstralNodeArchetype.Temporal:
                    // Ampulheta crono
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x - r * 0.72f, c.y - r * 0.88f));
                    p.LineTo(new Vector2(c.x + r * 0.72f, c.y - r * 0.88f));
                    p.LineTo(new Vector2(c.x - r * 0.72f, c.y + r * 0.88f));
                    p.LineTo(new Vector2(c.x + r * 0.72f, c.y + r * 0.88f));
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();
                    break;

                case AstralNodeArchetype.Keystone:
                default:
                    // Nova soberana de 8 pontas (Pedra-Chave)
                    p.BeginPath();
                    for (int k = 0; k < 8; k++)
                    {
                        float ang = k * Mathf.PI * 0.25f - Mathf.PI * 0.5f;
                        float rad = (k % 2 == 0) ? r * 1.14f : r * 0.48f;
                        var pt = new Vector2(c.x + Mathf.Cos(ang) * rad, c.y + Mathf.Sin(ang) * rad);
                        if (k == 0) p.MoveTo(pt);
                        else p.LineTo(pt);
                    }
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();
                    p.fillColor = fg;
                    p.BeginPath(); p.Arc(c, r * 0.26f, 0f, 360f); p.Fill();
                    break;
            }
        }

        private void ShowAstralHoverTooltip(
            CombatUnitState unit,
            AstralPassiveBoardDefinition board,
            AstralPassiveNodeDefinition node)
        {
            if (_astralHoverTooltip == null || _astralBoardStage == null || node == null) return;
            _astralHoverTooltip.Clear();

            var header = new VisualElement();
            header.AddToClassList("pd-astral-tip-header");

            var thumb = new VisualElement { pickingMode = PickingMode.Ignore };
            thumb.AddToClassList("pd-astral-tip-thumb");
            var sockTex = LoadAstralPassivesArt(GetNodeSocketResource(node.Tier));
            if (sockTex != null) thumb.style.backgroundImage = new StyleBackground(sockTex);
            thumb.Add(BuildAstralNodeIconElement(node, board, isActive: true, canUnlock: true, isAdjacent: true));
            header.Add(thumb);

            var headerMeta = new VisualElement();
            headerMeta.AddToClassList("pd-astral-tip-header-meta");

            var title = new Label(GetNodeTitle(node));
            title.AddToClassList("pd-astral-tip-title");
            headerMeta.Add(title);

            var pills = new VisualElement();
            pills.AddToClassList("pd-astral-tip-pills");
            pills.style.marginBottom = 0;

            var tierPill = new Label(GetTierLabel(node.Tier));
            tierPill.AddToClassList("pd-astral-pill");
            string tierClass = GetTierPillClass(node.Tier);
            if (!string.IsNullOrEmpty(tierClass)) tierPill.AddToClassList(tierClass);
            pills.Add(tierPill);

            var archPill = new Label(GetArchetypeLabel(node.Archetype));
            archPill.AddToClassList("pd-astral-pill");
            pills.Add(archPill);

            if (node.KeystoneInternalCooldownSeconds > 0f)
            {
                var cdPill = new Label(LocAstral(
                    $"Cadência {node.KeystoneInternalCooldownSeconds:0}s",
                    $"Cadence {node.KeystoneInternalCooldownSeconds:0}s"));
                cdPill.AddToClassList("pd-astral-pill");
                cdPill.AddToClassList("is-gold");
                pills.Add(cdPill);
            }
            headerMeta.Add(pills);
            header.Add(headerMeta);
            _astralHoverTooltip.Add(header);

            string statsText = AstralPassiveEvaluator.FormatNodeStatLines(node, IsAstralPortuguese);
            if (!string.IsNullOrEmpty(statsText))
            {
                var stats = new Label(statsText);
                stats.AddToClassList("pd-astral-tip-stats");
                _astralHoverTooltip.Add(stats);
            }

            var desc = new Label(GetNodeDescription(node));
            desc.AddToClassList("pd-astral-tip-desc");
            _astralHoverTooltip.Add(desc);

            bool isActive = AstralPassiveEvaluator.IsNodeActive(unit, node.Id);
            AstralUnlockFailureReason failReason = AstralUnlockFailureReason.None;
            bool canUnlock = !isActive && AstralPassiveEvaluator.CanUnlockNode(unit, node.Id, out failReason);
            string footerText;
            if (isActive)
            {
                footerText = node.Tier == AstralNodeTier.Origin
                    ? LocAstral("✦ Núcleo de Origem Ativo", "✦ Origin Core Active")
                    : LocAstral("✦ Ativo na Matriz Astral", "✦ Active in Astral Matrix");
            }
            else if (canUnlock)
            {
                footerText = LocAstral(
                    $"Clique duplo ou [F] para ativar · Custo: {node.PointCost} pt(s)",
                    $"Double-click or [F] to activate · Cost: {node.PointCost} pt(s)");
            }
            else
            {
                footerText = FormatAstralFailureReason(node, failReason);
            }

            var footer = new Label(footerText);
            footer.AddToClassList("pd-astral-tip-footer");
            _astralHoverTooltip.Add(footer);

            // Posiciona ao lado do nó com clamp seguro dentro do palco
            float stageW = _astralBoardStage.layout.width > 40f ? _astralBoardStage.layout.width : 920f;
            float stageH = _astralBoardStage.layout.height > 40f ? _astralBoardStage.layout.height : 580f;
            Vector2 center = _astralNodeCenters.TryGetValue(node.Id, out var c)
                ? c
                : new Vector2(stageW * 0.5f, stageH * 0.5f);
            float sz = _astralNodeSizes.TryGetValue(node.Id, out var s) ? s : 52f;

            const float tipW = 286f;
            const float tipEstH = 190f;
            float left = center.x + sz * 0.5f + 12f;
            if (left + tipW > stageW - 10f)
                left = center.x - sz * 0.5f - tipW - 12f;
            left = Mathf.Clamp(left, 10f, Mathf.Max(10f, stageW - tipW - 10f));
            float top = Mathf.Clamp(center.y - tipEstH * 0.45f, 10f, Mathf.Max(10f, stageH - tipEstH - 10f));

            _astralHoverTooltip.style.left = left;
            _astralHoverTooltip.style.top = top;
            _astralHoverTooltip.style.display = DisplayStyle.Flex;
        }

        private void HideAstralHoverTooltip()
        {
            _astralHoveredNodeId = "";
            if (_astralHoverTooltip != null)
                _astralHoverTooltip.style.display = DisplayStyle.None;
        }

        private VisualElement BuildAstralInspectorPanel(CombatUnitState unit, AstralPassiveBoardDefinition board)
        {
            var inspector = new VisualElement { name = "astral_inspector_panel" };
            inspector.AddToClassList("pd-astral-inspector");

            // Sub-abas: Nó | Efeitos (inspiração estrutural do print em identidade galáctica)
            var subTabs = new VisualElement { name = "astral_inspector_subtabs" };
            subTabs.AddToClassList("pd-astral-subtabs");

            var nodeSubBtn = new Button(() =>
            {
                _astralInspectorSubTab = 0;
                RefreshActiveTabContent();
            })
            {
                name = "astral_subtab_node",
                text = LocAstral("Nó", "Node")
            };
            nodeSubBtn.AddToClassList("pd-astral-subtab");
            if (_astralInspectorSubTab == 0) nodeSubBtn.AddToClassList("is-active");
            subTabs.Add(nodeSubBtn);

            var effectsSubBtn = new Button(() =>
            {
                _astralInspectorSubTab = 1;
                RefreshActiveTabContent();
            })
            {
                name = "astral_subtab_effects",
                text = LocAstral("Efeitos", "Effects")
            };
            effectsSubBtn.AddToClassList("pd-astral-subtab");
            if (_astralInspectorSubTab == 1) effectsSubBtn.AddToClassList("is-active");
            subTabs.Add(effectsSubBtn);

            inspector.Add(subTabs);

            // Corpo rolável do inspetor
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "astral_inspector_scroll" };
            scroll.AddToClassList("pd-astral-inspector-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            var content = scroll.contentContainer;
            content.style.flexDirection = FlexDirection.Column;
            content.style.paddingRight = 6;
            content.style.paddingBottom = 10;

            var selectedNode = AstralPassiveCatalog.GetNode(_astralSelectedNodeId) ??
                               AstralPassiveCatalog.GetNode(board.OriginNodeId);

            if (_astralInspectorSubTab == 0)
                BuildAstralNodeInspectorContent(content, unit, board, selectedNode);
            else
                BuildAstralEffectsInspectorContent(content, unit, board);

            inspector.Add(scroll);

            // Rodapé fixo: ↻ Redefinir + [F] Ativar/Desativar + Ativar Disponíveis + Toast
            inspector.Add(BuildAstralInspectorFooter(unit, board, selectedNode));

            return inspector;
        }

        private void BuildAstralNodeInspectorContent(
            VisualElement content,
            CombatUnitState unit,
            AstralPassiveBoardDefinition board,
            AstralPassiveNodeDefinition node)
        {
            if (node == null) return;
            bool isActive = AstralPassiveEvaluator.IsNodeActive(unit, node.Id);
            bool canUnlock = !isActive && AstralPassiveEvaluator.CanUnlockNode(unit, node.Id, out _);
            bool boardUnlocked = AstralPassiveEvaluator.IsBoardUnlocked(unit, board.BoardId);

            // Emblema ampliado 94x94 do nó selecionado com aura do tier + ícone pintado intuitivo
            var emblemStage = new VisualElement();
            emblemStage.AddToClassList("pd-astral-emblem-stage");

            var emblemAura = new VisualElement { pickingMode = PickingMode.Ignore };
            emblemAura.AddToClassList("pd-astral-emblem-aura");
            string auraClass = GetTierAuraClass(node.Tier);
            if (!string.IsNullOrEmpty(auraClass)) emblemAura.AddToClassList(auraClass);
            emblemStage.Add(emblemAura);

            var emblemFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            emblemFrame.AddToClassList("pd-astral-emblem-frame");
            var sockTex = LoadAstralPassivesArt(GetNodeSocketResource(node.Tier));
            if (sockTex != null) emblemFrame.style.backgroundImage = new StyleBackground(sockTex);

            emblemFrame.Add(BuildAstralNodeIconElement(node, board, isActive: true, canUnlock: canUnlock, isAdjacent: true));
            emblemStage.Add(emblemFrame);
            content.Add(emblemStage);

            // Título + pílulas de raridade / arquétipo / estado
            var titleLbl = new Label(GetNodeTitle(node)) { name = "astral_inspector_node_title" };
            titleLbl.AddToClassList("pd-astral-node-title");
            content.Add(titleLbl);

            var pills = new VisualElement();
            pills.AddToClassList("pd-astral-tip-pills");
            pills.style.justifyContent = Justify.Center;
            pills.style.marginBottom = 8;

            var tierPill = new Label(GetTierLabel(node.Tier));
            tierPill.AddToClassList("pd-astral-pill");
            string tierClass = GetTierPillClass(node.Tier);
            if (!string.IsNullOrEmpty(tierClass)) tierPill.AddToClassList(tierClass);
            pills.Add(tierPill);

            var archPill = new Label(GetArchetypeLabel(node.Archetype));
            archPill.AddToClassList("pd-astral-pill");
            pills.Add(archPill);

            var statePill = new Label(isActive
                ? LocAstral("Ativo", "Active")
                : (canUnlock ? LocAstral("Disponível", "Available") : LocAstral("Bloqueado", "Locked")));
            statePill.AddToClassList("pd-astral-pill");
            if (isActive) statePill.AddToClassList("is-gold");
            else if (!canUnlock) statePill.AddToClassList("is-common");
            pills.Add(statePill);
            content.Add(pills);

            // Descrição do nó (+ Lore da constelação se for o Núcleo de Origem)
            var descLbl = new Label(GetNodeDescription(node));
            descLbl.AddToClassList("pd-astral-node-desc");
            content.Add(descLbl);

            if (node.Tier == AstralNodeTier.Origin)
            {
                var loreCard = new VisualElement();
                loreCard.AddToClassList("pd-astral-card");
                var loreHeadRow = new VisualElement();
                loreHeadRow.AddToClassList("pd-astral-lore-header-row");
                var loreEmblem = new VisualElement { pickingMode = PickingMode.Ignore };
                loreEmblem.AddToClassList("pd-astral-lore-emblem");
                var boardTex = LoadAstralPassivesArt(GetBoardIconResource(board.BoardId));
                if (boardTex != null) loreEmblem.style.backgroundImage = new StyleBackground(boardTex);
                loreHeadRow.Add(loreEmblem);
                var loreHead = new Label(GetBoardFullTitle(board).ToUpperInvariant());
                loreHead.AddToClassList("pd-astral-card-heading");
                loreHead.style.marginBottom = 0;
                loreHeadRow.Add(loreHead);
                loreCard.Add(loreHeadRow);

                var loreText = new Label(LocAstral(board.LorePt, board.LoreEn));
                loreText.AddToClassList("pd-astral-node-desc");
                loreText.style.marginBottom = 4;
                loreCard.Add(loreText);

                var hiText = new Label(LocAstral(
                    $"Foco: {board.PrimaryHighlightsPt}",
                    $"Focus: {board.PrimaryHighlightsEn}"));
                hiText.AddToClassList("pd-astral-stat-val");
                hiText.AddToClassList("is-gold");
                hiText.style.whiteSpace = WhiteSpace.Normal;
                loreCard.Add(hiText);
                content.Add(loreCard);
            }

            // Card: Efeitos do Nó
            var effectsCard = new VisualElement { name = "astral_node_effects_card" };
            effectsCard.AddToClassList("pd-astral-card");
            var effHeading = new Label(LocAstral("EFEITOS DO NÓ", "NODE EFFECTS"));
            effHeading.AddToClassList("pd-astral-card-heading");
            effectsCard.Add(effHeading);

            string formatted = AstralPassiveEvaluator.FormatNodeStatLines(node, IsAstralPortuguese);
            if (!string.IsNullOrEmpty(formatted))
            {
                string[] lines = formatted.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    var statLine = new Label($"✦ {lines[i]}");
                    statLine.AddToClassList("pd-astral-stat-val");
                    statLine.style.marginBottom = 3;
                    statLine.style.whiteSpace = WhiteSpace.Normal;
                    effectsCard.Add(statLine);
                }
            }
            else if (node.Tier == AstralNodeTier.Origin)
            {
                var anchorLine = new Label(LocAstral(
                    "✦ Ponto de Ancoragem: conecta os 4 caminhos cardinais da constelação sem custo de pontos.",
                    "✦ Anchor Hub: links the 4 cardinal paths of this constellation at zero point cost."));
                anchorLine.AddToClassList("pd-astral-stat-val");
                anchorLine.AddToClassList("is-gold");
                anchorLine.style.whiteSpace = WhiteSpace.Normal;
                effectsCard.Add(anchorLine);
            }
            if (node.KeystoneInternalCooldownSeconds > 0f)
            {
                AddAstralKeyValueRow(
                    effectsCard,
                    LocAstral("Cadência de Ressonância", "Resonance Cadence"),
                    $"{node.KeystoneInternalCooldownSeconds:0}s",
                    isGold: true);
            }
            content.Add(effectsCard);

            // Card: Requisitos e Progresso
            var reqCard = new VisualElement { name = "astral_node_requirements_card" };
            reqCard.AddToClassList("pd-astral-card");
            var reqHeading = new Label(LocAstral("REQUISITOS E PROGRESSO", "REQUIREMENTS & PROGRESS"));
            reqHeading.AddToClassList("pd-astral-card-heading");
            reqCard.Add(reqHeading);

            AddAstralKeyValueRow(
                reqCard,
                LocAstral("Nível da Constelação", "Constellation Level"),
                $"Nv. {board.RequiredLevel} " + (boardUnlocked ? "✓" : "✕"),
                isWarn: !boardUnlocked);

            bool connected = isActive || AstralPassiveEvaluator.IsAdjacentToActiveNode(unit, node);
            AddAstralKeyValueRow(
                reqCard,
                LocAstral("Conexão na Matriz", "Matrix Link"),
                isActive
                    ? LocAstral("Conectado ✓", "Connected ✓")
                    : (connected ? LocAstral("Adjacente ✓", "Adjacent ✓") : LocAstral("Sem elo ✕", "Unlinked ✕")),
                isWarn: !connected);

            int availPts = AstralPassiveEvaluator.GetAvailablePoints(unit);
            bool enoughPts = isActive || availPts >= node.PointCost;
            AddAstralKeyValueRow(
                reqCard,
                LocAstral("Custo do Nó", "Node Cost"),
                node.PointCost == 0
                    ? LocAstral("Automático", "Automatic")
                    : LocAstral($"{node.PointCost} pt(s)", $"{node.PointCost} pt(s)"),
                isGold: node.PointCost > 0 && enoughPts,
                isWarn: !enoughPts);

            int remainingBoardPts = AstralPassiveEvaluator.GetRemainingBoardCost(unit, board.BoardId);
            AddAstralKeyValueRow(
                reqCard,
                LocAstral("Restante no Tabuleiro", "Remaining in Board"),
                LocAstral($"{remainingBoardPts} pts", $"{remainingBoardPts} pts"),
                isGold: remainingBoardPts == 0);

            content.Add(reqCard);
        }

        private void BuildAstralEffectsInspectorContent(
            VisualElement content,
            CombatUnitState unit,
            AstralPassiveBoardDefinition board)
        {
            // Seletor de escopo: Tabuleiro Atual | Global (5 Tabuleiros)
            var scopeRow = new VisualElement();
            scopeRow.AddToClassList("pd-astral-scope-row");

            var curBtn = new Button(() =>
            {
                _astralEffectsGlobalScope = false;
                RefreshActiveTabContent();
            })
            {
                name = "astral_scope_board",
                text = LocAstral($"Tabuleiro ({GetBoardShortName(board)})", $"Board ({GetBoardShortName(board)})")
            };
            curBtn.AddToClassList("pd-astral-scope-btn");
            if (!_astralEffectsGlobalScope) curBtn.AddToClassList("is-active");
            scopeRow.Add(curBtn);

            var globalBtn = new Button(() =>
            {
                _astralEffectsGlobalScope = true;
                RefreshActiveTabContent();
            })
            {
                name = "astral_scope_global",
                text = LocAstral("Global (5 Constelações)", "Global (5 Constellations)")
            };
            globalBtn.AddToClassList("pd-astral-scope-btn");
            if (_astralEffectsGlobalScope) globalBtn.AddToClassList("is-active");
            scopeRow.Add(globalBtn);

            content.Add(scopeRow);

            var totals = _astralEffectsGlobalScope
                ? AstralPassiveEvaluator.EvaluateTotals(unit)
                : AstralPassiveEvaluator.EvaluateBoardTotals(unit, board.BoardId);

            // Card de resumo
            var sumCard = new VisualElement();
            sumCard.AddToClassList("pd-astral-card");
            var sumHead = new Label(LocAstral("RESUMO EQUILIBRADO DA MATRIZ", "BALANCED MATRIX SUMMARY"));
            sumHead.AddToClassList("pd-astral-card-heading");
            sumCard.Add(sumHead);

            AddAstralKeyValueRow(sumCard, LocAstral("Nós Ativos", "Active Nodes"), $"{totals.ActiveNodeCount}");
            AddAstralKeyValueRow(sumCard, LocAstral("Pedras-Chave Ativas", "Active Keystones"), $"{totals.ActiveKeystoneCount}", isGold: totals.ActiveKeystoneCount > 0);
            AddAstralKeyValueRow(sumCard, LocAstral("Pontos Investidos", "Invested Points"), $"{totals.SpentPoints}", isGold: true);
            content.Add(sumCard);

            // Card de atributos com barras de teto balanceado (garantia de passivas sem excessos)
            var statsCard = new VisualElement { name = "astral_effects_totals_card" };
            statsCard.AddToClassList("pd-astral-card");
            var statsHead = new Label(LocAstral("BÔNUS ATIVOS (COM TETO DE EQUILÍBRIO)", "ACTIVE BONUSES (WITH BALANCE CAPS)"));
            statsHead.AddToClassList("pd-astral-card-heading");
            statsCard.Add(statsHead);

            int shownRows = 0;
            var ci = IsAstralPortuguese ? new CultureInfo("pt-BR") : CultureInfo.InvariantCulture;

            void AddIntCapRow(string label, int val, int cap)
            {
                if (val <= 0) return;
                shownRows++;
                float ratio = cap > 0 ? Mathf.Clamp01(val / (float)cap) : 0f;
                AddAstralCapBarRow(statsCard, label, $"+{val} / {cap}", ratio);
            }

            void AddPctCapRow(string label, float val, float cap, bool negSign = false)
            {
                if (val <= 0.0001f) return;
                shownRows++;
                float ratio = cap > 0f ? Mathf.Clamp01(val / cap) : 0f;
                string sign = negSign ? "-" : "+";
                string valTxt = $"{sign}{(val * 100f).ToString("0.#", ci)}% / {(cap * 100f).ToString("0.#", ci)}%";
                AddAstralCapBarRow(statsCard, label, valTxt, ratio);
            }

            AddIntCapRow(LocAstral("HP Máx.", "Max HP"), totals.BonusMaxHp, AstralPassiveCaps.MaxBonusHp);
            AddIntCapRow(LocAstral("MP Máx.", "Max MP"), totals.BonusMaxMp, AstralPassiveCaps.MaxBonusMp);
            AddIntCapRow(LocAstral("ATQ", "ATK"), totals.BonusAtk, AstralPassiveCaps.MaxBonusAtk);
            AddIntCapRow(LocAstral("MAG", "MAG"), totals.BonusMag, AstralPassiveCaps.MaxBonusMag);
            AddIntCapRow(LocAstral("DEF", "DEF"), totals.BonusDef, AstralPassiveCaps.MaxBonusDef);
            AddIntCapRow(LocAstral("Velocidade", "Speed"), totals.BonusSpeed, AstralPassiveCaps.MaxBonusSpeed);

            AddPctCapRow(LocAstral("Dano Físico", "Physical Damage"), totals.PhysicalDamageBonusPercent, AstralPassiveCaps.MaxPhysicalDamageBonus);
            AddPctCapRow(LocAstral("Dano Mágico", "Magical Damage"), totals.MagicalDamageBonusPercent, AstralPassiveCaps.MaxMagicalDamageBonus);
            AddPctCapRow(LocAstral("Dano Total Sofrido", "All Damage Taken"), totals.AllDamageReductionPercent, AstralPassiveCaps.MaxAllDamageReduction, negSign: true);
            AddPctCapRow(LocAstral("Dano Físico Sofrido", "Physical Damage Taken"), totals.PhysicalDamageReductionPercent, AstralPassiveCaps.MaxPhysicalDamageReduction, negSign: true);
            AddPctCapRow(LocAstral("Taxa Crítica", "Crit Chance"), totals.CritChanceBonus, AstralPassiveCaps.MaxCritChanceBonus);
            AddPctCapRow(LocAstral("Dano Crítico", "Crit Damage"), totals.CritDamageBonusPercent, AstralPassiveCaps.MaxCritDamageBonus);
            AddPctCapRow(LocAstral("Precisão", "Accuracy"), totals.HitChanceBonus, AstralPassiveCaps.MaxHitChanceBonus);
            AddPctCapRow(LocAstral("Esquiva", "Evasion"), totals.EvasionBonus, AstralPassiveCaps.MaxEvasionBonus);
            AddPctCapRow(LocAstral("Vel. de Ataque", "Attack Speed"), totals.AttackSpeedBonusPercent, AstralPassiveCaps.MaxAttackSpeedBonus);
            AddPctCapRow(LocAstral("Redução de Recarga", "Cooldown Reduction"), totals.CooldownReductionPercent, AstralPassiveCaps.MaxCooldownReduction);
            AddPctCapRow(LocAstral("Vel. de Conjuração", "Cast Speed"), totals.FastCastBonusPercent, AstralPassiveCaps.MaxFastCastBonus);
            AddPctCapRow(LocAstral("Custo de MP", "MP Cost"), totals.MpCostDiscountPercent, AstralPassiveCaps.MaxMpCostDiscount, negSign: true);
            AddPctCapRow(LocAstral("Penetração de DEF", "DEF Penetration"), totals.DefPenetrationPercent, AstralPassiveCaps.MaxDefPenetration);
            AddPctCapRow(LocAstral("Penetração Mágica", "MDEF Penetration"), totals.MDefPenetrationPercent, AstralPassiveCaps.MaxMDefPenetration);
            AddPctCapRow(LocAstral("Eficiência de Cura", "Healing Power"), totals.HealingBonusPercent, AstralPassiveCaps.MaxHealingBonus);
            AddPctCapRow(LocAstral("Resistência Elemental", "Elemental Resist"), totals.ElementalResistPercent, AstralPassiveCaps.MaxElementalResist);
            AddPctCapRow(LocAstral("Resistência a Debuffs", "Debuff Resist"), totals.DebuffResistPercent, AstralPassiveCaps.MaxDebuffResist);
            AddPctCapRow(LocAstral("Regen. HP/rodada", "HP Regen/round"), totals.HpRegenPerRoundPercent, AstralPassiveCaps.MaxHpRegenPerRound);
            AddPctCapRow(LocAstral("Regen. MP/rodada", "MP Regen/round"), totals.MpRegenPerRoundPercent, AstralPassiveCaps.MaxMpRegenPerRound);
            AddPctCapRow(LocAstral("Refletir Corpo-a-Corpo", "Melee Reflect"), totals.ReflectMeleePercent, AstralPassiveCaps.MaxReflectMelee);
            AddPctCapRow(LocAstral("Execução (< 50% HP)", "Execute (< 50% HP)"), totals.ExecuteBelow50HpBonusPercent, AstralPassiveCaps.MaxExecuteBelow50);

            if (shownRows == 0)
            {
                var emptyLbl = new Label(LocAstral(
                    "Nenhum bônus ativo ainda neste escopo. Alcance o nível exigido e conecte nós a partir do Núcleo de Origem.",
                    "No active bonuses in this scope yet. Reach the required level and link nodes from the Origin Core."));
                emptyLbl.AddToClassList("pd-astral-node-desc");
                emptyLbl.style.marginBottom = 0;
                statsCard.Add(emptyLbl);
            }
            content.Add(statsCard);

            // Card de Pedras-Chave ativas
            if (totals.ActiveKeystones.Count > 0)
            {
                var ksCard = new VisualElement();
                ksCard.AddToClassList("pd-astral-card");
                var ksHead = new Label(LocAstral("PEDRAS-CHAVE ATIVAS", "ACTIVE KEYSTONES"));
                ksHead.AddToClassList("pd-astral-card-heading");
                ksCard.Add(ksHead);

                for (int i = 0; i < totals.ActiveKeystones.Count; i++)
                {
                    var ks = totals.ActiveKeystones[i];
                    var ksTitle = new Label($"★ {GetNodeTitle(ks)}");
                    ksTitle.AddToClassList("pd-astral-stat-val");
                    ksTitle.AddToClassList("is-gold");
                    ksTitle.style.whiteSpace = WhiteSpace.Normal;
                    ksCard.Add(ksTitle);

                    var ksDesc = new Label(GetNodeDescription(ks));
                    ksDesc.AddToClassList("pd-astral-node-desc");
                    ksDesc.style.marginBottom = 6;
                    ksCard.Add(ksDesc);
                }
                content.Add(ksCard);
            }
        }

        private static void AddAstralKeyValueRow(
            VisualElement host,
            string key,
            string val,
            bool isGold = false,
            bool isWarn = false)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-astral-stat-row");

            var kLbl = new Label(key);
            kLbl.AddToClassList("pd-astral-stat-key");
            row.Add(kLbl);

            var vLbl = new Label(val);
            vLbl.AddToClassList("pd-astral-stat-val");
            if (isWarn) vLbl.AddToClassList("is-warn");
            else if (isGold) vLbl.AddToClassList("is-gold");
            row.Add(vLbl);

            host.Add(row);
        }

        private static void AddAstralCapBarRow(VisualElement host, string key, string valText, float fillRatio)
        {
            AddAstralKeyValueRow(host, key, valText, isGold: fillRatio >= 0.85f);

            var track = new VisualElement();
            track.AddToClassList("pd-astral-cap-track");

            var fill = new VisualElement();
            fill.AddToClassList("pd-astral-cap-fill");
            if (fillRatio >= 0.85f) fill.AddToClassList("is-gold");
            fill.style.width = Length.Percent(Mathf.Clamp(fillRatio * 100f, 3f, 100f));
            track.Add(fill);

            host.Add(track);
        }

        private VisualElement BuildAstralInspectorFooter(
            CombatUnitState unit,
            AstralPassiveBoardDefinition board,
            AstralPassiveNodeDefinition selectedNode)
        {
            var footer = new VisualElement { name = "astral_inspector_actions" };
            footer.AddToClassList("pd-astral-actions");

            var row = new VisualElement();
            row.AddToClassList("pd-astral-actions-row");

            bool boardUnlocked = AstralPassiveEvaluator.IsBoardUnlocked(unit, board.BoardId);
            int investedInBoard = AstralPassiveEvaluator.GetActiveNodeCountInBoard(unit, board.BoardId);
            bool hasResettablePoints = investedInBoard > 1;

            // Botão RESET responsivo com ícone vetorial Painter2D (sem estouro de texto e zero glifo tofu)
            var resetBtn = new Button(() => ResetActiveAstralBoard())
            {
                name = "astral_reset_board_btn",
                text = "",
                tooltip = LocAstral(
                    $"Redefinir todos os nós de {GetBoardShortName(board)} e recuperar 100% dos pontos gastos",
                    $"Reset all nodes in {GetBoardShortName(board)} and refund 100% of spent points")
            };
            resetBtn.AddToClassList("pd-astral-reset-btn");
            if (!hasResettablePoints) resetBtn.AddToClassList("is-empty");

            var resetIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            resetIcon.AddToClassList("pd-astral-btn-icon");
            Color resetInk = hasResettablePoints
                ? new Color(0.99f, 0.78f, 0.78f, 1f)
                : new Color(0.58f, 0.65f, 0.75f, 0.85f);
            resetIcon.generateVisualContent += ctx => PaintResetArrowIcon(ctx.painter2D, resetIcon.contentRect, resetInk);
            resetBtn.Add(resetIcon);

            var resetLbl = new Label(LocAstral("RESET", "RESET")) { pickingMode = PickingMode.Ignore };
            resetLbl.AddToClassList("pd-astral-btn-label");
            resetBtn.Add(resetLbl);
            row.Add(resetBtn);

            // Botão primário contextual ([F] Ativar Nó / Desativar Nó / Bloqueado com cadeado PNG)
            bool isActive = selectedNode != null && AstralPassiveEvaluator.IsNodeActive(unit, selectedNode.Id);
            AstralUnlockFailureReason failReason = AstralUnlockFailureReason.None;
            bool canUnlock = selectedNode != null && !isActive && AstralPassiveEvaluator.CanUnlockNode(unit, selectedNode.Id, out failReason);
            bool canRefund = selectedNode != null && isActive && AstralPassiveEvaluator.CanRefundNode(unit, selectedNode.Id);

            string primaryText;
            Action primaryAction;
            string primaryVariantClass = "";
            bool showLockIcon = false;

            if (selectedNode == null)
            {
                primaryText = LocAstral("Selecione um Nó", "Select a Node");
                primaryAction = () => { };
                primaryVariantClass = "is-disabled";
            }
            else if (canUnlock)
            {
                primaryText = LocAstral(
                    $"[F] Ativar Nó ({selectedNode.PointCost} pt)",
                    $"[F] Activate Node ({selectedNode.PointCost} pt)");
                primaryAction = () => TryUnlockSelectedAstralNode();
                primaryVariantClass = selectedNode.Tier == AstralNodeTier.Keystone ? "" : "is-cyan";
            }
            else if (canRefund)
            {
                primaryText = LocAstral(
                    $"Desativar Nó (+{selectedNode.PointCost} pt)",
                    $"Refund Node (+{selectedNode.PointCost} pt)");
                primaryAction = () => TryRefundSelectedAstralNode();
                primaryVariantClass = "is-refund";
            }
            else if (isActive)
            {
                primaryText = selectedNode.Tier == AstralNodeTier.Origin
                    ? LocAstral("✦ Origem Ativa", "✦ Origin Active")
                    : LocAstral("✦ Nó Conector Ativo", "✦ Active Bridge Node");
                primaryAction = () =>
                {
                    if (selectedNode.Tier != AstralNodeTier.Origin)
                        SetAstralToast(LocAstral(
                            "Desative os nós externos primeiro ou use RESET para redefinir o tabuleiro.",
                            "Refund outer nodes first or use RESET to clear this board."), isError: true);
                };
                primaryVariantClass = "is-disabled";
            }
            else
            {
                if (failReason == AstralUnlockFailureReason.BoardLevelLocked)
                {
                    primaryText = LocAstral($"Requer Nv. {board.RequiredLevel}", $"Requires Lv. {board.RequiredLevel}");
                    primaryVariantClass = "is-level-locked";
                    showLockIcon = true;
                }
                else if (failReason == AstralUnlockFailureReason.InsufficientAstralPoints)
                {
                    primaryText = LocAstral($"Faltam Pontos ({selectedNode.PointCost} pt)", $"Need {selectedNode.PointCost} pt");
                    primaryVariantClass = "is-disabled";
                }
                else
                {
                    primaryText = LocAstral("Conecte um Nó Adjacente", "Link Adjacent Node");
                    primaryVariantClass = "is-disabled";
                }
                primaryAction = () => TryUnlockSelectedAstralNode();
            }

            var primaryBtn = new Button(primaryAction)
            {
                name = "astral_primary_action_btn",
                text = ""
            };
            primaryBtn.AddToClassList("pd-astral-primary-btn");
            if (!string.IsNullOrEmpty(primaryVariantClass))
                primaryBtn.AddToClassList(primaryVariantClass);

            if (showLockIcon)
            {
                var lockImg = new VisualElement { pickingMode = PickingMode.Ignore };
                lockImg.AddToClassList("pd-astral-btn-icon");
                var lockTex = LoadAstralPassivesArt(PassivesBoardLockedIconResource);
                if (lockTex != null) lockImg.style.backgroundImage = new StyleBackground(lockTex);
                primaryBtn.Add(lockImg);
            }

            var primaryLbl = new Label(primaryText) { pickingMode = PickingMode.Ignore };
            primaryLbl.AddToClassList("pd-astral-primary-label");
            primaryBtn.Add(primaryLbl);
            row.Add(primaryBtn);

            footer.Add(row);

            // Botão secundário: Ativar Disponíveis (visual discreto quando o tabuleiro estiver bloqueado ou sem pontos)
            int availPts = AstralPassiveEvaluator.GetAvailablePoints(unit);
            var unlockAllBtn = new Button(() => TryUnlockAllAffordableInActiveBoard())
            {
                name = "astral_unlock_all_btn",
                text = LocAstral("✦ Ativar Nós Disponíveis no Tabuleiro", "✦ Activate Available Board Nodes")
            };
            unlockAllBtn.AddToClassList("pd-astral-secondary-btn");
            if (!boardUnlocked || availPts <= 0)
                unlockAllBtn.AddToClassList("is-locked");
            footer.Add(unlockAllBtn);

            // Toast inline
            _astralToastLabel = new Label(_astralToastText) { name = "astral_passives_toast" };
            _astralToastLabel.AddToClassList("pd-astral-toast");
            if (!string.IsNullOrWhiteSpace(_astralToastText))
            {
                _astralToastLabel.AddToClassList(_astralToastIsError ? "is-err" : "is-ok");
                _astralToastLabel.style.display = DisplayStyle.Flex;
            }
            else
            {
                _astralToastLabel.style.display = DisplayStyle.None;
            }
            footer.Add(_astralToastLabel);

            return footer;
        }

        private static void PaintResetArrowIcon(Painter2D p, Rect r, Color col)
        {
            if (p == null || r.width < 6f || r.height < 6f) return;
            Vector2 c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.37f;
            p.strokeColor = col;
            p.fillColor = col;
            p.lineWidth = 1.6f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            // Arco aberto no topo-esquerdo formando seta circular nítida
            p.BeginPath();
            p.Arc(c, rad, -145f, 155f);
            p.Stroke();

            // Ponta triangular da seta alinhada exatamente à tangente no início do arco (-145°)
            float tipAng = -145f * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(tipAng), Mathf.Sin(tipAng));
            Vector2 fwd = new Vector2(dir.y, -dir.x); // tangente anti-horária (saída do arco)
            Vector2 tip = c + dir * rad;
            p.BeginPath();
            p.MoveTo(tip + fwd * 1.6f);
            p.LineTo(tip - fwd * 3.0f + dir * 2.6f);
            p.LineTo(tip - fwd * 3.0f - dir * 2.6f);
            p.ClosePath();
            p.Fill();
        }
    }
}
