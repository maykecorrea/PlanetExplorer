using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Ponte com o COMBATE UNIVERSAL do projeto (mesmo padrão da Fase 1 / Khar-Dûn):
    ///  • herói = CombatUnitState da sessão (PlayerSquad[0]) ou CreateBalancedHeroForLevel + KharDunWorldCombatController.ApplyCurveTo;
    ///  • dano = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage (VaelMoraCombatRules.HeroHit/MobHit), crítico 8%;
    ///  • Espaço / Clique Esquerdo / Gamepad = combo da arma (KharDunWorldCombatController.ResolveComboClip + TriggerWeaponComboAttack);
    ///    G (WeaponCombo) = golpe pesado; 1–8 / Clique no HUD / Clique Direito curto (Slot 2) = barra completa de 8 skills da classe
    ///    com recargas reais na Session/HUD (CompactSceneVitalsAndClassBarHud), VFX 3D (AetherMagicArtEffect3DController) e números flutuantes.
    /// Regras de água mantidas: pesado (G ou skill com potência ≥ 1,5) quebra parede/postura e dá recuo aquático.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public const int SkillSlotsUsed = ClassSkillBarAndCooldownSystem.MaxBarSlots;
        private CombatUnitState _heroUnit;
        private readonly Dictionary<VaelMoraMobKind, CombatUnitState> _mobUnits = new Dictionary<VaelMoraMobKind, CombatUnitState>();
        private List<ClassSkillBarSlotData> _skillSlots;
        private readonly float[] _skillCd = new float[SkillSlotsUsed];
        private float _curPower = 1f, _curReachBonus, _curHalfAngle = 70f, _mpRegenAcc;
        private int _comboStep;
        private float _skillImpactOverride = -1f;
        private float _comboWindowT;
        private System.Func<int, bool> _vmHotbarCaster;
        private bool _lastHitWasCrit;
        public string LastCastSkillId { get; private set; } = "";
        public int LastHitDamage { get; private set; }

        public CombatUnitState HeroUnit => _heroUnit;
        public float HeroMaxHp => _heroUnit != null ? _heroUnit.MaxHp : 1000f;
        public int HeroLevel => _heroUnit != null ? _heroUnit.Level : VaelMoraCombatRules.DefaultHeroLevel;
        public IReadOnlyList<ClassSkillBarSlotData> SkillSlots => GetLiveSkillSlots();
        public float SkillCooldownRemaining(int i)
        {
            if (i < 0 || i >= SkillSlotsUsed) return 0f;
            var slots = GetLiveSkillSlots();
            if (_heroUnit != null && slots != null && i < slots.Count && slots[i] != null && !string.IsNullOrEmpty(slots[i].SkillId))
                return Mathf.Max(0f, _heroUnit.GetSkillCooldown(slots[i].SkillId));
            return Mathf.Max(0f, _skillCd[i]);
        }

        private List<ClassSkillBarSlotData> GetLiveSkillSlots()
        {
            if (Session != null && _heroUnit != null)
            {
                _skillSlots = Session.GetActiveHeroSkillBarSlots(_heroUnit);
                return _skillSlots;
            }
            if (_skillSlots == null && _heroUnit != null)
                _skillSlots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(_heroUnit, null, null, null);
            return _skillSlots;
        }

        private void InitCombatBridge()
        {
            var squad = Session != null ? Session.PlayerSquad : null;
            _heroUnit = squad != null && squad.Count > 0 ? squad[0] : null;
            if (_heroUnit == null)
            {
                _heroUnit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(VaelMoraCombatRules.DefaultHeroLevel);
                KharDunWorldCombatController.ApplyCurveTo(_heroUnit);
            }
            _heroUnit.CurrentHp = _heroUnit.MaxHp; _heroUnit.CurrentMp = _heroUnit.MaxMp;
            _heroHp = HeroMaxHp;
            _skillSlots = GetLiveSkillSlots();
            RegisterHotbarCaster();
        }

        private void RegisterHotbarCaster()
        {
            _vmHotbarCaster ??= TryCastHotbarSlotFromHud;
            SkillHotbarInput.Register(_vmHotbarCaster);
        }

        private void UnregisterHotbarCaster()
        {
            if (_vmHotbarCaster != null)
                SkillHotbarInput.Unregister(_vmHotbarCaster);
        }

        private bool TryCastHotbarSlotFromHud(int slotIndex)
        {
            if (!Initialized || _treeChoiceOpen || Mode == VmMode.Dead || Mode == VmMode.Dialogue || Mode == VmMode.Tribunal || Mode == VmMode.DiveTransition || BossVideoBlocking)
                return false;
            if (UIInputBlocker.AreGameplayKeysBlocked || IsVaelMoraMenuOpen)
                return false;
            if (_atkCd > 0f)
                return false;
            return BeginSkill(slotIndex);
        }

        private void TickHeroUnitSkillCooldowns(float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < SkillSlotsUsed; i++)
                if (_skillCd[i] > 0f) _skillCd[i] = Mathf.Max(0f, _skillCd[i] - dt);

            if (Session != null && Session.PlayerSquad != null)
            {
                for (int uIdx = 0; uIdx < Session.PlayerSquad.Count; uIdx++)
                {
                    var u = Session.PlayerSquad[uIdx];
                    if (u == null || u.SkillCooldowns == null) continue;
                    for (int i = u.SkillCooldowns.Count - 1; i >= 0; i--)
                    {
                        u.SkillCooldowns[i].RemainingSeconds -= dt;
                        if (u.SkillCooldowns[i].RemainingSeconds <= 0f)
                            u.SkillCooldowns.RemoveAt(i);
                    }
                }
            }
            else if (_heroUnit != null && _heroUnit.SkillCooldowns != null)
            {
                for (int i = _heroUnit.SkillCooldowns.Count - 1; i >= 0; i--)
                {
                    _heroUnit.SkillCooldowns[i].RemainingSeconds -= dt;
                    if (_heroUnit.SkillCooldowns[i].RemainingSeconds <= 0f)
                        _heroUnit.SkillCooldowns.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Mantém o catálogo canônico (Lv.14–18) para testes e jogadores já upados, mas evita parede impossível
        /// quando o jogador chega direto da Fase 1 em nível mais baixo (ex.: Lv.6–10), escalando monstros comuns para HeroLevel +0/+2.
        /// </summary>
        public int EffectiveMobLevel(VaelMoraMobDef d)
        {
            if (d == null) return Mathf.Max(1, HeroLevel);
            int hl = HeroLevel;
            if (hl >= d.Level - 1) return d.Level;
            int offset = d.IsElite ? 2 : (d.Kind == VaelMoraMobKind.SlimeBruto || d.Kind == VaelMoraMobKind.GuardiaoCristalBosque ? 1 : 0);
            return Mathf.Clamp(hl + offset, 1, d.Level);
        }

        public CombatUnitState MobUnitFor(VaelMoraMobDef d)
        {
            int effLv = EffectiveMobLevel(d);
            if (!_mobUnits.TryGetValue(d.Kind, out var u) || u == null || u.Level != effLv)
            {
                if (effLv == d.Level)
                {
                    u = VaelMoraCombatRules.MobUnit(d);
                }
                else
                {
                    var scaledDef = new VaelMoraMobDef
                    {
                        Kind = d.Kind, NamePt = d.NamePt, NameEn = d.NameEn, BehaviorPt = d.BehaviorPt,
                        Level = effLv, MaxHp = d.MaxHp, Atk = d.Atk, Def = d.Def,
                        MoveSpeed = d.MoveSpeed, IsElite = d.IsElite, IsPriorityTarget = d.IsPriorityTarget, AssetSlotId = d.AssetSlotId
                    };
                    u = VaelMoraCombatRules.MobUnit(scaledDef);
                }
                _mobUnits[d.Kind] = u;
            }
            return u;
        }
        public int MobMaxHp(VaelMoraMobDef d)
        {
            int effLv = EffectiveMobLevel(d);
            if (effLv == d.Level) return VaelMoraCombatRules.MobMaxHp(d);
            return MobUnitFor(d).MaxHp;
        }

        private bool RollCrit() => Random.value < VaelMoraCombatRules.BaseCritChance;

        public int HeroHitOn(int targetLevel, int targetDef, float flank = 1f)
        {
            int atk = _heroUnit != null ? _heroUnit.EffectiveAtk : 116;
            _lastHitWasCrit = RollCrit();
            LastHitDamage = VaelMoraCombatRules.HeroHit(HeroLevel, atk, targetLevel, targetDef, _curPower, _lastHitWasCrit, flank);
            return LastHitDamage;
        }
        public int HeroHitOnMob(VaelMoraMobDef d) { var u = MobUnitFor(d); return HeroHitOn(u.Level, u.EffectiveDef); }

        public float MobHitOnHero(VaelMoraMobDef d, float mult = 1f)
        {
            var u = MobUnitFor(d);
            return VaelMoraCombatRules.MobHit(u.Level, u.EffectiveAtk, HeroLevel, _heroUnit != null ? _heroUnit.EffectiveDef : 74, mult);
        }

        /// <summary>Mecânica de chefe/armadilha: valor em "por mil" da vida máxima (os números antigos eram sobre 1000 HP).</summary>
        public float Hazard(float perThousand) => VaelMoraCombatRules.HazardDamage(perThousand, HeroMaxHp);

        private float CurrentReach(float baseReach) => baseReach + _curReachBonus;

        /// <summary>Lê Espaço / Clique / G / 1–8 (e clique direito curto = Skill 2) respeitando UIInputBlocker.</summary>
        private bool TryBeginHeroAttack(float dt)
        {
            _comboWindowT -= dt;
            RegenMp(dt);
            if (UIInputBlocker.AreGameplayKeysBlocked || IsVaelMoraMenuOpen) return false;
            if (_atkCd > 0f) return false;

            // Teclas 1–8 da barra universal de skills
            int pressedSlot = SkillHotbarInput.TryReadPressedSlot();
            if (pressedSlot < 0 && Mode == VmMode.Surface && CameraOrbitInput.WorldRightClickThisFrame())
                pressedSlot = 1; // clique direito curto no mundo = Skill 2 (mesmo padrão da Fase 1)
            if (pressedSlot >= 0) return BeginSkill(pressedSlot);

            if (GameInputBindings.WasPressed(GameInputAction.WeaponCombo)) return BeginBasic(true);

            bool attackPressed = GameInputBindings.WasPressed(GameInputAction.Attack)
                              || DesktopInputRouter.IsPrimaryAttackKeyOrGamepadHeld()
                              || (Mode == VmMode.Surface && UIInputBlocker.WorldLeftPressedThisFrame() && _pendingMouseAttack);
            if (attackPressed)
            {
                _pendingMouseAttack = false;
                return BeginBasic(false);
            }
            return false;
        }

        private bool _pendingMouseAttack;

        private bool BeginBasic(bool heavy)
        {
            FaceNearestCombatTargetForAttack();
            _atkHeavy = heavy;
            _curPower = heavy ? VaelMoraCombatRules.HeavyPower : 1f;
            _curReachBonus = 0f; _curHalfAngle = 75f;
            _atkCd = heavy ? HeavyCooldown : LightCooldown;
            _atkImpactT = heavy ? HeavyImpact : LightImpact;
            Vector3 tp = ResolveAttackAimPoint(2.6f);
            if (heavy) { _comboStep = 0; _heroAnim?.TriggerWeaponComboAttack(tp, 0.85f); }
            else
            {
                // mesmo encadeamento de Khar-Dûn: passo 0→1→2 (finalizador) dentro da janela de combo
                _comboStep = _comboWindowT > 0f ? (_comboStep + 1) % 3 : 0; _comboWindowT = 1.45f;
                bool finisher = _comboStep == 2;
                if (_heroAnim != null)
                {
                    string clip = KharDunWorldCombatController.ResolveComboClip(_heroAnim, _comboStep);
                    var st = _comboStep == 0 ? HeroMotionState.StrikeObject : _comboStep == 1 ? HeroMotionState.MeleeDownwardAttack : HeroMotionState.CriticalStepBackAttack;
                    var info = _heroAnim.PlayTimedAction(clip, st, finisher ? 0.26f : 0.20f, "basic_" + (_comboStep + 1), tp, HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 0.70f);
                    if (info.Valid) _atkImpactT = info.ImpactSeconds;
                }
                if (finisher) _curPower = 1.25f;
            }
            LastCastSkillId = heavy ? "heavy" : "basic_" + (_comboStep + 1);
            return true;
        }

        private bool BeginSkill(int i)
        {
            var slots = GetLiveSkillSlots();
            if (slots == null || i < 0 || i >= slots.Count) return false;
            var s = slots[i];
            if (s == null || !s.HasSkill || !s.IsUnlocked) { _hud?.Toast(Ui("vaelmora.ui.skill_locked"), 1.2f); return false; }
            float cdRem = _heroUnit != null ? _heroUnit.GetSkillCooldown(s.SkillId) : (i < _skillCd.Length ? _skillCd[i] : 0f);
            if (cdRem > 0.05f) return false;
            if (_heroUnit != null && _heroUnit.CurrentMp < s.MpCost) { _hud?.Toast(Ui("vaelmora.ui.no_mp"), 1.2f); return false; }

            FaceNearestCombatTargetForAttack();

            if (_heroUnit != null)
            {
                _heroUnit.CurrentMp = Mathf.Max(0, _heroUnit.CurrentMp - s.MpCost);
                float cd = Mathf.Max(1f, s.CooldownTotalSeconds);
                _heroUnit.SetSkillCooldown(s.SkillId, cd);
                if (i < _skillCd.Length) _skillCd[i] = cd;
            }
            else if (i < _skillCd.Length)
            {
                _skillCd[i] = Mathf.Max(1f, s.CooldownTotalSeconds);
            }

            LastCastSkillId = s.SkillId;
            Vector3 targetPos = ResolveAttackAimPoint(4.0f);
            if (_heroAnim != null)
            {
                var ch = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
                string clip = ch != null && KharDunWorldCombatController.IsUsableStrikeClip(ch.AnimationClip) ? ch.AnimationClip : (_heroAnim.ActiveProfile != null ? _heroAnim.ActiveProfile.CastDefaultClip : null);
                if (!KharDunWorldCombatController.IsUsableStrikeClip(clip)) clip = "Sword_and_Shield_Pack_sword and shield power up";
                var info = _heroAnim.PlayTimedAction(clip, HeroMotionState.MagicCast1, 0.34f, s.SkillId, targetPos, HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 1.0f);
                _skillImpactOverride = info.Valid ? info.ImpactSeconds : -1f;
            }
            else _skillImpactOverride = -1f;

            // VFX 3D universal das habilidades (mesmo pipeline de Khar-Dûn)
            if (_hero != null && Application.isPlaying)
                AetherMagicArtEffect3DController.PlaySkillEffect(s.SkillId, _hero.position + Vector3.up * 1.0f, targetPos, this);

            if (s.IsHeal || s.IsSelfOrPartyBuff)
            {
                float heal = HeroMaxHp * (s.IsHeal ? 0.22f : 0.08f) * Mathf.Max(1f, s.PowerMultiplier);
                _heroHp = Mathf.Min(HeroMaxHp, _heroHp + heal);
                if (_hero != null)
                    FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 1.5f, Mathf.RoundToInt(heal), DamagePopupKind.Heal);
                _audio?.Play(_audio.Chime, 0.6f, 1.2f);
                _atkCd = LightCooldown;
                return true;
            }
            var spec = SkillDeliveryRules.ForSlot(s);
            _curPower = Mathf.Max(0.5f, s.PowerMultiplier);
            _atkHeavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            switch (spec.Type)
            {
                case SkillDeliveryType.AreaAroundSelf: _curHalfAngle = 180f; _curReachBonus = Mathf.Clamp(spec.RadiusMeters - 2.9f, 0f, 5f); break;
                case SkillDeliveryType.Cone: _curHalfAngle = Mathf.Acos(Mathf.Clamp(spec.ConeCosHalfAngle, -1f, 1f)) * Mathf.Rad2Deg; _curReachBonus = Mathf.Clamp(spec.RangeMeters - 2.9f, 0f, 6f); break;
                case SkillDeliveryType.Single: _curHalfAngle = 75f; _curReachBonus = 0.8f; break;
                default: _curHalfAngle = 40f; _curReachBonus = Mathf.Clamp(spec.RangeMeters - 2.9f, 0f, 8f); break; // projétil/feixe/área no alvo/dash: linha à frente
            }
            _atkCd = HeavyCooldown * 0.6f;
            _atkImpactT = _skillImpactOverride > 0f ? _skillImpactOverride : HeavyImpact;
            return true;
        }

        private void RegenMp(float dt)
        {
            if (_heroUnit == null || _heroUnit.CurrentMp >= _heroUnit.MaxMp) return;
            _mpRegenAcc += _heroUnit.MaxMp * 0.025f * dt;
            int whole = (int)_mpRegenAcc;
            if (whole > 0) { _mpRegenAcc -= whole; _heroUnit.CurrentMp = Mathf.Min(_heroUnit.MaxMp, _heroUnit.CurrentMp + whole); }
        }

        // ---------------------------------------------------------------- Amuleto da Corrente Abissal (slot de Colar)
        public bool AmuletEquipped => AbyssAmuletRules.IsEquipped(_heroUnit != null ? _heroUnit.EquippedNecklaceId : null);

        /// <summary>Ao receber o amuleto do baú secreto: equipa no Colar se o slot estiver vazio (pelo EquipmentManager real).</summary>
        private void TryAutoEquipAmulet(string itemId)
        {
            if (itemId != VaelMoraIds.AmuletoCorrenteAbissalItemId || _heroUnit == null) return;
            if (!AbyssAmuletRules.ShouldAutoEquip(_heroUnit.EquippedNecklaceId)) { _hud?.Toast(Ui("vaelmora.ui.amulet_in_bag"), 3f); return; }
            bool ok = false;
            if (Session != null && Session.Inventory != null) ok = PlanetDiscover.Core.Items.EquipmentManager.EquipItem(_heroUnit, itemId, Session.Inventory, out _);
            if (!ok) PlanetDiscover.Core.Items.EquipmentManager.SetEquippedItemId(_heroUnit, PlanetDiscover.Core.Items.EquipmentSlot.Necklace, itemId);
            ApplyAmuletEffects();
            _hud?.Toast(Ui("vaelmora.ui.amulet_equipped"), 3.5f);
        }

        /// <summary>Velocidade de nado e recarga do Anel conforme o colar equipado (chamado todo frame — trocar o colar no menu vale na hora).</summary>
        private void ApplyAmuletEffects()
        {
            bool eq = AmuletEquipped;
            _swim.SpeedMultiplier = AbyssAmuletRules.SwimSpeedMultiplier(eq);
            Temple.Time.CooldownSeconds = AbyssAmuletRules.RingCooldownSeconds(TimeShiftManagerLogic.DefaultCooldown, eq);
            if (ArenaFight != null) ArenaFight.AmuletEquipped = eq;
        }
    }
}
