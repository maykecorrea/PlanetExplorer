using System;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Tamanho único do baú no mundo (fechado == aberto) e encaixe do colisor/ponto de interação.
    /// Causa do bug "aberto MUITO maior que o fechado": nas cenas de Khar-Dûn o baú fechado é um prefab
    /// de cenário (escala 0,6747 → 1,1 m de altura) solto fora do Socket_Chest_*, enquanto o aberto era
    /// instanciado DENTRO do socket com escala 1,15 (o mesmo dos baús dinâmicos). As duas malhas têm a mesma
    /// base (2,0 × 1,6 un), então o aberto aparecia 1,7× maior e o fechado nem era escondido.
    /// Agora: o fechado da cena é adotado pelo socket, recebe a escala-mundo do aberto e o aberto copia a pose dele.
    /// </summary>
    public static class TreasureChestModelFit
    {
        /// <summary>Escala-mundo do baú comum (fechado e aberto): 1,631 m × 0,74 = 1,207 m.</summary>
        public const float CommonWorldScale = 0.74f;
        /// <summary>Escala-mundo do Super Baú (mesh único, sem modelo aberto): 1,38 m × 0,95 = 1,311 m.</summary>
        public const float SuperWorldScale = 0.95f;
        /// <summary>Altura do baú comum fechado no mundo (malha 1,631 un × 0,74).</summary>
        public const float CommonClosedHeightMeters = 1.207f;
        /// <summary>Tolerância relativa da base (largura/profundidade) entre fechado e aberto.</summary>
        public const float BaseFootprintTolerance = 0.05f;
        /// <summary>Raio (XZ) para achar o baú fechado de cenário que pertence a um Socket_Chest_*.</summary>
        public const float SceneClosedSearchRadius = 1.6f;
        /// <summary>FBX do baú comum articulado (Blender: fechado com a tampa separada na dobradiça).</summary>
        public const string CommonHingedChestModelName = "treasure_chest_anu_hinged";

        public static float WorldScaleFor(TreasureChestKind kind)
            => kind == TreasureChestKind.Super ? SuperWorldScale : CommonWorldScale;

        public static bool IsClosedCommonChestName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            return n.StartsWith(TreasureChestCatalog.CommonClosedChestModelName, StringComparison.Ordinal)
                   && n.IndexOf("_open", StringComparison.Ordinal) < 0
                   && n.IndexOf("_hinged", StringComparison.Ordinal) < 0
                   && n.IndexOf("_placeholder", StringComparison.Ordinal) < 0;
        }

        /// <summary>Define a escala local para que a escala no MUNDO seja <paramref name="worldScale"/> (uniforme).</summary>
        public static void ApplyUniformWorldScale(Transform t, float worldScale)
        {
            if (t == null) return;
            Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(
                worldScale / Mathf.Max(1e-4f, Mathf.Abs(p.x)),
                worldScale / Mathf.Max(1e-4f, Mathf.Abs(p.y)),
                worldScale / Mathf.Max(1e-4f, Mathf.Abs(p.z)));
        }

        /// <summary>O aberto fica no mesmo pai e com a MESMA pose local do fechado: sem pulo na troca.</summary>
        public static void MatchPose(Transform open, Transform closed)
        {
            if (open == null || closed == null) return;
            if (open.parent != closed.parent) open.SetParent(closed.parent, false);
            open.localPosition = closed.localPosition;
            open.localRotation = closed.localRotation;
            open.localScale = closed.localScale;
        }

        /// <summary>
        /// Procura na cena ativa o baú comum fechado de cenário mais perto de <paramref name="worldPos"/> (XZ),
        /// que ainda não pertença a um baú interativo.
        /// </summary>
        public static Transform FindSceneClosedChestNear(Vector3 worldPos, float radius = SceneClosedSearchRadius)
        {
            Transform best = null;
            float bestD = radius;
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            var roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                var all = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    var t = all[i];
                    if (!IsClosedCommonChestName(t.name)) continue;
                    if (t.GetComponentInParent<TreasureChestInteractable3D>(true) != null) continue;
                    if (t.parent != null && IsClosedCommonChestName(t.parent.name)) continue; // só a raiz do modelo
                    if (Mathf.Abs(t.position.y - worldPos.y) > 2.5f) continue;
                    float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(worldPos.x, worldPos.z));
                    if (d <= bestD)
                    {
                        bestD = d;
                        best = t;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// O socket adota o baú fechado de cenário (vira filho do pivô visual, mantendo a posição no mundo)
        /// e o fechado recebe a escala-mundo do baú comum.
        /// </summary>
        public static Transform AdoptSceneClosedModel(Transform visualRoot, Transform closed, TreasureChestKind kind)
        {
            if (visualRoot == null || closed == null) return null;
            if (closed.parent != visualRoot) closed.SetParent(visualRoot, true);
            // A frente (fechadura) acompanha o socket — o yaw velho do prefab de cenário não prevalece.
            TreasureChestFacingTransforms.AlignModelLocalYawToSocket(closed);
            ApplyUniformWorldScale(closed, WorldScaleFor(kind));
            closed.gameObject.SetActive(true);
            float floorY = SampleChestFloorY(closed.position, closed.position.y, visualRoot, closed, out bool hitFloor);
            if (hitFloor && TryGetMeshBoundsIn(closed, null, out var worldBounds))
            {
                float delta = floorY - worldBounds.min.y;
                if (Mathf.Abs(delta) <= 0.6f && Mathf.Abs(delta) > 0.005f)
                    closed.position += new Vector3(0f, delta, 0f);
            }
            EnsureTexturedMaterials(closed.gameObject, TreasureChestCatalog.CommonClosedChestModelName);
            return closed;
        }

        /// <summary>
        /// Baú sem textura (branco liso): o FBX <c>Models/Props/treasure_chest_anu</c> não tem o remap de material do
        /// importer (o de <c>Models/KharDun/</c> tem), então instanciado direto ele vem com o material padrão branco.
        /// Se algum slot do modelo estiver sem material, sem textura de base ou sem normal map esperado, aplica o PBR oficial.
        /// </summary>
        public static bool EnsureTexturedMaterials(GameObject model, string modelHint)
        {
            if (model == null || !NeedsTexturedMaterials(model)) return false;
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(model, modelHint);
            return true;
        }

        public static bool NeedsTexturedMaterials(GameObject model)
        {
            if (model == null) return false;
            var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mats = renderers[i] != null ? renderers[i].sharedMaterials : null;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                    if (!MaterialHasBaseTexture(mats[m]) || MaterialMissingExpectedNormalMap(mats[m])) return true;
            }
            return false;
        }

        private static bool MaterialHasBaseTexture(Material mat)
        {
            if (mat == null) return false;
            return (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null)
                   || (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null);
        }

        private static bool MaterialMissingExpectedNormalMap(Material mat)
        {
            if (mat == null) return false;
            return mat.HasProperty("_BumpMap")
                   && mat.IsKeywordEnabled("_NORMALMAP")
                   && mat.GetTexture("_BumpMap") == null;
        }

        /// <summary>Bounds das malhas (MeshFilter/Skinned) de <paramref name="root"/> no espaço local de <paramref name="space"/>.</summary>
        public static bool TryGetMeshBoundsIn(Transform root, Transform space, out Bounds bounds, bool includeInactive = true)
        {
            bounds = default;
            if (root == null) return false;
            bool any = false;
            Matrix4x4 toSpace = space != null ? space.worldToLocalMatrix : Matrix4x4.identity;

            var filters = root.GetComponentsInChildren<MeshFilter>(includeInactive);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Encapsulate(ref bounds, ref any, mf.sharedMesh.bounds, toSpace * mf.transform.localToWorldMatrix);
            }
            var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive);
            for (int i = 0; i < skinned.Length; i++)
            {
                var sm = skinned[i];
                if (sm == null || sm.sharedMesh == null) continue;
                Encapsulate(ref bounds, ref any, sm.sharedMesh.bounds, toSpace * sm.transform.localToWorldMatrix);
            }
            return any;
        }

        private static void Encapsulate(ref Bounds acc, ref bool any, Bounds local, Matrix4x4 m)
        {
            Vector3 c = local.center, e = local.extents;
            for (int k = 0; k < 8; k++)
            {
                var p = m.MultiplyPoint3x4(c + new Vector3(
                    (k & 1) == 0 ? -e.x : e.x,
                    (k & 2) == 0 ? -e.y : e.y,
                    (k & 4) == 0 ? -e.z : e.z));
                if (!any) { acc = new Bounds(p, Vector3.zero); any = true; }
                else acc.Encapsulate(p);
            }
        }

        /// <summary>Colisor clicável/sólido do tamanho do baú fechado (com uma folga pequena para o clique).</summary>
        public static bool FitBoxCollider(BoxCollider col, Transform closedModel, float padding = 0.06f)
        {
            if (col == null || closedModel == null) return false;
            if (!TryGetMeshBoundsIn(closedModel, col.transform, out var b)) return false;
            col.center = b.center;
            col.size = b.size + new Vector3(padding * 2f, padding, padding * 2f);
            return true;
        }

        /// <summary>
        /// Garante que a base da malha do baú fique apoiada exatamente em Y = 0 no espaço do pivô (sem afundar no chão
        /// nem flutuar quando o FBX tiver pivô deslocado ou rotação de eixo no root).
        /// </summary>
        public static bool SeatModelBaseOnFloor(Transform model, Transform pivotSpace, float yTolerance = 0.015f, float xzTolerance = 0.05f)
        {
            if (model == null || pivotSpace == null) return false;
            if (!TryGetMeshBoundsIn(model, pivotSpace, out var b)) return false;

            float dx = Mathf.Abs(b.center.x) > xzTolerance ? -b.center.x : 0f;
            float dy = Mathf.Abs(b.min.y) > yTolerance ? -b.min.y : 0f;
            float dz = Mathf.Abs(b.center.z) > xzTolerance ? -b.center.z : 0f;
            if (Mathf.Abs(dx) > 1e-4f || Mathf.Abs(dy) > 1e-4f || Mathf.Abs(dz) > 1e-4f)
            {
                Vector3 worldDelta = pivotSpace.TransformVector(new Vector3(dx, dy, dz));
                model.position += worldDelta;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Amostra a cota real do piso para um baú dropado ignorando herói, parceiro, inimigos (Animator/CharacterController)
        /// e outros baús, avaliando centro + 4 cantos da base para nenhuma quina afundar em rampas/terreno irregular.
        /// </summary>
        public static float SampleChestFloorY(
            Vector3 worldPos,
            float fallbackY,
            Transform ignoreRootA = null,
            Transform ignoreRootB = null,
            float footprintHalfRadius = 0.52f)
            => SampleChestFloorY(worldPos, fallbackY, ignoreRootA, ignoreRootB, out _, footprintHalfRadius);

        private static float SampleChestFloorY(
            Vector3 worldPos,
            float fallbackY,
            Transform ignoreRootA,
            Transform ignoreRootB,
            out bool hitFloor,
            float footprintHalfRadius = 0.52f)
        {
            float centerY = SampleSingleChestFloorPoint(worldPos.x, worldPos.z, fallbackY, ignoreRootA, ignoreRootB, out hitFloor);
            if (!hitFloor) return fallbackY;

            float r = Mathf.Max(0f, footprintHalfRadius);
            if (r <= 0.01f) return centerY;

            float bestY = centerY;
            float minCorner = centerY - 0.10f;
            float maxCorner = centerY + 0.35f;
            Vector2[] offsets =
            {
                new Vector2( r,  r),
                new Vector2(-r,  r),
                new Vector2( r, -r),
                new Vector2(-r, -r)
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                float cy = SampleSingleChestFloorPoint(worldPos.x + offsets[i].x, worldPos.z + offsets[i].y, centerY, ignoreRootA, ignoreRootB, out bool ok);
                if (ok && cy >= minCorner && cy <= maxCorner && cy > bestY)
                    bestY = cy;
            }
            return bestY;
        }

        private static float SampleSingleChestFloorPoint(
            float x,
            float z,
            float referenceY,
            Transform ignoreRootA,
            Transform ignoreRootB,
            out bool foundHit)
        {
            foundHit = false;
            float rayStartY = referenceY + 3.5f;
            int obstacleLayer = LayerMask.NameToLayer("WorldObstacle");
            int layerMask = obstacleLayer >= 0
                ? (Physics.DefaultRaycastLayers & ~(1 << obstacleLayer))
                : Physics.DefaultRaycastLayers;
            var hits = Physics.RaycastAll(new Vector3(x, rayStartY, z), Vector3.down, 12f, layerMask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return referenceY;

            float bestY = referenceY;
            float bestDist = float.MaxValue;
            float minAcceptable = referenceY - 1.6f;
            float maxAcceptable = referenceY + 1.8f;

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null || col.isTrigger) continue;
                if (hits[i].normal.y < 0.55f) continue;

                Transform tr = col.transform;
                if (ignoreRootA != null && (tr == ignoreRootA || tr.IsChildOf(ignoreRootA))) continue;
                if (ignoreRootB != null && (tr == ignoreRootB || tr.IsChildOf(ignoreRootB))) continue;
                // Nunca empilha baú em cima de outro baú nem em cima do corpo/colisor de um mob ou personagem.
                if (col.GetComponentInParent<TreasureChestInteractable3D>(true) != null) continue;
                if (col.GetComponentInParent<CharacterController>(true) != null) continue;
                if (col.GetComponentInParent<Animator>(true) != null) continue;

                float hy = hits[i].point.y;
                if (hy < minAcceptable || hy > maxAcceptable) continue;
                float dist = Mathf.Abs(hy - referenceY);
                if (!foundHit || dist < bestDist)
                {
                    bestDist = dist;
                    bestY = hy;
                    foundHit = true;
                }
            }

            return foundHit ? bestY : referenceY;
        }

        /// <summary>
        /// Boca do baú (onde a névoa nasce) no espaço local de <paramref name="space"/>:
        /// centro da base, a ~52% da altura do fechado; tamanho = 72% × 62% da base.
        /// </summary>
        public static bool TryGetMouth(Transform closedModel, Transform space, out Vector3 mouthLocal, out Vector2 mouthSize)
        {
            mouthLocal = new Vector3(0f, 0.95f, 0f);
            mouthSize = new Vector2(1.5f, 1.0f);
            if (!TryGetMeshBoundsIn(closedModel, space, out var b)) return false;
            mouthLocal = new Vector3(b.center.x, b.min.y + b.size.y * 0.52f, b.center.z);
            mouthSize = new Vector2(b.size.x * 0.72f, b.size.z * 0.62f);
            return true;
        }
    }
}
