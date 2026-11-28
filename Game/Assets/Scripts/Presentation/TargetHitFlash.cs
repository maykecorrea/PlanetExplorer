using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Flash de acerto no material do alvo (DS-11 etapa c): ~0,1 s de brilho por cima da cor base (e da emissão,
    /// quando o material já tem emissão ligada), com queda quadrática. Usa MaterialPropertyBlock por slot de
    /// material: NÃO altera o material compartilhado nem liga keyword (nada vaza para o asset nem para outros
    /// inimigos com o mesmo material). No fim o bloco é esvaziado, então o renderer volta ao SRP Batcher.
    /// Renderers que já usam MaterialPropertyBlock de outro sistema e materiais de partícula ficam de fora.
    /// </summary>
    public sealed class TargetHitFlash : MonoBehaviour
    {
        public static readonly Color EnemyHitColor = new Color(1f, 0.97f, 0.9f);
        public static readonly Color EnemyCritColor = new Color(1f, 0.82f, 0.45f);
        public static readonly Color HeroHurtColor = new Color(1f, 0.22f, 0.16f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private struct Slot
        {
            public Renderer R;
            public int Index;
            public int ColorProp;   // _BaseColor ou _Color
            public Color BaseColor;
            public bool HasEmission; // _EMISSION já ligado no material
            public Color Emission;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private MaterialPropertyBlock _mpb;
        private bool _cached;
        private float _t, _dur;
        private float _strength;
        private Color _color;
        private bool _active;

        public bool IsFlashing => _active;
        public int SlotCount { get { EnsureCache(); return _slots.Count; } }

        /// <summary>Dispara o flash no alvo (cria o componente na primeira vez).</summary>
        public static TargetHitFlash Flash(Transform target, Color color, float seconds = 0.1f, float strength = 1.6f)
        {
            if (target == null) return null;
            var f = target.GetComponent<TargetHitFlash>();
            if (f == null) f = target.gameObject.AddComponent<TargetHitFlash>();
            f.Begin(color, seconds, strength);
            return f;
        }

        private void EnsureCache()
        {
            if (_cached) return;
            _cached = true;
            _slots.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (r.GetComponentInParent<PooledVfx>() != null) continue; // VFX do pool presos no alvo
                if (r.HasPropertyBlock()) continue;                        // outro sistema já controla o bloco
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader == null) continue;
                    if (m.shader.name.IndexOf("Particle", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    int prop = m.HasProperty(BaseColorId) ? BaseColorId : (m.HasProperty(ColorId) ? ColorId : -1);
                    if (prop < 0) continue;
                    bool em = m.HasProperty(EmissionId) && m.IsKeywordEnabled("_EMISSION");
                    _slots.Add(new Slot
                    {
                        R = r, Index = i, ColorProp = prop, BaseColor = m.GetColor(prop),
                        HasEmission = em, Emission = em ? m.GetColor(EmissionId) : Color.black
                    });
                }
            }
        }

        /// <summary>Esquece o cache (ex.: troca de equipamento/modelo).</summary>
        public void Invalidate() { Clear(); _cached = false; }

        public void Begin(Color color, float seconds, float strength)
        {
            EnsureCache();
            if (_slots.Count == 0) return;
            _color = color;
            _dur = Mathf.Max(0.03f, seconds);
            _strength = Mathf.Max(0f, strength);
            _t = 0f;
            _active = true;
            Apply(1f);
        }

        private void Apply(float k)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float boost = 1f + _strength * k;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.R == null) continue;
                _mpb.Clear();
                // cor base empurrada para a cor do flash e acima de 1 (o bloom pega)
                Color b = Color.Lerp(s.BaseColor, _color, 0.55f * k) * boost;
                b.a = s.BaseColor.a;
                _mpb.SetColor(s.ColorProp, b);
                if (s.HasEmission) _mpb.SetColor(EmissionId, s.Emission + _color * (_strength * 1.5f * k));
                s.R.SetPropertyBlock(_mpb, s.Index);
            }
        }

        private void Clear()
        {
            // null remove o bloco (um bloco vazio ainda conta como "tem bloco" e tira o renderer do SRP Batcher).
            // Seguro: só entram no cache renderers que não tinham bloco de outro sistema.
            for (int i = 0; i < _slots.Count; i++)
            {
                var r = _slots[i].R;
                if (r == null) continue;
                r.SetPropertyBlock(null, _slots[i].Index);
                r.SetPropertyBlock(null);
            }
            _active = false;
        }

        public void Tick(float dt)
        {
            if (!_active) return;
            _t += dt;
            float k = 1f - Mathf.Clamp01(_t / _dur);
            if (k <= 0f) { Clear(); return; }
            Apply(k * k);
        }

        private void Update() => Tick(Time.deltaTime);
        private void OnDisable() { if (_active) Clear(); }
    }
}
