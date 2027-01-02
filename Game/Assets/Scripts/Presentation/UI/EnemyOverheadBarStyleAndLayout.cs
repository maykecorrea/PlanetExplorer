using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    public enum EnemyBarRank
    {
        Normal = 0,
        EliteOrGeneral = 1,
        Boss = 2
    }

    public struct EnemyOverheadLayoutItem
    {
        public Vector2 AnchorScreenPos;
        public Vector2 ResolvedScreenPos;
        public float HalfWidth;
        public float ExtentUp;
        public float ExtentDown;
        public int Priority;
        public bool ShowNameplate;
        public bool Visible;
    }

    /// <summary>
    /// Estilo AAA compartilhado e resolvedor anti-sobreposição (zero-GC) para barras aéreas e placas
    /// de nome de monstros em todas as cenas de combate (Khar-Dûn, Vael-Mora, Ferrum-IX, Nó-Zero,
    /// Miragem de Vidro e Selva de Vyr).
    /// - Elimina texto solto sem fundo (cria pílula obsidiana translúcida com borda e sombra legíveis).
    /// - Elimina barras cruas empilhadas (adiciona trilha fantasma de dano, brilho vítreo superior,
    ///   selo compacto de nível colorido por LevelGapRewardPolicy e ordenação por prioridade).
    /// - Mantém a área do alvo selecionado, banner superior/Jackpot e dock inferior sempre livres.
    /// - Zero emoji / glifo quebrado (apenas texto limpo e formas geométricas UI).
    /// </summary>
    public static class EnemyOverheadBarStyleAndLayout
    {
        public const int MaxFullNameplatesOnScreen = 5;
        public const int MaxBarsOnScreen = 10;
        public const int HighPriorityKeepNameThreshold = 200; // Hovered / Elite / Boss sempre preservam nome

        private const float GapX = 8f;
        private const float GapY = 4f;

        private static readonly List<int> OrderScratch = new List<int>(24);
        private static readonly List<Rect> PlacedScratch = new List<Rect>(28);

        public static Rect ComputeSafeViewportRect(float screenWidth, float screenHeight)
        {
            float w = Mathf.Max(320f, screenWidth);
            float h = Mathf.Max(240f, screenHeight);
            float side = Mathf.Clamp(w * 0.015f, 18f, 36f);
            float top = Mathf.Clamp(h * 0.165f, 128f, 188f);
            float bottom = Mathf.Clamp(h * 0.185f, 140f, 210f);
            return new Rect(side, bottom, Mathf.Max(120f, w - side * 2f), Mathf.Max(120f, h - top - bottom));
        }

        public static int ComputePriority(bool isHovered, EnemyBarRank rank, bool isInCombat, float distanceMeters)
        {
            int p = 0;
            if (isHovered) p += 320;
            if (rank == EnemyBarRank.Boss) p += 260;
            else if (rank == EnemyBarRank.EliteOrGeneral) p += 200;
            if (isInCombat) p += 110;
            else p += 50;
            p -= Mathf.Clamp(Mathf.RoundToInt(distanceMeters * 0.8f), 0, 45);
            return p;
        }

        /// <summary>
        /// Resolve posições em tela sem sobreposição para as barras visíveis (em pixels reais de tela).
        /// Prioridade maior fixa primeiro no ponto ideal sobre a cabeça do monstro; excesso distante
        /// perde apenas a placa de nome para evitar torres ilegíveis de texto.
        /// </summary>
        public static void ResolveLayout(
            List<EnemyOverheadLayoutItem> items,
            Rect safeRect,
            bool hasObstacle,
            Rect obstacleRect,
            float maxPushUp = 136f)
        {
            int count = items != null ? items.Count : 0;
            if (count == 0) return;

            OrderScratch.Clear();
            PlacedScratch.Clear();
            if (hasObstacle && obstacleRect.width > 1f && obstacleRect.height > 1f)
                PlacedScratch.Add(ExpandRect(obstacleRect, 4f, 4f));

            for (int i = 0; i < count; i++)
            {
                var it = items[i];
                if (!IsFinite(it.AnchorScreenPos.x) || !IsFinite(it.AnchorScreenPos.y))
                {
                    it.Visible = false;
                    it.ResolvedScreenPos = Vector2.zero;
                    items[i] = it;
                    continue;
                }
                it.Visible = true;
                it.ResolvedScreenPos = it.AnchorScreenPos;
                items[i] = it;
                OrderScratch.Add(i);
            }

            // Ordena por prioridade decrescente (insertion sort estável zero-GC)
            for (int i = 1; i < OrderScratch.Count; i++)
            {
                int keyIdx = OrderScratch[i];
                int keyPrio = items[keyIdx].Priority;
                int j = i - 1;
                while (j >= 0 && items[OrderScratch[j]].Priority < keyPrio)
                {
                    OrderScratch[j + 1] = OrderScratch[j];
                    j--;
                }
                OrderScratch[j + 1] = keyIdx;
            }

            int visibleCount = 0;
            int fullNameplatesUsed = 0;
            for (int k = 0; k < OrderScratch.Count; k++)
            {
                int idx = OrderScratch[k];
                var it = items[idx];

                // Descarta apenas o excedente mais distante além do teto visual
                if (visibleCount >= MaxBarsOnScreen && it.Priority < HighPriorityKeepNameThreshold)
                {
                    it.Visible = false;
                    items[idx] = it;
                    continue;
                }

                // Se já há muitos nomes abertos na tela, os mais distantes viram mini-barra compacta sem nome
                if (it.ShowNameplate && it.Priority < HighPriorityKeepNameThreshold && fullNameplatesUsed >= MaxFullNameplatesOnScreen)
                {
                    it.ShowNameplate = false;
                    it.ExtentUp = Mathf.Min(it.ExtentUp, 8f);
                }

                float hw = Mathf.Max(20f, it.HalfWidth);
                float eu = Mathf.Max(5f, it.ExtentUp);
                float ed = Mathf.Max(5f, it.ExtentDown);

                float x = Mathf.Clamp(it.AnchorScreenPos.x, safeRect.xMin + hw, Mathf.Max(safeRect.xMin + hw, safeRect.xMax - hw));
                float y = Mathf.Clamp(it.AnchorScreenPos.y, safeRect.yMin + ed, Mathf.Max(safeRect.yMin + ed, safeRect.yMax - eu));
                float maxAllowedY = Mathf.Min(safeRect.yMax - eu, y + Mathf.Max(24f, maxPushUp));

                Rect r = MakeBox(x, y, hw, eu, ed);

                // Até 6 passos de empurrão vertical limpo para cima; se bater no teto, tenta desvio lateral curto.
                for (int iter = 0; iter < 6; iter++)
                {
                    int hit = FindFirstOverlap(r);
                    if (hit < 0) break;
                    Rect other = PlacedScratch[hit];

                    float pushUpY = other.yMax + ed + GapY;
                    if (pushUpY <= maxAllowedY)
                    {
                        y = pushUpY;
                        r = MakeBox(x, y, hw, eu, ed);
                        continue;
                    }

                    // Se não cabe acima, tenta empurrar para o lado mais próximo ou descer um pouco.
                    float rightX = other.xMax + hw + GapX;
                    float leftX = other.xMin - hw - GapX;
                    bool canRight = rightX + hw <= safeRect.xMax;
                    bool canLeft = leftX - hw >= safeRect.xMin;
                    if (canRight && (!canLeft || Mathf.Abs(rightX - it.AnchorScreenPos.x) <= Mathf.Abs(leftX - it.AnchorScreenPos.x)))
                        x = rightX;
                    else if (canLeft)
                        x = leftX;
                    else
                    {
                        float pushDownY = other.yMin - eu - GapY;
                        if (pushDownY >= safeRect.yMin + ed)
                            y = pushDownY;
                    }
                    r = MakeBox(x, y, hw, eu, ed);
                }

                // Se mesmo após desvio ainda colide num aglomerado muito denso e não é prioridade alta, oculta só o nome.
                if (FindFirstOverlap(r) >= 0 && it.ShowNameplate && it.Priority < HighPriorityKeepNameThreshold)
                {
                    it.ShowNameplate = false;
                    eu = Mathf.Min(eu, 8f);
                    r = MakeBox(x, y, hw, eu, ed);
                }

                it.ResolvedScreenPos = new Vector2(x, y);
                it.ExtentUp = eu;
                items[idx] = it;
                PlacedScratch.Add(ExpandRect(r, GapX * 0.5f, GapY * 0.5f));
                visibleCount++;
                if (it.ShowNameplate) fullNameplatesUsed++;
            }
        }

        private static Rect MakeBox(float cx, float cy, float hw, float eu, float ed) =>
            new Rect(cx - hw, cy - ed, hw * 2f, eu + ed);

        private static Rect ExpandRect(Rect r, float ex, float ey) =>
            new Rect(r.xMin - ex, r.yMin - ey, r.width + ex * 2f, r.height + ey * 2f);

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static int FindFirstOverlap(Rect r)
        {
            for (int i = 0; i < PlacedScratch.Count; i++)
            {
                if (r.Overlaps(PlacedScratch[i])) return i;
            }
            return -1;
        }
    }

    /// <summary>
    /// Componente visual reutilizável de barra aérea + pílula de nome + selo de nível + trilha de dano.
    /// Pode ser anexado a qualquer pool de monstros sem depender de assets externos.
    /// </summary>
    public sealed class StyledEnemyOverheadBar
    {
        public GameObject Root;
        public RectTransform RootRt;
        public Image BarFrame;
        public Outline BarOutline;
        public Image BarTrail;
        public Image BarFill;
        public Image BarSheen;
        public GameObject NamePill;
        public RectTransform NamePillRt;
        public Outline NamePillOutline;
        public Text NameLabel;
        public GameObject LevelBadge;
        public RectTransform LevelBadgeRt;
        public Outline LevelBadgeOutline;
        public Text LevelLabel;

        public float BaseBarWidth;
        public float BaseBarHeight;
        public float DisplayedTrail01 = 1f;
        public object LastBoundOwner;
        private string _lastNameKey = "";
        private int _lastLevel = -1;
        private bool _lastGray;
        private float _measuredPillWidth = 108f;

        public float MeasuredHalfWidth(bool showNameplate)
        {
            float barHw = BaseBarWidth * 0.5f + 22f;
            if (!showNameplate) return barHw;
            return Mathf.Max(barHw, _measuredPillWidth * 0.5f);
        }

        /// <summary>
        /// Libera a referência forte ao inimigo vinculado e zera o cache visual do slot oculto.
        /// </summary>
        public void ClearBinding()
        {
            LastBoundOwner = null;
            _lastNameKey = "";
            _lastLevel = -1;
            _lastGray = false;
            DisplayedTrail01 = 1f;
            _measuredPillWidth = 108f;
        }

        public void SetVisible(bool visible)
        {
            if (Root != null && Root.activeSelf != visible)
                Root.SetActive(visible);
            if (!visible)
                ClearBinding();
        }

        public static StyledEnemyOverheadBar Build(Transform parent, Font font, string objName, EnemyBarRank rank)
        {
            float bw = rank == EnemyBarRank.Boss ? 142f : (rank == EnemyBarRank.EliteOrGeneral ? 118f : 98f);
            float bh = rank == EnemyBarRank.Boss ? 12f : (rank == EnemyBarRank.EliteOrGeneral ? 10f : 9f);

            var rootGo = new GameObject(objName, typeof(RectTransform), typeof(Image));
            rootGo.transform.SetParent(parent, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = rootRt.anchorMax = rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.sizeDelta = new Vector2(bw, bh);

            var frameImg = rootGo.GetComponent<Image>();
            frameImg.sprite = HudUiKit.WhiteSprite;
            frameImg.color = new Color(0.03f, 0.04f, 0.08f, 0.92f);
            frameImg.raycastTarget = false;

            var outline = rootGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.76f, 0.28f, 0.26f, 0.85f);
            outline.effectDistance = new Vector2(1.0f, -1.0f);

            var troughGo = CreateChildImage(rootGo.transform, "Trough", new Color(0.11f, 0.03f, 0.05f, 0.95f));
            StretchInset((RectTransform)troughGo.transform, 1.5f);

            var trailGo = CreateChildImage(troughGo.transform, "Trail", new Color(1.00f, 0.86f, 0.56f, 0.85f));
            StretchInset((RectTransform)trailGo.transform, 0f);
            var trailImg = SetupFill(trailGo.GetComponent<Image>());

            var fillGo = CreateChildImage(troughGo.transform, "Fill", new Color(0.90f, 0.17f, 0.21f, 0.98f));
            StretchInset((RectTransform)fillGo.transform, 0f);
            var fillImg = SetupFill(fillGo.GetComponent<Image>());
            MobHealthBarShimmer.Attach(fillImg);

            var sheenGo = CreateChildImage(troughGo.transform, "Sheen", new Color(1f, 0.88f, 0.88f, 0.22f));
            var sheenRt = (RectTransform)sheenGo.transform;
            sheenRt.anchorMin = new Vector2(0f, 0.56f);
            sheenRt.anchorMax = new Vector2(1f, 1f);
            sheenRt.offsetMin = Vector2.zero;
            sheenRt.offsetMax = Vector2.zero;

            // Selo compacto de nível ancorado à esquerda da barra (zero sobreposição com o texto do nome)
            var lvGo = CreateChildImage(rootGo.transform, "LevelBadge", new Color(0.04f, 0.055f, 0.11f, 0.94f));
            var lvRt = (RectTransform)lvGo.transform;
            lvRt.anchorMin = lvRt.anchorMax = new Vector2(0f, 0.5f);
            lvRt.pivot = new Vector2(1f, 0.5f);
            lvRt.anchoredPosition = new Vector2(-3f, 0f);
            lvRt.sizeDelta = new Vector2(30f, Mathf.Max(14f, bh + 5f));
            var lvOutline = lvGo.AddComponent<Outline>();
            lvOutline.effectColor = new Color(0.55f, 0.72f, 0.92f, 0.65f);
            lvOutline.effectDistance = new Vector2(0.8f, -0.8f);

            var lvLbl = CreateLabel(lvGo.transform, "LvTxt", font, 9, TextAnchor.MiddleCenter, Color.white);
            StretchInset((RectTransform)lvLbl.transform, 1f);
            lvLbl.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Pílula escura obsidiana translúcida atrás do nome (elimina texto cru flutuando no ar!)
            var pillGo = CreateChildImage(rootGo.transform, "NamePill", new Color(0.03f, 0.045f, 0.095f, 0.84f));
            var pillRt = (RectTransform)pillGo.transform;
            pillRt.anchorMin = pillRt.anchorMax = new Vector2(0.5f, 1f);
            pillRt.pivot = new Vector2(0.5f, 0f);
            pillRt.anchoredPosition = new Vector2(0f, 3f);
            pillRt.sizeDelta = new Vector2(128f, 17f);
            var pillOutline = pillGo.AddComponent<Outline>();
            pillOutline.effectColor = new Color(0.32f, 0.64f, 0.86f, 0.36f);
            pillOutline.effectDistance = new Vector2(0.75f, -0.75f);

            // Filete fino superior da pílula para acabamento cósmico limpo
            var topAccent = CreateChildImage(pillGo.transform, "AccentLine", new Color(0.42f, 0.84f, 1f, 0.38f));
            var taRt = (RectTransform)topAccent.transform;
            taRt.anchorMin = new Vector2(0.08f, 1f);
            taRt.anchorMax = new Vector2(0.92f, 1f);
            taRt.pivot = new Vector2(0.5f, 1f);
            taRt.sizeDelta = new Vector2(0f, 1f);

            var nameLbl = CreateLabel(pillGo.transform, "NameTxt", font, rank == EnemyBarRank.Boss ? 12 : 11, TextAnchor.MiddleCenter, Color.white);
            StretchInset((RectTransform)nameLbl.transform, 0f);
            ((RectTransform)nameLbl.transform).offsetMin = new Vector2(6f, 0f);
            ((RectTransform)nameLbl.transform).offsetMax = new Vector2(-6f, 0f);
            nameLbl.horizontalOverflow = HorizontalWrapMode.Overflow;
            nameLbl.verticalOverflow = VerticalWrapMode.Overflow;
            var nameOutline = nameLbl.gameObject.AddComponent<Outline>();
            nameOutline.effectColor = new Color(0.01f, 0.02f, 0.05f, 0.94f);
            nameOutline.effectDistance = new Vector2(0.9f, -0.9f);

            return new StyledEnemyOverheadBar
            {
                Root = rootGo,
                RootRt = rootRt,
                BarFrame = frameImg,
                BarOutline = outline,
                BarTrail = trailImg,
                BarFill = fillImg,
                BarSheen = sheenGo.GetComponent<Image>(),
                NamePill = pillGo,
                NamePillRt = pillRt,
                NamePillOutline = pillOutline,
                NameLabel = nameLbl,
                LevelBadge = lvGo,
                LevelBadgeRt = lvRt,
                LevelBadgeOutline = lvOutline,
                LevelLabel = lvLbl,
                BaseBarWidth = bw,
                BaseBarHeight = bh
            };
        }

        public void ApplyState(
            object ownerRef,
            string displayName,
            int level,
            bool grayLevel,
            float hp01,
            float dt,
            EnemyBarRank rank,
            bool isInCombat,
            bool isHovered,
            bool showNameplate)
        {
            float clampedHp = Mathf.Clamp01(hp01);
            bool ownerChanged = !ReferenceEquals(LastBoundOwner, ownerRef);
            if (ownerChanged)
            {
                LastBoundOwner = ownerRef;
                DisplayedTrail01 = clampedHp;
                _lastNameKey = "";
                _lastLevel = -1;
            }
            else if (clampedHp >= DisplayedTrail01)
            {
                DisplayedTrail01 = clampedHp;
            }
            else
            {
                DisplayedTrail01 = Mathf.MoveTowards(DisplayedTrail01, clampedHp, Mathf.Max(0.01f, dt * 1.45f));
            }

            float targetBw = rank == EnemyBarRank.Boss ? 142f : (rank == EnemyBarRank.EliteOrGeneral ? 118f : 98f);
            float targetBh = rank == EnemyBarRank.Boss ? 12f : (rank == EnemyBarRank.EliteOrGeneral ? 10f : 9f);
            if (Mathf.Abs(BaseBarWidth - targetBw) > 0.5f || Mathf.Abs(BaseBarHeight - targetBh) > 0.5f)
            {
                BaseBarWidth = targetBw;
                BaseBarHeight = targetBh;
                if (RootRt != null) RootRt.sizeDelta = new Vector2(targetBw, targetBh);
                if (LevelBadgeRt != null) LevelBadgeRt.sizeDelta = new Vector2(level >= 100 ? 36f : 30f, Mathf.Max(14f, targetBh + 5f));
            }

            if (BarFill != null)
            {
                BarFill.fillAmount = clampedHp;
                if (clampedHp <= 0.25f)
                    BarFill.color = new Color(1.00f, 0.22f, 0.16f, 0.99f);
                else if (rank == EnemyBarRank.Boss)
                    BarFill.color = new Color(0.95f, 0.30f, 0.22f, 0.98f);
                else if (rank == EnemyBarRank.EliteOrGeneral)
                    BarFill.color = new Color(0.96f, 0.50f, 0.14f, 0.98f);
                else
                    BarFill.color = new Color(0.88f, 0.16f, 0.20f, 0.97f);
            }
            if (BarTrail != null) BarTrail.fillAmount = DisplayedTrail01;

            if (BarOutline != null)
            {
                if (isHovered)
                    BarOutline.effectColor = new Color(1.00f, 0.80f, 0.34f, 0.98f);
                else if (rank == EnemyBarRank.Boss)
                    BarOutline.effectColor = new Color(0.98f, 0.72f, 0.26f, 0.95f);
                else if (rank == EnemyBarRank.EliteOrGeneral)
                    BarOutline.effectColor = new Color(0.94f, 0.64f, 0.24f, 0.90f);
                else if (isInCombat)
                    BarOutline.effectColor = new Color(0.86f, 0.30f, 0.28f, 0.86f);
                else
                    BarOutline.effectColor = new Color(0.32f, 0.42f, 0.56f, 0.78f);
            }

            int safeLv = Mathf.Max(1, level);
            if (_lastLevel != safeLv || _lastGray != grayLevel)
            {
                _lastLevel = safeLv;
                _lastGray = grayLevel;
                if (LevelLabel != null)
                {
                    LevelLabel.text = "Nv." + safeLv;
                    LevelLabel.color = grayLevel
                        ? new Color(0.62f, 0.65f, 0.70f, 0.88f)
                        : (rank != EnemyBarRank.Normal ? new Color(1.00f, 0.86f, 0.46f, 1f) : new Color(0.86f, 0.94f, 1.00f, 0.96f));
                }
                if (LevelBadgeRt != null)
                    LevelBadgeRt.sizeDelta = new Vector2(safeLv >= 100 ? 36f : (safeLv >= 10 ? 32f : 28f), Mathf.Max(14f, BaseBarHeight + 5f));
            }
            if (LevelBadgeOutline != null)
            {
                LevelBadgeOutline.effectColor = isHovered
                    ? new Color(1f, 0.82f, 0.36f, 0.92f)
                    : (rank != EnemyBarRank.Normal ? new Color(0.96f, 0.70f, 0.28f, 0.78f) : new Color(0.42f, 0.64f, 0.84f, 0.58f));
            }

            if (NamePill != null)
                NamePill.SetActive(showNameplate);

            if (showNameplate && NameLabel != null)
            {
                string cleanName = string.IsNullOrEmpty(displayName) ? "Inimigo" : displayName;
                if (!string.Equals(_lastNameKey, cleanName, StringComparison.Ordinal))
                {
                    _lastNameKey = cleanName;
                    NameLabel.text = cleanName;
                    _measuredPillWidth = Mathf.Clamp(NameLabel.preferredWidth + 18f, 68f, 236f);
                    if (NamePillRt != null)
                        NamePillRt.sizeDelta = new Vector2(_measuredPillWidth, rank == EnemyBarRank.Boss ? 19f : 17f);
                }

                NameLabel.color = isHovered
                    ? Color.white
                    : (rank != EnemyBarRank.Normal ? new Color(1.00f, 0.91f, 0.72f, 0.98f) : new Color(0.95f, 0.96f, 0.99f, 0.96f));

                if (NamePillOutline != null)
                {
                    NamePillOutline.effectColor = isHovered
                        ? new Color(1.00f, 0.78f, 0.34f, 0.78f)
                        : (rank != EnemyBarRank.Normal ? new Color(0.96f, 0.68f, 0.24f, 0.62f) : new Color(0.32f, 0.62f, 0.84f, 0.40f));
                }
            }
        }

        private static GameObject CreateChildImage(Transform parent, string name, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = HudUiKit.WhiteSprite;
            img.color = col;
            img.raycastTarget = false;
            return go;
        }

        private static Image SetupFill(Image img)
        {
            img.sprite = HudUiKit.WhiteSprite;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
            img.fillAmount = 1f;
            img.raycastTarget = false;
            return img;
        }

        private static Text CreateLabel(Transform parent, string name, Font font, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = color;
            t.supportRichText = false;
            t.raycastTarget = false;
            return t;
        }

        private static void StretchInset(RectTransform rt, float inset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
