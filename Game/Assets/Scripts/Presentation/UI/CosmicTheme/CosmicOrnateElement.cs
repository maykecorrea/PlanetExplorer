using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Moldura ornamentada cósmica para UI Toolkit (fundo absoluto do elemento hospedeiro): chanfros, borda dupla
    /// ouro + ciano com aura, gemas facetadas nos cantos, nebulosa sutil e hover/press animados.
    /// Malha gerada por <see cref="CosmicOrnateMesh"/> (sem textura). Só anima enquanto há transição
    /// (ou sempre, no botão heroico, apenas quando visível).
    /// </summary>
    public sealed class CosmicOrnateElement : VisualElement
    {
        public const string UssClass = "pd-ornate-frame";
        public const int TickMs = 33;

        readonly CosmicOrnateMesh _mesh = new CosmicOrnateMesh();
        CosmicOrnateStyle _ornateStyle;
        float _hover, _press, _hoverTarget, _pressTarget, _selected, _dim, _seed;
        IVisualElementScheduledItem _tick;

        public CosmicOrnateStyle OrnateStyle { get => _ornateStyle; set { _ornateStyle = value; MarkDirtyRepaint(); EnsureTick(); } }
        public float Selected { get => _selected; set { _selected = Mathf.Clamp01(value); MarkDirtyRepaint(); } }
        public float Dim { get => _dim; set { _dim = Mathf.Clamp01(value); MarkDirtyRepaint(); } }
        public float Seed { get => _seed; set { _seed = value; MarkDirtyRepaint(); } }
        public float Hover => _hover;
        bool AlwaysAnimate => _ornateStyle == CosmicOrnateStyle.HeroButton;

        public CosmicOrnateElement() : this(CosmicOrnateStyle.Panel) { }

        public CosmicOrnateElement(CosmicOrnateStyle ornateStyle)
        {
            _ornateStyle = ornateStyle;
            name = "OrnateFrame";
            AddToClassList(UssClass);
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            generateVisualContent += OnGenerate;
            RegisterCallback<AttachToPanelEvent>(_ => EnsureTick());
            RegisterCallback<DetachFromPanelEvent>(_ => _tick?.Pause());
        }

        public void SetHover(bool on) { _hoverTarget = on ? 1f : 0f; EnsureTick(); }
        public void SetPressed(bool on) { _pressTarget = on ? 1f : 0f; EnsureTick(); }

        void EnsureTick()
        {
            if (panel == null) return;
            if (_tick == null) _tick = schedule.Execute(Tick).Every(TickMs);
            else _tick.Resume();
        }

        static bool Approach(ref float v, float target, float step)
        {
            if (Mathf.Approximately(v, target)) return false;
            v = Mathf.MoveTowards(v, target, step);
            return true;
        }

        bool IsShown()
        {
            for (VisualElement e = this; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.opacity <= 0.001f) return false;
            return true;
        }

        void Tick()
        {
            if (panel == null) return;
            bool changed = Approach(ref _hover, _hoverTarget, 0.2f) | Approach(ref _press, _pressTarget, 0.34f);
            if (changed) { MarkDirtyRepaint(); return; }
            if (AlwaysAnimate) { if (IsShown()) MarkDirtyRepaint(); return; }
            _tick?.Pause();
        }

        void OnGenerate(MeshGenerationContext ctx)
        {
            var st = new CosmicOrnateState
            {
                Hover = _hover,
                Pressed = _press,
                Selected = _selected,
                Dim = _dim,
                Time = Time.realtimeSinceStartup,
                Seed = _seed
            };
            _mesh.Build(contentRect, _ornateStyle, st, false, Color.white);
            CosmicOrnateUi.Write(ctx, _mesh);
        }
    }

    /// <summary>Gema de nível em losango (cheia = conquistada, vazia = a conquistar), desenhada em vetor.</summary>
    public sealed class CosmicGemElement : VisualElement
    {
        public const string UssClass = "pd-ornate-gem";
        readonly CosmicOrnateMesh _mesh = new CosmicOrnateMesh();
        bool _filled;
        float _dim;

        public bool Filled { get => _filled; set { _filled = value; MarkDirtyRepaint(); } }
        public float Dim { get => _dim; set { _dim = Mathf.Clamp01(value); MarkDirtyRepaint(); } }

        public CosmicGemElement() : this(false) { }

        public CosmicGemElement(bool filled, float dim = 0f)
        {
            _filled = filled;
            _dim = Mathf.Clamp01(dim);
            AddToClassList(UssClass);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerate;
        }

        void OnGenerate(MeshGenerationContext ctx)
        {
            _mesh.BuildGem(contentRect, _filled, _dim, false, Color.white);
            CosmicOrnateUi.Write(ctx, _mesh);
        }
    }

    /// <summary>Atalhos para vestir elementos UI Toolkit com o kit ornamentado cósmico.</summary>
    public static class CosmicOrnateUi
    {
        public const string HostClass = "pd-ornate-host";
        public const string ButtonLabelClass = "pd-ornate-btn-label";

        internal static void Write(MeshGenerationContext ctx, CosmicOrnateMesh m)
        {
            int vc = m.Positions.Count, ic = m.Indices.Count;
            if (vc < 3 || ic < 3 || vc > 65000) return;
            var mwd = ctx.Allocate(vc, ic);
            for (int i = 0; i < vc; i++)
            {
                var p = m.Positions[i];
                mwd.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = m.Colors[i] });
            }
            for (int i = 0; i < ic; i++) mwd.SetNextIndex((ushort)m.Indices[i]);
        }

        /// <summary>Insere a moldura como primeiro filho (fundo) do hospedeiro.</summary>
        public static CosmicOrnateElement Frame(VisualElement host, CosmicOrnateStyle ornateStyle, float selected = 0f, float dim = 0f)
        {
            if (host == null) return null;
            var f = new CosmicOrnateElement(ornateStyle) { Selected = selected, Dim = dim };
            host.AddToClassList(HostClass);
            host.Insert(0, f);
            return f;
        }

        /// <summary>Hover/press animados na moldura a partir dos eventos de ponteiro do alvo.</summary>
        public static void MakeInteractive(VisualElement target, CosmicOrnateElement frame)
        {
            if (target == null || frame == null) return;
            target.RegisterCallback<PointerEnterEvent>(_ => frame.SetHover(true));
            target.RegisterCallback<PointerLeaveEvent>(_ => { frame.SetHover(false); frame.SetPressed(false); });
            target.RegisterCallback<PointerDownEvent>(_ => frame.SetPressed(true), TrickleDown.TrickleDown);
            target.RegisterCallback<PointerUpEvent>(_ => frame.SetPressed(false), TrickleDown.TrickleDown);
        }

        /// <summary>
        /// Veste um Button: a moldura fica atrás e o texto passa para um Label filho (o texto próprio do Button
        /// seria desenhado ATRÁS dos filhos). Use <see cref="SetButtonText"/> para trocar o texto depois.
        /// </summary>
        public static CosmicOrnateElement DressButton(Button button, CosmicOrnateStyle ornateStyle, Color textColor, float fontSize, float selected = 0f)
        {
            if (button == null) return null;
            var f = Frame(button, ornateStyle, selected);
            var lbl = new Label(button.text) { name = "OrnateLabel", pickingMode = PickingMode.Ignore };
            lbl.AddToClassList(ButtonLabelClass);
            lbl.style.flexGrow = 1;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.marginLeft = 0; lbl.style.marginRight = 0; lbl.style.marginTop = 0; lbl.style.marginBottom = 0;
            lbl.style.paddingLeft = 0; lbl.style.paddingRight = 0; lbl.style.paddingTop = 0; lbl.style.paddingBottom = 0;
            lbl.style.color = textColor;
            lbl.style.fontSize = fontSize;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.text = string.Empty;
            button.Add(lbl);
            MakeInteractive(button, f);
            return f;
        }

        public static void SetButtonText(Button button, string text)
        {
            if (button == null) return;
            var l = button.Q<Label>(className: ButtonLabelClass);
            if (l != null) l.text = text;
            else button.text = text;
        }
    }
}
