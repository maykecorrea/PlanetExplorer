using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public enum VmBossTargetKind
    {
        None = 0,
        AncestralTree = 1,
        TreeSoldier = 2,
        CosmicSerpent = 3,
        ArenaBoss = 4
    }

    /// <summary>
    /// Mira, travamento, auto-combate, entrega de skills [1–8] e feedback visceral unificado para todos os
    /// Bosses de superfície e arena de Vael-Mora (Árvore Ancestral + Soldados da Clareira, Serpente Cósmica e Vael).
    /// Garante 100% de paridade com o combate contra mobs comuns: clique esquerdo, clique direito (auto-caça),
    /// hover com cursor de ataque, aproximação automática respeitando o raio do colisor, todas as entregas de skill
    /// (Single, Multi-hit, Dash, Cone, LineBeam, Area, GroundTarget, Projectile) e números flutuantes de dano.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        private VmBossTargetKind _hoveredBossKind;
        private int _hoveredBossIndex = -1;
        private VmBossTargetKind _lockedBossKind;
        private int _lockedBossIndex = -1;
        private readonly List<TreeEvent> _bossStrikeTreeEv = new List<TreeEvent>(4);
        private const float SerpentHeadLowStartY = 10.5f;
        private const float SerpentHeadLowEndY = 16.0f;
        private static readonly List<Collider> s_retiredTreeSiblingCols = new List<Collider>(8);
        private static readonly List<Collider> s_siblingColScratch = new List<Collider>(8);

        public VmBossTargetKind LockedBossTargetKind => _lockedBossKind;
        public int LockedBossTargetIndex => _lockedBossIndex;
        public VmBossTargetKind HoveredBossTargetKind => _hoveredBossKind;

        private float AncestralTreeBodyRadius => 5.6f * (TreeFight != null ? TreeFight.Scale : 1f);
        private float AncestralTreeHeight => 24.0f * (TreeFight != null ? TreeFight.Scale : 1f);

        private void ClearLockedBossTarget()
        {
            _lockedBossKind = VmBossTargetKind.None;
            _lockedBossIndex = -1;
        }

        private TreeSoldier FindTreeSoldierById(int id)
        {
            if (TreeFight == null) return null;
            var list = TreeFight.Soldiers;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s != null && s.Alive && s.Id == id) return s;
            }
            return null;
        }

        private Vector3 GetTreeSoldierWorldPos(TreeSoldier s)
        {
            if (s == null) return TreeCenter;
            if (_treeSoldierGo.TryGetValue(s.Id, out var go) && go != null)
                return go.transform.position;
            return TreeW(s.X, s.Z, 0f);
        }

        public bool IsBossTargetValid(VmBossTargetKind kind, int index)
        {
            switch (kind)
            {
                case VmBossTargetKind.AncestralTree:
                    return Mode == VmMode.Surface && World != null && World.GiantTree != null
                        && !Tree.IsResolved && Tree.Phase == GuardianPhase.Combate;
                case VmBossTargetKind.TreeSoldier:
                    return Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved
                        && FindTreeSoldierById(index) != null;
                case VmBossTargetKind.CosmicSerpent:
                    return Mode == VmMode.Surface && World != null && World.SerpentRoot != null
                        && !SerpentFight.IsResolved && SerpentFight.Phase == GuardianPhase.Combate
                        && (SerpentCombat == null || !SerpentCombat.Defeated);
                case VmBossTargetKind.ArenaBoss:
                    if (Mode != VmMode.Arena || ArenaFight == null || _arenaDone) return false;
                    if (Vael != null) return !Vael.Defeated;
                    return World != null && World.CrystalGuardian != null && !ArenaFight.Defeated;
                default:
                    return false;
            }
        }

        private Vector3 SerpentFrontAltarAimPoint()
        {
            return SerpAltarW + _serpZ * 8.0f + Vector3.up * 1.4f;
        }

        private int ResolveBestSerpentHeadIndex(Vector3 feet, int preferredIndex)
        {
            if (World == null || World.SerpentRoot == null) return Mathf.Clamp(preferredIndex, 0, 2);
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            if (rig == null || rig.Heads == null || rig.Heads.Length < 3) return Mathf.Clamp(preferredIndex, 0, 2);

            if (SerpentCombat != null && SerpentCombat.MidHeadDown && rig.Heads[1] != null)
            {
                float dMid = Vector3.Distance(Flat(feet), Flat(rig.Heads[1].position));
                if (dMid <= 16f || preferredIndex < 0) return 1;
            }

            if (preferredIndex >= 0 && preferredIndex < 3 && rig.Heads[preferredIndex] != null)
            {
                if (rig.Heads[preferredIndex].position.y <= _serpFloorY + SerpentHeadLowEndY)
                    return preferredIndex;
            }

            int best = preferredIndex >= 0 && preferredIndex < 3 ? preferredIndex : 1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                if (rig.Heads[i] == null) continue;
                Vector3 hp = rig.Heads[i].position;
                float d = Vector3.Distance(feet + Vector3.up, hp);
                float headBlend = 1f - Mathf.InverseLerp(_serpFloorY + SerpentHeadLowStartY, _serpFloorY + SerpentHeadLowEndY, hp.y);
                d -= 25f * headBlend; // prioriza cabeça abaixada no chão sem salto brusco
                if (d < bestScore) { bestScore = d; best = i; }
            }
            return best;
        }

        private bool TryGetBossTargetInfo(
            VmBossTargetKind kind,
            int index,
            Vector3 heroFeet,
            out Vector3 worldPos,
            out Vector3 aimPoint,
            out float bodyRadius,
            out float height,
            out Transform visualTransform)
        {
            worldPos = Vector3.zero;
            aimPoint = Vector3.zero;
            bodyRadius = 2.0f;
            height = 3.0f;
            visualTransform = null;

            if (!IsBossTargetValid(kind, index)) return false;

            switch (kind)
            {
                case VmBossTargetKind.AncestralTree:
                {
                    worldPos = World.GiantTree.position;
                    bodyRadius = AncestralTreeBodyRadius;
                    height = AncestralTreeHeight;
                    Vector3 toHero = Flat(heroFeet - worldPos);
                    Vector3 frontOffset = toHero.sqrMagnitude > 0.01f ? toHero.normalized * Mathf.Min(bodyRadius * 0.65f, 3.6f) : Vector3.zero;
                    aimPoint = worldPos + frontOffset + Vector3.up * 2.4f;
                    visualTransform = World.GiantTree;
                    return true;
                }
                case VmBossTargetKind.TreeSoldier:
                {
                    var s = FindTreeSoldierById(index);
                    if (s == null) return false;
                    worldPos = GetTreeSoldierWorldPos(s);
                    bodyRadius = 0.95f * s.Scale;
                    height = 2.8f * s.Scale;
                    aimPoint = worldPos + Vector3.up * (height * 0.55f);
                    if (_treeSoldierGo.TryGetValue(s.Id, out var go) && go != null) visualTransform = go.transform;
                    return true;
                }
                case VmBossTargetKind.CosmicSerpent:
                {
                    var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                    int hIdx = ResolveBestSerpentHeadIndex(heroFeet, index);
                    float scale = Mathf.Max(1f, World.SerpentRoot.localScale.x);
                    Vector3 front = SerpentFrontAltarAimPoint();
                    Vector3 frontFlat = new Vector3(front.x, _serpFloorY, front.z);
                    if (rig != null && rig.Heads != null && hIdx >= 0 && hIdx < rig.Heads.Length && rig.Heads[hIdx] != null)
                    {
                        Vector3 hp = rig.Heads[hIdx].position;
                        Vector3 headFlat = new Vector3(hp.x, _serpFloorY, hp.z);
                        // Transição contínua entre a cabeça abaixada e a borda frontal do altar (evita salto ao cruzar +12 m).
                        float headBlend = 1f - Mathf.InverseLerp(_serpFloorY + SerpentHeadLowStartY, _serpFloorY + SerpentHeadLowEndY, hp.y);
                        worldPos = Vector3.Lerp(frontFlat, headFlat, headBlend);
                        aimPoint = Vector3.Lerp(front + Vector3.up * 0.6f, hp, headBlend);
                        bodyRadius = Mathf.Lerp(5.2f * scale, 4.8f * scale, headBlend);
                        height = Mathf.Lerp(8.0f * scale, 6.5f * scale, headBlend);
                        visualTransform = SerpentModel != null && SerpentModel.Model != null ? SerpentModel.Model.transform : rig.Heads[hIdx];
                        return true;
                    }
                    worldPos = frontFlat;
                    aimPoint = front + Vector3.up * 0.6f;
                    bodyRadius = 5.2f * scale;
                    height = 8.0f * scale;
                    visualTransform = World.SerpentRoot;
                    return true;
                }
                case VmBossTargetKind.ArenaBoss:
                {
                    if (Vael != null)
                    {
                        worldPos = Vael.BossPosition;
                        bodyRadius = VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.26f;
                        height = VaelMoraCrystalGuardianBoss.TargetHeightMeters;
                        aimPoint = Vael.Fight != null && Vael.Fight.CrystalVulnerable ? Vael.CrystalPosition : (worldPos + Vector3.up * 2.2f);
                        visualTransform = Vael.Model != null ? Vael.Model.transform : null;
                        return true;
                    }
                    if (World != null && World.CrystalGuardian != null)
                    {
                        worldPos = World.CrystalGuardian.position;
                        bodyRadius = ArenaGuardianBodyRadius;
                        height = 7.0f;
                        aimPoint = worldPos + Vector3.up * 2.4f;
                        visualTransform = World.CrystalGuardian;
                        return true;
                    }
                    return false;
                }
                default:
                    return false;
            }
        }

        private bool IsBossInStrikeReach(VmBossTargetKind kind, int index, Vector3 heroFeet, float reachSurface, bool wasInReach)
        {
            if (!TryGetBossTargetInfo(kind, index, heroFeet, out Vector3 worldPos, out _, out float bodyRadius, out _, out _))
                return false;

            if (kind == VmBossTargetKind.CosmicSerpent)
            {
                Vector2 hero2 = new Vector2(heroFeet.x, heroFeet.z);
                Vector3 front = SerpentFrontAltarAimPoint();
                Vector2 front2 = new Vector2(front.x, front.z);
                float effReach = Mathf.Max(reachSurface, 3.0f);
                if (AutoCombatRules.InReach(hero2, new Vector2(worldPos.x, worldPos.z), bodyRadius, effReach, wasInReach))
                    return true;
                float scale = World != null && World.SerpentRoot != null ? Mathf.Max(1f, World.SerpentRoot.localScale.x) : 1f;
                return AutoCombatRules.InReach(hero2, front2, Mathf.Max(bodyRadius, 5.2f * scale), effReach, wasInReach);
            }

            if (kind == VmBossTargetKind.ArenaBoss && Vael != null && Vael.Fight != null && Vael.Fight.CrystalVulnerable && reachSurface >= 6f)
                return Vector3.Distance(Flat(heroFeet), Flat(worldPos)) <= reachSurface + bodyRadius + 30f;

            return AutoCombatRules.InReach(new Vector2(heroFeet.x, heroFeet.z), new Vector2(worldPos.x, worldPos.z), bodyRadius, reachSurface, wasInReach);
        }

        // ================================================================ Detecção sob o mouse (Hover + Clique)
        private static float DistanceRayToVerticalSegment(Ray ray, Vector3 segBottom, float segHeight)
        {
            Vector3 segTop = segBottom + Vector3.up * Mathf.Max(0.1f, segHeight);
            Vector3 u = ray.direction;
            Vector3 v = segTop - segBottom;
            Vector3 w = ray.origin - segBottom;
            float a = Vector3.Dot(u, u);
            float b = Vector3.Dot(u, v);
            float c = Vector3.Dot(v, v);
            float d = Vector3.Dot(u, w);
            float e = Vector3.Dot(v, w);
            float denom = a * c - b * b;
            float sc, tc;
            if (denom < 1e-5f)
            {
                sc = 0f;
                tc = c > 1e-5f ? Mathf.Clamp01(e / c) : 0f;
            }
            else
            {
                sc = (b * e - c * d) / denom;
                tc = (a * e - b * d) / denom;
                if (sc < 0f) { sc = 0f; tc = c > 1e-5f ? Mathf.Clamp01(e / c) : 0f; }
                else if (tc < 0f) { tc = 0f; sc = Mathf.Max(0f, -d / Mathf.Max(1e-5f, a)); }
                else if (tc > 1f) { tc = 1f; sc = Mathf.Max(0f, (b - d) / Mathf.Max(1e-5f, a)); }
            }
            Vector3 pRay = ray.origin + u * sc;
            Vector3 pSeg = segBottom + v * tc;
            return Vector3.Distance(pRay, pSeg);
        }

        private bool FindBossUnderScreenPoint(Vector2 screenPos, Camera cam, out VmBossTargetKind kind, out int index)
        {
            kind = VmBossTargetKind.None;
            index = -1;
            if (cam == null) return false;

            float best = float.MaxValue;

            // 1) Soldados da Clareira (prioridade sobre o tronco quando estão na frente!)
            if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
            {
                for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                {
                    var s = TreeFight.Soldiers[i];
                    if (s == null || !s.Alive) continue;
                    Vector3 basePos = GetTreeSoldierWorldPos(s);
                    float h = 2.8f * s.Scale;
                    Vector3 mid = basePos + Vector3.up * (h * 0.5f);
                    Vector3 sp = cam.WorldToScreenPoint(mid);
                    if (sp.z <= 0f || sp.z > 90f) continue;
                    float rWorld = Mathf.Max(1.05f, 1.15f * s.Scale);
                    Vector3 sEdge = cam.WorldToScreenPoint(mid + cam.transform.right * rWorld);
                    Vector3 sTop = cam.WorldToScreenPoint(basePos + Vector3.up * h);
                    float rx = Mathf.Max(34f, Mathf.Abs(sEdge.x - sp.x));
                    float ry = Mathf.Max(42f, Mathf.Abs(sTop.y - sp.y) * 1.15f);
                    float nx = (screenPos.x - sp.x) / rx;
                    float ny = (screenPos.y - sp.y) / ry;
                    float d = nx * nx + ny * ny;
                    if (d <= 1f && d < best)
                    {
                        best = d;
                        kind = VmBossTargetKind.TreeSoldier;
                        index = s.Id;
                    }
                }
                if (kind != VmBossTargetKind.None) return true;
            }

            // 2) Árvore Ancestral (testa múltiplos pontos ao longo dos 28 m de tronco/raízes/copa)
            if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1))
            {
                Vector3 basePos = World.GiantTree.position;
                float scale = TreeFight != null ? TreeFight.Scale : 1f;
                float rWorld = 5.8f * scale;
                float[] sampleHeights = { 2.0f, 6.5f, 12.0f, 18.0f };
                for (int k = 0; k < sampleHeights.Length; k++)
                {
                    Vector3 mid = basePos + Vector3.up * (sampleHeights[k] * scale);
                    Vector3 sp = cam.WorldToScreenPoint(mid);
                    if (sp.z <= 0f || sp.z > 130f) continue;
                    Vector3 sEdge = cam.WorldToScreenPoint(mid + cam.transform.right * rWorld);
                    Vector3 sTop = cam.WorldToScreenPoint(mid + Vector3.up * (4.2f * scale));
                    float rx = Mathf.Max(54f, Mathf.Abs(sEdge.x - sp.x));
                    float ry = Mathf.Max(58f, Mathf.Abs(sTop.y - sp.y));
                    float nx = (screenPos.x - sp.x) / rx;
                    float ny = (screenPos.y - sp.y) / ry;
                    float d = nx * nx + ny * ny;
                    if (d <= 1f && d < best)
                    {
                        best = d;
                        kind = VmBossTargetKind.AncestralTree;
                        index = 0;
                    }
                }
            }

            // 3) Serpente Cósmica (3 cabeças + osso real do modelo)
            if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1))
            {
                var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                float scale = Mathf.Max(1f, World.SerpentRoot.localScale.x);
                for (int i = 0; i < 3 && rig != null; i++)
                {
                    Vector3 hp = (SerpentModel != null && SerpentModel.Valid && SerpentModel.HeadBone(i) != null)
                        ? SerpentModel.HeadBone(i).position
                        : (rig.Heads[i] != null ? rig.Heads[i].position : Vector3.zero);
                    if (hp == Vector3.zero) continue;
                    Vector3 sp = cam.WorldToScreenPoint(hp);
                    if (sp.z <= 0f || sp.z > 220f) continue;
                    Vector3 sEdge = cam.WorldToScreenPoint(hp + cam.transform.right * (6.5f * scale));
                    float rx = Mathf.Max(54f, Mathf.Abs(sEdge.x - sp.x));
                    float ry = Mathf.Max(54f, rx);
                    float nx = (screenPos.x - sp.x) / rx;
                    float ny = (screenPos.y - sp.y) / ry;
                    float d = nx * nx + ny * ny;
                    if (d <= 1f && d < best)
                    {
                        best = d;
                        kind = VmBossTargetKind.CosmicSerpent;
                        index = i;
                    }
                }
            }

            // 4) Vael / Guardião do Cristal na Arena
            if (IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1))
            {
                Vector3 basePos = Vael != null ? Vael.BossPosition : World.CrystalGuardian.position;
                float h = Vael != null ? VaelMoraCrystalGuardianBoss.TargetHeightMeters : 7.0f;
                float rWorld = Vael != null ? 4.8f : 3.4f;
                float[] fracs = { 0.16f, 0.45f, 0.72f };
                for (int k = 0; k < fracs.Length; k++)
                {
                    Vector3 mid = basePos + Vector3.up * (h * fracs[k]);
                    Vector3 sp = cam.WorldToScreenPoint(mid);
                    if (sp.z <= 0f || sp.z > 140f) continue;
                    Vector3 sEdge = cam.WorldToScreenPoint(mid + cam.transform.right * rWorld);
                    float rx = Mathf.Max(48f, Mathf.Abs(sEdge.x - sp.x));
                    float ry = Mathf.Max(56f, rx * 1.15f);
                    float nx = (screenPos.x - sp.x) / rx;
                    float ny = (screenPos.y - sp.y) / ry;
                    float d = nx * nx + ny * ny;
                    if (d <= 1f && d < best)
                    {
                        best = d;
                        kind = VmBossTargetKind.ArenaBoss;
                        index = 0;
                    }
                }
            }

            if (kind != VmBossTargetKind.None) return true;
            return FindBossUnderCursor(cam.ScreenPointToRay(screenPos), out kind, out index);
        }

        private bool FindBossUnderCursor(Ray ray, out VmBossTargetKind kind, out int index)
        {
            kind = VmBossTargetKind.None;
            index = -1;
            float bestDist = float.MaxValue;

            // 1) Soldados da Clareira (prioridade sobre o tronco)
            if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
            {
                for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                {
                    var s = TreeFight.Soldiers[i];
                    if (s == null || !s.Alive) continue;
                    Vector3 pos = GetTreeSoldierWorldPos(s);
                    float d = DistanceRayToVerticalSegment(ray, pos, 2.8f * s.Scale);
                    float r = Mathf.Max(1.45f, 1.35f * s.Scale);
                    if (d <= r && d < bestDist)
                    {
                        bestDist = d;
                        kind = VmBossTargetKind.TreeSoldier;
                        index = s.Id;
                    }
                }
                if (kind != VmBossTargetKind.None) return true;
            }

            // 2) Árvore Ancestral (cilindro vertical de 24 m + acerto direto no colisor da cápsula)
            if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1))
            {
                float scale = TreeFight != null ? TreeFight.Scale : 1f;
                float d = DistanceRayToVerticalSegment(ray, World.GiantTree.position, AncestralTreeHeight);
                if (d <= 6.2f * scale)
                {
                    kind = VmBossTargetKind.AncestralTree;
                    index = 0;
                    return true;
                }
            }

            // 3) Serpente Cósmica (cabeças + corpo enrolado via raycast)
            if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1))
            {
                var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                float scale = Mathf.Max(1f, World.SerpentRoot.localScale.x);
                for (int i = 0; i < 3 && rig != null; i++)
                {
                    if (rig.Heads[i] == null) continue;
                    float d = DistanceRayToVerticalSegment(ray, rig.Heads[i].position - Vector3.up * 3f, 7f * scale);
                    if (d <= 6.5f * scale && d < bestDist)
                    {
                        bestDist = d;
                        kind = VmBossTargetKind.CosmicSerpent;
                        index = i;
                    }
                }
                if (kind != VmBossTargetKind.None) return true;

                if (Physics.Raycast(ray, out RaycastHit sHit, 220f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && sHit.collider != null && sHit.collider.transform.IsChildOf(World.SerpentRoot))
                {
                    kind = VmBossTargetKind.CosmicSerpent;
                    index = ResolveBestSerpentHeadIndex(_hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero, -1);
                    return true;
                }
            }

            // 4) Vael / Guardião do Cristal na Arena
            if (IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1))
            {
                Vector3 basePos = Vael != null ? Vael.BossPosition : World.CrystalGuardian.position;
                float h = Vael != null ? VaelMoraCrystalGuardianBoss.TargetHeightMeters : 7.0f;
                float r = Vael != null ? 5.2f : 3.8f;
                if (DistanceRayToVerticalSegment(ray, basePos, h) <= r)
                {
                    kind = VmBossTargetKind.ArenaBoss;
                    index = 0;
                    return true;
                }
            }

            return false;
        }

        private bool HasLineOfSightToGiantTree(Vector3 fromFeet, Vector3 treePos)
        {
            Transform tree = World != null ? World.GiantTree : null;
            Transform parent = tree != null ? tree.parent : null;
            if (parent == null)
                return CombatLineOfSightAndDetour.HasCombatLineOfSight(fromFeet, treePos, _hero, tree);

            s_retiredTreeSiblingCols.Clear();
            try
            {
                int childCount = parent.childCount;
                for (int i = 0; i < childCount; i++)
                {
                    Transform sibling = parent.GetChild(i);
                    if (sibling == null || sibling == tree) continue;
                    string n = sibling.name;
                    if (!n.StartsWith("PROC_boss_gigante_arvore", StringComparison.OrdinalIgnoreCase)
                        && !n.StartsWith("ART_boss_gigante_arvore", StringComparison.OrdinalIgnoreCase))
                        continue;
                    sibling.GetComponentsInChildren(true, s_siblingColScratch);
                    for (int j = 0; j < s_siblingColScratch.Count; j++)
                    {
                        Collider col = s_siblingColScratch[j];
                        if (col != null && col.enabled)
                        {
                            col.enabled = false;
                            s_retiredTreeSiblingCols.Add(col);
                        }
                    }
                    s_siblingColScratch.Clear();
                }

                return CombatLineOfSightAndDetour.HasCombatLineOfSight(fromFeet, treePos, _hero, tree);
            }
            finally
            {
                for (int i = 0; i < s_retiredTreeSiblingCols.Count; i++)
                {
                    if (s_retiredTreeSiblingCols[i] != null)
                        s_retiredTreeSiblingCols[i].enabled = true;
                }
                s_retiredTreeSiblingCols.Clear();
                s_siblingColScratch.Clear();
            }
        }

        private bool FindAutoBossTarget(Vector3 fromFeet, float maxSurfaceDist, out VmBossTargetKind kind, out int index, out float bestScore)
        {
            kind = VmBossTargetKind.None;
            index = -1;
            bestScore = float.MaxValue;
            float clampedMax = Mathf.Min(maxSurfaceDist, AutoAttackToggleRules.LeashMeters);
            if (clampedMax < 0f) return false;
            Vector2 f2 = new Vector2(fromFeet.x, fromFeet.z);

            // Soldados vivos da Árvore Ancestral (reduzem dano do tronco em 25%, então têm prioridade alta quando próximos!)
            if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
            {
                for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                {
                    var s = TreeFight.Soldiers[i];
                    if (s == null || !s.Alive) continue;
                    Vector3 sp = GetTreeSoldierWorldPos(s);
                    float surf = AutoCombatRules.SurfaceDistance(f2, new Vector2(sp.x, sp.z), 0.95f * s.Scale);
                    if (surf > clampedMax) continue;
                    if (!AutoAttackToggleRules.HasVerticalDeltaOk(fromFeet.y, sp.y)) continue;
                    Transform st = _treeSoldierGo.TryGetValue(s.Id, out var sgo) && sgo != null ? sgo.transform : null;
                    if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(fromFeet, sp, _hero, st)) continue;
                    float score = AutoCombatRules.TargetScore(surf, isBoss: true, isGenesisNode: false, engaged: true) - 0.5f;
                    if (score < bestScore) { bestScore = score; kind = VmBossTargetKind.TreeSoldier; index = s.Id; }
                }
            }

            // Árvore Ancestral
            if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1))
            {
                Vector3 tp = World.GiantTree.position;
                float surf = AutoCombatRules.SurfaceDistance(f2, new Vector2(tp.x, tp.z), AncestralTreeBodyRadius);
                if (surf <= clampedMax
                    && AutoAttackToggleRules.HasVerticalDeltaOk(fromFeet.y, tp.y)
                    && HasLineOfSightToGiantTree(fromFeet, tp))
                {
                    float score = AutoCombatRules.TargetScore(surf, isBoss: true, isGenesisNode: false, engaged: true);
                    if (score < bestScore) { bestScore = score; kind = VmBossTargetKind.AncestralTree; index = 0; }
                }
            }

            // Serpente Cósmica
            if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1))
            {
                int hIdx = ResolveBestSerpentHeadIndex(fromFeet, -1);
                if (TryGetBossTargetInfo(VmBossTargetKind.CosmicSerpent, hIdx, fromFeet, out Vector3 sp, out _, out float sr, out _, out Transform serpentT))
                {
                    float surf = AutoCombatRules.SurfaceDistance(f2, new Vector2(sp.x, sp.z), sr);
                    Transform serpentIgnore = World.SerpentRoot != null ? World.SerpentRoot : serpentT;
                    if (surf <= clampedMax
                        && AutoAttackToggleRules.HasVerticalDeltaOk(fromFeet.y, sp.y)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(fromFeet, sp, _hero, serpentIgnore))
                    {
                        float score = AutoCombatRules.TargetScore(surf, isBoss: true, isGenesisNode: false, engaged: true);
                        if (score < bestScore) { bestScore = score; kind = VmBossTargetKind.CosmicSerpent; index = hIdx; }
                    }
                }
            }

            // Vael / Guardião do Cristal na Arena
            if (IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1))
            {
                Vector3 bp = Vael != null ? Vael.BossPosition : World.CrystalGuardian.position;
                float br = Vael != null ? VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.26f : ArenaGuardianBodyRadius;
                Transform bt = Vael != null ? (Vael.Model != null ? Vael.Model.transform : null) : World.CrystalGuardian;
                float surf = AutoCombatRules.SurfaceDistance(f2, new Vector2(bp.x, bp.z), br);
                if (surf <= clampedMax
                    && AutoAttackToggleRules.HasVerticalDeltaOk(fromFeet.y, bp.y)
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(fromFeet, bp, _hero, bt))
                {
                    float score = AutoCombatRules.TargetScore(surf, isBoss: true, isGenesisNode: false, engaged: true);
                    if (score < bestScore) { bestScore = score; kind = VmBossTargetKind.ArenaBoss; index = 0; }
                }
            }

            return kind != VmBossTargetKind.None;
        }

        // ================================================================ Aplicação unificada de dano em Bosses + feedback visceral AAA
        public int ApplyHeroDamageToBoss(
            VmBossTargetKind kind,
            int index,
            float power,
            bool isSkill,
            bool heavy,
            ElementType element,
            bool isRanged,
            float reachMeters = 3.5f)
        {
            if (Mode == VmMode.Dead || _hero == null) return 0;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;

            switch (kind)
            {
                case VmBossTargetKind.AncestralTree:
                {
                    if (World == null || World.GiantTree == null || Tree.IsResolved) return 0;
                    bool wasPeace = Tree.Phase != GuardianPhase.Combate;
                    int raw = HeroHitOnElement(VaelMoraCombatRules.TreeLevel, VaelMoraCombatRules.TreeDef, element, RelativeArc.Front, 1f, Mathf.Max(0.4f, power));
                    int dealt = Tree.ApplyDamageToBody(TreeTrunkDamage(raw));
                    if (wasPeace)
                    {
                        _hud?.Banner(Ui("vaelmora.ui.tree_angry"), 2.5f);
                        PlayBossVideo(BossVideoHook.TreeIntro, LocalizationCatalog.T("ÁRVORE ANCESTRAL", "ANCESTRAL TREE", Lang), () => { if (TreeFight == null) BeginTreeFight(feet); }, null);
                    }
                    if (dealt > 0)
                    {
                        bool critVisual = _lastHitWasCrit || (TreeFight != null && TreeFight.CoreOpen);
                        Vector3 trunk = World.GiantTree.position;
                        Vector3 toHero = Flat(feet - trunk);
                        Vector3 impactPos = trunk + (toHero.sqrMagnitude > 0.01f ? toHero.normalized * Mathf.Min(AncestralTreeBodyRadius * 0.65f, 3.6f) : Vector3.zero) + Vector3.up * 2.3f;
                        SpawnBossHitFeedback(impactPos, World.GiantTree, dealt, element, critVisual, heavy, isSkill, feet);
                        TreeModel?.PlayHit();
                        if (Tree.IsResolved)
                        {
                            PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_arvore_ancestral", PlanetDiscover.Core.Audio.MysticMonsterAction.Death, trunk + Vector3.up * 2.5f, 1.0f);
                            ClearLockedBossTarget();
                            OnTreeResolved();
                        }
                        else
                        {
                            PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_arvore_ancestral", PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, impactPos, 0.72f);
                        }
                    }
                    return dealt;
                }
                case VmBossTargetKind.TreeSoldier:
                {
                    var s = FindTreeSoldierById(index);
                    if (s == null || TreeFight == null) return 0;
                    int raw = HeroHitOnElement(VaelMoraCombatRules.TreeLevel, VaelMoraCombatRules.TreeDef / 2, element, RelativeArc.Front, 1f, Mathf.Max(0.4f, power));
                    int hpBefore = s.Hp;
                    _bossStrikeTreeEv.Clear();
                    TreeFight.DamageSoldier(s, raw, _bossStrikeTreeEv);
                    int dealt = Mathf.Max(0, hpBefore - Mathf.Max(0, s.Hp));
                    for (int i = 0; i < _bossStrikeTreeEv.Count; i++)
                        if (_treeVfx != null) PresentTreeEvent(_bossStrikeTreeEv[i], feet);
                    _bossStrikeTreeEv.Clear();

                    if (dealt > 0)
                    {
                        Vector3 sp = GetTreeSoldierWorldPos(s);
                        Transform st = _treeSoldierGo.TryGetValue(s.Id, out var sgo) && sgo != null ? sgo.transform : null;
                        SpawnBossHitFeedback(sp + Vector3.up * (2.2f * s.Scale), st, dealt, element, _lastHitWasCrit, heavy, isSkill, feet);
                        if (st != null)
                        {
                            var bm = st.GetComponentInChildren<VaelMoraBossModel>(true);
                            if (bm != null && s.Alive) bm.PlayHit();
                        }
                        if (!s.Alive && _lockedBossKind == VmBossTargetKind.TreeSoldier && _lockedBossIndex == s.Id)
                        {
                            ClearLockedBossTarget();
                            _autoRetargetSeconds = _autoHuntChainActive ? Mathf.Max(1.2f, AutoCombatRules.RetargetWindowSeconds) : AutoCombatRules.RetargetWindowSeconds;
                        }
                    }
                    return dealt;
                }
                case VmBossTargetKind.CosmicSerpent:
                {
                    if (World == null || World.SerpentRoot == null || SerpentFight.IsResolved) return 0;
                    if (SerpentFight.Phase == GuardianPhase.Adormecido)
                    {
                        SerpentFight.BeginFight(false);
                        _hud?.Banner(Ui("vaelmora.ui.serpent_fight"), 2.5f);
                        PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_serpente_cosmica", PlanetDiscover.Core.Audio.MysticMonsterAction.Spawn, World.SerpentRoot.position, 1.0f);
                    }
                    if (SerpentFight.Phase == GuardianPhase.Combate && SerpentCombat == null)
                        BeginSerpentCombat(feet);
                    if (SerpentCombat == null || SerpentCombat.Defeated) return 0;

                    int hIdx = ResolveBestSerpentHeadIndex(feet, index);
                    var side = (SerpentSide)Mathf.Clamp(hIdx, 0, 2);
                    int raw = HeroHitOnElement(VaelMoraCombatRules.SerpentLevel, VaelMoraCombatRules.SerpentHeadDef, element, RelativeArc.Front, 1f, Mathf.Max(0.4f, power));
                    int dealt = SerpentCombat.Damage(side, raw);
                    if (dealt > 0)
                    {
                        var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                        Vector3 altarHitPos = SerpentFrontAltarAimPoint() + Vector3.up * 1.4f;
                        Vector3 hitPos = altarHitPos;
                        if (rig != null && rig.Heads != null && hIdx >= 0 && hIdx < rig.Heads.Length && rig.Heads[hIdx] != null)
                        {
                            Vector3 hp = rig.Heads[hIdx].position;
                            float headBlend = 1f - Mathf.InverseLerp(_serpFloorY + SerpentHeadLowStartY, _serpFloorY + SerpentHeadLowEndY, hp.y);
                            hitPos = Vector3.Lerp(altarHitPos, hp + Vector3.up * 1.2f, headBlend);
                        }
                        Transform flashT = SerpentModel != null && SerpentModel.Model != null ? SerpentModel.Model.transform : World.SerpentRoot;
                        bool critVisual = _lastHitWasCrit || (side == SerpentSide.Meio && SerpentCombat.MidDownIsSpecialWindow);
                        SpawnBossHitFeedback(hitPos, flashT, dealt, element, critVisual, heavy, isSkill, feet);
                        SerpentModel?.Model?.PlayHit();
                        if (SerpentCombat.Defeated)
                        {
                            PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_serpente_cosmica", PlanetDiscover.Core.Audio.MysticMonsterAction.Death, hitPos, 1.0f);
                            ClearLockedBossTarget();
                            ResolveSerpentCombat();
                        }
                        else
                        {
                            PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_serpente_cosmica", PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, hitPos, 0.72f);
                        }
                    }
                    return dealt;
                }
                case VmBossTargetKind.ArenaBoss:
                {
                    if (Mode != VmMode.Arena || ArenaFight == null || _arenaDone) return 0;
                    int raw = HeroHitOnElement(VaelMoraCombatRules.CrystalGuardianLevel, VaelMoraCombatRules.CrystalGuardianDef, element, RelativeArc.Front, 1f, Mathf.Max(0.4f, power));
                    if (Vael != null)
                    {
                        int hpBefore = Vael.Fight != null ? Vael.Fight.Hp : 0;
                        bool landed = Vael.HeroStrike(raw, heavy, feet, Mathf.Max(reachMeters, 3.5f), isRanged);
                        if (!landed) return 0;
                        int dealt = Mathf.Max(1, hpBefore - (Vael.Fight != null ? Vael.Fight.Hp : 0));
                        Vector3 impactPos = Vael.Fight != null && Vael.Fight.CrystalVulnerable ? Vael.CrystalPosition : (Vael.BossPosition + Vector3.up * 2.4f);
                        SpawnBossHitFeedback(impactPos, Vael.Model != null ? Vael.Model.transform : null, dealt, element, _lastHitWasCrit, heavy, isSkill, feet, spawnDamagePopup: false);
                        if (Vael.Defeated)
                        {
                            PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_guardiao_cristal", PlanetDiscover.Core.Audio.MysticMonsterAction.Death, impactPos, 1.0f);
                            ClearLockedBossTarget();
                        }
                        else
                        {
                            PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_guardiao_cristal", PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, impactPos, 0.72f);
                        }
                        return dealt;
                    }
                    if (World == null || World.CrystalGuardian == null) return 0;
                    bool wasShield = ArenaFight.ShieldUp;
                    int prevHp = ArenaFight.Hp;
                    float prevShield = ArenaFight.Shield;
                    ArenaFight.ApplyHit(raw, heavy);
                    int dealtCg = Mathf.Max(1, (prevHp - ArenaFight.Hp) + Mathf.RoundToInt(Mathf.Max(0f, prevShield - ArenaFight.Shield)));
                    SpawnBossHitFeedback(World.CrystalGuardian.position + Vector3.up * 2.6f, World.CrystalGuardian, dealtCg, element, _lastHitWasCrit, heavy, isSkill, feet);
                    if (wasShield && !ArenaFight.ShieldUp)
                    {
                        _hud?.Toast(Ui("vaelmora.ui.guardian_shield_broken"), 1.8f);
                        _audio?.Play(_audio.DeepImpact, 1f, 1.2f);
                        if (GuardianBoss != null) GuardianBoss.PlayStagger();
                    }
                    else if (GuardianBoss != null)
                    {
                        GuardianBoss.PlayHit();
                    }
                    if (ArenaFight.Defeated)
                    {
                        PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_guardiao_cristal", PlanetDiscover.Core.Audio.MysticMonsterAction.Death, World.CrystalGuardian.position, 1.0f);
                        ClearLockedBossTarget();
                        OnArenaGuardianDefeated();
                    }
                    return dealtCg;
                }
                default:
                    return 0;
            }
        }

        private void SpawnBossHitFeedback(
            Vector3 impactPos,
            Transform flashTarget,
            int dealt,
            ElementType element,
            bool isCrit,
            bool heavy,
            bool isSkill,
            Vector3 heroFeet,
            bool spawnDamagePopup = true)
        {
            if (spawnDamagePopup && dealt > 0)
            {
                RelativeArc? bossArc = flashTarget != null
                    ? TacticalTerrainRules.ComputeArc(heroFeet.x, heroFeet.z, flashTarget.position.x, flashTarget.position.z, flashTarget.eulerAngles.y)
                    : (RelativeArc?)null;
                var popKind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
                FloatingDamageNumberSystem.Spawn(impactPos, dealt, popKind, isCrit, attackArc: bossArc);
                if (_lastWetElementalMod.IsModified && !string.IsNullOrEmpty(_lastWetElementalMod.ShortTagPt))
                    FloatingDamageNumberSystem.Spawn(impactPos + Vector3.up * 0.85f, 0,
                        _lastWetElementalMod.Affinity == WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                        false, false, _lastWetElementalMod.ShortTagPt);
            }
            if (Application.isPlaying)
            {
                VisceralCombatImpactController.PlayStaggeredHitSequence(
                    impactPos, heroFeet, element, isCrit,
                    spawnBlood: false,
                    intensity: isSkill ? 1.30f : (heavy ? 1.20f : 1.05f),
                    allowHitStop: false);
                if (flashTarget != null)
                    TargetHitFlash.Flash(flashTarget, isCrit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, isCrit || heavy ? 0.12f : 0.09f);
                float stop = isCrit ? 0.065f : (heavy || isSkill ? 0.050f : 0.036f);
                HD2DCameraRig.TriggerGlobalHitStop(stop);
                SkillWorldVfx.Impact(
                    impactPos, impactPos.y - 1.2f,
                    isCrit ? new Color(1.0f, 0.85f, 0.25f) : new Color(0.45f, 0.90f, 1.0f),
                    Color.white, isCrit ? 1.2f : 0.9f, 1.2f);
            }
            _audio?.Play(_audio.Impact, heavy ? 0.92f : 0.70f, isCrit ? 1.15f : (heavy ? 0.85f : 1.0f));
        }

        // ================================================================ Ataque Básico + Skills [1–8] direcionados ao Boss
        private void StartSurfaceBasicStrikeOnBoss(VmBossTargetKind kind, int index)
        {
            float basicInterval = HeroBasicAttackInterval;
            _atkCd = basicInterval;
            float safeWin = CombatFluidityRules.ComputeSafeComboWindowSeconds(basicInterval, 1.45f);
            bool chained = _sinceLastBasic <= safeWin && _comboStep >= 0;
            _comboStep = AttackTimingRules.NextComboStep(_comboStep, _sinceLastBasic, basicInterval, AttackTimingRules.BasicAttackChainLength);
            _sinceLastBasic = 0f;
            _comboWindowT = safeWin;
            bool finisher = AttackTimingRules.IsFourHitFinisher(_comboStep);
            string tag = "basic_" + (_comboStep + 1);
            LastCastSkillId = tag;

            var profile = ResolveHeroBasicWeaponProfile();
            bool isRanged = profile != null && profile.IsRanged;
            float strikeReach = Mathf.Max(3.8f, profile != null ? profile.ReachMeters : 3.8f);
            ElementType elem = isRanged ? profile.ImpactElement : ElementType.Physical;

            Vector3 feetNow = _hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero;
            Vector3 aim = TryGetBossTargetInfo(kind, index, feetNow, out _, out Vector3 bossAim, out _, out _, out _)
                ? bossAim
                : ResolveAttackAimPoint(strikeReach);

            float impact = isRanged ? CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(finisher ? 0.24f : 0.18f)) : (finisher ? CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(0.44f)) : LightImpact);
            if (_heroAnim != null)
            {
                _heroAnim.SyncBasicVisualComboStep(_comboStep - 1, AttackTimingRules.BasicAttackChainLength);
                string clip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(_heroAnim, _comboStep, profile, out var st, _heroUnit?.EquippedWeaponId);
                float blend = chained ? HeroAnimationController.IntraComboBlendSeconds : HeroAnimationController.StrikeBlendSeconds;
                var info = _heroAnim.PlayTimedAction(clip, st, impact, tag, aim, blend, CombatTuning.PlayerAdjustedPlayback(CombatTuning.FasterPlayback(0.55f)), CombatTuning.PlayerAdjustedPlayback(CombatTuning.FasterPlayback(2.2f)), CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(isRanged ? 0.85f : 1.05f)));
                if (info.Valid) impact = info.ImpactSeconds;
                if (profile != null)
                {
                    var fw = AttackFootworkRules.ForWeapon(profile.WeaponKind, profile.IsTwoHanded, _comboStep, _heroAnim.EquippedGunFamily == GunFamily.Pistol);
                    _heroAnim.BeginAttackFootwork(
                        fw,
                        aim,
                        info.Valid ? info.DurationSeconds : basicInterval,
                        isRanged ? 3.2f : 1.5f,
                        isRanged ? 0f : Mathf.Max(2.6f, strikeReach * 0.90f),
                        (x0, z0, x1, z1) => IsPetPointWalkableInVaelMora(new Vector3(x1, feetNow.y, z1)));
                }
            }
            if (!isRanged && SamuraiFlameBladeRules.ShouldUseSamuraiFlame(_heroUnit?.ArcanaClassId))
            {
                _heroWeapon?.TriggerVolumetricFlameSwing(SamuraiFlameBladeRules.ResolveForBasicStrike(_comboStep), impact + 0.22f);
            }
            else
            {
                Color? trailTint = isRanged ? new Color(profile.PrimaryR, profile.PrimaryG, profile.PrimaryB) : (Color?)null;
                _heroWeapon?.TriggerWeaponSwingTrail(impact + 0.16f, trailTint, finisher ? 1.22f : 1.0f);
            }

            float power = AttackTimingRules.FourHitComboPowerMultiplier(_comboStep);
            int capturedStep = _comboStep;
            Vector3 capturedFeet = _hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero;
            _vmPendingHits.Add(new VmPendingHit
            {
                Timer = impact,
                Apply = () =>
                {
                    if (Mode == VmMode.Dead || _hero == null) return;
                    Vector3 curFeet = _hero.position - Vector3.up * _heroFoot;

                    if (isRanged)
                    {
                        if (IsBossTargetValid(kind, index) && IsBossInStrikeReach(kind, index, curFeet, strikeReach + 4.5f, wasInReach: true))
                        {
                            Vector3 curAim = TryGetBossTargetInfo(kind, index, curFeet, out _, out Vector3 liveAim, out _, out _, out _) ? liveAim : aim;
                            var runner = WeaponBasicProjectileRunner.EnsureFor(this);
                            if (runner == null)
                            {
                                ApplyHeroDamageToBoss(kind, index, power, isSkill: false, heavy: finisher, elem, isRanged: true, reachMeters: strikeReach);
                                TryDamageJackpotFromTargetedBasic(strikeReach, true, power, finisher);
                                return;
                            }

                            runner.LaunchWeaponBurst(
                                profile,
                                useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(_hero, _heroWeapon, _heroAnim, profile, curAim, useOffHand),
                                curAim,
                                () =>
                                {
                                    if (!IsBossTargetValid(kind, index) || _hero == null) return null;
                                    Vector3 f = _hero.position - Vector3.up * _heroFoot;
                                    return TryGetBossTargetInfo(kind, index, f, out _, out Vector3 live, out _, out _, out _) ? live : (Vector3?)null;
                                },
                                (shotIdx, totalShots, _) =>
                                {
                                    if (Mode == VmMode.Dead || _hero == null || !IsBossTargetValid(kind, index)) return;
                                    float shotPower = totalShots > 1 ? power * (1.12f / totalShots) : power;
                                    ApplyHeroDamageToBoss(kind, index, shotPower, isSkill: false, heavy: finisher && shotIdx == totalShots - 1, elem, isRanged: true, reachMeters: strikeReach + 6.0f);
                                    Vector3 impactAt = _.sqrMagnitude > 0.0001f ? _ : curAim;
                                    TryDamageJackpotAlongSegment(capturedFeet, impactAt, 0.9f, shotPower, finisher && shotIdx == totalShots - 1);
                                },
                                capturedStep);
                        }
                        else
                        {
                            ResolveHeroStrikeSurface(curFeet, finisher);
                        }
                        return;
                    }

                    if (IsBossTargetValid(kind, index) && IsBossInStrikeReach(kind, index, curFeet, strikeReach, wasInReach: true))
                    {
                        ApplyHeroDamageToBoss(kind, index, power, isSkill: false, heavy: finisher, elem, isRanged: false, reachMeters: strikeReach);
                        TryDamageJackpotFromTargetedBasic(strikeReach, false, power, finisher);
                    }
                    else
                    {
                        ResolveHeroStrikeSurface(curFeet, finisher);
                    }
                }
            });
        }

        private void ExecuteTypedSurfaceSkillOnBoss(int slotIndex, ClassSkillBarSlotData s, VmBossTargetKind kind, int index, bool alreadyPaid = false)
        {
            if (_hero == null || !IsBossTargetValid(kind, index)) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            if (!TryGetBossTargetInfo(kind, index, feet, out Vector3 worldPos, out Vector3 aimPoint, out float bodyRadius, out _, out _))
                return;

            if (!alreadyPaid) PaySkillCostAndCooldown(slotIndex, s);
            _atkCd = CombatFluidityRules.ComputePostSkillBasicCooldown(LightCooldown, 0.35f);

            var spec = SkillDeliveryRules.ForSlot(s);
            Vector3 dir = Flat(worldPos - feet);
            if (dir.sqrMagnitude < 0.001f) dir = _hero.forward;
            dir.y = 0f; dir.Normalize();

            float impact = PlayVmSkillGesture(s.SkillId, aimPoint, s.Element);
            if (Application.isPlaying)
            {
                AetherMagicArtEffect3DController.PlaySkillEffect(s.SkillId, _hero.position + Vector3.up, aimPoint, this);
                SpawnVmArchetypeSkillVfx(s, aimPoint, Mathf.Max(2.2f, spec.VisualRadiusMeters), 1.05f);
            }

            bool isHeavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            float skillReach = Mathf.Max(3.5f, ResolveHeroSlotRangeMeters(s));
            bool isRanged = skillReach >= 6f;

            if (SpecialCosmicMageClassSystem.IsDualMeteorSkill(s.SkillId) && Application.isPlaying)
                DualLightDarkMeteorVfx.Spawn(worldPos);

            switch (spec.Type)
            {
                case SkillDeliveryType.AreaAroundSelf:
                {
                    Vector3 c = feet;
                    ShowVmRingTelegraph(s.SkillId, c, spec.VisualRadiusMeters, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => ApplySurfaceAreaSkill(s, spec, c) });
                    break;
                }
                case SkillDeliveryType.AreaAtTarget:
                case SkillDeliveryType.GroundTarget:
                {
                    Vector3 c = worldPos;
                    ShowVmRingTelegraph(s.SkillId, c, spec.VisualRadiusMeters, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => ApplySurfaceAreaSkill(s, spec, c) });
                    break;
                }
                case SkillDeliveryType.Cone:
                {
                    ShowVmConeTelegraph(s.SkillId, feet, dir, spec.RangeMeters, spec.ConeCosHalfAngle, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => ApplySurfaceConeSkill(s, spec, dir) });
                    break;
                }
                case SkillDeliveryType.LineBeam:
                {
                    Vector3 end = feet + dir * Mathf.Max(spec.RangeMeters, Vector3.Distance(Flat(feet), Flat(worldPos)));
                    ShowVmLineTelegraph(s.SkillId, feet, end, spec.HalfWidthMeters, impact);
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => ApplySurfaceLineSkill(s, spec, dir) });
                    break;
                }
                case SkillDeliveryType.Projectile:
                {
                    Vector3 end = feet + dir * (spec.RangeMeters + 1f);
                    ShowVmLineTelegraph(s.SkillId, feet, end, 0.12f, impact);
                    Vector3 capturedAim = aimPoint;
                    _vmPendingHits.Add(new VmPendingHit { Timer = impact, Apply = () => SpawnVmProjectileAt(s, spec, capturedAim) });
                    break;
                }
                case SkillDeliveryType.Dash:
                {
                    Vector3 stopPos = worldPos - dir * Mathf.Max(1.6f, bodyRadius + 1.1f);
                    ShowVmLineTelegraph(s.SkillId, feet, stopPos, 0.35f, impact * 0.6f);
                    _vmPendingHits.Add(new VmPendingHit
                    {
                        Timer = impact * 0.45f,
                        Apply = () => TryMoveHeroSafelyTo(stopPos, worldPos)
                    });
                    _vmPendingHits.Add(new VmPendingHit
                    {
                        Timer = impact,
                        Apply = () =>
                        {
                            if (Mode == VmMode.Dead || !IsBossTargetValid(kind, index)) return;
                            ApplyHeroDamageToBoss(kind, index, Mathf.Max(0.8f, s.PowerMultiplier), true, isHeavy, s.Element, isRanged, skillReach);
                        }
                    });
                    break;
                }
                default: // Single / BlinkStrike (inclui multi-golpe)
                {
                    int hits = Mathf.Clamp(SkillHitRules.ParseExactHitCount(s.Description), 1, 5);
                    float perHitPower = Mathf.Max(0.6f, s.PowerMultiplier) / hits;
                    for (int k = 0; k < hits; k++)
                    {
                        bool lastPart = k == hits - 1;
                        _vmPendingHits.Add(new VmPendingHit
                        {
                            Timer = impact + k * 0.11f,
                            Apply = () =>
                            {
                                if (Mode == VmMode.Dead || !IsBossTargetValid(kind, index)) return;
                                ApplyHeroDamageToBoss(kind, index, perHitPower, true, isHeavy && lastPart, s.Element, isRanged, skillReach);
                            }
                        });
                    }
                    break;
                }
            }
        }

        private void SpawnVmProjectileAt(ClassSkillBarSlotData s, SkillDeliverySpec spec, Vector3 aimWorldPos)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            Vector3 dir = Flat(aimWorldPos - feet);
            if (dir.sqrMagnitude < 0.001f) dir = _hero.forward;
            dir.y = 0f; dir.Normalize();

            var chor = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
            Color primary = chor != null ? chor.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            Color secondary = chor != null ? chor.SecondaryColor : Color.white;
            float scale = chor != null ? chor.Scale : 1f;

            var lr = TakeVmLine(s.SkillId, false);
            if (lr != null) { lr.positionCount = 2; lr.loop = false; }

            _vmProjectiles.Add(new VmSkillProjectile
            {
                Slot = s,
                Spec = spec,
                Pos = feet,
                Dir = dir,
                Left = spec.RangeMeters + 4f,
                Lr = lr,
                Vfx = Application.isPlaying ? SkillWorldVfx.SpawnProjectile(feet + Vector3.up * 1.1f, dir, primary, secondary, scale) : null
            });
        }

        // ================================================================ Acertos de Área / Cone / Linha / Projétil em Bosses!
        private void ApplySurfaceBossAreaDamage(ClassSkillBarSlotData s, SkillDeliverySpec spec, Vector3 center)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            bool heavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            float power = Mathf.Max(0.75f, s.PowerMultiplier);
            float r = Mathf.Max(1.5f, spec.RadiusMeters);
            Vector2 c2 = new Vector2(center.x, center.z);

            if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
            {
                for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                {
                    var sol = TreeFight.Soldiers[i];
                    if (sol == null || !sol.Alive) continue;
                    Vector3 sp = GetTreeSoldierWorldPos(sol);
                    if (AutoCombatRules.SurfaceDistance(c2, new Vector2(sp.x, sp.z), 0.95f * sol.Scale) <= r)
                        ApplyHeroDamageToBoss(VmBossTargetKind.TreeSoldier, sol.Id, power, true, heavy, s.Element, isRanged: r >= 6f, reachMeters: r);
                }
            }
            if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1))
            {
                Vector3 tp = World.GiantTree.position;
                if (AutoCombatRules.SurfaceDistance(c2, new Vector2(tp.x, tp.z), AncestralTreeBodyRadius) <= r + 1.0f)
                    ApplyHeroDamageToBoss(VmBossTargetKind.AncestralTree, 0, power, true, heavy, s.Element, isRanged: r >= 6f, reachMeters: r);
            }
            if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1))
            {
                Vector3 feet = _hero.position - Vector3.up * _heroFoot;
                if (TryGetBossTargetInfo(VmBossTargetKind.CosmicSerpent, -1, feet, out Vector3 sp, out _, out float sr, out _, out _))
                {
                    if (AutoCombatRules.SurfaceDistance(c2, new Vector2(sp.x, sp.z), sr) <= r + 2.5f)
                        ApplyHeroDamageToBoss(VmBossTargetKind.CosmicSerpent, -1, power, true, heavy, s.Element, isRanged: true, reachMeters: Mathf.Max(r, spec.RangeMeters));
                }
            }
            if (IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1))
            {
                Vector3 bp = Vael != null ? Vael.BossPosition : World.CrystalGuardian.position;
                float br = Vael != null ? VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.26f : ArenaGuardianBodyRadius;
                if (AutoCombatRules.SurfaceDistance(c2, new Vector2(bp.x, bp.z), br) <= r + 1.5f)
                    ApplyHeroDamageToBoss(VmBossTargetKind.ArenaBoss, 0, power, true, heavy, s.Element, isRanged: spec.RangeMeters >= 6f, reachMeters: Mathf.Max(r, spec.RangeMeters));
            }
        }

        private void ApplySurfaceBossConeDamage(ClassSkillBarSlotData s, SkillDeliverySpec spec, Vector3 origin, Vector3 dir)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            bool heavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            float power = Mathf.Max(0.75f, s.PowerMultiplier);
            Vector2 o2 = new Vector2(origin.x, origin.z);
            Vector2 d2 = new Vector2(dir.x, dir.z).normalized;

            bool InCone(Vector3 pos, float bodyR)
            {
                Vector2 to = new Vector2(pos.x, pos.z) - o2;
                float dist = to.magnitude;
                if (dist - bodyR > spec.RangeMeters) return false;
                if (dist <= bodyR + 0.5f) return true;
                return Vector2.Dot(to / dist, d2) >= spec.ConeCosHalfAngle - 0.12f;
            }

            if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
            {
                for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                {
                    var sol = TreeFight.Soldiers[i];
                    if (sol == null || !sol.Alive) continue;
                    if (InCone(GetTreeSoldierWorldPos(sol), 0.95f * sol.Scale))
                        ApplyHeroDamageToBoss(VmBossTargetKind.TreeSoldier, sol.Id, power, true, heavy, s.Element, isRanged: spec.RangeMeters >= 6f, reachMeters: spec.RangeMeters);
                }
            }
            if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1) && InCone(World.GiantTree.position, AncestralTreeBodyRadius))
                ApplyHeroDamageToBoss(VmBossTargetKind.AncestralTree, 0, power, true, heavy, s.Element, isRanged: spec.RangeMeters >= 6f, reachMeters: spec.RangeMeters);

            if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1)
                && TryGetBossTargetInfo(VmBossTargetKind.CosmicSerpent, -1, origin, out Vector3 sp, out _, out float sr, out _, out _)
                && InCone(sp, sr + 2f))
                ApplyHeroDamageToBoss(VmBossTargetKind.CosmicSerpent, -1, power, true, heavy, s.Element, isRanged: true, reachMeters: spec.RangeMeters);

            if (IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1))
            {
                Vector3 bp = Vael != null ? Vael.BossPosition : World.CrystalGuardian.position;
                float br = Vael != null ? VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.26f : ArenaGuardianBodyRadius;
                if (InCone(bp, br))
                    ApplyHeroDamageToBoss(VmBossTargetKind.ArenaBoss, 0, power, true, heavy, s.Element, isRanged: spec.RangeMeters >= 6f, reachMeters: spec.RangeMeters);
            }
        }

        private void ApplySurfaceBossLineDamage(ClassSkillBarSlotData s, SkillDeliverySpec spec, Vector3 origin, Vector3 dir)
        {
            if (Mode == VmMode.Dead || _hero == null) return;
            bool heavy = VaelMoraCombatRules.IsHeavySkill(s.PowerMultiplier) || s.AppliesKnockback;
            float power = Mathf.Max(0.75f, s.PowerMultiplier);
            Vector2 o2 = new Vector2(origin.x, origin.z);
            Vector2 d2 = new Vector2(dir.x, dir.z).normalized;

            bool OnLine(Vector3 pos, float bodyR)
            {
                Vector2 to = new Vector2(pos.x, pos.z) - o2;
                float along = Vector2.Dot(to, d2);
                if (along < -bodyR || along > spec.RangeMeters + bodyR) return false;
                float perp = Mathf.Abs(to.x * d2.y - to.y * d2.x);
                return perp <= spec.HalfWidthMeters + bodyR;
            }

            if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
            {
                for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                {
                    var sol = TreeFight.Soldiers[i];
                    if (sol == null || !sol.Alive) continue;
                    if (OnLine(GetTreeSoldierWorldPos(sol), 0.95f * sol.Scale))
                        ApplyHeroDamageToBoss(VmBossTargetKind.TreeSoldier, sol.Id, power, true, heavy, s.Element, isRanged: true, reachMeters: spec.RangeMeters);
                }
            }
            if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1) && OnLine(World.GiantTree.position, AncestralTreeBodyRadius))
                ApplyHeroDamageToBoss(VmBossTargetKind.AncestralTree, 0, power, true, heavy, s.Element, isRanged: true, reachMeters: spec.RangeMeters);

            if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1)
                && TryGetBossTargetInfo(VmBossTargetKind.CosmicSerpent, -1, origin, out Vector3 sp, out _, out float sr, out _, out _)
                && OnLine(sp, sr + 2f))
                ApplyHeroDamageToBoss(VmBossTargetKind.CosmicSerpent, -1, power, true, heavy, s.Element, isRanged: true, reachMeters: spec.RangeMeters);

            if (IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1))
            {
                Vector3 bp = Vael != null ? Vael.BossPosition : World.CrystalGuardian.position;
                float br = Vael != null ? VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.26f : ArenaGuardianBodyRadius;
                if (OnLine(bp, br))
                    ApplyHeroDamageToBoss(VmBossTargetKind.ArenaBoss, 0, power, true, heavy, s.Element, isRanged: true, reachMeters: spec.RangeMeters);
            }
        }

        private bool TryHitBossAlongProjectileSegment(Vector3 segA, Vector3 segB, float halfWidth, out VmBossTargetKind hitKind, out int hitIdx, out Vector3 hitAt)
        {
            hitKind = VmBossTargetKind.None;
            hitIdx = -1;
            hitAt = segB;
            Vector2 a = new Vector2(segA.x, segA.z);
            Vector2 b = new Vector2(segB.x, segB.z);
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(1e-6f, ab.sqrMagnitude);

            bool HitsCircle(Vector3 pos, float r)
            {
                Vector2 p = new Vector2(pos.x, pos.z);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                Vector2 closest = a + ab * t;
                return Vector2.Distance(closest, p) <= r + halfWidth;
            }

            if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
            {
                for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                {
                    var sol = TreeFight.Soldiers[i];
                    if (sol == null || !sol.Alive) continue;
                    Vector3 sp = GetTreeSoldierWorldPos(sol);
                    if (HitsCircle(sp, 0.95f * sol.Scale))
                    {
                        hitKind = VmBossTargetKind.TreeSoldier;
                        hitIdx = sol.Id;
                        hitAt = sp;
                        return true;
                    }
                }
            }
            if (IsBossTargetValid(VmBossTargetKind.AncestralTree, -1) && HitsCircle(World.GiantTree.position, AncestralTreeBodyRadius))
            {
                hitKind = VmBossTargetKind.AncestralTree;
                hitIdx = 0;
                hitAt = World.GiantTree.position;
                return true;
            }
            if (IsBossTargetValid(VmBossTargetKind.CosmicSerpent, -1))
            {
                Vector3 feet = _hero != null ? _hero.position - Vector3.up * _heroFoot : segA;
                if (TryGetBossTargetInfo(VmBossTargetKind.CosmicSerpent, -1, feet, out Vector3 sp, out _, out float sr, out _, out _) && HitsCircle(sp, sr + 2f))
                {
                    hitKind = VmBossTargetKind.CosmicSerpent;
                    hitIdx = -1;
                    hitAt = sp;
                    return true;
                }
            }
            if (IsBossTargetValid(VmBossTargetKind.ArenaBoss, -1))
            {
                Vector3 bp = Vael != null ? Vael.BossPosition : World.CrystalGuardian.position;
                float br = Vael != null ? VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.26f : ArenaGuardianBodyRadius;
                if (HitsCircle(bp, br))
                {
                    hitKind = VmBossTargetKind.ArenaBoss;
                    hitIdx = 0;
                    hitAt = bp;
                    return true;
                }
            }
            return false;
        }
    }
}
