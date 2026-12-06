using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Ponte com o COMBATE REAL do projeto (mesmo pipeline de Khar-Dûn):
    ///  • herói = CombatUnitState da sessão (PlayerSquad[0]) ou CreateBalancedHeroForLevel + KharDunWorldCombatController.ApplyCurveTo;
    ///  • dano = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage (VaelMoraCombatRules.HeroHit/MobHit), crítico 8%;
    ///  • Espaço = combo da arma (KharDunWorldCombatController.ResolveComboClip + TriggerWeaponComboAttack);
    ///    G (WeaponCombo) = golpe pesado; 1–4 = barra de skills da classe (ClassSkillBarAndCooldownSystem: MP, recarga, potência)
    ///    com formato de acerto de SkillDeliveryRules.ForSlot e coreografia HeroAnimationController.PlaySkillChoreography.
    /// Regras de água mantidas: pesado (G ou skill com potência ≥ 1,5) quebra parede/postura e dá recuo aquático.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public const int SkillSlotsUsed = 4;
        private CombatUnitState _heroUnit;
        private readonly Dictionary<VaelMoraMobKind, CombatUnitState> _mobUnits = new Dictionary<VaelMoraMobKind, CombatUnitState>();
        private List<ClassSkillBarSlotData> _skillSlots;
        private readonly float[] _skillCd = new float[SkillSlotsUsed];
        private float _curPower = 1f, _curReachBonus, _curHalfAngle = 70f, _mpRegenAcc;
        private int _comboStep;
        private float _skillImpactOverride = -1f;
        private float _comboWindowT;
        public string LastCastSkillId { get; private set; } = "";
        public int LastHitDamage { get; private set; }

        public CombatUnitState HeroUnit => _heroUnit;
        public float HeroMaxHp => _heroUnit != null ? _heroUnit.MaxHp : 1000f;
        public int HeroLevel => _heroUnit != null ? _heroUnit.Level : VaelMoraCombatRules.DefaultHeroLevel;
        public IReadOnlyList<ClassSkillBarSlotData> SkillSlots => _skillSlots;
        public float SkillCooldownRemaining(int i) => i >= 0 && i < SkillSlotsUsed ? Mathf.Max(0f, _skillCd[i]) : 0f;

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
            _skillSlots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(_heroUnit, null, null, null);
        }

        public CombatUnitState MobUnitFor(VaelMoraMobDef d)
        {
            if (!_mobUnits.TryGetValue(d.Kind, out var u)) { u = VaelMoraCombatRules.MobUnit(d); _mobUnits[d.Kind] = u; }
            return u;
        }
        public int MobMaxHp(VaelMoraMobDef d) => VaelMoraCombatRules.MobMaxHp(d);

        private bool RollCrit() => Random.value < VaelMoraCombatRules.BaseCritChance;

        public int HeroHitOn(int targetLevel, int targetDef, float flank = 1f)
        {
            int atk = _heroUnit != null ? _heroUnit.EffectiveAtk : 116;
            LastHitDamage = VaelMoraCombatRules.HeroHit(HeroLevel, atk, targetLevel, targetDef, _curPower, RollCrit(), flank);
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

        /// <summary>Lê Espaço / G / 1–4 e inicia o golpe. Retorna true quando algo foi lançado (impacto após _atkImpactT).</summary>
        private bool TryBeginHeroAttack(float dt)
        {
            for (int i = 0; i < SkillSlotsUsed; i++) _skillCd[i] -= dt;
            _comboWindowT -= dt;
            RegenMp(dt);
            if (_atkCd > 0f) return false;
            if (GameInputBindings.WasPressed(GameInputAction.Attack)) return BeginBasic(false);
            if (GameInputBindings.WasPressed(GameInputAction.WeaponCombo)) return BeginBasic(true);
            for (int i = 0; i < SkillSlotsUsed; i++)
                if (GameInputBindings.WasPressed(SkillAction(i))) return BeginSkill(i);
            return false;
        }

        private static GameInputAction SkillAction(int i) =>
            i == 0 ? GameInputAction.Skill1 : i == 1 ? GameInputAction.Skill2 : i == 2 ? GameInputAction.Skill3 : GameInputAction.Skill4;

        private bool BeginBasic(bool heavy)
        {
            _atkHeavy = heavy;
            _curPower = heavy ? VaelMoraCombatRules.HeavyPower : 1f;
            _curReachBonus = 0f; _curHalfAngle = 70f;
            _atkCd = heavy ? HeavyCooldown : LightCooldown;
            _atkImpactT = heavy ? HeavyImpact : LightImpact;
            Vector3 tp = _hero.position + _hero.forward * 2.5f;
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
            if (_skillSlots == null || i >= _skillSlots.Count) return false;
            var s = _skillSlots[i];
            if (s == null || !s.HasSkill || !s.IsUnlocked) { _hud.Toast(Ui("vaelmora.ui.skill_locked"), 1.2f); return false; }
            if (_skillCd[i] > 0f) return false;
            if (_heroUnit != null && _heroUnit.CurrentMp < s.MpCost) { _hud.Toast(Ui("vaelmora.ui.no_mp"), 1.2f); return false; }
            if (_heroUnit != null) _heroUnit.CurrentMp -= s.MpCost;
            _skillCd[i] = Mathf.Max(1f, s.CooldownTotalSeconds);
            LastCastSkillId = s.SkillId;
            if (_heroAnim != null)
            {
                var ch = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
                string clip = ch != null && KharDunWorldCombatController.IsUsableStrikeClip(ch.AnimationClip) ? ch.AnimationClip : (_heroAnim.ActiveProfile != null ? _heroAnim.ActiveProfile.CastDefaultClip : null);
                if (!KharDunWorldCombatController.IsUsableStrikeClip(clip)) clip = "Sword_and_Shield_Pack_sword and shield power up";
                var info = _heroAnim.PlayTimedAction(clip, HeroMotionState.MagicCast1, 0.34f, s.SkillId, _hero.position + _hero.forward * 3f, HeroAnimationController.StrikeBlendSeconds, 0.8f, 2.2f, 1.0f);
                _skillImpactOverride = info.Valid ? info.ImpactSeconds : -1f;
            }
            else _skillImpactOverride = -1f;
            if (s.IsHeal || s.IsSelfOrPartyBuff)
            {
                float heal = HeroMaxHp * (s.IsHeal ? 0.18f : 0.06f) * Mathf.Max(1f, s.PowerMultiplier);
                _heroHp = Mathf.Min(HeroMaxHp, _heroHp + heal);
                _audio.Play(_audio.Chime, 0.6f, 1.2f);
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
                case SkillDeliveryType.Single: _curHalfAngle = 70f; _curReachBonus = 0.5f; break;
                default: _curHalfAngle = 35f; _curReachBonus = Mathf.Clamp(spec.RangeMeters - 2.9f, 0f, 8f); break; // projétil/feixe/área no alvo/dash: linha à frente
            }
            _atkCd = HeavyCooldown * 0.6f;
            _atkImpactT = _skillImpactOverride > 0f ? _skillImpactOverride : HeavyImpact;
            return true;
        }

        private void RegenMp(float dt)
        {
            if (_heroUnit == null || _heroUnit.CurrentMp >= _heroUnit.MaxMp) return;
            _mpRegenAcc += _heroUnit.MaxMp * 0.02f * dt; // 2%/s (mesmo ritmo fora de combate do HUD de Khar-Dûn não se aplica aqui: fase sem cidade)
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
