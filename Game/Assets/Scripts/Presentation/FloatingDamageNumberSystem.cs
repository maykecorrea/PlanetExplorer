using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;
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
        TypeMixed = 18,
        /// <summary>Dano recebido pelo jogador/aliados de monstros, inimigos, DoT ou perigos (vermelho vívido).</summary>
        IncomingEnemyDamage = 19,
        /// <summary>Dano crítico recebido pelo jogador/aliados de monstros ou inimigos (carmesim intenso).</summary>
        IncomingEnemyCrit = 20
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
        private RelativeArc? _attackArc;
        private PositionalHitTier _positionalTier;
        private Transform _posTagRoot;
        private TextMesh _posTagMain;
        private TextMesh[] _posTagGlows;
        private TextMesh[] _posTagOutlines;
        private Color _posTagColor = Color.white;
        private Color _posTagGlowColor = Color.white;
        private Color _posTagOutlineColor = new Color(0.04f, 0.03f, 0.06f, 0.96f);
        private float _posTagGlowBaseAlpha;

        private static Font _cachedCjkTagFont;
        private static Font _cachedArabicTagFont;

        public DamagePopupKind Kind => _kind;
        public Color MainColor => _mainColor;
        public string DisplayedText => _mainText != null ? _mainText.text : string.Empty;
        public float Elapsed => _elapsed;
        public DamagePopupCategory Category => _style.Category;
        public int Amount => _amount;
        public bool IsMergeable => _mergeable;
        public RelativeArc? AttackArc => _attackArc;
        public PositionalHitTier PositionalTier => _positionalTier;
        public string PositionalTagText => _posTagMain != null ? _posTagMain.text : string.Empty;
        public bool HasPositionalTag => _posTagMain != null && !string.IsNullOrEmpty(_posTagMain.text);
        public Color PositionalTagColor => _posTagColor;
        public Color PositionalTagGlowColor => _posTagGlowColor;
        public float PositionalTagLocalY => _posTagRoot != null ? _posTagRoot.localPosition.y : 0f;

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

        private static readonly Vector2[] PositionalGlowOffsets =
        {
            new Vector2(-0.026f,  0.012f),
            new Vector2( 0.026f,  0.012f),
            new Vector2(-0.026f, -0.012f),
            new Vector2( 0.026f, -0.012f)
        };

        private static readonly Vector2[] PositionalOutlineOffsets =
        {
            new Vector2(-0.016f,  0.000f),
            new Vector2( 0.016f,  0.000f),
            new Vector2( 0.000f, -0.016f),
            new Vector2( 0.000f,  0.016f)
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

        /// <summary>Dano recebido pelo jogador/aliados (ataque, magia, DoT ou perigo): sempre vermelho (normal ou crítico).</summary>
        public static DamagePopupKind ResolveIncomingDamageKind(bool isCritical = false, bool isHeadshot = false)
            => (isCritical || isHeadshot) ? DamagePopupKind.IncomingEnemyCrit : DamagePopupKind.IncomingEnemyDamage;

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
        public const int MaxLivePopups = 48;
        public const float FeetVerticalOffsetMeters = 1.48f;
        private const float NearbyScatterWindowSeconds = 0.35f;
        private const float NearbyScatterRadiusSqr = 2.25f;

        private static readonly float[] FanOffsetsX =
        {
            0.00f, 0.34f, -0.34f, 0.62f, -0.62f, 0.20f, -0.20f, 0.84f, -0.84f
        };

        private static readonly System.Collections.Generic.List<FloatingDamageNumberSystem> LivePopups =
            new System.Collections.Generic.List<FloatingDamageNumberSystem>(MaxLivePopups);

        public static FloatingDamageNumberSystem Spawn(
            Vector3 worldPos,
            int amount,
            DamagePopupKind kind,
            bool isCritical = false,
            bool isHeadshot = false,
            string customLabel = null,
            bool mergeTicks = false,
            RelativeArc? attackArc = null)
        {
            return SpawnInternal(worldPos, amount, kind, isCritical, isHeadshot, customLabel, mergeTicks, attackArc, anchorIsFeet: true);
        }

        /// <summary>
        /// Variante explícita para chamadores que já informam a altura da cabeça/tronco (<paramref name="anchorIsFeet"/> = false),
        /// evitando somar novamente <see cref="FeetVerticalOffsetMeters"/> sem alterar o comportamento padrão de <see cref="Spawn"/>.
        /// </summary>
        public static FloatingDamageNumberSystem SpawnAtWorldAnchor(
            Vector3 worldPos,
            int amount,
            DamagePopupKind kind,
            bool isCritical = false,
            bool isHeadshot = false,
            string customLabel = null,
            bool mergeTicks = false,
            RelativeArc? attackArc = null,
            bool anchorIsFeet = false)
        {
            return SpawnInternal(worldPos, amount, kind, isCritical, isHeadshot, customLabel, mergeTicks, attackArc, anchorIsFeet);
        }

        private static FloatingDamageNumberSystem SpawnInternal(
            Vector3 worldPos,
            int amount,
            DamagePopupKind kind,
            bool isCritical,
            bool isHeadshot,
            string customLabel,
            bool mergeTicks,
            RelativeArc? attackArc,
            bool anchorIsFeet)
        {
            if (mergeTicks && string.IsNullOrEmpty(customLabel) && !isCritical && !isHeadshot && !attackArc.HasValue)
            {
                var stacked = TryMergeIntoLive(worldPos, amount, kind);
                if (stacked != null) return stacked;
            }

            EnforceLivePopupCap(MaxLivePopups);

            var go = new GameObject($"FloatingDamage_{kind}_{(string.IsNullOrEmpty(customLabel) ? amount.ToString() : customLabel)}");
            var popup = go.AddComponent<FloatingDamageNumberSystem>();
            popup.Initialize(worldPos, amount, kind, isCritical, isHeadshot, customLabel, mergeTicks, attackArc, anchorIsFeet);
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

        private static void EnforceLivePopupCap(int maxAllowed)
        {
            PruneLivePopups();
            int softThreshold = (maxAllowed * 3) / 4;
            if (LivePopups.Count >= softThreshold)
            {
                int excess = LivePopups.Count - softThreshold + 1;
                for (int i = 0; i < LivePopups.Count && i < excess; i++)
                {
                    var p = LivePopups[i];
                    if (p == null || p._style.Category == DamagePopupCategory.Critical) continue;
                    // Acelera suavemente apenas popups já visíveis há algum tempo (evita apagar o início de um AoE simultâneo)
                    float fadeStart = p._duration * 0.65f;
                    if (p._elapsed >= 0.18f && p._elapsed < fadeStart)
                        p._elapsed = fadeStart;
                }
            }

            while (LivePopups.Count >= maxAllowed)
            {
                int victimIdx = -1;
                float bestScore = float.MinValue;
                for (int i = 0; i < LivePopups.Count; i++)
                {
                    var p = LivePopups[i];
                    if (p == null) { victimIdx = i; break; }
                    float progress = p._duration > 0.01f ? (p._elapsed / p._duration) : 1f;
                    float score = progress - (p._style.Category == DamagePopupCategory.Critical ? 0.35f : 0f);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        victimIdx = i;
                    }
                }
                if (victimIdx < 0) break;
                var victim = LivePopups[victimIdx];
                LivePopups.RemoveAt(victimIdx);
                if (victim != null)
                {
                    if (Application.isPlaying) Destroy(victim.gameObject);
                    else DestroyImmediate(victim.gameObject);
                }
            }
        }

        private static void PruneLivePopups()
        {
            for (int i = LivePopups.Count - 1; i >= 0; i--)
            {
                if (LivePopups[i] == null) LivePopups.RemoveAt(i);
            }
        }

        public static FloatingDamageNumberSystem SpawnFromCombatEvent(Vector3 worldPos, CombatDamagePopupEvent ev, bool targetIsPlayerTeam = false)
        {
            if (ev == null) return null;
            bool isIncomingToPlayer = targetIsPlayerTeam || ev.TargetIsPlayerTeam;
            bool isDamageHit = !ev.IsHeal && !ev.IsDodge && !ev.IsBlock && string.IsNullOrEmpty(ev.CustomLabel) && ev.Amount > 0;
            DamagePopupKind kind;
            if (isIncomingToPlayer && isDamageHit)
            {
                kind = ResolveIncomingDamageKind(ev.IsCritical, ev.IsHeadshot);
            }
            else
            {
                kind = ResolveKindFromElement(ev.Element, ev.IsHeal, ev.IsPoison, ev.IsDodge, ev.IsBlock);
                if (!ev.IsHeal && !ev.IsDodge && !ev.IsBlock && !ev.IsPoison)
                {
                    if (!string.IsNullOrEmpty(ev.SkillId))
                        kind = ResolveKindFromSkillAndElement(ev.SkillId, ev.Element, false);

                    bool hasExplicitElement = ev.Element != ElementType.Physical || kind != DamagePopupKind.Physical;
                    if (isDamageHit && !hasExplicitElement)
                        kind = ResolveKindFromHit(ev.SkillId, ev.Element);
                }
            }
            bool merge = ShouldMergeTinyTick(ev.Amount, ev.IsCritical, ev.IsHeadshot, ev.CustomLabel)
                         && (ev.IsPoison || ev.Element == ElementType.Fire || ev.Element == ElementType.Ice
                             || ev.Element == ElementType.Lightning || ev.Element == ElementType.Cosmic
                             || kind == DamagePopupKind.Fire || kind == DamagePopupKind.Ice
                             || kind == DamagePopupKind.Lightning || kind == DamagePopupKind.Poison
                             || kind == DamagePopupKind.Cosmic);
            return Spawn(worldPos, ev.Amount, kind, ev.IsCritical, ev.IsHeadshot, ev.CustomLabel, merge, ev.AttackArc);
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
            bool mergeTicks,
            RelativeArc? attackArc = null,
            bool anchorIsFeet = true)
        {
            if (kind == DamagePopupKind.IncomingEnemyDamage && (isCritical || isHeadshot))
                kind = DamagePopupKind.IncomingEnemyCrit;
            _kind = kind;
            _amount = amount;
            _attackArc = attackArc;
            _mergeable = mergeTicks && string.IsNullOrEmpty(customLabel) && !isCritical && !isHeadshot && !attackArc.HasValue;
            _mergeAnchor = worldPos;
            _isCritical = isCritical;
            _isHeadshot = isHeadshot;
            _customLabel = customLabel;
            _style = DamagePopupStyleCatalog.Resolve(kind, isCritical, isHeadshot, PerformanceProfile.IsLowSpec);
            _mainColor = DamagePopupStyleCatalog.ApplyTint(ResolveColor(kind), _style);
            if (_mergeable) _baseScaleBias = 0.88f;

            // Conta popups recentes no mesmo alvo para abrir em leque esquerda/direita/arco sem empilhar
            int nearbyCount = 0;
            for (int i = 0; i < LivePopups.Count; i++)
            {
                var p = LivePopups[i];
                if (p == null) continue;
                if (p._elapsed > NearbyScatterWindowSeconds) continue;
                if ((p._mergeAnchor - worldPos).sqrMagnitude <= NearbyScatterRadiusSqr)
                    nearbyCount++;
            }
            LivePopups.Add(this);

            if (kind != DamagePopupKind.IncomingEnemyCrit
                && kind != DamagePopupKind.IncomingEnemyDamage
                && CriticalHitImpactBannerRules.ShouldTriggerForHit(
                    isCritical,
                    isHeadshot,
                    amount,
                    isNonDamageCategory: _style.Category != DamagePopupCategory.Critical,
                    hasCustomLabel: !string.IsNullOrEmpty(customLabel)))
            {
                PlanetDiscover.Presentation.UI.CriticalHitImpactBannerOverlay.TriggerCritical(isHeadshot, attackArc: attackArc);
            }

            // Dispersão em leque alternado alinhada à câmera para múltiplos hits simultâneos nunca ficarem empilhados
            int slot = nearbyCount > 0 ? nearbyCount : (_scatterCounter++ & 0x7FFFFFFF);
            int fanIdx = slot % FanOffsetsX.Length;
            float fanX = FanOffsetsX[fanIdx];
            int ring = (slot / FanOffsetsX.Length) % 3;
            float arcY = 0.22f * (1f - Mathf.Clamp01(Mathf.Abs(fanX) / 0.90f)) + ring * 0.12f;
            float spreadZ = (ring - 1) * 0.12f;

            Vector3 rightAxis = Vector3.right;
            Vector3 forwardAxis = Vector3.forward;
            var cam = ResolveActiveCamera();
            if (cam != null)
            {
                Vector3 cr = cam.transform.right;
                cr.y = 0f;
                if (cr.sqrMagnitude >= 0.001f) rightAxis = cr.normalized;
                Vector3 cf = cam.transform.forward;
                cf.y = 0f;
                if (cf.sqrMagnitude >= 0.001f) forwardAxis = cf.normalized;
            }

            float baseY = (anchorIsFeet ? FeetVerticalOffsetMeters : 0f) + arcY;
            _startWorldPos = worldPos + rightAxis * fanX + Vector3.up * baseY + forwardAxis * spreadZ;
            transform.position = _startWorldPos;
            _basePos = _startWorldPos;

            // Movimento/escala por tipo (normal, crítico, cura, status, defensivo) — ver DamagePopupStyleCatalog
            float sideDrift;
            if (fanX > 0.05f) sideDrift = Mathf.Clamp(fanX * 0.92f, 0.20f, 0.68f);
            else if (fanX < -0.05f) sideDrift = Mathf.Clamp(fanX * 0.92f, -0.68f, -0.20f);
            else sideDrift = (slot % 2 == 0 ? 1f : -1f) * 0.16f;
            _velocity = rightAxis * sideDrift + Vector3.up * _style.RiseSpeed;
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

            bool isNonDamageCategory = _style.Category == DamagePopupCategory.Heal
                                       || _style.Category == DamagePopupCategory.Status
                                       || _style.Category == DamagePopupCategory.Defensive;
            if (attackArc.HasValue && PositionalAttackTagRules.ShouldAttachPositionalTag(amount, isNonDamageCategory, !string.IsNullOrEmpty(customLabel)))
            {
                var lang = GameSettingsManager.CurrentLanguage;
                var tagSpec = PositionalAttackTagRules.ResolveTag(attackArc.Value, isCritical, isHeadshot, lang);
                if (tagSpec.HasTag)
                {
                    _positionalTier = tagSpec.Tier;
                    _baseScale *= tagSpec.PopupScaleBoost;
                    BuildPositionalTagLayers(tagSpec, lang);
                }
            }

            FaceActiveCamera();
            transform.localScale = Vector3.one * (_baseScale * 0.55f);
        }

        private void BuildPositionalTagLayers(PositionalHitTagSpec spec, GameLanguage language)
        {
            var rootGo = new GameObject("PositionalTag");
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.localPosition = new Vector3(0f, spec.VerticalOffset, -0.006f);
            rootGo.transform.localRotation = Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;
            _posTagRoot = rootGo.transform;

            _posTagColor = new Color(spec.TextR, spec.TextG, spec.TextB, 1f);
            _posTagGlowColor = new Color(spec.GlowR, spec.GlowG, spec.GlowB, spec.GlowAlpha);
            _posTagGlowBaseAlpha = spec.GlowAlpha;
            _posTagOutlineColor = new Color(spec.OutlineR, spec.OutlineG, spec.OutlineB, 0.96f);

            Font tagFont = ResolvePositionalTagFont(language);
            FontStyle fontStyle = spec.Italic ? FontStyle.BoldAndItalic : FontStyle.Bold;
            float charSize = 0.054f * spec.RelativeScale;

            _posTagMain = CreateChildTextLayer(
                _posTagRoot, "PositionalTagMain", spec.Text, _posTagColor,
                Vector3.zero, sortingOrder: 323, tagFont, 64, charSize, fontStyle);

            // Halo luminoso incandescente (4 pontos nos modos normal/alto, 2 pontos no modo leve)
            int glowCount = PerformanceProfile.IsLowSpec ? 2 : PositionalGlowOffsets.Length;
            float glowSpread = spec.IsCritical ? 1.0f : 0.68f;
            _posTagGlows = new TextMesh[glowCount];
            for (int i = 0; i < glowCount; i++)
            {
                Vector3 gOff = new Vector3(
                    PositionalGlowOffsets[i].x * glowSpread,
                    PositionalGlowOffsets[i].y * glowSpread,
                    0.006f);
                _posTagGlows[i] = CreateChildTextLayer(
                    _posTagRoot, $"PositionalTagGlow_{i}", spec.Text, _posTagGlowColor,
                    gOff, sortingOrder: 322, tagFont, 64, charSize, fontStyle);
            }

            // Contorno escuro fino de contraste atrás do halo para leitura nítida sobre céu, neve ou lava
            int outlineCount = PerformanceProfile.IsLowSpec ? 2 : PositionalOutlineOffsets.Length;
            _posTagOutlines = new TextMesh[outlineCount];
            for (int i = 0; i < outlineCount; i++)
            {
                Vector3 oOff = new Vector3(
                    PositionalOutlineOffsets[i].x,
                    PositionalOutlineOffsets[i].y,
                    0.014f);
                _posTagOutlines[i] = CreateChildTextLayer(
                    _posTagRoot, $"PositionalTagOutline_{i}", spec.Text, _posTagOutlineColor,
                    oOff, sortingOrder: 321, tagFont, 64, charSize, fontStyle);
            }
        }

        private static Font ResolvePositionalTagFont(GameLanguage lang)
        {
            if (lang == GameLanguage.CH)
            {
                if (_cachedCjkTagFont == null)
                    _cachedCjkTagFont = TryCreateDynamicOsFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "SimHei", "WenQuanYi Zen Hei", "Segoe UI", "Arial" });
                return _cachedCjkTagFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (lang == GameLanguage.AR)
            {
                if (_cachedArabicTagFont == null)
                    _cachedArabicTagFont = TryCreateDynamicOsFont(new[] { "Segoe UI", "Tahoma", "Arial", "Noto Sans Arabic", "DejaVu Sans" });
                return _cachedArabicTagFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont
                   ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Font TryCreateDynamicOsFont(string[] candidates)
        {
            try
            {
                return Font.CreateDynamicFontFromOSFont(candidates, 48);
            }
            catch
            {
                return null;
            }
        }

        private TextMesh CreateTextLayer(string layerName, string text, Color color, Vector3 localOffset, int sortingOrder)
        {
            var cosmicFont = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont;
            return CreateChildTextLayer(transform, layerName, text, color, localOffset, sortingOrder, cosmicFont, 68, 0.054f, FontStyle.Bold);
        }

        private static TextMesh CreateChildTextLayer(
            Transform parent,
            string layerName,
            string text,
            Color color,
            Vector3 localOffset,
            int sortingOrder,
            Font font,
            int fontSize,
            float characterSize,
            FontStyle fontStyle)
        {
            var child = new GameObject(layerName);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localOffset;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;

            var tm = child.AddComponent<TextMesh>();
            if (font != null)
                tm.font = font;
            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = characterSize;
            tm.fontStyle = fontStyle;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.richText = false;

            var mr = child.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (font != null && font.material != null)
                    mr.sharedMaterial = font.material;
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
            var lang = GameSettingsManager.CurrentLanguage;
            if (kind == DamagePopupKind.Dodge) return LocalizationCatalog.T("ESQUIVA", "DODGE", lang);
            if (kind == DamagePopupKind.Block)
            {
                string blockLabel = LocalizationCatalog.T("BLOQUEIO", "BLOCK", lang);
                return amount > 0 ? $"{blockLabel} {amount}" : blockLabel;
            }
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

            if (_posTagRoot != null)
            {
                // Slash-in cinético para tags de crítico posicional (BACK / FLANK / FRONT CRITICAL)
                if (_isCritical || _isHeadshot)
                {
                    float punchP = Mathf.Clamp01(_elapsed / 0.14f);
                    float easeOut = 1f - (1f - punchP) * (1f - punchP);
                    float sx = Mathf.Lerp(1.24f, 1.0f, easeOut);
                    float sy = Mathf.Lerp(0.86f, 1.0f, easeOut);
                    _posTagRoot.localScale = new Vector3(sx, sy, 1f);
                }

                if (_posTagMain != null)
                {
                    Color pc = _posTagColor;
                    pc.a = alpha;
                    _posTagMain.color = pc;
                }
                if (_posTagGlows != null)
                {
                    float glowPulse = (_isCritical || _isHeadshot)
                        ? (0.88f + 0.12f * Mathf.Sin(_elapsed * 22f))
                        : 1f;
                    Color gc = _posTagGlowColor;
                    gc.a = Mathf.Clamp01(alpha * _posTagGlowBaseAlpha * glowPulse);
                    for (int i = 0; i < _posTagGlows.Length; i++)
                    {
                        if (_posTagGlows[i] != null)
                            _posTagGlows[i].color = gc;
                    }
                }
                if (_posTagOutlines != null)
                {
                    Color poc = _posTagOutlineColor;
                    poc.a = alpha * 0.96f;
                    for (int i = 0; i < _posTagOutlines.Length; i++)
                    {
                        if (_posTagOutlines[i] != null)
                            _posTagOutlines[i].color = poc;
                    }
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
            StepSimulation(Mathf.Min(0.05f, Time.unscaledDeltaTime));
        }

        private static Camera ResolveActiveCamera()
        {
            var main = Camera.main;
            if (main != null && main.isActiveAndEnabled) return main;
            var all = Camera.allCameras;
            Camera fallback = null;
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i];
                if (c == null || !c.isActiveAndEnabled) continue;
                if (c.cameraType == CameraType.Game) return c;
                if (fallback == null) fallback = c;
            }
            return fallback;
        }

        private void FaceActiveCamera()
        {
            var cam = ResolveActiveCamera();
            if (cam != null)
                transform.rotation = cam.transform.rotation;
        }
    }
}
