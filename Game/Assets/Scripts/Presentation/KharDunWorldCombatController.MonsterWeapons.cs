using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public MonsterWeaponRig WeaponRig;
            public MonsterWeaponCombat Armed;
            public MonsterArmedAction PendingArmedAction;
            public bool HasPendingArmedAction;
        }

        private int _armedMonsterVariantCursor;

        private void ArmWorldEnemy(WorldEnemy e)
        {
            if (e == null || e.T == null) return;
            if (e.IsBoss) return; // chefes de corpo especial (caranguejo etc.) ficam de fora
            // Sem rig humanoide, caranguejo, lobo, animador customizado ou de mini-boss (malha estática/Generic): postura de combate procedural (t669u)
            if (e.Anim == null && e.Crab == null && e.Wolf == null && e.CustomAnim == null && e.MiniBossAnim == null && e.Stance == null)
                e.Stance = MonsterProceduralCombatStance.Attach(e.T, e.Height);
            KharDunMonsterReadability.Apply(e.T.gameObject); // piso de albedo + contorno (antes da arma: arma fica com o material dela)
            if (e.IsStrategicMiniBoss) return; // mini-bosses estratégicos usam corpo/skills próprios, sem armas humanoides do catálogo
            int variantIndex = MonsterWeaponCatalog.IsHumanoidCompatible(e.SpeciesId) ? _armedMonsterVariantCursor++ : -1;
            var rig = MonsterWeaponRig.AttachIfArmed(e.T.gameObject, e.SpeciesId, e.Level, variantIndex);
            e.WeaponRig = rig;
            e.Armed = rig != null ? MonsterWeaponCombat.Bind(e.T.gameObject, rig) : null;
            if (e.Armed != null)
                e.AttackRange = Mathf.Max(e.AttackRange, e.Armed.AttackRange);
        }

        /// <summary>Arma equipada e cérebro de combate ligados (mesma condição do golpe armado em TryBeginArmedAttack).</summary>
        private static bool HasEquippedWeapon(WorldEnemy e) => e != null && e.Armed != null && e.WeaponRig != null;

        /// <summary>Se o monstro está armado, escolhe combo/skill da arma e dispara o VFX de telegraph. True = golpe armado iniciado.</summary>
        private bool TryBeginArmedAttack(WorldEnemy e, Vector3 targetPos, bool targetPartner)
        {
            if (!HasEquippedWeapon(e)) return false;
            e.Armed.Tick(0f);
            var action = e.Armed.NextAttack(FlatDist(e.T.position, targetPos));
            e.PendingArmedAction = action;
            e.HasPendingArmedAction = true;
            e.AttackOnPartner = targetPartner;
            e.AttackCd = CombatTuning.FasterSeconds(e.Armed.AttackInterval); // t679u

            // t679u: combo da arma 1,5x mais rápido; telegrafia de skill da arma intacta
            bool combo = action.Kind != MonsterArmedActionKind.Skill;
            float armedImpact = combo ? CombatTuning.FasterSeconds(action.ImpactSeconds) : action.ImpactSeconds;
            float impact = armedImpact;
            if (e.Anim != null)
            {
                var c = e.Anim.GetLoadedClip(action.Motion);
                string clipName = null;
                if (!string.IsNullOrEmpty(action.ClipName) && HeroAnimationController.LoadClipByResourceName(action.ClipName) != null)
                    clipName = action.ClipName; // golpe novo explícito (t669u)
                else if (c != null)
                    clipName = HeroAnimationController.GetResourceNameOfClip(c);
                if (clipName != null)
                {
                    var info = e.Anim.PlayTimedAction(
                        clipName, action.Motion,
                        armedImpact, action.Kind == MonsterArmedActionKind.Skill ? "enemy_skill" : "enemy_attack",
                        targetPos, 0.10f,
                        combo ? CombatTuning.FasterPlayback(0.9f) : 0.7f,
                        combo ? CombatTuning.FasterPlayback(1.7f) : 2.0f,
                        combo ? CombatTuning.FasterSeconds(1.0f) : 1.0f);
                    if (info.Valid) impact = info.ImpactSeconds;
                }
                else
                    e.Anim.TriggerActionAnimation(action.Motion, Mathf.Max(0.4f, armedImpact + 0.25f));
            }

            if (action.Kind == MonsterArmedActionKind.Skill)
                MonsterWeaponSkillVfx.PlayTelegraph(e.WeaponRig, action.Skill, targetPos, e.T);

            e.AttackImpactTimer = impact;
            return true;
        }

        private void ResolveArmedAttackImpact(WorldEnemy e, Vector3 targetPos, CombatUnitState unit, bool targetPartner, ref int dmg)
        {
            if (e.Armed == null || !e.HasPendingArmedAction) return;
            var action = e.PendingArmedAction;
            e.HasPendingArmedAction = false;
            dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * action.DamageMultiplier));
            MonsterWeaponSkillVfx.PlayImpact(e.WeaponRig, action, targetPos, e.T);
        }

        private bool TryArmedDefend(WorldEnemy e, Vector3 fromPos, ref int dealt)
        {
            if (e == null || e.Armed == null || e.IsBoss) return false;
            var result = e.Armed.TryDefendOrDodge();
            if (result == MonsterArmedDefendResult.None) return false;
            e.Armed.PlayDefendMotion(result, e.Anim);
            Vector3 popAt = EnemyPos(e) + Vector3.up * Mathf.Min(e.Height, 3.2f);
            if (result == MonsterArmedDefendResult.Dodged)
            {
                FloatingDamageNumberSystem.Spawn(popAt, 0, DamagePopupKind.Status, false, false, "Esquiva");
                return true; // cancelou o hit
            }
            dealt = Mathf.Max(1, Mathf.RoundToInt(dealt * e.Armed.Weapon.BlockDamageFactor));
            FloatingDamageNumberSystem.Spawn(popAt, 0, DamagePopupKind.Status, false, false, "Bloqueio");
            return false;
        }
    }
}
