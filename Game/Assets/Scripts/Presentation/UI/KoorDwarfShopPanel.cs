using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel UI Interativo do 1º NPC Comerciante ("O Anão" na Cidade do Koor · Cenário C):
    /// - Aba COMPRAR: mostra estoque limitado (5× Poção de Vida 53G · 5× Poção de Mana 68G · +50% mais caro no subterrâneo,
    ///   ou preço normal/ilimitado caso já tenha sido resgatado para a Sala de Máquinas da Nave!).
    /// - Aba VENDER: lista os itens da Bag do jogador pagando SEMPRE exatamente 25% do preço normal de compra!
    /// </summary>
    public sealed class KoorDwarfShopPanel : MonoBehaviour
    {
        private GameSession _session;
        private Canvas _canvas;
        private Text _headerGoldText;
        private Text _toastText;
        private Transform _listContainer;
        private bool _isSellTab;
        private Action _onClosed;
        private UguiPanelTransition _anim;

        /// <summary>Estado lógico: fechando já é falso (a animação de saída não conta).</summary>
        public bool IsOpen => _anim != null && _anim.IsOpen;
        /// <summary>Aberto ou ainda fazendo a animação de saída (0,14 s): use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _anim != null && _anim.IsVisibleOrClosing;

        public void Open(GameSession session, Action onClosed = null)
        {
            if (session == null) return;
            _session = session;
            _onClosed = onClosed;
            _isSellTab = false;
            EnsureUi();
            _anim.Show(); // fade + zoom 0,965→1 + subida (instantâneo no EditMode e modo leve)
            _toastText.text = "O Anão: \"Subterrâneo é caro, viajante... +50% nas poções e pago 25% no que você trouxer!\"";
            RebuildRows();
        }

        public void Close()
        {
            if (_anim != null) _anim.Hide(); // fade + zoom 1→0,975 em 0,14 s, input bloqueado até sumir
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();

            if (DesktopInputRouter.WasCloseModalPressed())
            {
                Close();
                return;
            }

            if (DesktopInputRouter.WasTabPrevPressed() || DesktopInputRouter.WasTabNextPressed())
            {
                _isSellTab = !_isSellTab;
                RebuildRows();
            }
        }

        private void EnsureUi()
        {
            if (_canvas != null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var cGo = new GameObject("KoorDwarfShopCanvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9950;
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            cGo.AddComponent<GraphicRaycaster>();
            UguiEventSystemBootstrap.Ensure(); // sem EventSystem nenhum clique chega aos botões (as cenas Khar-Dûn não têm um)

            var dim = new GameObject("DimBg");
            dim.transform.SetParent(cGo.transform, false);
            dim.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.04f, 0.78f);
            Stretch(dim.GetComponent<RectTransform>());

            var panel = new GameObject("ShopWindow");
            panel.transform.SetParent(cGo.transform, false);
            var prt = panel.AddComponent<RectTransform>();
            prt.sizeDelta = new Vector2(920f, 640f);
            panel.AddComponent<Image>().color = new Color(0.08f, 0.06f, 0.09f, 0.96f);
            _anim = UguiPanelTransition.Attach(cGo, prt);

            // Retrato oficial do Anão de Koor (não usa ICONES PERSONAGENS).
            var portraitTex = CharacterPortraitView.LoadForCharacter("koor_dwarf");
            if (portraitTex != null)
            {
                var frame = CharacterPortraitView.CreateFramedUgui(
                    panel.transform, "DwarfPortrait",
                    new Vector2(-365f, 240f), new Vector2(126f, 126f), portraitTex);
                var frt = (RectTransform)frame.transform;
                frt.anchorMin = new Vector2(0.5f, 0.5f);
                frt.anchorMax = new Vector2(0.5f, 0.5f);
                frt.pivot = new Vector2(0.5f, 0.5f);
                frt.anchoredPosition = new Vector2(-365f, 240f);
                frt.sizeDelta = new Vector2(126f, 126f);
            }

            CreateLabel(panel.transform, "Title", "O ANÃO DA CIDADE DO KOOR — 1º COMERCIANTE",
                font, 24, new Color(1f, 0.84f, 0.36f), new Vector2(30f, 268f), new Vector2(680f, 38f));

            _headerGoldText = CreateLabel(panel.transform, "GoldText", "Soberanos: 0",
                font, 20, new Color(0.96f, 0.90f, 0.56f), new Vector2(30f, 228f), new Vector2(680f, 30f));

            // Abas Comprar / Vender / Fechar
            CreateButton(panel.transform, "TabBuy", "COMPRAR POÇÕES (+50%)", new Color(0.18f, 0.36f, 0.24f),
                new Vector2(-240f, 165f), new Vector2(280f, 44f), font, () => { _isSellTab = false; RebuildRows(); });
            CreateButton(panel.transform, "TabSell", "VENDER ITENS (25%)", new Color(0.38f, 0.24f, 0.14f),
                new Vector2(70f, 165f), new Vector2(280f, 44f), font, () => { _isSellTab = true; RebuildRows(); });
            CreateButton(panel.transform, "BtnClose", "FECHAR [ESC]", new Color(0.45f, 0.16f, 0.16f),
                new Vector2(345f, 165f), new Vector2(170f, 44f), font, Close);

            // Container de linhas
            var listGo = new GameObject("ListContainer");
            listGo.transform.SetParent(panel.transform, false);
            var lrt = listGo.AddComponent<RectTransform>();
            lrt.anchoredPosition = new Vector2(0f, -45f);
            lrt.sizeDelta = new Vector2(840f, 340f);
            listGo.AddComponent<Image>().color = new Color(0.05f, 0.04f, 0.06f, 0.85f);
            var vlg = listGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 10;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;
            _listContainer = listGo.transform;

            _toastText = CreateLabel(panel.transform, "Toast", "",
                font, 17, new Color(0.84f, 0.92f, 1f), new Vector2(0f, -268f), new Vector2(840f, 48f));
        }

        private void RebuildRows()
        {
            if (_session == null || _listContainer == null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int i = _listContainer.childCount - 1; i >= 0; i--)
                Destroy(_listContainer.GetChild(i).gameObject);

            _headerGoldText.text = $"Seus Soberanos: {_session.Inventory.Gold:N0}   |   Regra: Recompra sempre 25% do valor normal";

            if (!_isSellTab)
            {
                var merchant = _session.KoorDwarfMerchant;
                if (merchant == null || merchant.Stock == null) return;
                foreach (var entry in merchant.Stock)
                {
                    if (entry == null) continue;
                    bool limited = entry.MaxStock > 0;
                    string stockLabel = limited ? $"Estoque: {entry.RemainingStock}/{entry.MaxStock}" : "Estoque: Ilimitado";
                    string line = $"{entry.DisplayName}   |   {stockLabel}   |   Normal: {entry.NormalBasePrice} Sob. → Anão: {entry.MerchantUnitPrice} Sob.";
                    bool canBuy = (!limited || entry.RemainingStock > 0) && _session.Inventory.Gold >= entry.MerchantUnitPrice;
                    string itemId = entry.ItemId;
                    AddRow(font, line, canBuy ? $"COMPRAR ({entry.MerchantUnitPrice} Sob.)" : "INDISPONÍVEL",
                        canBuy ? new Color(0.18f, 0.44f, 0.28f) : new Color(0.24f, 0.22f, 0.24f),
                        () =>
                        {
                            var r = _session.TryBuyFromKoorDwarf(itemId, 1);
                            _toastText.text = r.Message;
                            RebuildRows();
                        });
                }
            }
            else
            {
                var stacks = _session.Inventory.Stacks;
                int shown = 0;
                for (int i = 0; i < stacks.Count && shown < 5; i++)
                {
                    var st = stacks[i];
                    if (st == null || st.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(st.ItemId);
                    if (def == null) continue;
                    int unitSell = NpcMerchantShop.ComputeSellValue(def.BasePrice);
                    string line = $"{def.Name} (×{st.Quantity})   |   Compra Normal: {def.BasePrice} Sob. → Venda 25%: +{unitSell} Sob./un";
                    string id = st.ItemId;
                    AddRow(font, line, $"VENDER 1 (+{unitSell} Sob.)", new Color(0.46f, 0.30f, 0.14f),
                        () =>
                        {
                            var r = _session.TrySellToKoorDwarf(id, 1);
                            _toastText.text = r.Message;
                            RebuildRows();
                        });
                    shown++;
                }

                if (shown == 0)
                    CreateLabel(_listContainer, "EmptySell", "Nenhum item vendável na sua bolsa no momento.", font, 18, new Color(0.706f, 0.776f, 0.871f, 1f), Vector2.zero, new Vector2(800f, 44f));
            }
        }

        private void AddRow(Font font, string text, string btnLabel, Color btnColor, Action onClick)
        {
            var row = new GameObject("Row");
            row.transform.SetParent(_listContainer, false);
            var rt = row.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(810f, 54f);
            row.AddComponent<Image>().color = new Color(0.11f, 0.10f, 0.14f, 0.92f);

            var lbl = CreateLabel(row.transform, "Text", text, font, 16, Color.white, new Vector2(-105f, 0f), new Vector2(580f, 46f));
            lbl.alignment = TextAnchor.MiddleLeft;

            CreateButton(row.transform, "ActionBtn", btnLabel, btnColor, new Vector2(295f, 0f), new Vector2(195f, 38f), font, onClick);
        }

        private static Text CreateLabel(Transform parent, string name, string content, Font font, int size, Color col, Vector2 pos, Vector2 dims)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            var t = go.AddComponent<Text>();
            t.text = content;
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = col;
            return t;
        }

        private static void CreateButton(Transform parent, string name, string label, Color bg, Vector2 pos, Vector2 dims, Font font, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            go.AddComponent<Image>().color = bg;
            var b = go.AddComponent<Button>();
            b.onClick.AddListener(() => onClick?.Invoke());
            CreateLabel(go.transform, "Lbl", label, font, 15, Color.white, Vector2.zero, dims);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
