using System;
using PlanetDiscover.Backend;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Painel UI Interativo dos 4 Slots Independentes de Save (Checkpoint de Khar-Dûn & Menu de Jogo):
    /// - Permite escolher salvar em qualquer um dos 4 slots (1..4) sem sobrescrever os saves anteriores!
    /// - Ao salvar em um Checkpoint, restaura 100% do HP e MP de todo o grupo.
    /// - Exibe nome do herói, nível, local, data e selo da escolha com Valerius Korr.
    /// </summary>
    public sealed class SaveSlotsModalPanel : MonoBehaviour
    {
        private GameSession _session;
        private string _checkpointLocationLabel = "Khar-Dûn · Checkpoint";
        private bool _healPartyOnSave = true;
        private Canvas _canvas;
        private Transform _slotsContainer;
        private Text _statusText;
        private Action _onClosed;

        public bool IsOpen => _canvas != null && _canvas.gameObject.activeSelf;

        public void Open(GameSession session, string locationLabel, bool healPartyOnSave = true, Action onClosed = null)
        {
            if (session == null) return;
            _session = session;
            _checkpointLocationLabel = string.IsNullOrWhiteSpace(locationLabel) ? "Khar-Dûn · Checkpoint" : locationLabel;
            _healPartyOnSave = healPartyOnSave;
            _onClosed = onClosed;

            EnsureUi();
            _canvas.gameObject.SetActive(true);
            _statusText.text = $"Checkpoint ativo ({_checkpointLocationLabel}) — Escolha 1 dos 4 slots independentes para Salvar ou Carregar.";
            RefreshSlots();
        }

        public void Close()
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();

            if (DesktopInputRouter.WasCloseModalPressed())
                Close();
        }

        private void EnsureUi()
        {
            if (_canvas != null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var cGo = new GameObject("SaveSlots4Canvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9960;
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            cGo.AddComponent<GraphicRaycaster>();

            var dim = new GameObject("DimBg");
            dim.transform.SetParent(cGo.transform, false);
            dim.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.80f);
            Stretch(dim.GetComponent<RectTransform>());

            var panel = new GameObject("SlotsWindow");
            panel.transform.SetParent(cGo.transform, false);
            panel.AddComponent<RectTransform>().sizeDelta = new Vector2(960f, 610f);
            panel.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.96f);

            CreateLabel(panel.transform, "Title", "CHECKPOINT · 4 SLOTS INDEPENDENTES DE SAVE",
                font, 24, new Color(0.36f, 0.92f, 1f), new Vector2(-70f, 255f), new Vector2(720f, 40f));

            CreateButton(panel.transform, "BtnClose", "FECHAR [ESC]", new Color(0.45f, 0.16f, 0.16f),
                new Vector2(365f, 255f), new Vector2(165f, 40f), font, Close);

            var listGo = new GameObject("SlotsContainer");
            listGo.transform.SetParent(panel.transform, false);
            var lrt = listGo.AddComponent<RectTransform>();
            lrt.anchoredPosition = new Vector2(0f, -5f);
            lrt.sizeDelta = new Vector2(880f, 410f);
            var vlg = listGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;
            _slotsContainer = listGo.transform;

            _statusText = CreateLabel(panel.transform, "StatusText", "",
                font, 16, new Color(0.95f, 0.88f, 0.56f), new Vector2(0f, -258f), new Vector2(880f, 44f));
        }

        private void RefreshSlots()
        {
            if (_session == null || _slotsContainer == null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int i = _slotsContainer.childCount - 1; i >= 0; i--)
                Destroy(_slotsContainer.GetChild(i).gameObject);

            var summaries = _session.ListManualSaveSlots();
            foreach (var s in summaries)
            {
                int slotIdx = s.SlotIndex;
                var row = new GameObject($"SlotRow_{slotIdx}");
                row.transform.SetParent(_slotsContainer, false);
                row.AddComponent<RectTransform>().sizeDelta = new Vector2(860f, 88f);
                row.AddComponent<Image>().color = s.Exists
                    ? new Color(0.10f, 0.14f, 0.20f, 0.94f)
                    : new Color(0.08f, 0.09f, 0.12f, 0.84f);

                string korrTag = s.KorrLoyaltyEarned
                    ? "  [★ LEALDADE KORR]"
                    : (s.KorrCityAbandoned ? "  [⚠ CIDADE ABANDONADA]" : "");

                string info = s.Exists
                    ? $"SLOT {slotIdx}  ·  {s.HeroName} (Lv.{s.HeroLevel})  ·  {s.LocationLabel}{korrTag}\nSalvo em: {s.SavedAtIso}"
                    : $"SLOT {slotIdx}  ·  [VAZIO — Clique em SALVAR para gravar sem apagar outros slots]";

                var lbl = CreateLabel(row.transform, "Info", info, font, 16,
                    s.Exists ? Color.white : new Color(0.65f, 0.70f, 0.78f),
                    new Vector2(-155f, 0f), new Vector2(520f, 76f));
                lbl.alignment = TextAnchor.MiddleLeft;

                CreateButton(row.transform, "BtnSave", "SALVAR AQUI", new Color(0.16f, 0.44f, 0.30f),
                    new Vector2(205f, 0f), new Vector2(150f, 44f), font, () =>
                    {
                        if (_healPartyOnSave && _session.PlayerSquad != null)
                        {
                            for (int u = 0; u < _session.PlayerSquad.Count; u++)
                            {
                                var unit = _session.PlayerSquad[u];
                                if (unit == null) continue;
                                unit.IsDowned = false;
                                unit.CurrentHp = unit.MaxHp;
                                unit.CurrentMp = unit.MaxMp;
                            }
                        }
                        var res = _session.SaveToManualSlot(slotIdx, _checkpointLocationLabel);
                        _statusText.text = res.Message + (_healPartyOnSave ? " (HP e MP do grupo restaurados 100%!)" : "");
                        RefreshSlots();
                    });

                CreateButton(row.transform, "BtnLoad", "CARREGAR",
                    s.Exists ? new Color(0.20f, 0.34f, 0.56f) : new Color(0.22f, 0.22f, 0.25f),
                    new Vector2(355f, 0f), new Vector2(130f, 44f), font, () =>
                    {
                        var res = _session.LoadFromManualSlot(slotIdx);
                        _statusText.text = res.Message;
                        RefreshSlots();
                    });
            }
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
