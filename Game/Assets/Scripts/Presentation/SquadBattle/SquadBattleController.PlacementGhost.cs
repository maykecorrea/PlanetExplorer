using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Ghost Placement 3D nivel WC3 / StarCraft 2:
    /// - Avaliacao por tile via SquadPlacementRules.Evaluate (Emerald=Ok, Crimson=Bloqueado/Ocupado, Amber=Nevoa/LinhaMineral, Magenta=Inimigo).
    /// - Aneis 3D de alcance (AttackRange, SplashRadius interno, AuraOrGatherRadius).
    /// - Linhas 3D de vinculo para ResourceLinks proximos (cristais/metais).
    /// - Marcadores numerados 3D para fila Shift de construcoes pendentes dos coletores.
    /// - Feixe 3D de Rally Point conectando o predio selecionado ate o ponto de encontro.
    /// </summary>
    public sealed partial class SquadBattleController
    {
        private static readonly Color GhostEmerald = new Color(0.16f, 0.96f, 0.56f, 0.48f);
        private static readonly Color GhostCrimson = new Color(0.98f, 0.22f, 0.28f, 0.54f);
        private static readonly Color GhostAmber = new Color(0.98f, 0.74f, 0.18f, 0.52f);
        private static readonly Color GhostMagenta = new Color(0.90f, 0.26f, 0.96f, 0.54f);

        private GameObject _ghost;
        private string _ghostId;
        private readonly List<GameObject> _ghostTiles = new List<GameObject>();
        private readonly List<Renderer> _ghostRenderers = new List<Renderer>();
        private Material _ghostOkMat, _ghostCrimsonMat, _ghostAmberMat, _ghostMagentaMat;
        private Material _tileOkMat, _tileCrimsonMat, _tileAmberMat, _tileMagentaMat;
        private Material _ringAttackMat, _ringSplashMat, _ringAuraMat;
        private Material _resourceLinkMat;
        private Material _rallyBeamMat;
        private Material _shiftMarkerMat;

        private GameObject _ringAttackGo, _ringSplashGo, _ringAuraGo;
        private readonly List<LineRenderer> _resourceLinkLines = new List<LineRenderer>();
        private readonly List<GameObject> _shiftQueueMarkers = new List<GameObject>();
        private LineRenderer _rallyBeam;

        private void EnsureGhostMaterials()
        {
            if (_ghostOkMat == null)
                _ghostOkMat = SquadVisualKit.CreateOwnedTransparent(GhostEmerald, null, false, 10);
            if (_ghostCrimsonMat == null)
                _ghostCrimsonMat = SquadVisualKit.CreateOwnedTransparent(GhostCrimson, null, false, 10);
            if (_ghostAmberMat == null)
                _ghostAmberMat = SquadVisualKit.CreateOwnedTransparent(GhostAmber, null, false, 10);
            if (_ghostMagentaMat == null)
                _ghostMagentaMat = SquadVisualKit.CreateOwnedTransparent(GhostMagenta, null, false, 10);

            if (_tileOkMat == null)
                _tileOkMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.18f, 0.96f, 0.52f, 0.48f), null, false, 11);
            if (_tileCrimsonMat == null)
                _tileCrimsonMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.98f, 0.20f, 0.26f, 0.55f), null, false, 11);
            if (_tileAmberMat == null)
                _tileAmberMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.98f, 0.72f, 0.16f, 0.54f), null, false, 11);
            if (_tileMagentaMat == null)
                _tileMagentaMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.92f, 0.24f, 0.96f, 0.56f), null, false, 11);

            if (_ringAttackMat == null)
                _ringAttackMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.32f, 0.92f, 1.0f, 0.78f), SquadVisualKit.RingTexture, true, 14);
            if (_ringSplashMat == null)
                _ringSplashMat = SquadVisualKit.CreateOwnedTransparent(new Color(1.0f, 0.48f, 0.22f, 0.85f), SquadVisualKit.RingTexture, true, 15);
            if (_ringAuraMat == null)
                _ringAuraMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.28f, 0.98f, 0.64f, 0.74f), SquadVisualKit.RingTexture, true, 13);
            if (_resourceLinkMat == null)
                _resourceLinkMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.36f, 0.96f, 1.0f, 0.90f), null, true, 16);
            if (_rallyBeamMat == null)
                _rallyBeamMat = SquadVisualKit.CreateOwnedTransparent(new Color(1.0f, 0.82f, 0.34f, 0.90f), null, true, 17);
            if (_shiftMarkerMat == null)
                _shiftMarkerMat = SquadVisualKit.CreateOwnedTransparent(new Color(0.32f, 0.88f, 1.0f, 0.45f), SquadVisualKit.RingTexture, true, 12);
        }

        private Material GhostMatForReason(SquadPlacementFailReason reason)
        {
            switch (reason)
            {
                case SquadPlacementFailReason.Ok:
                    return _ghostOkMat;
                case SquadPlacementFailReason.FogUnexplored:
                case SquadPlacementFailReason.TooCloseToMineralLine:
                    return _ghostAmberMat;
                case SquadPlacementFailReason.BlockedByEnemyUnit:
                    return _ghostMagentaMat;
                default:
                    return _ghostCrimsonMat;
            }
        }

        private Material TileMatForReason(SquadPlacementFailReason reason)
        {
            switch (reason)
            {
                case SquadPlacementFailReason.Ok:
                    return _tileOkMat;
                case SquadPlacementFailReason.FogUnexplored:
                case SquadPlacementFailReason.TooCloseToMineralLine:
                    return _tileAmberMat;
                case SquadPlacementFailReason.BlockedByEnemyUnit:
                    return _tileMagentaMat;
                default:
                    return _tileCrimsonMat;
            }
        }

        private void UpdateGhost(Vector3? ground)
        {
            if (_mode != Mode.Place || !ground.HasValue || Sim == null)
            {
                if (_mode != Mode.Place) DestroyGhost();
                else SetGhostGroupVisible(false);
                return;
            }

            var d = SquadCatalog.Building(_placeId);
            if (d == null)
            {
                DestroyGhost();
                return;
            }

            EnsureGhostMaterials();

            if (_ghost == null || _ghostId != _placeId)
            {
                DestroyGhost();
                EnsureGhostMaterials();
                _ghostId = _placeId;
                _ghost = new GameObject("PlacementGhost");
                _ghost.transform.SetParent(_world, false);
                SquadVisualKit.BuildBuildingVisual(d, _ghost.transform);

                var holoPrefab = Resources.Load<GameObject>(SquadVisualKit.TnBuildGhostHoloPath);
                if (holoPrefab != null)
                {
                    var holo = Instantiate(holoPrefab, _ghost.transform);
                    holo.name = "GhostHoloBase";
                    foreach (var col in holo.GetComponentsInChildren<Collider>(true)) SquadVisualKit.SafeDestroy(col);
                    float fpSize = d.FootprintTiles * SquadGrid.TileSize;
                    SquadVisualKit.FitToFootprint(holo.transform, fpSize * 1.05f, 0.9f);
                }

                _ghostRenderers.Clear();
                foreach (var r in _ghost.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var mats = new Material[Math.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = _ghostOkMat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _ghostRenderers.Add(r);
                }

                int tileCount = d.FootprintTiles * d.FootprintTiles;
                for (int i = 0; i < tileCount; i++)
                    _ghostTiles.Add(SquadVisualKit.GroundQuad("GhostTile_" + i, _world, SquadGrid.TileSize * 0.92f, _tileOkMat, 0.085f));

                _ringAttackGo = SquadVisualKit.GroundQuad("GhostRangeAttack", _world, 1f, _ringAttackMat, 0.065f);
                _ringSplashGo = SquadVisualKit.GroundQuad("GhostRangeSplash", _world, 1f, _ringSplashMat, 0.070f);
                _ringAuraGo = SquadVisualKit.GroundQuad("GhostRangeAura", _world, 1f, _ringAuraMat, 0.060f);

                SetLayerRecursive(_ghost, WorldLayer);
                foreach (var t in _ghostTiles) SetLayerRecursive(t, WorldLayer);
                SetLayerRecursive(_ringAttackGo, WorldLayer);
                SetLayerRecursive(_ringSplashGo, WorldLayer);
                SetLayerRecursive(_ringAuraGo, WorldLayer);
            }

            SetGhostGroupVisible(true);

            var rawPos = new Vec2(ground.Value.x, ground.Value.z);
            var eval = SquadPlacementRules.Evaluate(Sim, Human, _placeId, rawPos);
            Vector3 centerWorld = ToWorld(eval.SnappedCenter);
            _ghost.transform.position = centerWorld;

            // 1. Tiles coloridos individualmente por motivo (Emerald / Crimson / Amber / Magenta)
            for (int i = 0; i < _ghostTiles.Count; i++)
            {
                var q = _ghostTiles[i];
                if (i < eval.Tiles.Count)
                {
                    q.SetActive(true);
                    var ti = eval.Tiles[i];
                    var tc = Sim.Grid.TileCenter(ti.Tx, ti.Tz);
                    q.transform.position = new Vector3(tc.X, 0.085f, tc.Z);
                    var mr = q.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = TileMatForReason(ti.Reason);
                }
                else
                {
                    q.SetActive(false);
                }
            }

            // 2. Material global do fantasma conforme OverallReason + pulso holografico suave
            var activeGhostMat = GhostMatForReason(eval.OverallReason);
            if (activeGhostMat != null)
            {
                Color baseCol = eval.OverallReason == SquadPlacementFailReason.Ok ? GhostEmerald
                    : (eval.OverallReason == SquadPlacementFailReason.FogUnexplored || eval.OverallReason == SquadPlacementFailReason.TooCloseToMineralLine) ? GhostAmber
                    : eval.OverallReason == SquadPlacementFailReason.BlockedByEnemyUnit ? GhostMagenta
                    : GhostCrimson;
                float pulseAlpha = Mathf.Clamp01(baseCol.a + 0.08f * Mathf.Sin(Time.unscaledTime * 4.5f));
                var tint = new Color(baseCol.r, baseCol.g, baseCol.b, pulseAlpha);
                if (activeGhostMat.HasProperty("_BaseColor")) activeGhostMat.SetColor("_BaseColor", tint);
                activeGhostMat.color = tint;
            }
            for (int ri = 0; ri < _ghostRenderers.Count; ri++)
            {
                var r = _ghostRenderers[ri];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats.Length > 0 && mats[0] == activeGhostMat) continue;
                for (int mi = 0; mi < mats.Length; mi++) mats[mi] = activeGhostMat;
                r.sharedMaterials = mats;
            }

            // 3. Aneis 3D de alcance: AttackRange, SplashRadius interno, AuraOrGatherRadius
            SyncPreviewRing(_ringAttackGo, centerWorld, eval.AttackRange, 0.065f);
            SyncPreviewRing(_ringSplashGo, centerWorld, eval.SplashRadius, 0.070f);
            SyncPreviewRing(_ringAuraGo, centerWorld, eval.AuraOrGatherRadius, 0.060f);

            // 4. Linhas 3D de vinculo para ResourceLinks proximos
            SyncResourceLinkLines(centerWorld, eval.ResourceLinks);

            // 5. Dica central detalhada com motivo exato e custo (predios nunca exibem Organica)
            string costStr = d.CostMetals > 0
                ? LocalizationCatalog.T($"{d.CostMinerals} Cristais, {d.CostMetals} Metal", $"{d.CostMinerals} Crystals, {d.CostMetals} Metal")
                : LocalizationCatalog.T($"{d.CostMinerals} Cristais", $"{d.CostMinerals} Crystals");
            if (eval.CanPlace)
            {
                _hud.SetCenterHint(LocalizationCatalog.T(
                    $"{d.NamePt} ({costStr}) - Clique esquerdo confirma | Shift encadeia fila | Botão direito cancela",
                    $"{d.NamePt} ({costStr}) - Left-click confirms | Shift queues | Right-click cancels"));
            }
            else
            {
                string reasonPt = SquadPlacementRules.FailReasonTextPt(eval.OverallReason);
                _hud.SetCenterHint(LocalizationCatalog.T(
                    $"{d.NamePt} ({costStr}) - BLOQUEADO: {reasonPt}",
                    $"{d.NamePt} ({costStr}) - BLOCKED: {reasonPt}"));
            }
        }

        private static void SyncPreviewRing(GameObject ringGo, Vector3 centerWorld, float radius, float y)
        {
            if (ringGo == null) return;
            bool show = radius > 0.25f;
            if (ringGo.activeSelf != show) ringGo.SetActive(show);
            if (!show) return;
            ringGo.transform.position = new Vector3(centerWorld.x, y, centerWorld.z);
            float diameter = radius * 2f;
            ringGo.transform.localScale = new Vector3(diameter, diameter, 1f);
        }

        private void SyncResourceLinkLines(Vector3 originWorld, List<Vec2> links)
        {
            int count = links != null ? links.Count : 0;
            while (_resourceLinkLines.Count < count)
            {
                var go = new GameObject("GhostResourceLink_" + _resourceLinkLines.Count);
                go.transform.SetParent(_world, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.22f;
                lr.endWidth = 0.14f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = _resourceLinkMat;
                lr.startColor = new Color(0.28f, 0.96f, 1f, 0.95f);
                lr.endColor = new Color(1f, 0.86f, 0.34f, 0.88f);
                SetLayerRecursive(go, WorldLayer);
                _resourceLinkLines.Add(lr);
            }

            for (int i = 0; i < _resourceLinkLines.Count; i++)
            {
                var lr = _resourceLinkLines[i];
                if (lr == null) continue;
                bool active = i < count;
                if (lr.gameObject.activeSelf != active) lr.gameObject.SetActive(active);
                if (!active) continue;
                var lp = links[i];
                lr.SetPosition(0, new Vector3(originWorld.x, 0.45f, originWorld.z));
                lr.SetPosition(1, new Vector3(lp.X, 0.55f, lp.Z));
            }
        }

        private void SetGhostGroupVisible(bool visible)
        {
            if (_ghost != null && _ghost.activeSelf != visible) _ghost.SetActive(visible);
            for (int i = 0; i < _ghostTiles.Count; i++)
                if (_ghostTiles[i] != null && _ghostTiles[i].activeSelf != visible) _ghostTiles[i].SetActive(visible);
            if (!visible)
            {
                if (_ringAttackGo != null) _ringAttackGo.SetActive(false);
                if (_ringSplashGo != null) _ringSplashGo.SetActive(false);
                if (_ringAuraGo != null) _ringAuraGo.SetActive(false);
                for (int i = 0; i < _resourceLinkLines.Count; i++)
                    if (_resourceLinkLines[i] != null) _resourceLinkLines[i].gameObject.SetActive(false);
            }
        }

        private void DestroyGhost()
        {
            if (_ghost != null) SquadVisualKit.SafeDestroy(_ghost);
            _ghost = null;
            _ghostId = null;
            _ghostRenderers.Clear();

            foreach (var t in _ghostTiles) if (t != null) SquadVisualKit.SafeDestroy(t);
            _ghostTiles.Clear();

            if (_ringAttackGo != null) { SquadVisualKit.SafeDestroy(_ringAttackGo); _ringAttackGo = null; }
            if (_ringSplashGo != null) { SquadVisualKit.SafeDestroy(_ringSplashGo); _ringSplashGo = null; }
            if (_ringAuraGo != null) { SquadVisualKit.SafeDestroy(_ringAuraGo); _ringAuraGo = null; }

            foreach (var lr in _resourceLinkLines) if (lr != null) SquadVisualKit.SafeDestroy(lr.gameObject);
            _resourceLinkLines.Clear();
        }

        // ── Marcadores numerados 3D para fila Shift de obras pendentes ──────

        private void RefreshQueuedBuildMarkers()
        {
            if (Sim == null || _world == null) return;
            EnsureGhostMaterials();

            var pending = new List<(Vec2 pos, int fp, int index)>();
            int idx = 1;
            foreach (var e in Sim.Entities)
            {
                if (!e.Alive || e.Faction != Human || !e.IsWorker) continue;
                if (e.Order.Type == SquadOrderType.Build)
                {
                    var def = SquadCatalog.Building(e.Order.BuildingId);
                    pending.Add((e.Order.Point, def != null ? def.FootprintTiles : 2, idx++));
                }
                for (int qi = 0; qi < e.Queue.Count; qi++)
                {
                    var q = e.Queue[qi];
                    if (q.Type != SquadOrderType.Build) continue;
                    var def = SquadCatalog.Building(q.BuildingId);
                    pending.Add((q.Point, def != null ? def.FootprintTiles : 2, idx++));
                }
            }

            while (_shiftQueueMarkers.Count < pending.Count)
            {
                var root = new GameObject("ShiftBuildMarker_" + _shiftQueueMarkers.Count);
                root.transform.SetParent(_world, false);
                var pad = SquadVisualKit.GroundQuad("Pad", root.transform, 1f, _shiftMarkerMat, 0.09f);
                var lblGo = new GameObject("NumLabel");
                lblGo.transform.SetParent(root.transform, false);
                lblGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                var tm = lblGo.AddComponent<TextMesh>();
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontSize = 48;
                tm.characterSize = 0.22f;
                tm.color = new Color(0.95f, 0.98f, 1f, 1f);
                SetLayerRecursive(root, WorldLayer);
                _shiftQueueMarkers.Add(root);
            }

            for (int i = 0; i < _shiftQueueMarkers.Count; i++)
            {
                var m = _shiftQueueMarkers[i];
                if (m == null) continue;
                bool active = i < pending.Count;
                if (m.activeSelf != active) m.SetActive(active);
                if (!active) continue;
                var item = pending[i];
                m.transform.position = new Vector3(item.pos.X, 0f, item.pos.Z);
                var padT = m.transform.Find("Pad");
                if (padT != null)
                {
                    float sz = item.fp * SquadGrid.TileSize * 0.96f;
                    padT.localScale = new Vector3(sz, sz, 1f);
                }
                var lblT = m.transform.Find("NumLabel");
                if (lblT != null)
                {
                    var tm = lblT.GetComponent<TextMesh>();
                    if (tm != null) tm.text = item.index.ToString();
                    if (_cam != null && _cam.Cam != null)
                        lblT.rotation = _cam.Cam.transform.rotation;
                }
            }
        }

        // ── Feixe 3D de Rally Point (predio selecionado -> RallyPoint) ───────

        private void UpdateRallyBeam()
        {
            if (Sim == null || _world == null || ActiveSelection == null)
            {
                if (_rallyBeam != null) _rallyBeam.gameObject.SetActive(false);
                return;
            }
            var prim = ActiveSelection.Primary(Sim, _subgroup);
            bool show = prim != null && prim.Alive && prim.IsBuilding && prim.Faction == Human && prim.HasRally && prim.Building.Trains.Length > 0;
            if (!show)
            {
                if (_rallyBeam != null) _rallyBeam.gameObject.SetActive(false);
                return;
            }
            EnsureGhostMaterials();
            if (_rallyBeam == null)
            {
                var go = new GameObject("RallyPointBeam");
                go.transform.SetParent(_world, false);
                _rallyBeam = go.AddComponent<LineRenderer>();
                _rallyBeam.positionCount = 8;
                _rallyBeam.startWidth = 0.24f;
                _rallyBeam.endWidth = 0.14f;
                _rallyBeam.useWorldSpace = true;
                _rallyBeam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _rallyBeam.receiveShadows = false;
                _rallyBeam.sharedMaterial = _rallyBeamMat;
                _rallyBeam.startColor = new Color(0.32f, 0.94f, 1f, 0.90f);
                _rallyBeam.endColor = new Color(1f, 0.86f, 0.34f, 0.95f);
                SetLayerRecursive(go, WorldLayer);
            }
            _rallyBeam.gameObject.SetActive(true);
            Vector3 from = new Vector3(prim.Pos.X, 1.3f, prim.Pos.Z);
            Vector3 to = new Vector3(prim.RallyPoint.X, 0.55f, prim.RallyPoint.Z);
            float dist = Vector3.Distance(from, to);
            float arcH = Mathf.Clamp(dist * 0.12f, 0.8f, 3.8f);
            for (int i = 0; i < 8; i++)
            {
                float t = i / 7f;
                Vector3 pt = Vector3.Lerp(from, to, t);
                pt.y += Mathf.Sin(t * Mathf.PI) * arcH;
                _rallyBeam.SetPosition(i, pt);
            }
        }

        private void DestroyPlacementVisuals()
        {
            DestroyGhost();
            foreach (var m in _shiftQueueMarkers) if (m != null) SquadVisualKit.SafeDestroy(m);
            _shiftQueueMarkers.Clear();
            if (_rallyBeam != null) { SquadVisualKit.SafeDestroy(_rallyBeam.gameObject); _rallyBeam = null; }

            DestroyOwnedMat(ref _ghostOkMat);
            DestroyOwnedMat(ref _ghostCrimsonMat);
            DestroyOwnedMat(ref _ghostAmberMat);
            DestroyOwnedMat(ref _ghostMagentaMat);
            DestroyOwnedMat(ref _tileOkMat);
            DestroyOwnedMat(ref _tileCrimsonMat);
            DestroyOwnedMat(ref _tileAmberMat);
            DestroyOwnedMat(ref _tileMagentaMat);
            DestroyOwnedMat(ref _ringAttackMat);
            DestroyOwnedMat(ref _ringSplashMat);
            DestroyOwnedMat(ref _ringAuraMat);
            DestroyOwnedMat(ref _resourceLinkMat);
            DestroyOwnedMat(ref _rallyBeamMat);
            DestroyOwnedMat(ref _shiftMarkerMat);
        }

        private static void DestroyOwnedMat(ref Material m)
        {
            if (m != null) { SquadVisualKit.SafeDestroy(m); m = null; }
        }
    }
}
