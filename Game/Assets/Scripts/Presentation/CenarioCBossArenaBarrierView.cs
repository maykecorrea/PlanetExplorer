using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Muro de energia cósmica no portão da arena do Colosso: VFX + collider + bloqueio de nav.
    /// Fecha ao entrar, dissolve quando o Boss morre ou o jogador volta ao checkpoint de fora.
    /// </summary>
    public sealed class CenarioCBossArenaBarrierView : MonoBehaviour
    {
        public const string ObjectName = "CenarioC_BossArena_ForceField";

        WalkGridNavGraph _nav;
        GameObject _root;
        bool _solid;
        float _pulse;

        public bool IsSolid => _solid;

        public static CenarioCBossArenaBarrierView Ensure(Transform parent, WalkGridNavGraph nav)
        {
            var existing = parent != null ? parent.GetComponentInChildren<CenarioCBossArenaBarrierView>(true) : null;
            if (existing == null)
            {
                var go = new GameObject(ObjectName);
                if (parent != null) go.transform.SetParent(parent, false);
                existing = go.AddComponent<CenarioCBossArenaBarrierView>();
            }
            existing._nav = nav;
            existing.BuildIfNeeded();
            return existing;
        }

        void BuildIfNeeded()
        {
            if (_root != null) return;

            var grid = KharDunCenarioCGridData.Build();
            float x0 = KharDunCenarioCGridData.GridToWorldX(KharDunCenarioCGridData.GateMinX) - KharDunCenarioCGridData.TileSizeMeters * 0.5f;
            float x1 = KharDunCenarioCGridData.GridToWorldX(KharDunCenarioCGridData.GateMaxX) + KharDunCenarioCGridData.TileSizeMeters * 0.5f;
            float z0 = KharDunCenarioCGridData.GridToWorldZ(KharDunCenarioCGridData.GateMaxY) - KharDunCenarioCGridData.TileSizeMeters * 0.5f;
            float z1 = KharDunCenarioCGridData.GridToWorldZ(KharDunCenarioCGridData.GateMinY) + KharDunCenarioCGridData.TileSizeMeters * 0.5f;
            float cx = (x0 + x1) * 0.5f;
            float cz = (z0 + z1) * 0.5f;
            float width = Mathf.Max(0.6f, x1 - x0);
            float depth = Mathf.Max(KharDunCenarioCGridData.TileSizeMeters * 0.35f, Mathf.Abs(z1 - z0));
            float groundY = grid.GetWorldYAt(KharDunCenarioCGridData.GateMinX, (KharDunCenarioCGridData.GateMinY + KharDunCenarioCGridData.GateMaxY) / 2);
            const float height = 6.2f;

            _root = new GameObject("ForceFieldVisual");
            _root.transform.SetParent(transform, false);
            _root.transform.position = new Vector3(cx, groundY + height * 0.5f, cz);

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "CosmicForceFieldWall";
            wall.transform.SetParent(_root.transform, false);
            wall.transform.localPosition = Vector3.zero;
            wall.transform.localScale = new Vector3(width, height, depth);
            var col = wall.GetComponent<BoxCollider>();
            if (col != null) col.isTrigger = false;

            if (sh != null)
            {
                var mat = new Material(sh);
                var tint = new Color(0.55f, 0.22f, 1.0f, 0.42f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.72f, 0.28f, 1.0f) * 2.4f);
                }
                var r = wall.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = mat;
            }

            var lightGo = new GameObject("ForceFieldLight");
            lightGo.transform.SetParent(_root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.4f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.70f, 0.35f, 1.0f);
            light.range = 12f;
            light.intensity = 6.5f;

            _root.SetActive(false);
        }

        public void SetSolid(bool solid, bool instant = false)
        {
            BuildIfNeeded();
            if (_solid == solid && !instant) return;
            _solid = solid;
            if (_root != null) _root.SetActive(solid);

            if (_nav != null)
            {
                for (int x = KharDunCenarioCGridData.GateMinX; x <= KharDunCenarioCGridData.GateMaxX; x++)
                for (int y = KharDunCenarioCGridData.GateMinY; y <= KharDunCenarioCGridData.GateMaxY; y++)
                    _nav.SetPropBlocked(x, y, solid);
            }
        }

        void Update()
        {
            if (_root == null || !_solid) return;
            _pulse += Time.deltaTime * 3.2f;
            float s = 1f + Mathf.Sin(_pulse) * 0.04f;
            _root.transform.localScale = new Vector3(s, 1f, s);
        }
    }
}
