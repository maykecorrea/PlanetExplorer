using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Medidas compartilhadas do cartão de identidade e da barra da party no canto superior esquerdo.
    /// Escala 8/12/16. O cartão cabe no conteúdo (sem folga à direita do Nv. / dos minerais);
    /// as linhas da party têm a mesma largura, alinhadas à esquerda.
    /// </summary>
    public static class HudTopLeftLayout
    {
        public const float Space4 = 4f;
        public const float Space8 = 8f;
        public const float Space12 = 12f;
        public const float Space16 = 16f;

        public const float Margin = Space16;
        public const float Pad = Space8;
        public const float PortraitSize = 100f;
        public const float PortraitTextGap = Space8;
        public const float NameLevelGap = Space8;
        public const float LineGap = 2f;
        public const float StackGap = Space8;

        public const float NameFont = 16f;
        public const float LevelFont = 12f;
        public const float ClassFont = 12f;
        public const float CurrencyFont = 11f;

        public const float NameLineH = 22f;
        public const float ClassLineH = 18f;
        public const float CurrencyLineH = 16f;

        public const float CardHeight = Pad + PortraitSize + Pad;
        public const float TextLeft = Pad + PortraitSize + PortraitTextGap;
        public const float MinCardWidth = 300f;
        public const float MaxCardWidth = 640f;

        /// <summary>Largura atual do cartão (e da party), atualizada quando o texto muda.</summary>
        public static float CurrentCardWidth { get; private set; } = 360f;

        /// <summary>Topo da faixa de buffs: logo abaixo do cartão do herói.</summary>
        public static float BuffTrayTop => Margin + CardHeight + StackGap;

        /// <summary>Altura reservada pela bandeja de buffs (0 quando vazia; inclui o espaço até a party).</summary>
        public static float BuffTrayReserved { get; private set; }

        public static void SetBuffTrayReserved(float height)
        {
            BuffTrayReserved = Mathf.Max(0f, height);
        }

        /// <summary>A party fica logo abaixo da lista de buffs (ou do cartão, se não houver buffs).</summary>
        public static float PartyTop => BuffTrayTop + BuffTrayReserved;
        public static float PartyWidth => CurrentCardWidth;

        public static float WidthForTextColumn(float textWidth)
        {
            return Mathf.Clamp(TextLeft + Mathf.Max(0f, textWidth) + Pad, MinCardWidth, MaxCardWidth);
        }

        public static void SetCurrentCardWidth(float width)
        {
            CurrentCardWidth = Mathf.Clamp(width, MinCardWidth, MaxCardWidth);
        }

        public static float Preferred(Text text)
        {
            return text != null ? Mathf.Max(1f, text.preferredWidth) : 1f;
        }

        // =========================================================================
        // Identidade Visual Conectada Cósmica ANU (Hero Card <-> Buffs <-> Party)
        // =========================================================================

        /// <summary>Eixo X vertical compartilhado (a partir da borda esquerda do bloco HUD) que une os pinos ciano-dourados do Cartão do Herói, Buffs e Party.</summary>
        public const float ConduitSpineX = 22f;

        /// <summary>Deslocamento horizontal da placa da party para alinhar sua coluna luminosa ciano-dourada exatamente em <see cref="ConduitSpineX"/>.</summary>
        public const float PartyPlateLeftOffset = 12f;

        public const string AnuArtFolder = "Textures/UI/Hud/AnuTopLeft/";

        public static readonly Color AnuGold = new Color(0.86f, 0.71f, 0.38f, 1f);
        public static readonly Color AnuGoldBright = new Color(0.97f, 0.87f, 0.56f, 1f);
        public static readonly Color AnuGoldRim = new Color(0.72f, 0.58f, 0.30f, 0.78f);
        public static readonly Color AnuCyan = new Color(0.28f, 0.88f, 1.00f, 1f);
        public static readonly Color AnuObsidianBg = new Color(0.049f, 0.049f, 0.049f, 0.92f);
        public static readonly Color AnuTitleIvory = new Color(0.96f, 0.97f, 1.00f, 1f);

        private static Texture2D _texHeroChassis, _texPartyPlate, _texPillBadge, _texBuffSocket;
        private static Texture2D _texPortraitHalo, _texConduitBridge, _texConduitH, _texDockClasp;
        private static Sprite _spHeroChassis, _spPartyPlate, _spPillBadge;
        private static bool _anuArtLoaded;

        private static void EnsureAnuArtLoaded()
        {
            if (_anuArtLoaded && (_texHeroChassis != null || _texPartyPlate != null)) return;
            _anuArtLoaded = true;
            _texHeroChassis = Resources.Load<Texture2D>(AnuArtFolder + "hud_anu_hero_chassis");
            _texPartyPlate = Resources.Load<Texture2D>(AnuArtFolder + "hud_anu_party_plate");
            _texPillBadge = Resources.Load<Texture2D>(AnuArtFolder + "hud_anu_pill_badge");
            _texBuffSocket = Resources.Load<Texture2D>(AnuArtFolder + "hud_anu_buff_socket");
            _texPortraitHalo = Resources.Load<Texture2D>(AnuArtFolder + "hud_anu_portrait_halo");
            _texConduitBridge = Resources.Load<Texture2D>(AnuArtFolder + "hud_anu_conduit_bridge");
            _texConduitH = Resources.Load<Texture2D>(AnuArtFolder + "hud_anu_conduit_h");
            _texDockClasp = Resources.Load<Texture2D>(AnuArtFolder + "hud_anu_dock_clasp");

            _spHeroChassis = CreateSliced(_texHeroChassis, new Vector4(68f, 36f, 68f, 36f), "PD_AnuHeroChassis");
            _spPartyPlate = CreateSliced(_texPartyPlate, new Vector4(128f, 22f, 102f, 22f), "PD_AnuPartyPlate");
            _spPillBadge = CreateSliced(_texPillBadge, new Vector4(52f, 14f, 52f, 14f), "PD_AnuPillBadge");
        }

        private static Sprite CreateSliced(Texture2D tex, Vector4 borderPx, string name)
        {
            if (tex == null) return null;
            var b = new Vector4(
                Mathf.Min(borderPx.x, tex.width * 0.45f),
                Mathf.Min(borderPx.y, tex.height * 0.45f),
                Mathf.Min(borderPx.z, tex.width * 0.45f),
                Mathf.Min(borderPx.w, tex.height * 0.45f));
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, b);
            sp.name = name;
            return sp;
        }

        public static Sprite AnuHeroChassisSprite { get { EnsureAnuArtLoaded(); return _spHeroChassis; } }
        public static Sprite AnuPartyPlateSprite { get { EnsureAnuArtLoaded(); return _spPartyPlate; } }
        public static Sprite AnuPillBadgeSprite { get { EnsureAnuArtLoaded(); return _spPillBadge; } }
        public static Texture2D AnuBuffSocketTexture { get { EnsureAnuArtLoaded(); return _texBuffSocket; } }
        public static Texture2D AnuPortraitHaloTexture { get { EnsureAnuArtLoaded(); return _texPortraitHalo; } }
        public static Texture2D AnuConduitBridgeTexture { get { EnsureAnuArtLoaded(); return _texConduitBridge; } }
        public static Texture2D AnuConduitHorizontalTexture { get { EnsureAnuArtLoaded(); return _texConduitH; } }
        public static Texture2D AnuDockClaspTexture { get { EnsureAnuArtLoaded(); return _texDockClasp; } }

        /// <summary>Cria um segmento vertical de conduto energético ANU centralizado em <paramref name="centerX"/>.</summary>
        public static RectTransform CreateAnuConduitVertical(Transform parent, string name, float centerX, float topOffsetY, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(centerX, topOffsetY);
            rt.sizeDelta = new Vector2(width, height);
            var raw = go.GetComponent<RawImage>();
            raw.texture = AnuConduitBridgeTexture;
            raw.color = raw.texture != null ? Color.white : new Color(AnuGold.r, AnuGold.g, AnuGold.b, 0.72f);
            raw.raycastTarget = false;
            return rt;
        }
    }
}
