using System;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Quadro do parceiro no HUD (canto superior esquerdo, logo abaixo do cartão de identidade 440×112 em (16,-16)):
    /// retrato 3D vivo, nome, HP e o ícone do modo da IA. Clique abre o Controle da IA.
    /// </summary>
    public sealed class HudPartyFrame
    {
        public const float Left = 16f;
        public const float Top = 136f;   // 16 + 112 do cartão de identidade + 8 de folga
        public const float Width = 330f;
        public const float Height = 92f;

        public RectTransform Root { get; private set; }
        public event Action Clicked;

        private RawImage _portrait;
        private Text _initial, _name, _hpText, _modeText, _state;
        private Image _hpFill, _modeGem;
        private PartnerAiMode _lastMode = (PartnerAiMode)(-1);

        public static HudPartyFrame Build(Transform canvasRoot)
        {
            var f = new HudPartyFrame();
            f.BuildInternal(canvasRoot);
            return f;
        }

        private void BuildInternal(Transform canvasRoot)
        {
            Root = PartyUiKit.Place(PartyUiKit.Rect(canvasRoot, "HudPartyFrame"), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(Left, -Top), new Vector2(Width, Height));
            var bg = PartyUiKit.Frame(Root, PartyUiKit.TexDeityGold, PartyUiKit.BorderDeity, 1.5f);
            bg.raycastTarget = true;
            var btn = Root.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.ColorTint;
            btn.onClick.AddListener(() => Clicked?.Invoke());

            var slot = PartyUiKit.Place(PartyUiKit.Rect(Root, "Slot"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(76f, 76f));
            var inner = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "Inner"), 7, 7, 7, 7);
            _portrait = inner.gameObject.AddComponent<RawImage>();
            _portrait.raycastTarget = false;
            _initial = PartyUiKit.Label(inner, "I", "V", PartyUiKit.TitleFont, 30, PartyUiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_initial.transform);
            var sf = PartyUiKit.Stretch(PartyUiKit.Rect(slot, "F"));
            PartyUiKit.Frame(sf, PartyUiKit.TexCardSlot, PartyUiKit.BorderSlot, 4f).fillCenter = false;
            sf.SetAsLastSibling();

            _name = PartyUiKit.Label(Root, "Name", PartyCompanionIds.ValeriusDisplayName, PartyUiKit.TitleFont, 16, PartyUiKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            PartyUiKit.Place((RectTransform)_name.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(94, -10), new Vector2(-160, 24));
            _state = PartyUiKit.Label(Root, "State", "1º Parceiro", PartyUiKit.BodyFont, 11, PartyUiKit.TextSoft, TextAnchor.MiddleLeft);
            PartyUiKit.Place((RectTransform)_state.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(94, -33), new Vector2(-160, 18));
            var hpRt = PartyUiKit.Place(PartyUiKit.Rect(Root, "Hp"), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(94, 16), new Vector2(-166, 18));
            _hpFill = PartyUiKit.HpBar(hpRt, out _hpText);
            _hpText.fontSize = 11;

            var gem = PartyUiKit.Place(PartyUiKit.Rect(Root, "ModeGem"), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(60, 60));
            PartyUiKit.Frame(gem, PartyUiKit.TexCardSlot, PartyUiKit.BorderSlot, 4.2f);
            _modeGem = PartyUiKit.Solid(gem, "Gem", Color.white);
            PartyUiKit.Stretch((RectTransform)_modeGem.transform, 9, 9, 9, 9);
            _modeText = PartyUiKit.Label(gem, "M", "", PartyUiKit.BodyFont, 13, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            PartyUiKit.Stretch((RectTransform)_modeText.transform);
            var key = PartyUiKit.Keycap(gem, PartyCompanionDirector.AiPanelKeyLabel, 22f);
            PartyUiKit.Place(key, new Vector2(1, 0), new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-4, 4), new Vector2(22, 22));
        }

        public void SetVisible(bool v)
        {
            if (Root != null && Root.gameObject.activeSelf != v) Root.gameObject.SetActive(v);
        }

        public void Refresh(PartyMemberView m, PartnerAiMode mode)
        {
            if (Root == null) return;
            _portrait.texture = m.Portrait;
            _portrait.color = m.Portrait != null ? Color.white : new Color(0.06f, 0.09f, 0.14f, 1f);
            _initial.text = m.Portrait != null ? "" : "V";
            _name.text = m.Name;
            _state.text = m.IsDowned ? "CAÍDO" : $"1º Parceiro · {PartnerAiLabels.Mode(mode)}";
            _state.color = m.IsDowned ? PartyUiKit.HpRed : PartyUiKit.TextSoft;
            PartyUiKit.SetHp(_hpFill, _hpText, m.Hp, m.MaxHp);
            if (mode != _lastMode)
            {
                _lastMode = mode;
                PartnerAiControlPanel.ApplyModeGem(_modeGem, _modeText, mode);
            }
        }
    }
}
