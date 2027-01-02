using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed class EquipStatDelta
    {
        public string Label;
        public float Delta;
        public bool IsPercent;
        /// <summary>Delta em ataques/s (Velocidade de Ataque).</summary>
        public bool IsAttacksPerSecond;
        public bool IsGain => Delta > 0f;

        public string FormatLine() => FormatLine(Label);

        /// <summary>Linha em inglês: o rótulo vem do mapa fechado abaixo (o glossário palavra-a-palavra gerava "Poder Skill" misturado).</summary>
        public string FormatLineEn() => FormatLine(LabelEn(Label));

        private string FormatLine(string label)
        {
            string arrow = IsGain ? "▲" : "▼";
            string sign = IsGain ? "+" : "-";
            float abs = Mathf.Abs(Delta);
            if (IsAttacksPerSecond)
                return $"{arrow}  {sign}{abs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')}/s  {label}";
            if (IsPercent)
                return $"{arrow}  {sign}{Mathf.RoundToInt(abs * 100f)}%  {label}";
            return $"{arrow}  {sign}{Mathf.RoundToInt(abs)}  {label}";
        }

        /// <summary>Rótulos de status do banner de equipar (PT → EN), todos explícitos.</summary>
        public static string LabelEn(string pt)
        {
            switch (pt)
            {
                case "ATQ": return "ATK";
                case "MAG": return "MAG";
                case "DEF": return "DEF";
                case "DEF.M": return "M.DEF";
                case "HP Máx": return "Max HP";
                case "MP Máx": return "Max MP";
                case "VEL": return "SPD";
                case "FOR": return "STR";
                case "INT": return "INT";
                case "DES": return "DEX";
                case "VIT": return "VIT";
                case "Crítico": return "Crit";
                case "Vel. Ataque":
                case "Velocidade de Ataque": return "Attack Speed";
                case "Res. Elemental": return "Elemental Res.";
                case "Res. Efeitos": return "Effect Res.";
                case "Poder Habilidade": return "Skill Power";
                default: return PlanetDiscover.Core.EnglishTextCatalog.Translate(pt);
            }
        }
    }

    public struct EquipStatSnapshot
    {
        public int Atk, Mag, Def, MDef, MaxHp, MaxMp, Speed, Str, Int, Dex, Sta;
        public float CritChance, AttackSpeedPct, ElemResistPct, DebuffResistPct, SkillPowerPct;

        private static readonly EquipmentSlot[] AllEquippedSlots =
        {
            EquipmentSlot.Weapon,
            EquipmentSlot.Shield,
            EquipmentSlot.Armor,
            EquipmentSlot.Forearm,
            EquipmentSlot.Arm,
            EquipmentSlot.Gloves,
            EquipmentSlot.LegShinKnee,
            EquipmentSlot.Feet,
            EquipmentSlot.Headpiece,
            EquipmentSlot.Necklace,
            EquipmentSlot.Ring,
            EquipmentSlot.Ring2,
            EquipmentSlot.HiddenWeapon,
            EquipmentSlot.Pet
        };

        public static EquipStatSnapshot Capture(CombatUnitState unit)
        {
            var s = new EquipStatSnapshot();
            if (unit == null) return s;

            int holderLevel = unit.Level;
            for (int i = 0; i < AllEquippedSlots.Length; i++)
            {
                string id = EquipmentManager.GetEquippedItemId(unit, AllEquippedSlots[i]);
                if (string.IsNullOrEmpty(id)) continue;
                var d = ItemCatalog.Get(id);
                if (d == null) continue;

                s.Atk += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusAtk, holderLevel);
                s.Mag += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusMag, holderLevel);
                s.Def += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusDef, holderLevel);
                s.MDef += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusMDef, holderLevel);
                s.MaxHp += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusMaxHp, holderLevel);
                s.MaxMp += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusMaxMp, holderLevel);
                s.Speed += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusSpeed, holderLevel);
                s.Str += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusStr, holderLevel);
                s.Int += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusInt, holderLevel);
                s.Dex += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusDex, holderLevel);
                s.Sta += UniqueWeaponScalingSystem.ScaleIntBonus(d, d.BonusSta, holderLevel);
                s.CritChance += UniqueWeaponScalingSystem.ScaleFloatBonus(d, d.BonusCritChance, holderLevel);
                s.AttackSpeedPct += UniqueWeaponScalingSystem.ScaleFloatBonus(d, d.BonusAttackSpeedPercent, holderLevel);
                s.ElemResistPct += UniqueWeaponScalingSystem.ScaleFloatBonus(d, d.BonusElementalResistPercent, holderLevel);
                s.DebuffResistPct += UniqueWeaponScalingSystem.ScaleFloatBonus(d, d.BonusDebuffResistPercent, holderLevel);
                s.SkillPowerPct += d.BoostedSkillPowerBonusPercent;
            }

            var setBonuses = ArmorSetEvaluator.ComputeTotalBonuses(unit);
            s.Atk += setBonuses.BonusAtk;
            s.Mag += setBonuses.BonusMag;
            s.Def += setBonuses.BonusDef;
            s.MaxHp += setBonuses.BonusMaxHp;
            s.MaxMp += setBonuses.BonusMaxMp;
            s.Speed += setBonuses.BonusSpeed;
            s.CritChance += setBonuses.BonusCritChance;
            s.AttackSpeedPct += setBonuses.BonusAttackSpeedPercent;
            s.ElemResistPct += setBonuses.BonusElementalResistPercent;
            s.DebuffResistPct += setBonuses.BonusDebuffResistPercent;

            return s;
        }

        public static List<EquipStatDelta> ComputeDeltas(EquipStatSnapshot before, EquipStatSnapshot after)
        {
            var gains = new List<EquipStatDelta>(8);
            var losses = new List<EquipStatDelta>(8);

            void AddInt(string label, int b, int a)
            {
                int diff = a - b;
                if (diff == 0) return;
                var d = new EquipStatDelta { Label = label, Delta = diff, IsPercent = false };
                if (diff > 0) gains.Add(d); else losses.Add(d);
            }

            void AddPct(string label, float b, float a)
            {
                float diff = a - b;
                if (Mathf.Abs(diff) < 0.004f) return;
                var d = new EquipStatDelta { Label = label, Delta = diff, IsPercent = true };
                if (diff > 0f) gains.Add(d); else losses.Add(d);
            }

            AddInt("ATQ", before.Atk, after.Atk);
            AddInt("MAG", before.Mag, after.Mag);
            AddInt("DEF", before.Def, after.Def);
            AddInt("DEF.M", before.MDef, after.MDef);
            AddInt("HP Máx", before.MaxHp, after.MaxHp);
            AddInt("MP Máx", before.MaxMp, after.MaxMp);
            AddInt("VEL", before.Speed, after.Speed);
            AddInt("FOR", before.Str, after.Str);
            AddInt("INT", before.Int, after.Int);
            AddInt("DES", before.Dex, after.Dex);
            AddInt("VIT", before.Sta, after.Sta);
            AddPct("Crítico", before.CritChance, after.CritChance);
            {
                float dAps = AttackSpeedRules.PercentBonusAsAttacksPerSecond(after.AttackSpeedPct - before.AttackSpeedPct);
                if (Mathf.Abs(dAps) >= 0.005f)
                {
                    var d = new EquipStatDelta { Label = AttackSpeedRules.NamePt, Delta = dAps, IsAttacksPerSecond = true };
                    if (dAps > 0f) gains.Add(d); else losses.Add(d);
                }
            }
            AddPct("Res. Elemental", before.ElemResistPct, after.ElemResistPct);
            AddPct("Res. Efeitos", before.DebuffResistPct, after.DebuffResistPct);
            AddPct("Poder Habilidade", before.SkillPowerPct, after.SkillPowerPct);

            gains.AddRange(losses);
            return gains;
        }
    }

    /// <summary>
    /// Aviso visual AAA ao equipar item (duplo-clique ou menu de contexto no inventário):
    /// exibe "Equipamento &lt;Nome&gt; foi equipado com sucesso!" com moldura chanfrada na cor da raridade,
    /// miniatura do item e lista abaixo com todos os status que subiram (VERDE ▲) e que caíram (VERMELHO ▼).
    /// Non-blocking (click-through) e animado em tempo unscaled (funciona com o inventário aberto ou fechado).
    /// </summary>
    public sealed class EquipmentEquipBannerOverlay : MonoBehaviour
    {
        public const float EnterDuration = 0.24f;
        public const float HoldDuration = 3.40f;   // 1 s a menos que antes (4.40 s), a pedido do Mayke; entrada/saída inalteradas
        public const float ExitDuration = 0.45f;

        public static readonly Color GainColor = new Color(0.32f, 0.96f, 0.52f, 1f);
        public static readonly Color LossColor = new Color(1.00f, 0.31f, 0.38f, 1f);
        private static readonly Color GainPillBg = new Color(0.04f, 0.20f, 0.10f, 1f);
        private static readonly Color LossPillBg = new Color(0.24f, 0.05f, 0.08f, 1f);
        private static readonly Color NeutralColor = new Color(0.45f, 0.88f, 1.00f, 1f);

        private static EquipmentEquipBannerOverlay _instance;

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _card;
        private BannerGraphic _graphic;
        private VisualElement _slot;
        private VisualElement _slotGlow;
        private VisualElement _icon;
        private Label _eyebrow;
        private Label _title;
        private Button _closeBtn;
        private VisualElement _divider;
        private VisualElement _statsList;

        private bool _built;
        private bool _visible;
        private float _elapsed;

        public bool IsShowing => _visible;
        public string LastTitleText => _title != null ? _title.text : "";
        public int LastRenderedDeltaCount { get; private set; }
        public Button CloseButton => _closeBtn;

        public void Dismiss()
        {
            _visible = false;
            _elapsed = 0f;
            if (_card != null)
                _card.style.display = DisplayStyle.None;
        }

        public static EquipmentEquipBannerOverlay Ensure()
        {
            if (_instance != null)
            {
                _instance.EnsureBuilt();
                return _instance;
            }
            var existing = FindFirstObjectByType<EquipmentEquipBannerOverlay>();
            if (existing != null)
            {
                _instance = existing;
                existing.EnsureBuilt();
                return existing;
            }
            var go = new GameObject("EquipmentEquipBannerOverlay");
            _instance = go.AddComponent<EquipmentEquipBannerOverlay>();
            _instance.EnsureBuilt();
            return _instance;
        }

        public static void ShowEquipped(ItemDefinition def, IReadOnlyList<EquipStatDelta> deltas)
        {
            if (def == null) return;
            Ensure().Present(def, deltas);
        }

        public void Present(ItemDefinition def, IReadOnlyList<EquipStatDelta> deltas)
        {
            EnsureBuilt();
            if (def == null) return;

            Color rarityColor = LootFeedPalette.ForRarity(def.RarityTier);
            _graphic.Accent = rarityColor;
            _graphic.Sweep01 = 0f;
            _graphic.MarkDirtyRepaint();

            OrnateUiFrames.ApplyItemSlotFrame(_slot, _slotGlow, def.RarityTier, rarityColor);
            string thumbPath = def.GetThumbnailResourcePath();
            Texture2D tex = !string.IsNullOrEmpty(thumbPath) ? Resources.Load<Texture2D>(thumbPath) : null;
            if (tex != null)
            {
                _icon.style.backgroundImage = new StyleBackground(tex);
                _icon.style.display = DisplayStyle.Flex;
            }
            else
            {
                _icon.style.backgroundImage = StyleKeyword.None;
                _icon.style.display = DisplayStyle.None;
            }

            var lang = GameSettingsManager.CurrentLanguage;
            string slotLabel = def.EquipSlot != EquipmentSlot.None
                ? EquipmentManager.GetSlotDisplayName(def.EquipSlot)
                : "Equipamento";
            _eyebrow.text = BuildEyebrowText(slotLabel, lang);
            _eyebrow.style.color = Color.Lerp(rarityColor, Color.white, 0.25f);

            string itemName = string.IsNullOrEmpty(def.Name) ? def.Id : def.Name;
            _title.text = BuildTitleText(itemName, lang);
            _title.style.color = new Color(0.95f, 0.98f, 1f, 1f);

            _divider.style.backgroundColor = new Color(rarityColor.r, rarityColor.g, rarityColor.b, 0.45f);

            _statsList.Clear();
            LastRenderedDeltaCount = 0;

            if (deltas != null && deltas.Count > 0)
            {
                for (int i = 0; i < deltas.Count; i++)
                {
                    var d = deltas[i];
                    if (d == null) continue;
                    LastRenderedDeltaCount++;
                    _statsList.Add(BuildStatRow(d, lang));
                }
            }
            else
            {
                var neutralRow = new VisualElement { pickingMode = PickingMode.Ignore };
                neutralRow.style.flexDirection = FlexDirection.Row;
                neutralRow.style.alignItems = Align.Center;
                neutralRow.style.paddingLeft = 12;
                neutralRow.style.paddingRight = 12;
                neutralRow.style.paddingTop = 6;
                neutralRow.style.paddingBottom = 6;
                neutralRow.style.backgroundColor = new Color(0.024f, 0.024f, 0.024f, 1f);
                neutralRow.style.borderLeftWidth = 3f;
                neutralRow.style.borderLeftColor = NeutralColor;
                neutralRow.style.borderTopLeftRadius = 4;
                neutralRow.style.borderTopRightRadius = 4;
                neutralRow.style.borderBottomLeftRadius = 4;
                neutralRow.style.borderBottomRightRadius = 4;

                var lbl = new Label(BuildNeutralLineText(def.UniqueArmorAbilityName, lang))
                {
                    pickingMode = PickingMode.Ignore,
                    userData = PreLocalizedText.Marker
                };
                lbl.style.fontSize = 15;
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lbl.style.color = NeutralColor;
                neutralRow.Add(lbl);
                _statsList.Add(neutralRow);
            }

            _elapsed = 0f;
            _visible = true;
            _card.style.display = DisplayStyle.Flex;
            ApplyAnimState(0f);
        }

        // ── Textos montados POR IDIOMA (uma só língua em cada frase; o tradutor global não os reprocessa) ──
        private static bool IsPt(PlanetDiscover.Core.GameLanguage lang) => PlanetDiscover.Core.LocalizationCatalog.IsPortuguese(lang);

        private static string En(string pt) => PlanetDiscover.Core.EnglishTextCatalog.Translate(pt);

        /// <summary>PT: "Colar de Impacto de Escudo [T2 · Raro] equipado com sucesso!" · EN: "… equipped successfully!"</summary>
        public static string BuildTitleText(string itemName, PlanetDiscover.Core.GameLanguage lang)
            => IsPt(lang) ? $"{itemName} equipado com sucesso!" : $"{En(itemName)} equipped successfully!";

        public static string BuildEyebrowText(string slotDisplayNamePt, PlanetDiscover.Core.GameLanguage lang)
            => IsPt(lang)
                ? $"✦ EQUIPADO · {slotDisplayNamePt.ToUpperInvariant()}"
                : $"✦ EQUIPPED · {En(slotDisplayNamePt).ToUpperInvariant()}";

        public static string BuildNeutralLineText(string uniqueAbilityName, PlanetDiscover.Core.GameLanguage lang)
        {
            if (string.IsNullOrEmpty(uniqueAbilityName))
                return IsPt(lang) ? "◆  Atributos base mantidos" : "◆  Base attributes kept";
            return IsPt(lang) ? $"✦  Passiva ativa: {uniqueAbilityName}" : $"✦  Active passive: {En(uniqueAbilityName)}";
        }

        private static VisualElement BuildStatRow(EquipStatDelta delta, PlanetDiscover.Core.GameLanguage lang)
        {
            Color textColor = delta.IsGain ? GainColor : LossColor;
            Color bgColor = delta.IsGain ? GainPillBg : LossPillBg;

            var row = new VisualElement { name = delta.IsGain ? "equip_delta_gain" : "equip_delta_loss", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 5;
            row.style.paddingLeft = 12;
            row.style.paddingRight = 14;
            row.style.paddingTop = 6;
            row.style.paddingBottom = 6;
            row.style.backgroundColor = bgColor;
            row.style.borderLeftWidth = 3.5f;
            row.style.borderLeftColor = textColor;
            row.style.borderTopLeftRadius = 4;
            row.style.borderTopRightRadius = 6;
            row.style.borderBottomLeftRadius = 4;
            row.style.borderBottomRightRadius = 6;

            string line = IsPt(lang) ? delta.FormatLine() : delta.FormatLineEn();
            var lbl = new Label(line) { pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            lbl.style.fontSize = 16;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = textColor;
            lbl.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 2f, color = new Color(0f, 0f, 0f, 0.88f) };
            row.Add(lbl);
            return row;
        }

        private void OnDestroy()
        {
            if (_closeBtn != null)
                PlanetDiscover.Presentation.Input.UIInputBlocker.UnregisterPickArea(_closeBtn);
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (!_built || !_visible) return;
            _elapsed += Time.unscaledDeltaTime;
            float total = EnterDuration + HoldDuration + ExitDuration;
            if (_elapsed >= total)
            {
                _visible = false;
                _card.style.display = DisplayStyle.None;
                return;
            }
            ApplyAnimState(_elapsed);
        }

        private void ApplyAnimState(float t)
        {
            float alpha;
            float yOffset;
            float scale;

            if (t < EnterDuration)
            {
                float u = Mathf.Clamp01(t / EnterDuration);
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                alpha = ease;
                yOffset = Mathf.Lerp(-24f, 0f, ease);
                scale = Mathf.Lerp(0.94f, 1f, ease);
            }
            else if (t < EnterDuration + HoldDuration)
            {
                alpha = 1f;
                yOffset = 0f;
                scale = 1f;
            }
            else
            {
                float u = Mathf.Clamp01((t - EnterDuration - HoldDuration) / ExitDuration);
                float ease = u * u;
                alpha = 1f - ease;
                yOffset = Mathf.Lerp(0f, -18f, ease);
                scale = Mathf.Lerp(1f, 0.97f, ease);
            }

            _card.style.opacity = alpha;
            _card.style.translate = new Translate(0f, yOffset);
            _card.style.scale = new Scale(new Vector3(scale, scale, 1f));

            if (_graphic != null)
            {
                float sweep = t / 0.80f;
                _graphic.Sweep01 = sweep < 1f ? sweep : -1f;
                _graphic.MarkDirtyRepaint();
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;

            _document = GetComponent<UIDocument>();
            if (_document == null) _document = gameObject.AddComponent<UIDocument>();
            if (_document.panelSettings == null)
            {
                var ps = ScriptableObject.CreateInstance<PanelSettings>();
                var theme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (theme != null) ps.themeStyleSheet = theme;
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                ps.sortingOrder = 260; // Acima da ficha/inventário (200), abaixo do cursor (30000)
                _document.panelSettings = ps;
            }

            _root = _document.rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.top = 0;
            _root.style.right = 0;
            _root.style.bottom = 0;
            _root.style.alignItems = Align.Center;
            _root.style.justifyContent = Justify.FlexStart;
            _root.style.paddingTop = 64;

            SolidTextBackdrop.Watch(_root);
            _card = new VisualElement { name = "equip_success_banner", pickingMode = PickingMode.Ignore };
            _card.style.minWidth = 430;
            _card.style.maxWidth = 560;
            _card.style.paddingLeft = 20;
            _card.style.paddingRight = 22;
            _card.style.paddingTop = 16;
            _card.style.paddingBottom = 16;
            _card.style.flexDirection = FlexDirection.Column;
            _card.style.display = DisplayStyle.None;
            _card.style.overflow = Overflow.Visible;
            _root.Add(_card);

            _graphic = new BannerGraphic();
            _card.Add(_graphic);

            // Cabeçalho: Ícone ornamentado + Título de sucesso
            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            _card.Add(header);

            _slot = new VisualElement { name = "equip_banner_slot", pickingMode = PickingMode.Ignore };
            _slot.style.position = Position.Relative;
            _slot.style.width = 58;
            _slot.style.height = 58;
            _slot.style.flexShrink = 0;
            _slot.style.marginRight = 14;
            _slot.style.overflow = Overflow.Hidden;
            header.Add(_slot);

            _slotGlow = new VisualElement { pickingMode = PickingMode.Ignore };
            _slotGlow.style.position = Position.Absolute;
            _slotGlow.style.left = 1; _slotGlow.style.right = 1; _slotGlow.style.top = 1; _slotGlow.style.bottom = 1;
            _slotGlow.style.borderTopWidth = 1.5f; _slotGlow.style.borderBottomWidth = 1.5f;
            _slotGlow.style.borderLeftWidth = 1.5f; _slotGlow.style.borderRightWidth = 1.5f;
            _slot.Add(_slotGlow);

            _icon = new VisualElement { pickingMode = PickingMode.Ignore };
            _icon.style.position = Position.Absolute;
            _icon.style.left = 3; _icon.style.right = 3; _icon.style.top = 3; _icon.style.bottom = 3;   // arte preenche o slot (≈5% de folga)
            _icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            _slot.Add(_icon);

            var titleCol = new VisualElement { pickingMode = PickingMode.Ignore };
            titleCol.style.flexDirection = FlexDirection.Column;
            titleCol.style.flexGrow = 1;
            titleCol.style.flexShrink = 1;
            header.Add(titleCol);

            _eyebrow = new Label("✦ EQUIPADO") { pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            _eyebrow.style.fontSize = 12;
            _eyebrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            _eyebrow.style.letterSpacing = 1.6f;
            _eyebrow.style.marginBottom = 3;
            titleCol.Add(_eyebrow);

            _title = new Label("") { name = "equip_banner_title", pickingMode = PickingMode.Ignore, userData = PreLocalizedText.Marker };
            _title.style.fontSize = 18;
            _title.style.unityFontStyleAndWeight = FontStyle.Bold;
            _title.style.whiteSpace = WhiteSpace.Normal;
            _title.style.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 3f, color = new Color(0f, 0f, 0f, 0.92f) };
            titleCol.Add(_title);

            // Botão X clean no canto superior direito para fechar o aviso imediatamente
            Color closeIdleBg = new Color(1f, 1f, 1f, 0.08f);
            Color closeHoverBg = new Color(0.86f, 0.26f, 0.36f, 0.34f);
            Color closeIdleBorder = new Color(0.82f, 0.88f, 0.96f, 0.24f);
            Color closeHoverBorder = new Color(1f, 0.56f, 0.62f, 0.78f);
            Color closeIdleText = new Color(0.88f, 0.93f, 0.99f, 0.92f);

            _closeBtn = new Button(() =>
            {
                PlanetDiscover.Presentation.Input.UIInputBlocker.SwallowPointer();
                Dismiss();
            })
            {
                name = "equip_banner_close_btn",
                text = "X",
                pickingMode = PickingMode.Position,
                userData = PreLocalizedText.Marker
            };
            _closeBtn.style.width = 30;
            _closeBtn.style.height = 30;
            _closeBtn.style.marginLeft = 12;
            _closeBtn.style.marginTop = 0;
            _closeBtn.style.marginBottom = 0;
            _closeBtn.style.marginRight = 0;
            _closeBtn.style.paddingLeft = 0;
            _closeBtn.style.paddingRight = 0;
            _closeBtn.style.paddingTop = 0;
            _closeBtn.style.paddingBottom = 0;
            _closeBtn.style.flexShrink = 0;
            _closeBtn.style.alignSelf = Align.FlexStart;
            _closeBtn.style.fontSize = 14;
            _closeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            _closeBtn.style.unityTextAlign = TextAnchor.MiddleCenter;
            _closeBtn.style.color = closeIdleText;
            _closeBtn.style.backgroundColor = closeIdleBg;
            _closeBtn.style.borderTopLeftRadius = _closeBtn.style.borderTopRightRadius =
                _closeBtn.style.borderBottomLeftRadius = _closeBtn.style.borderBottomRightRadius = 8;
            _closeBtn.style.borderTopWidth = _closeBtn.style.borderBottomWidth =
                _closeBtn.style.borderLeftWidth = _closeBtn.style.borderRightWidth = 1f;
            _closeBtn.style.borderTopColor = _closeBtn.style.borderBottomColor =
                _closeBtn.style.borderLeftColor = _closeBtn.style.borderRightColor = closeIdleBorder;
            _closeBtn.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _closeBtn.style.backgroundColor = closeHoverBg;
                _closeBtn.style.borderTopColor = _closeBtn.style.borderBottomColor =
                    _closeBtn.style.borderLeftColor = _closeBtn.style.borderRightColor = closeHoverBorder;
                _closeBtn.style.color = Color.white;
            });
            _closeBtn.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                _closeBtn.style.backgroundColor = closeIdleBg;
                _closeBtn.style.borderTopColor = _closeBtn.style.borderBottomColor =
                    _closeBtn.style.borderLeftColor = _closeBtn.style.borderRightColor = closeIdleBorder;
                _closeBtn.style.color = closeIdleText;
            });
            header.Add(_closeBtn);
            PlanetDiscover.Presentation.Input.UIInputBlocker.RegisterPickArea(_closeBtn);

            _divider = new VisualElement { pickingMode = PickingMode.Ignore };
            _divider.style.height = 1.5f;
            _divider.style.marginTop = 12;
            _divider.style.marginBottom = 10;
            _card.Add(_divider);

            _statsList = new VisualElement { name = "equip_banner_stats", pickingMode = PickingMode.Ignore };
            _statsList.style.flexDirection = FlexDirection.Column;
            _card.Add(_statsList);

            _built = true;
        }

        private sealed class BannerGraphic : VisualElement
        {
            public Color Accent = new Color(0.98f, 0.78f, 0.28f, 1f);
            public float Sweep01 = -1f;
            private static readonly Color Glass = new Color(0.020f, 0.020f, 0.020f, 1f);   // 100% opaco
            private readonly List<Vector2> _poly = new List<Vector2>(8);
            private readonly List<Vector2> _tmp = new List<Vector2>(16);
            private readonly List<Vector2> _out = new List<Vector2>(16);

            public BannerGraphic()
            {
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
                generateVisualContent += Draw;
            }

            private static void PathOf(Painter2D p, List<Vector2> pts)
            {
                p.BeginPath();
                p.MoveTo(pts[0]);
                for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]);
                p.ClosePath();
            }

            private void FillClipped(Painter2D p, List<Vector2> shape, Color c)
            {
                LootFeedOverlay.ChamferRowGraphic.Clip(shape, _poly, _out, _tmp);
                if (_out.Count < 3) return;
                p.fillColor = c;
                PathOf(p, _out);
                p.Fill();
            }

            private void Draw(MeshGenerationContext mgc)
            {
                float w = contentRect.width, h = contentRect.height;
                if (w < 8f || h < 8f) return;
                var p = mgc.painter2D;
                float c = 14f;
                var a = Accent;

                // Halo neon externo
                LootFeedOverlay.ChamferRowGraphic.ChamferPoly(_poly, w, h, c, -2f);
                PathOf(p, _poly); p.lineJoin = LineJoin.Miter;
                p.strokeColor = new Color(a.r, a.g, a.b, 0.14f); p.lineWidth = 9f; p.Stroke();
                LootFeedOverlay.ChamferRowGraphic.ChamferPoly(_poly, w, h, c, -0.5f);
                PathOf(p, _poly);
                p.strokeColor = new Color(a.r, a.g, a.b, 0.30f); p.lineWidth = 4f; p.Stroke();

                // Vidro obsidiana espacial
                LootFeedOverlay.ChamferRowGraphic.ChamferPoly(_poly, w, h, c, 0f);
                p.fillColor = Glass;
                PathOf(p, _poly); p.Fill();

                // Reflexo superior + aura de raridade
                var sheen = new List<Vector2> { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h * 0.35f), new Vector2(0, h * 0.35f) };
                FillClipped(p, sheen, new Color(0.65f, 0.85f, 1f, 0.08f));
                var topBar = new List<Vector2> { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, 3.5f), new Vector2(0, 3.5f) };
                FillClipped(p, topBar, new Color(a.r, a.g, a.b, 0.92f));

                // Varredura luminosa na entrada
                if (Sweep01 >= 0f && Sweep01 < 1f)
                {
                    float e = Sweep01 * Sweep01 * (3f - 2f * Sweep01);
                    float cx = Mathf.Lerp(-0.2f * w - 40f, 1.2f * w + 40f, e);
                    float fade = Mathf.Sin(Mathf.PI * Sweep01);
                    Color sc = Color.Lerp(a, Color.white, 0.6f);
                    float hw = 32f, sk = h * 0.32f;
                    var band = new List<Vector2> { new Vector2(cx - hw + sk, 0), new Vector2(cx + hw + sk, 0), new Vector2(cx + hw - sk, h), new Vector2(cx - hw - sk, h) };
                    FillClipped(p, band, new Color(sc.r, sc.g, sc.b, 0.22f * fade));
                }

                // Contorno chanfrado nítido
                LootFeedOverlay.ChamferRowGraphic.ChamferPoly(_poly, w, h, c, 0.75f);
                PathOf(p, _poly);
                p.strokeColor = new Color(a.r, a.g, a.b, 0.94f); p.lineWidth = 1.75f; p.Stroke();
            }
        }
    }
}
