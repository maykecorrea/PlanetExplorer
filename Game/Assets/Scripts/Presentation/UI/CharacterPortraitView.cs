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
    /// Aplica retratos em recorte circular com moldura, sem esticar a arte (cover + centro).
    /// UITK e UGUI. A moldura usa frame_portrait_circle (o retrato fica no miolo, inset 16%).
    /// </summary>
    public static class CharacterPortraitView
    {
        public const string FrameObjectName = "HeroPortraitFrame";
        public const string PhotoObjectName = "PortraitPhoto";
        public static event Action RequestPlayerPortraitPicker;

        private static Sprite _runtimeCircleMask;
        private static readonly string[] SearchFolders =
        {
            CharacterPortraitCatalog.ResourceFolder,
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
            VisualElement root;
            if (onClick != null)
            {
                var btn = new UnityEngine.UIElements.Button(onClick);
                btn.text = string.Empty;
                btn.style.backgroundImage = StyleKeyword.None;
                btn.style.backgroundColor = new Color(0.04f, 0.05f, 0.08f, 1f);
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
                root.style.backgroundColor = new Color(0.04f, 0.05f, 0.08f, 1f);
            }

            root.name = FrameObjectName;
            root.style.width = size;
            root.style.height = size;
            root.style.flexShrink = 0;
            root.style.overflow = Overflow.Hidden;
            root.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            root.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            root.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            var frameTex = Resources.Load<Texture2D>("Textures/UI/panels/frame_portrait_circle")
                           ?? Resources.Load<Texture2D>("Textures/UI/Panels/frame_portrait_circle");
            if (frameTex != null)
                root.style.backgroundImage = new StyleBackground(frameTex);

            var hole = new VisualElement { name = "PortraitClip", pickingMode = PickingMode.Ignore };
            hole.style.position = Position.Absolute;
            Length inset = Length.Percent(CharacterPortraitCatalog.CircleFrameInnerInset * 100f);
            hole.style.left = inset;
            hole.style.top = inset;
            hole.style.right = inset;
            hole.style.bottom = inset;
            hole.style.overflow = Overflow.Hidden;
            hole.style.borderTopLeftRadius = 999;
            hole.style.borderTopRightRadius = 999;
            hole.style.borderBottomLeftRadius = 999;
            hole.style.borderBottomRightRadius = 999;

            var photo = new VisualElement { name = PhotoObjectName, pickingMode = PickingMode.Ignore };
            photo.style.position = Position.Absolute;
            photo.style.left = 0;
            photo.style.top = 0;
            photo.style.right = 0;
            photo.style.bottom = 0;
            photo.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            photo.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            photo.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            if (tex != null)
                photo.style.backgroundImage = new StyleBackground(tex);
            hole.Add(photo);
            root.Add(hole);
            return root;
        }

        public static void SetUitkPhoto(VisualElement frame, Texture2D tex)
        {
            if (frame == null || tex == null) return;
            var photo = frame.Q<VisualElement>(PhotoObjectName);
            if (photo != null)
                photo.style.backgroundImage = new StyleBackground(tex);
        }

        public static GameObject CreateFramedUgui(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Texture2D tex, Action onClick = null)
        {
            var root = new GameObject(string.IsNullOrEmpty(name) ? FrameObjectName : name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rt = (RectTransform)root.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var frameImg = root.AddComponent<RawImage>();
            var frameTex = Resources.Load<Texture2D>("Textures/UI/panels/frame_portrait_circle")
                           ?? Resources.Load<Texture2D>("Textures/UI/Panels/frame_portrait_circle");
            if (frameTex != null) frameImg.texture = frameTex;
            frameImg.color = Color.white;
            frameImg.raycastTarget = onClick != null;

            var hole = new GameObject("PortraitClip", typeof(RectTransform));
            hole.transform.SetParent(root.transform, false);
            var holeRt = (RectTransform)hole.transform;
            float inset = CharacterPortraitCatalog.CircleFrameInnerInset;
            holeRt.anchorMin = new Vector2(inset, inset);
            holeRt.anchorMax = new Vector2(1f - inset, 1f - inset);
            holeRt.offsetMin = Vector2.zero;
            holeRt.offsetMax = Vector2.zero;

            var maskImg = hole.AddComponent<UIImage>();
            maskImg.sprite = GetCircleMaskSprite();
            maskImg.color = Color.white;
            maskImg.preserveAspect = true;
            maskImg.raycastTarget = false;
            var mask = hole.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var photoGo = new GameObject(PhotoObjectName, typeof(RectTransform));
            photoGo.transform.SetParent(hole.transform, false);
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
                var btn = root.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = frameImg;
                btn.onClick.AddListener(() => onClick());
            }
            return root;
        }

        public static void SetUguiPhoto(GameObject frame, Texture2D tex)
        {
            if (frame == null) return;
            var photo = frame.transform.Find("PortraitClip/" + PhotoObjectName);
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
            _runtimeCircleMask = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
            _runtimeCircleMask.name = "ui_circle_mask_runtime";
            return _runtimeCircleMask;
        }
    }
}
