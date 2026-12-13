using System;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UIImage = UnityEngine.UI.Image;
using UITKImage = UnityEngine.UIElements.Image;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Retratos limpos, sem anel nem moldura: usa o recorte com alpha (*_cut) quando existe,
    /// ou a imagem com cantos suaves. UITK e UGUI. Sem esticar a arte.
    /// </summary>
    public static class CharacterPortraitView
    {
        public const string FrameObjectName = "HeroPortraitFrame";
        public const string PhotoObjectName = "PortraitPhoto";
        public static event Action RequestPlayerPortraitPicker;

        private static Sprite _runtimeCircleMask;
        private static Sprite _runtimeSoftRoundMask;
        private static readonly string[] SearchFolders =
        {
            CharacterPortraitCatalog.ResourceFolder,
            CharacterPortraitCatalog.AvatarResourceFolder,
            "Textures/UI/Portraits/",
            "Textures/UI/panels/",
            "Textures/UI/Panels/"
        };

        public static void RaisePickerRequest()
        {
            RequestPlayerPortraitPicker?.Invoke();
        }

        public static Texture2D LoadTexture(string assetName)
        {
            if (string.IsNullOrWhiteSpace(assetName)) return null;
            string resolved = CharacterPortraitCatalog.ResolveAssetName(assetName);
            Texture2D tex = LoadDirect(resolved);
            if (tex == null && !string.Equals(resolved, assetName, StringComparison.OrdinalIgnoreCase))
                tex = LoadDirect(assetName);
            return tex;
        }

        public static Texture2D LoadForCharacter(string characterOrKey)
        {
            return LoadTexture(CharacterPortraitCatalog.ResolveAssetName(characterOrKey));
        }

        public static Texture2D LoadPlayerTexture(string portraitId, bool isFemale)
        {
            string id = CharacterPortraitCatalog.SanitizePortraitId(portraitId, isFemale);
            return LoadTexture(CharacterPortraitCatalog.AssetNameForPortraitId(id));
        }

        public const string CutoutFolder = "Textures/UI/Portraits/Cutout/";
        public const string AvatarCutoutFolder = "Textures/UI/Avatars/Cutout/";

        public static Texture2D LoadCutout(string characterOrKeyOrAsset)
        {
            if (string.IsNullOrWhiteSpace(characterOrKeyOrAsset)) return null;
            string asset = CharacterPortraitCatalog.ResolveAssetName(characterOrKeyOrAsset);
            if (string.IsNullOrEmpty(asset)) asset = characterOrKeyOrAsset.Trim();
            if (CharacterPortraitCatalog.TryExtractAvatarPresetId(asset, out string avatarPreset))
            {
                var avatarCut = LoadDirect(AvatarCutoutFolder + CharacterPortraitCatalog.AvatarPortraitPrefix + avatarPreset + "_cut");
                if (avatarCut != null) return avatarCut;
            }
            if (asset.StartsWith("char_portrait_", StringComparison.OrdinalIgnoreCase)
                && asset.EndsWith("_cut", StringComparison.OrdinalIgnoreCase) == false)
                return LoadDirect(CutoutFolder + asset + "_cut");
            if (!asset.EndsWith("_cut", StringComparison.OrdinalIgnoreCase))
            {
                var cut = LoadDirect(CutoutFolder + asset + "_cut");
                if (cut != null) return cut;
            }
            return LoadDirect(CutoutFolder + asset);
        }

        /// <summary>Recorte com alpha se existir; senão o retrato cheio.</summary>
        public static Texture2D PreferCutout(Texture2D tex)
        {
            if (tex == null) return null;
            string n = tex.name ?? "";
            if (n.EndsWith("_cut", StringComparison.OrdinalIgnoreCase)) return tex;
            if (CharacterPortraitCatalog.TryExtractAvatarPresetId(n, out string avatarPreset))
            {
                var avatarCut = LoadDirect(AvatarCutoutFolder + CharacterPortraitCatalog.AvatarPortraitPrefix + avatarPreset + "_cut");
                if (avatarCut != null) return avatarCut;
            }
            var cut = LoadDirect(CutoutFolder + n + "_cut");
            return cut != null ? cut : tex;
        }

        public static Texture2D LoadPreferred(string characterOrKey)
        {
            var cut = LoadCutout(characterOrKey);
            return cut != null ? cut : LoadForCharacter(characterOrKey);
        }

        public static Texture2D LoadPreferredPlayer(string portraitId, bool isFemale)
        {
            string id = CharacterPortraitCatalog.SanitizePortraitId(portraitId, isFemale);
            var cut = LoadCutout(CharacterPortraitCatalog.AssetNameForPortraitId(id));
            return cut != null ? cut : LoadPlayerTexture(id, isFemale);
        }

        /// <summary>
        /// Resolve o retrato 2D (foto de perfil) de qualquer falante em conversas/diálogos.
        /// Tenta primeiro portraitKey, depois speakerName (completo e trechos separados por '·', '—', ':'),
        /// e por fim o retrato ativo do herói quando indicado.
        /// </summary>
        public static Texture2D LoadForDialogueSpeaker(string portraitKey, string speakerName, bool fallbackToHero = true)
        {
            if (!string.IsNullOrWhiteSpace(portraitKey))
            {
                var tex = LoadPreferred(portraitKey);
                if (tex != null) return tex;
            }

            if (!string.IsNullOrWhiteSpace(speakerName))
            {
                var tex = LoadPreferred(speakerName);
                if (tex != null) return tex;

                // Tenta partes de títulos compostos (ex.: "TRIPULAÇÃO · VALERIUS", "Anão de Koor — Ferreiro")
                string[] parts = speakerName.Split(new[] { '·', '—', '-', ':', '|' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string part = parts[i].Trim();
                    if (string.IsNullOrEmpty(part)) continue;
                    tex = LoadPreferred(part);
                    if (tex != null) return tex;
                }
            }

            return fallbackToHero ? LoadPreferred("hero") : null;
        }

        private static bool IsCutout(Texture tex)
        {
            return tex != null && !string.IsNullOrEmpty(tex.name)
                && tex.name.EndsWith("_cut", StringComparison.OrdinalIgnoreCase);
        }

        private static Texture2D LoadDirect(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (name.Contains("/"))
            {
                var exact = Resources.Load<Texture2D>(name);
                if (exact != null) return exact;
            }
            for (int i = 0; i < SearchFolders.Length; i++)
            {
                var tex = Resources.Load<Texture2D>(SearchFolders[i] + name);
                if (tex != null) return tex;
            }
            return Resources.Load<Texture2D>(name);
        }

        public static VisualElement CreateFramedUitk(float size, Texture2D tex, Action onClick = null)
        {
            tex = PreferCutout(tex);
            VisualElement root;
            if (onClick != null)
            {
                var btn = new UnityEngine.UIElements.Button(onClick);
                btn.text = string.Empty;
                btn.style.backgroundImage = StyleKeyword.None;
                btn.style.backgroundColor = Color.clear;
                btn.style.paddingTop = 0;
                btn.style.paddingBottom = 0;
                btn.style.paddingLeft = 0;
                btn.style.paddingRight = 0;
                btn.style.borderTopWidth = 0;
                btn.style.borderBottomWidth = 0;
                btn.style.borderLeftWidth = 0;
                btn.style.borderRightWidth = 0;
                btn.style.unityBackgroundImageTintColor = Color.white;
                root = btn;
            }
            else
            {
                root = new VisualElement();
                root.style.backgroundColor = Color.clear;
            }

            root.name = FrameObjectName;
            root.style.width = size;
            root.style.height = size;
            root.style.flexShrink = 0;
            root.style.overflow = Overflow.Hidden;
            root.style.backgroundImage = StyleKeyword.None;
            root.style.backgroundColor = Color.clear;
            if (!IsCutout(tex))
            {
                Length radius = Length.Percent(18);
                root.style.borderTopLeftRadius = radius;
                root.style.borderTopRightRadius = radius;
                root.style.borderBottomLeftRadius = radius;
                root.style.borderBottomRightRadius = radius;
            }

            var photo = new VisualElement { name = PhotoObjectName, pickingMode = PickingMode.Ignore };
            photo.style.position = Position.Absolute;
            photo.style.left = 0;
            photo.style.top = 0;
            photo.style.right = 0;
            photo.style.bottom = 0;
            photo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            photo.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            photo.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            if (tex != null)
                photo.style.backgroundImage = new StyleBackground(tex);
            root.Add(photo);
            return root;
        }

        public static void SetUitkPhoto(VisualElement frame, Texture2D tex)
        {
            if (frame == null) return;
            tex = PreferCutout(tex);
            var photo = frame.Q<VisualElement>(PhotoObjectName) ?? frame;
            if (photo != null && tex != null)
                photo.style.backgroundImage = new StyleBackground(tex);
        }

        public static GameObject CreateFramedUgui(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Texture2D tex, Action onClick = null)
        {
            tex = PreferCutout(tex);
            var root = new GameObject(string.IsNullOrEmpty(name) ? FrameObjectName : name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            GameObject photoParent = root;
            if (!IsCutout(tex))
            {
                var hole = new GameObject("PortraitClip", typeof(RectTransform));
                hole.transform.SetParent(root.transform, false);
                var holeRt = (RectTransform)hole.transform;
                holeRt.anchorMin = Vector2.zero;
                holeRt.anchorMax = Vector2.one;
                holeRt.offsetMin = Vector2.zero;
                holeRt.offsetMax = Vector2.zero;
                var maskImg = hole.AddComponent<UIImage>();
                maskImg.sprite = GetSoftRoundMaskSprite();
                maskImg.color = Color.white;
                maskImg.preserveAspect = true;
                maskImg.raycastTarget = false;
                var mask = hole.AddComponent<Mask>();
                mask.showMaskGraphic = false;
                photoParent = hole;
            }

            var photoGo = new GameObject(PhotoObjectName, typeof(RectTransform));
            photoGo.transform.SetParent(photoParent.transform, false);
            var photoRt = (RectTransform)photoGo.transform;
            photoRt.anchorMin = Vector2.zero;
            photoRt.anchorMax = Vector2.one;
            photoRt.offsetMin = Vector2.zero;
            photoRt.offsetMax = Vector2.zero;
            var raw = photoGo.AddComponent<RawImage>();
            raw.color = Color.white;
            raw.raycastTarget = false;
            ApplyUnstretched(raw, tex);

            if (onClick != null)
            {
                var hit = root.GetComponent<RawImage>() ?? root.AddComponent<RawImage>();
                if (root.GetComponent<RawImage>() == hit && hit.texture == null)
                {
                    hit.color = new Color(1f, 1f, 1f, 0.01f);
                    hit.raycastTarget = true;
                }
                var btn = root.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = hit;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => onClick());
            }
            return root;
        }

        public static void SetUguiPhoto(GameObject frame, Texture2D tex)
        {
            if (frame == null) return;
            tex = PreferCutout(tex);
            var photo = frame.transform.Find("PortraitClip/" + PhotoObjectName)
                        ?? frame.transform.Find(PhotoObjectName);
            if (photo == null) return;
            var raw = photo.GetComponent<RawImage>();
            ApplyUnstretched(raw, tex);
        }

        public static void ApplyUnstretched(RawImage raw, Texture tex)
        {
            if (raw == null) return;
            raw.texture = tex;
            raw.uvRect = new Rect(0f, 0f, 1f, 1f);
            if (tex == null) return;
            // Fonte quadrada em destino quadrado: UV cheio, sem esticar.
            // Se o destino não for quadrado, recorta no eixo maior (cover) via UV.
            var rt = raw.rectTransform;
            float dw = rt.rect.width;
            float dh = rt.rect.height;
            if (dw < 1f || dh < 1f) return;
            float texAspect = (float)tex.width / Mathf.Max(1, tex.height);
            float destAspect = dw / dh;
            if (Mathf.Abs(texAspect - destAspect) < 0.01f)
            {
                raw.uvRect = new Rect(0f, 0f, 1f, 1f);
                return;
            }
            if (texAspect > destAspect)
            {
                float w = destAspect / texAspect;
                raw.uvRect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                float h = texAspect / destAspect;
                raw.uvRect = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }
        }

        public static void ApplyUnstretched(UITKImage img, Texture tex)
        {
            if (img == null) return;
            img.image = tex;
            img.scaleMode = ScaleMode.ScaleToFit;
        }

        private static Sprite GetSoftRoundMaskSprite()
        {
            if (_runtimeSoftRoundMask != null) return _runtimeSoftRoundMask;
            const int n = 64;
            const float corner = 0.22f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float rad = corner * (n - 1);
            float r2 = rad * rad;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float ax = x < rad ? rad - x : (x > n - 1 - rad ? x - (n - 1 - rad) : 0f);
                    float ay = y < rad ? rad - y : (y > n - 1 - rad ? y - (n - 1 - rad) : 0f);
                    float a = 1f;
                    if (ax > 0f && ay > 0f)
                    {
                        float d2 = ax * ax + ay * ay;
                        float edge = Mathf.Sqrt(d2) - rad;
                        a = Mathf.Clamp01(0.5f - edge);
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, false);
            _runtimeSoftRoundMask = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect, Vector4.one * 16f);
            _runtimeSoftRoundMask.name = "ui_soft_round_mask_runtime";
            return _runtimeSoftRoundMask;
        }

        private static Sprite GetCircleMaskSprite()
        {
            if (_runtimeCircleMask != null) return _runtimeCircleMask;
            var imported = Resources.Load<Sprite>(CharacterPortraitCatalog.CircleMaskResourcePath);
            if (imported != null)
            {
                _runtimeCircleMask = imported;
                return imported;
            }
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float c = (n - 1) * 0.5f;
            float r = c - 0.5f;
            float r2 = r * r;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    tex.SetPixel(x, y, dx * dx + dy * dy <= r2 ? Color.white : Color.clear);
                }
            }
            tex.Apply(false, false);
            _runtimeCircleMask = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
            _runtimeCircleMask.name = "ui_circle_mask_runtime";
            return _runtimeCircleMask;
        }
    }
}
