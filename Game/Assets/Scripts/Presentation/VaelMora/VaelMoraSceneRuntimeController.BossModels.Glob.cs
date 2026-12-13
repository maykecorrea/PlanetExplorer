using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public VaelMoraBossModel GlobModel => World != null && World.CosmicSlime != null ? World.CosmicSlime.GetComponentInChildren<VaelMoraBossModel>(true) : null;

        private Vector3 _globLastPos; private bool _globHasLastPos, _globWasDefeated;

        private void GlobModelEvent(GlobEvent e)
        {
            var m = GlobModel; if (m == null) return;
            switch (e.Kind)
            {
                case GlobEventKind.SkillStart:
                    m.PlaySkill(VaelMoraBossModels.ClipFor(e.Skill), e.Skill == GlobSkill.ChuvaSucata ? GlobKingFight.LaneWarn : 0f); m.Kick(0.6f);
                    m.SetRimBoost(GlobRimCovered(e.Skill) ? VaelMoraBossModels.GlobRimVortex : 0f); break;
                case GlobEventKind.Compress: m.Kick(0.9f); break;
                case GlobEventKind.DashStart: m.Kick(-0.8f); break;
                case GlobEventKind.CrashImpact: m.Kick(1.2f); break;
                case GlobEventKind.Inflate: m.SetInflate(1f); m.SetRimBoost(0f); break;   // inchado fica na frente do redemoinho: sem reforço (estoura no bloom)
                case GlobEventKind.Expel: m.SetInflate(0f); m.Kick(-0.6f); break;
                case GlobEventKind.CoreOpen: m.Play(VaelMoraBossModels.CoreOpen, 0.25f); m.SetInflate(0f); break;
                case GlobEventKind.CoreClose: m.Play(VaelMoraBossModels.Idle, 0.4f); m.SetRimBoost(0f); break;
                case GlobEventKind.VortexEnd: case GlobEventKind.WaveEnd: m.SetRimBoost(0f); break;
                case GlobEventKind.FormDefeated:
                case GlobEventKind.Defeated:
                    m.SetInflate(0f);
                    m.PlayDeath();
                    if (!_globWasDefeated && Application.isPlaying && World != null && World.CosmicSlime != null)
                    {
                        PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene)
                            .TriggerDeathFluidExplosionByArchetype(
                                World.CosmicSlime.position, 4.2f,
                                PlanetDiscover.Core.Combat.EnemyBloodArchetype.CrystalAndAlien,
                                isBoss: true, isElite: true, hitDirection: Vector3.forward);
                    }
                    _globWasDefeated = true;
                    break;
                case GlobEventKind.Form2Begin: m.Revive(); m.SetTint(VaelMoraBossModels.Glob12xTint, VaelMoraBossModels.Glob12xEmission); m.SetRimEnabled(false); _globWasDefeated = false; break;
            }
        }

        /// <summary>Skills cujo efeito (vórtice, ondas, bolhas, redemoinho do especial) cobre o corpo: contorno reforçado.</summary>
        public static bool GlobRimCovered(GlobSkill s) => s == GlobSkill.Vortice || s == GlobSkill.Esmagamento || s == GlobSkill.JatoBolhas || s == GlobSkill.TudoQueAfunda;

        /// <summary>Glob encarando a câmera (−Z), girando suavemente para o herói sem cisalhamento; nada (Swim) quando se desloca rápido.</summary>
        private void GlobModelPlace(float dt)
        {
            var m = GlobModel; if (m == null || GlobCombat == null || dt <= 0f) return;
            var t = World.CosmicSlime;
            if (!_globHasLastPos) { _globLastPos = t.position; _globHasLastPos = true; }
            float v = (t.position - _globLastPos).magnitude / dt; _globLastPos = t.position;
            if (!m.IsDead)
            {
                m.Rest = v > 2.5f ? "Swim" : VaelMoraBossModels.Idle;
                if (v > 2.5f && m.Current == VaelMoraBossModels.Idle) m.Play("Swim", 0.25f);
                else if (v <= 2.5f && m.Current == "Swim") m.Play(VaelMoraBossModels.Idle, 0.3f);
            }
            // titã 12x: modelo de primeiro plano sai de cena para não bloquear avisos, e o Titã colossal assume o plano de fundo
            bool titan = GlobCombat.Form >= 2;
            if (titan == m.Visible)
            {
                m.SetVisible(!titan);
                if (!titan) { m.SetTint(VaelMoraBossModels.GlobArenaTint); m.SetRimEnabled(true); }
            }
            if (World != null && World.GlobTitanBackdrop != null)
            {
                bool showBackdrop = titan && !GlobCombat.Defeated;
                if (World.GlobTitanBackdrop.activeSelf != showBackdrop)
                    World.GlobTitanBackdrop.SetActive(showBackdrop);
                if (showBackdrop)
                {
                    float sway = Mathf.Sin(Time.time * 0.9f) * 0.65f;
                    float breath = 1f + Mathf.Sin(Time.time * 1.4f) * 0.025f;
                    World.GlobTitanBackdrop.transform.localPosition = new Vector3(4f + sway, 4.2f + Mathf.Cos(Time.time * 0.7f) * 0.45f, 26f);
                    World.GlobTitanBackdrop.transform.localScale = new Vector3(breath, breath, 1f);
                }
            }
            float yaw = 180f + Mathf.Clamp((GL.x - GlobCombat.BossX) * 1.6f, -10f, 10f);
            var lr = m.transform.localRotation; m.transform.localRotation = Quaternion.Slerp(lr, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-4f * dt));
        }

        partial void DebugStepGlobModel(float dt) { var m = GlobModel; if (m != null) m.DebugStep(dt); }
    }
}
