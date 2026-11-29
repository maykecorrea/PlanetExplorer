using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Presentation;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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
        private Canvas _canvas;
        private Transform _slotsContainer;
        private Text _statusText;
        private Action _onClosed;
        private UguiPanelTransition _anim;
        private readonly SaveSlotSelection _selection = new SaveSlotSelection(4);
        private readonly List<int> _slotIndexByRow = new List<int>();
        private readonly List<Outline> _rowOutlines = new List<Outline>();
        private int _openedFrame = -1;
        private readonly SaveOverwritePrompt _overwrite = new SaveOverwritePrompt();
        private readonly List<bool> _slotExistsByRow = new List<bool>();
        private GameObject _confirmRoot;
        private Text _confirmLabel;

        /// <summary>Estado lógico: fechando já é falso (a animação de saída não conta).</summary>
        public bool IsOpen => _anim != null && _anim.IsOpen;
        /// <summary>Aberto ou ainda fazendo a animação de saída (0,14 s): use para liberar input de jogo.</summary>
        public bool IsVisibleOrClosing => _anim != null && _anim.IsVisibleOrClosing;

        public void Open(GameSession session, string locationLabel, Action onClosed = null)
        {
            if (session == null) return;
            _session = session;
            _checkpointLocationLabel = string.IsNullOrWhiteSpace(locationLabel) ? "Khar-Dûn · Checkpoint" : locationLabel;
            _onClosed = onClosed;

            EnsureUi();
            if (_overwrite.IsOpen) { _overwrite.Cancel(); HideConfirmDialog(); }
            _openedFrame = Time.frameCount; // Enter/F que abriu o painel (interagir com o disco) não pode salvar no mesmo quadro
            _anim.Show(); // fade + zoom 0,965→1 + subida (instantâneo no EditMode e modo leve)
            RefreshSlots(pickDefaultSelection: true);
            SetStatus($"Checkpoint ativo ({_checkpointLocationLabel})");
            GameCursorTheme.SetUiPointerRequired("save-slots", true);
        }

        private void SetStatus(string message)
        {
            if (_statusText == null) return;
            int slot = _selection.Index < _slotIndexByRow.Count ? _slotIndexByRow[_selection.Index] : _selection.Index + 1;
            _statusText.text = $"{message}\n[SETAS] escolher slot  ·  [ENTER / F] salvar no slot {slot}  ·  [ESC] fechar";
        }

        /// <summary>Caminho único do SALVAR AQUI e do Enter/F: slot vazio grava direto; ocupado pede "Sobrescrever Slot N?".</summary>
        private void RequestSave(int slotIdx)
        {
            int row = _slotIndexByRow.IndexOf(slotIdx);
            bool exists = row >= 0 ? (row < _slotExistsByRow.Count && _slotExistsByRow[row]) : SlotExistsInSession(slotIdx);
            if (SaveOverwritePrompt.RequiresConfirmation(exists))
            {
                _overwrite.Ask(slotIdx);
                ShowConfirmDialog(slotIdx);
                return;
            }
            CommitSave(slotIdx);
        }

        private bool SlotExistsInSession(int slotIdx)
        {
            if (_session == null) return false;
            var summaries = _session.ListManualSaveSlots();
            for (int i = 0; i < summaries.Length; i++)
                if (summaries[i].SlotIndex == slotIdx) return summaries[i].Exists;
            return false;
        }

        private void CommitSave(int slotIdx)
        {
            if (_session == null) return;
            HideConfirmDialog();
            // Salvar não cura (HP/MP só dormindo no acampamento/nave/Base, com cura ou poção)
            var res = _session.SaveToManualSlot(slotIdx, _checkpointLocationLabel);
            int row = _slotIndexByRow.IndexOf(slotIdx);
            if (row >= 0) _selection.Select(row);
            RefreshSlots(pickDefaultSelection: false);
            SetStatus(res.Message);
            PlanetDiscover.Presentation.Audio.SfxBus.RaiseSaved(res != null && res.Ok); // quick_save / erro (SfxEventRouter)
        }

        private void ConfirmOverwrite()
        {
            if (!_overwrite.TryConfirm(out int slotIdx)) return;
            CommitSave(slotIdx);
        }

        private void CancelOverwrite()
        {
            if (!_overwrite.IsOpen) return;
            int slot = _overwrite.SlotIndex;
            _overwrite.Cancel();
            HideConfirmDialog();
            SetStatus($"Sobrescrita do Slot {slot} cancelada");
        }

        public void Close()
        {
            if (_overwrite.IsOpen) { _overwrite.Cancel(); HideConfirmDialog(); }
            if (_anim != null) _anim.Hide(); // fade + zoom 1→0,975 em 0,14 s, input bloqueado até sumir
            GameCursorTheme.SetUiPointerRequired("save-slots", false);
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen) return;
            DesktopInputRouter.PollActiveDeviceAndRumble();

            if (Time.frameCount <= _openedFrame) return; // ignora o quadro em que o painel abriu (e o Enter/F que o abriu)

            // Confirmação de sobrescrita: ESC cancela SÓ o diálogo (o painel continua aberto); Enter/F confirma.
            if (_overwrite.IsOpen)
            {
                if (DesktopInputRouter.WasCloseModalPressed()) { CancelOverwrite(); return; }
                if (DesktopInputRouter.WasInteractOrConfirmPressed()) { ConfirmOverwrite(); return; }
                return;
            }

            if (DesktopInputRouter.WasCloseModalPressed())
            {
                Close();
                return;
            }

            var kb = Keyboard.current;
            var gp = Gamepad.current;
            int delta = 0;
            if ((kb != null && kb.upArrowKey.wasPressedThisFrame) || (gp != null && gp.dpad.up.wasPressedThisFrame)) delta = -1;
            else if ((kb != null && kb.downArrowKey.wasPressedThisFrame) || (gp != null && gp.dpad.down.wasPressedThisFrame)) delta = 1;
            if (delta != 0)
            {
                _selection.Move(delta);
                ApplySelectionVisual();
                SetStatus("Slot selecionado");
            }

            if (DesktopInputRouter.WasInteractOrConfirmPressed() && _selection.Index < _slotIndexByRow.Count)
                RequestSave(_slotIndexByRow[_selection.Index]);
        }

        private void ApplySelectionVisual()
        {
            for (int i = 0; i < _rowOutlines.Count; i++)
                if (_rowOutlines[i] != null) _rowOutlines[i].enabled = i == _selection.Index;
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
            UguiEventSystemBootstrap.Ensure(); // sem EventSystem nenhum clique chega aos botões (as cenas Khar-Dûn não têm um)

            var dim = new GameObject("DimBg");
            dim.transform.SetParent(cGo.transform, false);
            dim.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.80f);
            Stretch(dim.GetComponent<RectTransform>());

            var panel = new GameObject("SlotsWindow");
            panel.transform.SetParent(cGo.transform, false);
            panel.AddComponent<RectTransform>().sizeDelta = new Vector2(960f, 610f);
            panel.AddComponent<Image>().color = new Color(0.06f, 0.08f, 0.12f, 0.96f);
            _anim = UguiPanelTransition.Attach(cGo, panel.GetComponent<RectTransform>());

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

            BuildConfirmDialog(cGo.transform, font);
        }

        private void BuildConfirmDialog(Transform canvas, Font font)
        {
            _confirmRoot = new GameObject("OverwriteConfirm");
            _confirmRoot.transform.SetParent(canvas, false);
            var rootRt = _confirmRoot.AddComponent<RectTransform>();
            Stretch(rootRt);
            var dim = _confirmRoot.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.06f, 0.72f); // engole cliques no painel atrás

            var box = new GameObject("ConfirmBox");
            box.transform.SetParent(_confirmRoot.transform, false);
            var brt = box.AddComponent<RectTransform>();
            brt.sizeDelta = new Vector2(560f, 200f);
            box.AddComponent<Image>().color = new Color(0.07f, 0.09f, 0.13f, 0.98f);
            var boxOutline = box.AddComponent<Outline>();
            boxOutline.effectColor = new Color(0.98f, 0.82f, 0.30f, 0.95f);
            boxOutline.effectDistance = new Vector2(2f, -2f);

            _confirmLabel = CreateLabel(box.transform, "Question", "Sobrescrever Slot 1?",
                font, 24, new Color(0.98f, 0.88f, 0.45f), new Vector2(0f, 44f), new Vector2(500f, 56f));

            CreateLabel(box.transform, "Hint", "[ENTER] sim    ·    [ESC] não",
                font, 14, new Color(0.70f, 0.74f, 0.80f), new Vector2(0f, 6f), new Vector2(500f, 28f));

            CreateButton(box.transform, "BtnYes", "SIM", new Color(0.16f, 0.44f, 0.30f),
                new Vector2(-90f, -52f), new Vector2(160f, 44f), font, ConfirmOverwrite);
            CreateButton(box.transform, "BtnNo", "NÃO", new Color(0.45f, 0.16f, 0.16f),
                new Vector2(90f, -52f), new Vector2(160f, 44f), font, CancelOverwrite);

            _confirmRoot.SetActive(false);
        }

        private void ShowConfirmDialog(int slotIdx)
        {
            if (_confirmRoot == null) return;
            if (_confirmLabel != null) _confirmLabel.text = $"Sobrescrever Slot {slotIdx}?";
            _confirmRoot.SetActive(true);
            _confirmRoot.transform.SetAsLastSibling();
        }

        private void HideConfirmDialog()
        {
            if (_confirmRoot != null) _confirmRoot.SetActive(false);
        }

        private void RefreshSlots(bool pickDefaultSelection = false)
        {
            if (_session == null || _slotsContainer == null) return;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int i = _slotsContainer.childCount - 1; i >= 0; i--)
            {
                // Desliga já: Destroy só remove no fim do quadro e as linhas velhas não podem contar como slots.
                var old = _slotsContainer.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }
            _slotIndexByRow.Clear();
            _slotExistsByRow.Clear();
            _rowOutlines.Clear();

            var summaries = _session.ListManualSaveSlots();
            var exists = new bool[summaries.Length];
            for (int k = 0; k < summaries.Length; k++) exists[k] = summaries[k].Exists;
            if (pickDefaultSelection) _selection.PickDefault(exists);

            foreach (var s in summaries)
            {
                int slotIdx = s.SlotIndex;
                var row = new GameObject($"SlotRow_{slotIdx}");
                row.transform.SetParent(_slotsContainer, false);
                row.AddComponent<RectTransform>().sizeDelta = new Vector2(860f, 88f);
                row.AddComponent<Image>().color = s.Exists
                    ? new Color(0.10f, 0.14f, 0.20f, 0.94f)
                    : new Color(0.08f, 0.09f, 0.12f, 0.84f);
                var outline = row.AddComponent<Outline>(); // contorno dourado na linha selecionada
                outline.effectColor = new Color(0.98f, 0.82f, 0.30f, 0.95f);
                outline.effectDistance = new Vector2(2f, -2f);
                outline.enabled = false;
                _slotIndexByRow.Add(slotIdx);
                _slotExistsByRow.Add(s.Exists);
                _rowOutlines.Add(outline);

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
                    new Vector2(205f, 0f), new Vector2(150f, 44f), font, () => RequestSave(slotIdx));

                CreateButton(row.transform, "BtnLoad", "CARREGAR",
                    s.Exists ? new Color(0.20f, 0.34f, 0.56f) : new Color(0.22f, 0.22f, 0.25f),
                    new Vector2(355f, 0f), new Vector2(130f, 44f), font, () =>
                    {
                        var res = _session.LoadFromManualSlot(slotIdx);
                        if (res != null && res.Ok)
                            PlanetDiscover.Presentation.Input.GameInputBindings.LoadForAccount(_session.ActiveAccountId);
                        int row = _slotIndexByRow.IndexOf(slotIdx);
                        if (row >= 0) _selection.Select(row);
                        RefreshSlots(pickDefaultSelection: false);
                        SetStatus(res.Message);
                    });
            }
            ApplySelectionVisual();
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
