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
            public bool HasEmission; // _EMISSION já ligado no material (ou controlado pelo MonsterEmberGlow)
            public Color Emission;
            public bool PreserveExternalBlock; // Renderer compartilhado com MonsterEmberGlow
            public bool HadSlotBlock;
            public bool HadSlotColor;
            public Color PrevSlotColor;
            public bool HadSlotEmission;
            public Color PrevSlotEmission;
            public Color SnapshotBaseColor;
            public Color SnapshotEmission;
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
                bool hasExistingBlock = r.HasPropertyBlock();
                bool hasEmberGlow = r.GetComponentInParent<MonsterEmberGlow>() != null;
                if (hasExistingBlock && !hasEmberGlow) continue;          // outro sistema já controla o bloco
                var mats = r.sharedMaterials;
                // Espelha MonsterEmberGlow.Build(): só acompanha o renderer se slot 0 tiver _EmissionColor != black (exceto EmberHeart*).
                bool isEmberOwnedRenderer = false;
                if (hasEmberGlow && !r.name.StartsWith("EmberHeart", System.StringComparison.Ordinal) && mats.Length > 0)
                {
                    var slot0 = mats[0];
                    isEmberOwnedRenderer = slot0 != null
                        && slot0.HasProperty(EmissionId)
                        && Color.black != slot0.GetColor(EmissionId);
                }
                if (hasExistingBlock && !isEmberOwnedRenderer) continue;   // bloco não pertence ao MonsterEmberGlow
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader == null) continue;
                    if (m.shader.name.IndexOf("Particle", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    int prop = m.HasProperty(BaseColorId) ? BaseColorId : (m.HasProperty(ColorId) ? ColorId : -1);
                    if (prop < 0) continue;
                    // Só o slot 0 é controlado pelo MonsterEmberGlow; submalhas secundárias sem _EMISSION mantêm o pulso HDR em _BaseColor/_Color.
                    bool isEmberOwnedSlot = isEmberOwnedRenderer && i == 0;
                    bool em = m.HasProperty(EmissionId) && (m.IsKeywordEnabled("_EMISSION") || isEmberOwnedSlot);
                    Color baseCol = m.GetColor(prop);
                    Color baseEm = em ? m.GetColor(EmissionId) : Color.black;
                    _slots.Add(new Slot
                    {
                        R = r, Index = i, ColorProp = prop, BaseColor = baseCol,
                        HasEmission = em, Emission = baseEm,
                        // Mantém PreserveExternalBlock no renderer rastreado para Clear() não apagar o MPB whole-renderer do MonsterEmberGlow.
                        PreserveExternalBlock = isEmberOwnedRenderer,
                        SnapshotBaseColor = baseCol,
                        SnapshotEmission = baseEm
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
            if (!_active)
                SnapshotExternalBlocks();
            _color = color;
            _dur = Mathf.Max(0.03f, seconds);
            _strength = Mathf.Max(0f, strength);
            _t = 0f;
            _active = true;
            Apply(1f);
        }

        private void SnapshotExternalBlocks()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (!s.PreserveExternalBlock || s.R == null) continue;

                _mpb.Clear();
                s.R.GetPropertyBlock(_mpb, s.Index);
                s.HadSlotBlock = !_mpb.isEmpty;
                if (s.HadSlotBlock)
                {
                    s.HadSlotColor = _mpb.HasColor(s.ColorProp);
                    s.PrevSlotColor = s.HadSlotColor ? _mpb.GetColor(s.ColorProp) : s.BaseColor;
                    s.HadSlotEmission = _mpb.HasColor(EmissionId);
                    s.PrevSlotEmission = s.HadSlotEmission ? _mpb.GetColor(EmissionId) : s.Emission;
                    s.SnapshotBaseColor = s.PrevSlotColor;
                    s.SnapshotEmission = s.PrevSlotEmission;
                }
                else
                {
                    s.HadSlotColor = false;
                    s.HadSlotEmission = false;
                    _mpb.Clear();
                    s.R.GetPropertyBlock(_mpb);
                    s.SnapshotBaseColor = (!_mpb.isEmpty && _mpb.HasColor(s.ColorProp)) ? _mpb.GetColor(s.ColorProp) : s.BaseColor;
                    s.SnapshotEmission = (!_mpb.isEmpty && _mpb.HasColor(EmissionId)) ? _mpb.GetColor(EmissionId) : s.Emission;
                }
                _slots[i] = s;
            }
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
                if (s.PreserveExternalBlock)
                {
                    if (s.HadSlotBlock) s.R.GetPropertyBlock(_mpb, s.Index);
                    else s.R.GetPropertyBlock(_mpb);
                }

                // cor base empurrada para a cor do flash e acima de 1 (o bloom pega)
                Color baseCol = s.PreserveExternalBlock ? s.SnapshotBaseColor : s.BaseColor;
                Color b = Color.Lerp(baseCol, _color, (s.HasEmission ? 0.55f : 0.78f) * k) * boost;
                if (!s.HasEmission)
                {
                    // Sem _EMISSION ativo (malhas escuras de caverna), soma pulso HDR aditivo em _BaseColor/_Color
                    // para romper a sombra e acionar o Bloom sem ligar keyword nem mutar o material compartilhado.
                    Color pulseAdd = _color * (_strength * 1.65f * k);
                    b.r += pulseAdd.r;
                    b.g += pulseAdd.g;
                    b.b += pulseAdd.b;
                }
                b.a = baseCol.a;
                _mpb.SetColor(s.ColorProp, b);
                if (s.HasEmission)
                {
                    Color baseEm = s.PreserveExternalBlock ? s.SnapshotEmission : s.Emission;
                    _mpb.SetColor(EmissionId, baseEm + _color * (_strength * 1.5f * k));
                }
                s.R.SetPropertyBlock(_mpb, s.Index);
            }
        }

        private void Clear()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                var r = s.R;
                if (r == null) continue;
                if (s.PreserveExternalBlock)
                {
                    if (s.HadSlotBlock)
                    {
                        if (_mpb == null) _mpb = new MaterialPropertyBlock();
                        _mpb.Clear();
                        r.GetPropertyBlock(_mpb, s.Index);
                        _mpb.SetColor(s.ColorProp, s.HadSlotColor ? s.PrevSlotColor : s.BaseColor);
                        if (s.HasEmission)
                            _mpb.SetColor(EmissionId, s.HadSlotEmission ? s.PrevSlotEmission : s.Emission);
                        r.SetPropertyBlock(_mpb, s.Index);
                    }
                    else
                    {
                        // Remove apenas o override temporário do slot; o bloco whole-renderer do MonsterEmberGlow segue intacto.
                        r.SetPropertyBlock(null, s.Index);
                    }
                }
                else
                {
                    // null remove o bloco (um bloco vazio ainda conta como "tem bloco" e tira o renderer do SRP Batcher).
                    // Seguro: aqui só entram renderers sem bloco externo.
                    r.SetPropertyBlock(null, s.Index);
                    r.SetPropertyBlock(null);
                }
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
