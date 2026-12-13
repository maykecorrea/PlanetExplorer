using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Modelos reais dos Guardiões e dos soldados da clareira (Serpente/Glob nos parciais BossModels.Serpent/.Glob): liga eventos da luta → clipes
    /// (cada skill/especial tem o seu; revanche e 12x usam os mesmos clipes com escala/tinta), reação a golpe e morte.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        /// <summary>Revanche: mesmos clipes, casca mais fria/escura e veios mais acesos.</summary>
        public static readonly Color RematchTint = new Color(0.72f, 0.78f, 0.95f);
        public const float RematchEmission = 1.8f;

        public VaelMoraBossModel TreeModel => World != null && World.GiantTree != null ? World.GiantTree.GetComponentInChildren<VaelMoraBossModel>(true) : null;

        // ---------------------------------------------------------------- Árvore
        private void TreeModelBegin()
        {
            var m = TreeModel; if (m == null) return;
            m.Revive();
            if (TreeRematch) m.SetTint(RematchTint, RematchEmission); else m.SetTint(null);
            m.Play("Intro", 0.1f);
        }

        private void TreeModelEvent(TreeEvent e)
        {
            var m = TreeModel; if (m == null) return;
            switch (e.Kind)
            {
                case TreeEventKind.SkillStart:
                    if (e.Skill == TreeSkill.MilInvernos) break; // o especial começa em SpecialStart
                    m.PlaySkill(VaelMoraBossModels.ClipFor(e.Skill), e.Skill == TreeSkill.ErupcaoRaizes ? AncestralTreeFight.RootTelegraphSeconds : 0f);
                    break;
                case TreeEventKind.SpecialStart: m.PlaySkill("MilInvernos"); break;
                case TreeEventKind.BranchFree: m.Play("AcoiteSolta", 0.15f); break;     // Açoite segura o galho cravado (ClampForever) até soltar
                case TreeEventKind.CoreOpen: m.Play(VaelMoraBossModels.CoreOpen, 0.25f); break;
                case TreeEventKind.CoreClose: m.Play(VaelMoraBossModels.Idle, 0.4f); break;
            }
        }

        // ---------------------------------------------------------------- soldados (lanceiro / arqueiro-mago)
        private readonly Dictionary<int, float> _soldierDeadT = new Dictionary<int, float>();
        private readonly Dictionary<int, Vector3> _soldierLast = new Dictionary<int, Vector3>();

        /// <summary>Soldado com o modelo real (pés no chão, frente +Z). Escudeiro mantém o escudo de vidro. null = sem modelo (placeholder).</summary>
        private GameObject CreateTreeSoldierModel(TreeSoldier s)
        {
            var spec = s.Archer ? VaelMoraBossModels.Mage : VaelMoraBossModels.Lancer;
            var holder = new GameObject((s.Archer ? "Soldado_Mago_" : "Soldado_Lanceiro_") + s.Id);
            holder.transform.SetParent(World.SurfaceRoot, false);
            var m = VaelMoraBossModel.Spawn(spec, holder.transform, Vector3.zero, Quaternion.identity, spec.DesignHeight * s.Scale);
            if (m == null) { Object.DestroyImmediate(holder); return null; }
            if (TreeRematch) m.SetTint(RematchTint, RematchEmission);
            m.Play("Spawn", 0f);
            if (s.Shielded)
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "EscudoDeVidro", holder.transform, new Vector3(0f, 1.2f * s.Scale, 0.9f * s.Scale), new Vector3(1.3f, 1.4f, 0.12f) * s.Scale,
                    VaelMoraVisuals.Fresnel("ph_glass_shield", new Color(0.7f, 1f, 0.95f), 0.5f), false);
            return holder;
        }

        /// <summary>Morto: toca Death e some 1,6 s depois. Vivo: Walk/Idle pelo deslocamento. Retorna se segue visível.</summary>
        private bool TreeSoldierModelTick(TreeSoldier s, GameObject go, Vector3 feetPos, float dt)
        {
            var m = go.GetComponentInChildren<VaelMoraBossModel>(true);
            if (m == null) { go.SetActive(s.Alive); return s.Alive; }
            if (!s.Alive)
            {
                if (!_soldierDeadT.TryGetValue(s.Id, out var t))
                {
                    t = 0f;
                    m.PlayDeath();
                    if (Application.isPlaying)
                    {
                        PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene)
                            .TriggerDeathFluidExplosionByArchetype(
                                feetPos, 2.0f * Mathf.Max(0.8f, s.Scale),
                                PlanetDiscover.Core.Combat.EnemyBloodArchetype.CrystalAndAlien,
                                isBoss: false, isElite: s.Shielded,
                                hitDirection: _hero != null ? (feetPos - _hero.position) : Vector3.forward,
                                groundYSampler: (pt, defY) => { float gy = ProbeGround(pt + Vector3.up * 2.5f, out bool hit); return hit ? gy : defY; });
                    }
                }
                t += dt; _soldierDeadT[s.Id] = t;
                go.SetActive(t < 1.6f);
                return false;
            }
            _soldierDeadT.Remove(s.Id);
            if (!go.activeSelf) { go.SetActive(true); m.Revive(); m.Play("Spawn", 0f); }
            float v = _soldierLast.TryGetValue(s.Id, out var last) && dt > 0f ? Vector3.Distance(Flat(last), Flat(feetPos)) / dt : 0f;
            _soldierLast[s.Id] = feetPos;
            if (v > 0.4f && m.Current == VaelMoraBossModels.Idle) m.Play("Walk", 0.2f);
            else if (v <= 0.4f && m.Current == "Walk") m.Play(VaelMoraBossModels.Idle, 0.25f);
            m.Rest = v > 0.4f ? "Walk" : VaelMoraBossModels.Idle;
            return true;
        }

        private void TreeSoldierModelEvent(TreeEvent e)
        {
            if (e.Kind != TreeEventKind.SoldierAttack) return;
            if (_treeSoldierGo.TryGetValue(e.Index, out var go) && go != null)
            { var m = go.GetComponentInChildren<VaelMoraBossModel>(true); if (m != null) m.PlaySkill("Attack"); }
        }

        /// <summary>Captura/testes no editor: avança clipes, corpo mole e o IK da serpente sem Update.</summary>
        public void DebugStepBossModels(float dt)
        {
            var t = TreeModel; if (t != null) t.DebugStep(dt);
            foreach (var go in _treeSoldierGo.Values) if (go != null && go.activeSelf) { var m = go.GetComponentInChildren<VaelMoraBossModel>(); if (m != null) m.DebugStep(dt); }
            DebugStepSerpentModel(dt); DebugStepGlobModel(dt);
        }
        partial void DebugStepSerpentModel(float dt);
        partial void DebugStepGlobModel(float dt);
    }
}
