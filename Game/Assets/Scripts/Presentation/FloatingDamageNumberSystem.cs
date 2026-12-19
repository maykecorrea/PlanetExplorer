using System;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Categoria visual do número de dano/cura flutuante subindo sobre o alvo.
    /// Cada tipo de dano usa a paleta compartilhada <see cref="ElementalColorPalette"/> (a mesma do painel de resistências):
    /// - Físico: Branco puro (único uso de branco)
    /// - Fogo / Queimadura: Laranja 0xFF6B35
    /// - Gelo: Ciano 0x52D6FF
    /// - Veneno: Verde 0x7AE552
    /// - Raio: Violeta 0xA77BFF
    /// - Cósmico: Magenta 0xE255FF
    /// - Cura: Menta brilhante (+valor), distinta do veneno
    /// - MP: Azul 0x4F9BFF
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
        Status = 14,
        Mana = 15,
        /// <summary>Dano de skill/golpe Físico (âmbar) — cor pelo TIPO de dano, não pelo elemento.</summary>
        TypePhysical = 16,
        /// <summary>Dano Mágico (azul-violeta arcano).</summary>
        TypeMagical = 17,
        /// <summary>Dano Misto (rosa-coral: ATK + MAG).</summary>
        TypeMixed = 18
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
        private float _baseScaleBias;
        private Color _mainColor = Color.white;
        private TextMesh _mainText;
        private TextMesh[] _outlineTexts;
        private DamagePopupKind _kind;
        private DamagePopupStyle _style;
        private Vector3 _basePos;
        private int _amount;
        private bool _mergeable;
        private Vector3 _mergeAnchor;
        private bool _isCritical;
        private bool _isHeadshot;
        private string _customLabel;

        public DamagePopupKind Kind => _kind;
        public Color MainColor => _mainColor;
        public string DisplayedText => _mainText != null ? _mainText.text : string.Empty;
        public float Elapsed => _elapsed;
        public DamagePopupCategory Category => _style.Category;
        public int Amount => _amount;
        public bool IsMergeable => _mergeable;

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
            => ElementalColorPalette.ForPopupKind(kind);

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

        /// <summary>Tipo de dano -> categoria de cor do número flutuante (Cura/Suporte não são dano).</summary>
        public static DamagePopupKind ResolveKindFromDamageType(SkillDamageType type)
        {
            switch (type)
            {
                case SkillDamageType.Magical: return DamagePopupKind.TypeMagical;
                case SkillDamageType.Mixed: return DamagePopupKind.TypeMixed;
                case SkillDamageType.Heal: return DamagePopupKind.Heal;
                default: return DamagePopupKind.TypePhysical;
            }
        }

        /// <summary>
        /// Número de dano de um golpe do herói/parceiro/monstro: cor pelo TIPO de dano (Físico/Mágico/Misto).
        /// Skill da árvore usa o tipo catalogado; golpe sem skill é Físico (elemento Físico) ou Mágico.
        /// </summary>
        public static DamagePopupKind ResolveKindFromHit(string skillId, ElementType element, bool forceMagicStat = false)
            => ResolveKindFromDamageType(SkillDamageTypeRules.ResolveForHit(skillId, element, forceMagicStat));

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

        /// <summary>Rótulos de status (ex.: QUEIMADURA!) seguem a cor do elemento do efeito.</summary>
        public static DamagePopupKind ResolveKindFromStatus(StatusEffectType status)
        {
            switch (status)
            {
                case StatusEffectType.Burn: return DamagePopupKind.Fire;
                case StatusEffectType.Poison: return DamagePopupKind.Poison;
                case StatusEffectType.Regen: return DamagePopupKind.Heal;
                default: return DamagePopupKind.Status;
            }
        }

        public const float TickMergeWindowSeconds = 0.42f;
        public const float TickMergeRadius = 1.4f;
        public const int TinyTickMergeMaxAmount = 12;

        private static readonly System.Collections.Generic.List<FloatingDamageNumberSystem> LivePopups =
            new System.Collections.Generic.List<FloatingDamageNumberSystem>(32);

        public static FloatingDamageNumberSystem Spawn(
            Vector3 worldPos,
            int amount,
            DamagePopupKind kind,
            bool isCritical = false,
            bool isHeadshot = false,
            string customLabel = null,
            bool mergeTicks = false)
        {
            if (mergeTicks && string.IsNullOrEmpty(customLabel) && !isCritical && !isHeadshot)
            {
                var stacked = TryMergeIntoLive(worldPos, amount, kind);
                if (stacked != null) return stacked;
            }

            var go = new GameObject($"FloatingDamage_{kind}_{(string.IsNullOrEmpty(customLabel) ? amount.ToString() : customLabel)}");
            var popup = go.AddComponent<FloatingDamageNumberSystem>();
            popup.Initialize(worldPos, amount, kind, isCritical, isHeadshot, customLabel, mergeTicks);
            return popup;
        }

        /// <summary>Funde ticks rápidos do mesmo tipo no mesmo alvo (ex.: vários '1' de queimadura/rajada).</summary>
        public static bool ShouldMergeTinyTick(int amount, bool isCritical, bool isHeadshot, string customLabel)
        {
            if (isCritical || isHeadshot || !string.IsNullOrEmpty(customLabel)) return false;
            return amount > 0 && amount <= TinyTickMergeMaxAmount;
        }

        private static FloatingDamageNumberSystem TryMergeIntoLive(Vector3 worldPos, int amount, DamagePopupKind kind)
        {
            PruneLivePopups();
            for (int i = 0; i < LivePopups.Count; i++)
            {
                var p = LivePopups[i];
                if (p == null || !p._mergeable || p._kind != kind) continue;
                if (p._style.Category == DamagePopupCategory.Critical) continue;
                if (p._elapsed > TickMergeWindowSeconds) continue;
                if ((p._mergeAnchor - worldPos).sqrMagnitude > TickMergeRadius * TickMergeRadius) continue;
                p.AddStackedAmount(amount);
                return p;
            }
            return null;
        }

        private static void PruneLivePopups()
        {
            for (int i = LivePopups.Count - 1; i >= 0; i--)
            {
                if (LivePopups[i] == null) LivePopups.RemoveAt(i);
            }
        }

        public static FloatingDamageNumberSystem SpawnFromCombatEvent(Vector3 worldPos, CombatDamagePopupEvent ev)
        {
            if (ev == null) return null;
            var kind = ResolveKindFromElement(ev.Element, ev.IsHeal, ev.IsPoison, ev.IsDodge, ev.IsBlock);
            if (!ev.IsHeal && !ev.IsDodge && !ev.IsBlock && !ev.IsPoison && !string.IsNullOrEmpty(ev.SkillId))
                kind = ResolveKindFromSkillAndElement(ev.SkillId, ev.Element, false);
            if (!ev.IsHeal && !ev.IsDodge && !ev.IsBlock && !ev.IsPoison && string.IsNullOrEmpty(ev.CustomLabel) && ev.Amount > 0)
                kind = ResolveKindFromHit(ev.SkillId, ev.Element);
            bool merge = ShouldMergeTinyTick(ev.Amount, ev.IsCritical, ev.IsHeadshot, ev.CustomLabel)
                         && (ev.IsPoison || kind == DamagePopupKind.Fire || kind == DamagePopupKind.Ice
                             || kind == DamagePopupKind.Lightning || kind == DamagePopupKind.Poison
                             || kind == DamagePopupKind.Cosmic);
            return Spawn(worldPos, ev.Amount, kind, ev.IsCritical, ev.IsHeadshot, ev.CustomLabel, merge);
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
            string customLabel,
            bool mergeTicks)
        {
            _kind = kind;
            _amount = amount;
            _mergeable = mergeTicks && string.IsNullOrEmpty(customLabel) && !isCritical && !isHeadshot;
            _mergeAnchor = worldPos;
            _isCritical = isCritical;
            _isHeadshot = isHeadshot;
            _customLabel = customLabel;
            _style = DamagePopupStyleCatalog.Resolve(kind, isCritical, isHeadshot, PerformanceProfile.IsLowSpec);
            _mainColor = DamagePopupStyleCatalog.ApplyTint(ResolveColor(kind), _style);
            if (_mergeable) _baseScaleBias = 0.88f;
            LivePopups.Add(this);

            if (CriticalHitImpactBannerRules.ShouldTriggerForHit(
                isCritical,
                isHeadshot,
                amount,
                isNonDamageCategory: _style.Category != DamagePopupCategory.Critical,
                hasCustomLabel: !string.IsNullOrEmpty(customLabel)))
            {
                PlanetDiscover.Presentation.UI.CriticalHitImpactBannerOverlay.TriggerCritical(isHeadshot);
            }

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
            _baseScale = _style.Scale * (_baseScaleBias > 0f ? _baseScaleBias : 1f);

            string display = FormatAmountText(amount, kind, isCritical, isHeadshot, customLabel);

            // Cria texto principal em alta definição + contorno preto nítido em 8 direções (igual à referência!)
            _mainText = CreateTextLayer("Main", display, _mainColor, Vector3.zero, sortingOrder: 320);

            // Modo leve: só as 4 camadas cardeais (as 4 primeiras do array)
            int layers = Mathf.Clamp(_style.OutlineLayers, 0, OutlineOffsets.Length);
            _outlineTexts = new TextMesh[layers];
            Color outlineCol = new Color(0.03f, 0.03f, 0.05f, 0.96f);
            // Crítico: contorno com um brilho do matiz do tipo (tamanho/tremor já distinguem o crítico).
            if (_style.Category == DamagePopupCategory.Critical)
                outlineCol = new Color(0.03f + _mainColor.r * 0.22f, 0.03f + _mainColor.g * 0.22f, 0.05f + _mainColor.b * 0.22f, 0.96f);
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
            var cosmicFont = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont;
            if (cosmicFont != null)
                tm.font = cosmicFont;
            tm.text = text;
            tm.fontSize = 68;
            tm.characterSize = 0.054f;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.richText = false;

            var mr = child.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (cosmicFont != null && cosmicFont.material != null)
                    mr.sharedMaterial = cosmicFont.material;
                mr.sortingOrder = sortingOrder;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return tm;
        }

        private void AddStackedAmount(int amount)
        {
            if (amount <= 0) return;
            _amount += amount;
            _elapsed = Mathf.Min(_elapsed, 0.10f);
            _baseScaleBias = Mathf.Min(1.0f, 0.88f + _amount * 0.012f);
            _baseScale = _style.Scale * _baseScaleBias;
            ApplyDisplayText(FormatAmountText(_amount, _kind, _isCritical, _isHeadshot, _customLabel));
        }

        private static string FormatAmountText(int amount, DamagePopupKind kind, bool isCritical, bool isHeadshot, string customLabel)
        {
            if (!string.IsNullOrEmpty(customLabel)) return customLabel;
            if (kind == DamagePopupKind.Dodge) return "ESQUIVA";
            if (kind == DamagePopupKind.Block) return amount > 0 ? $"BLOCK {amount}" : "BLOCK";
            if (kind == DamagePopupKind.Heal || kind == DamagePopupKind.Mana) return $"+{Mathf.Abs(amount)}";
            string num = Mathf.Max(0, amount).ToString();
            if (isHeadshot) return $"{num}!!";
            if (isCritical) return $"{num}!";
            return num;
        }

        private void ApplyDisplayText(string display)
        {
            if (_mainText != null) _mainText.text = display;
            if (_outlineTexts == null) return;
            for (int i = 0; i < _outlineTexts.Length; i++)
            {
                if (_outlineTexts[i] != null) _outlineTexts[i].text = display;
            }
        }

        private void OnDestroy()
        {
            LivePopups.Remove(this);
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
            float alpha = (t < 0.65f ? 1f : Mathf.Clamp01(1f - (t - 0.65f) / 0.35f)) * PlanetDiscover.Presentation.UI.HudUiKit.CombatUiAlpha;
            if (_mainText != null)
            {
                Color c = _mainColor;
                c.a = alpha;
                _mainText.color = c;
            }
            if (_outlineTexts != null)
            {
                Color oc = _style.Category == DamagePopupCategory.Critical
                    ? new Color(0.03f + _mainColor.r * 0.22f, 0.03f + _mainColor.g * 0.22f, 0.05f + _mainColor.b * 0.22f, alpha * 0.96f)
                    : new Color(0.03f, 0.03f, 0.05f, alpha * 0.96f);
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
