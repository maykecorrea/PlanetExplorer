using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public VaelMoraBossModel GlobModel => World != null && World.CosmicSlime != null ? World.CosmicSlime.GetComponentInChildren<VaelMoraBossModel>(true) : null;

        private Vector3 _globLastPos; private bool _globWasDefeated;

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
                case GlobEventKind.FormDefeated: case GlobEventKind.Defeated: m.SetInflate(0f); m.PlayDeath(); _globWasDefeated = true; break;
                case GlobEventKind.Form2Begin: m.Revive(); m.SetTint(VaelMoraBossModels.Glob12xTint, VaelMoraBossModels.Glob12xEmission); m.SetRimEnabled(false); _globWasDefeated = false; break;
            }
        }

        /// <summary>Skills cujo efeito (vórtice, ondas, bolhas, redemoinho do especial) cobre o corpo: contorno reforçado.</summary>
        public static bool GlobRimCovered(GlobSkill s) => s == GlobSkill.Vortice || s == GlobSkill.Esmagamento || s == GlobSkill.JatoBolhas || s == GlobSkill.TudoQueAfunda;

        /// <summary>Glob encarando a câmera (−Z), girando até 25° para o herói; nada (Swim) quando se desloca rápido.</summary>
        private void GlobModelPlace(float dt)
        {
            var m = GlobModel; if (m == null || GlobCombat == null || dt <= 0f) return;
            var t = World.CosmicSlime;
            float v = (t.position - _globLastPos).magnitude / dt; _globLastPos = t.position;
            if (!m.IsDead)
            {
                m.Rest = v > 2.5f ? "Swim" : VaelMoraBossModels.Idle;
                if (v > 2.5f && m.Current == VaelMoraBossModels.Idle) m.Play("Swim", 0.25f);
                else if (v <= 2.5f && m.Current == "Swim") m.Play(VaelMoraBossModels.Idle, 0.3f);
            }
            // titã 12x: fora do quadro (atrás da arte do fundo a névoa o transformava num fantasma gigante por cima dos avisos)
            bool titan = GlobCombat.Form >= 2;
            if (titan == m.Visible)
            {
                m.SetVisible(!titan);
                if (!titan) { m.SetTint(VaelMoraBossModels.GlobArenaTint); m.SetRimEnabled(true); }
            }
            float yaw = 180f + Mathf.Clamp((GL.x - GlobCombat.BossX) * 2f, -12f, 12f); // pouco: a caixa do corpo fica atrás do plano de jogo
            var lr = m.transform.localRotation; m.transform.localRotation = Quaternion.Slerp(lr, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-4f * dt));
        }

        partial void DebugStepGlobModel(float dt) { var m = GlobModel; if (m != null) m.DebugStep(dt); }
    }
}
