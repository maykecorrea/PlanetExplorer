using System;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Categoria visual do número de dano/cura flutuante subindo sobre o alvo.
    /// Cada tipo de dano possui sua própria cor distinta e legível (como nos clássicos Action-RPG / AAA):
    /// - Físico: Branco puro
    /// - Gelo: Azul cristalino
    /// - Raio: Amarelo escuro / âmbar elétrico
    /// - Veneno / Bio: Verde tóxico
    /// - Fogo: Laranja-fogo vibrante
    /// - Vazio / Sombra: Roxo abissal
    /// - Luz / Sagrado: Dourado solar claro
    /// - Água: Azul turquesa
    /// - Terra: Ocre terroso
    /// - Vento: Verde-menta aéreo
    /// - Cósmico / Quântico: Ciano astral
    /// - Cura: Verde esmeralda (+valor)
    /// </summary>
    public enum DamagePopupKind
    {
        Physical = 0,
        Ice = 1,
        Lightning = 2,
        Poison = 3,
        Fire = 4,
        Water = 5,
        Earth = 6,
        Wind = 7,
        Light = 8,
        Dark = 9,
        Cosmic = 10,
        Heal = 11,
        Dodge = 12,
        Block = 13,
        Status = 14
    }

    /// <summary>
    /// Sistema de Números de Dano Flutuantes em World-Space com Contorno Preto Nítido:
    /// - Sobe suavemente em arco sobre o alvo atingido com pop elástico inicial e fade-out limpo.
    /// - 100% compatível com URP Desktop (DX11/DX12), WebGL2 e Testes EditMode sem depender de Canvas externo.
    /// - Contorno nítido em 8 direções + sombra projetada para leitura imediata sobre chão claro ou escuro.
    /// </summary>
    public sealed class FloatingDamageNumberSystem : MonoBehaviour
    {
        private Vector3 _startWorldPos;
        private Vector3 _velocity;
        private float _elapsed;
        private float _duration = 1.05f;
        private float _baseScale = 1.0f;
        private Color _mainColor = Color.white;
        private TextMesh _mainText;
        private TextMesh[] _outlineTexts;
        private DamagePopupKind _kind;
        private DamagePopupStyle _style;
        private Vector3 _basePos;

        public DamagePopupKind Kind => _kind;
        public Color MainColor => _mainColor;
        public string DisplayedText => _mainText != null ? _mainText.text : string.Empty;
        public float Elapsed => _elapsed;
        public DamagePopupCategory Category => _style.Category;

        private static int _scatterCounter;
        private static readonly Vector2[] OutlineOffsets =
        {
            new Vector2(-0.022f,  0.000f),
            new Vector2( 0.022f,  0.000f),
            new Vector2( 0.000f, -0.022f),
            new Vector2( 0.000f,  0.022f),
            new Vector2(-0.016f, -0.016f),
            new Vector2( 0.016f, -0.016f),
            new Vector2(-0.016f,  0.016f),
            new Vector2( 0.016f,  0.016f)
        };

        /// <summary>
        /// Paleta oficial de cores por tipo de dano — 100% contrastada e distinta entre elementos.
        /// </summary>
        public static Color ResolveColor(DamagePopupKind kind)
        {
            switch (kind)
            {
                case DamagePopupKind.Physical:  return new Color(1.00f, 1.00f, 1.00f, 1f); // Branco puro
                case DamagePopupKind.Ice:       return new Color(0.24f, 0.74f, 1.00f, 1f); // Azul gelo
                case DamagePopupKind.Lightning: return new Color(0.84f, 0.58f, 0.02f, 1f); // Amarelo escuro / âmbar elétrico
                case DamagePopupKind.Poison:    return new Color(0.20f, 0.86f, 0.30f, 1f); // Verde veneno
                case DamagePopupKind.Fire:      return new Color(1.00f, 0.40f, 0.10f, 1f); // Laranja-fogo
                case DamagePopupKind.Water:     return new Color(0.12f, 0.65f, 0.88f, 1f); // Azul oceano
                case DamagePopupKind.Earth:     return new Color(0.78f, 0.55f, 0.25f, 1f); // Ocre / terra
                case DamagePopupKind.Wind:      return new Color(0.52f, 0.94f, 0.76f, 1f); // Verde-menta vento
                case DamagePopupKind.Light:     return new Color(1.00f, 0.94f, 0.60f, 1f); // Dourado luz claro
                case DamagePopupKind.Dark:      return new Color(0.68f, 0.34f, 0.98f, 1f); // Roxo sombra / vazio
                case DamagePopupKind.Cosmic:    return new Color(0.20f, 0.92f, 0.98f, 1f); // Ciano cósmico / quântico
                case DamagePopupKind.Heal:      return new Color(0.18f, 0.95f, 0.62f, 1f); // Verde esmeralda cura
                case DamagePopupKind.Dodge:     return new Color(0.82f, 0.86f, 0.92f, 1f); // Prata esquiva
                case DamagePopupKind.Block:     return new Color(0.54f, 0.82f, 0.98f, 1f); // Aço bloqueio
                case DamagePopupKind.Status:    return new Color(0.96f, 0.56f, 0.92f, 1f); // Magenta status
                default:                        return Color.white;
            }
        }

        public static DamagePopupKind ResolveKindFromElement(ElementType element, bool isHeal = false, bool isPoison = false, bool isDodge = false, bool isBlock = false)
        {
            if (isDodge) return DamagePopupKind.Dodge;
            if (isBlock) return DamagePopupKind.Block;
            if (isHeal) return DamagePopupKind.Heal;
            if (isPoison) return DamagePopupKind.Poison;

            switch (element)
            {
                case ElementType.Physical:  return DamagePopupKind.Physical;
                case ElementType.Ice:       return DamagePopupKind.Ice;
                case ElementType.Lightning: return DamagePopupKind.Lightning;
                case ElementType.Fire:      return DamagePopupKind.Fire;
                case ElementType.Water:     return DamagePopupKind.Water;
                case ElementType.Earth:     return DamagePopupKind.Earth;
                case ElementType.Wind:      return DamagePopupKind.Wind;
                case ElementType.Light:     return DamagePopupKind.Light;
                case ElementType.Dark:      return DamagePopupKind.Dark;
                case ElementType.Cosmic:    return DamagePopupKind.Cosmic;
                default:                    return DamagePopupKind.Physical;
            }
        }

        public static DamagePopupKind ResolveKindFromSkillAndElement(string skillId, ElementType element, bool isHeal = false)
        {
            if (isHeal) return DamagePopupKind.Heal;
            if (!string.IsNullOrEmpty(skillId))
            {
                string low = skillId.ToLowerInvariant();
                if (low.Contains("pois") || low.Contains("venom") || low.Contains("bio") || low.Contains("toxic") || low.Contains("acid"))
                    return DamagePopupKind.Poison;
                if (low.Contains("bliz") || low.Contains("ice") || low.Contains("cryo") || low.Contains("frost"))
                    return DamagePopupKind.Ice;
                if (low.Contains("thun") || low.Contains("volt") || low.Contains("shock") || low.Contains("lightning") || low.Contains("bolt"))
                    return DamagePopupKind.Lightning;
                if (low.Contains("fire") || low.Contains("flame") || low.Contains("burn") || low.Contains("flare") || low.Contains("meteor") || low.Contains("nova"))
                    return DamagePopupKind.Fire;
                if (low.Contains("holy") || low.Contains("solar") || low.Contains("pal_") || low.Contains("lum_"))
                    return DamagePopupKind.Light;
                if (low.Contains("cav_") || low.Contains("dark") || low.Contains("abyss") || low.Contains("death") || low.Contains("doom") || low.Contains("void"))
                    return DamagePopupKind.Dark;
                if (low.Contains("ora_") || low.Contains("cro_") || low.Contains("psi_") || low.Contains("grav"))
                    return DamagePopupKind.Cosmic;
            }
            return ResolveKindFromElement(element);
        }

        public static FloatingDamageNumberSystem Spawn(
            Vector3 worldPos,
            int amount,
            DamagePopupKind kind,
            bool isCritical = false,
            bool isHeadshot = false,
            string customLabel = null)
        {
            var go = new GameObject($"FloatingDamage_{kind}_{(string.IsNullOrEmpty(customLabel) ? amount.ToString() : customLabel)}");
            var popup = go.AddComponent<FloatingDamageNumberSystem>();
            popup.Initialize(worldPos, amount, kind, isCritical, isHeadshot, customLabel);
            return popup;
        }

        public static FloatingDamageNumberSystem SpawnFromCombatEvent(Vector3 worldPos, CombatDamagePopupEvent ev)
        {
            if (ev == null) return null;
            var kind = ResolveKindFromElement(ev.Element, ev.IsHeal, ev.IsPoison, ev.IsDodge, ev.IsBlock);
            if (!ev.IsHeal && !ev.IsDodge && !ev.IsBlock && !ev.IsPoison && !string.IsNullOrEmpty(ev.SkillId))
                kind = ResolveKindFromSkillAndElement(ev.SkillId, ev.Element, false);
            return Spawn(worldPos, ev.Amount, kind, ev.IsCritical, ev.IsHeadshot, ev.CustomLabel);
        }

        /// <summary>
        /// Aviso discreto (ex.: "Sem recompensa"): usa o motion de Status (menor/mais lento)
        /// com cor prata-cinza, sem o magenta de status effect.
        /// </summary>
        public static readonly Color DiscreetNoticeColor = new Color(0.78f, 0.80f, 0.86f, 0.95f);

        public static FloatingDamageNumberSystem SpawnDiscreetNotice(Vector3 worldPos, string label)
        {
            var popup = Spawn(worldPos, 0, DamagePopupKind.Status, false, false, label);
            if (popup != null) popup.ApplyColorOverride(DiscreetNoticeColor);
            return popup;
        }

        public void ApplyColorOverride(Color color)
        {
            _mainColor = color;
            if (_mainText != null) _mainText.color = color;
        }

        private void Initialize(
            Vector3 worldPos,
            int amount,
            DamagePopupKind kind,
            bool isCritical,
            bool isHeadshot,
            string customLabel)
        {
            _kind = kind;
            _style = DamagePopupStyleCatalog.Resolve(kind, isCritical, isHeadshot, PerformanceProfile.IsLowSpec);
            _mainColor = DamagePopupStyleCatalog.ApplyTint(ResolveColor(kind), _style);

            // Pequena dispersão lateral alternada para múltiplos hits simultâneos nunca ficarem empilhados
            int slot = _scatterCounter++;
            float spreadX = ((slot % 5) - 2) * 0.24f;
            float spreadZ = (((slot / 5) % 3) - 1) * 0.14f;
            _startWorldPos = worldPos + new Vector3(spreadX, 1.48f + (slot % 3) * 0.12f, spreadZ);
            transform.position = _startWorldPos;
            _basePos = _startWorldPos;

            // Movimento/escala por tipo (normal, crítico, cura, status, defensivo) — ver DamagePopupStyleCatalog
            float sideDrift = (slot % 2 == 0 ? 1f : -1f) * 0.22f;
            _velocity = new Vector3(sideDrift, _style.RiseSpeed, 0f);
            _duration = _style.Duration;
            _baseScale = _style.Scale;

            string display;
            if (!string.IsNullOrEmpty(customLabel))
            {
                display = customLabel;
            }
            else if (kind == DamagePopupKind.Dodge)
            {
                display = "ESQUIVA";
            }
            else if (kind == DamagePopupKind.Block)
            {
                display = amount > 0 ? $"BLOCK {amount}" : "BLOCK";
            }
            else if (kind == DamagePopupKind.Heal)
            {
                display = $"+{Mathf.Abs(amount)}";
            }
            else
            {
                string num = Mathf.Max(0, amount).ToString();
                if (isHeadshot) display = $"{num}!!";
                else if (isCritical) display = $"{num}!";
                else display = num;
            }

            // Cria texto principal em alta definição + contorno preto nítido em 8 direções (igual à referência!)
            _mainText = CreateTextLayer("Main", display, _mainColor, Vector3.zero, sortingOrder: 320);

            // Modo leve: só as 4 camadas cardeais (as 4 primeiras do array)
            int layers = Mathf.Clamp(_style.OutlineLayers, 0, OutlineOffsets.Length);
            _outlineTexts = new TextMesh[layers];
            Color outlineCol = new Color(0.03f, 0.03f, 0.05f, 0.96f);
            for (int i = 0; i < layers; i++)
            {
                Vector3 off = new Vector3(OutlineOffsets[i].x, OutlineOffsets[i].y, 0.012f);
                _outlineTexts[i] = CreateTextLayer($"Outline_{i}", display, outlineCol, off, sortingOrder: 319);
            }

            FaceActiveCamera();
            transform.localScale = Vector3.one * (_baseScale * 0.55f);
        }

        private TextMesh CreateTextLayer(string layerName, string text, Color color, Vector3 localOffset, int sortingOrder)
        {
            var child = new GameObject(layerName);
            child.transform.SetParent(transform, false);
            child.transform.localPosition = localOffset;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;

            var tm = child.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 0.055f;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.richText = false;

            var mr = child.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingOrder = sortingOrder;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return tm;
        }

        public void StepSimulation(float dt)
        {
            if (dt <= 0f) return;
            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, _duration));

            // Movimento parabólico suave subindo e desacelerando no topo (como dano clássico de RPG!)
            _velocity.y = Mathf.Max(0.32f, _velocity.y - dt * 1.45f);
            _basePos += _velocity * dt;
            Vector3 shake = Vector3.zero;
            if (_style.ShakeAmplitude > 0f && _elapsed < _style.ShakeSeconds)
            {
                // Tremor curto do crítico, lateral à câmera e amortecido
                float damp = 1f - _elapsed / Mathf.Max(0.01f, _style.ShakeSeconds);
                shake = transform.right * (Mathf.Sin(_elapsed * 95f) * _style.ShakeAmplitude * damp);
            }
            transform.position = _basePos + shake;

            // Pop elástico no primeiro 0.18s -> estabiliza -> leve encolhimento suave no final
            float popScale;
            if (t < 0.16f)
            {
                float p = t / 0.16f;
                popScale = Mathf.Lerp(0.55f, _style.PopPeak, 1f - Mathf.Pow(1f - p, 3f));
            }
            else if (t < 0.32f)
            {
                float p = (t - 0.16f) / 0.16f;
                popScale = Mathf.Lerp(_style.PopPeak, 1.0f, p);
            }
            else
            {
                popScale = 1.0f;
            }
            transform.localScale = Vector3.one * (_baseScale * popScale);

            // Fade-out suave nos últimos 35% da vida
            float alpha = t < 0.65f ? 1f : Mathf.Clamp01(1f - (t - 0.65f) / 0.35f);
            if (_mainText != null)
            {
                Color c = _mainColor;
                c.a = alpha;
                _mainText.color = c;
            }
            if (_outlineTexts != null)
            {
                Color oc = new Color(0.03f, 0.03f, 0.05f, alpha * 0.96f);
                for (int i = 0; i < _outlineTexts.Length; i++)
                {
                    if (_outlineTexts[i] != null)
                        _outlineTexts[i].color = oc;
                }
            }

            FaceActiveCamera();

            if (_elapsed >= _duration)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }

        private void Update()
        {
            StepSimulation(Time.deltaTime);
        }

        private void FaceActiveCamera()
        {
            var cam = Camera.main;
            if (cam != null)
                transform.rotation = cam.transform.rotation;
        }
    }
}
