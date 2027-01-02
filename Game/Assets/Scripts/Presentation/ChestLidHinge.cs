using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Tampa do baú comum ABERTO = a própria tampa do baú fechado (FBX treasure_chest_anu_hinged, separada no
    /// Blender pelos componentes acima da linha da dobradiça, pivô na dobradiça de trás). Mesma textura/material
    /// do fechado → lê como o MESMO baú. Abre de 0° a 105° em 0,6 s com ease-out.
    /// </summary>
    public sealed class ChestLidHinge : MonoBehaviour
    {
        public const string LidName = "ChestLid";
        public const string BaseName = "ChestBase";
        public const string InteriorName = "ChestInterior";
        public const string LootNamePrefix = "ChestLoot";
        /// <summary>Forro do lado de dentro da tampa (couro azul-petróleo, moldura com rebites, runa teal).</summary>
        public const string LinerName = "ChestLidLiner";
        public const string LinerMaterialResourcePath = "Materials/KharDun/Prop_treasure_chest_anu_lid_liner";
        public const float OpenAngleDegrees = 105f;
        public const float OpenDurationSeconds = 0.6f;

        public Transform Lid;
        public bool UseUnscaledTime = true;
        public float CurrentAngle { get; private set; }
        public bool IsAnimating => _elapsed >= 0f;

        private Quaternion _rest = Quaternion.identity;
        private float _sign = 1f;
        private float _elapsed = -1f;

        public static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public static float EvaluateAngle(float elapsedSeconds)
            => OpenAngleDegrees * EaseOutCubic(elapsedSeconds / OpenDurationSeconds);

        /// <summary>Liga a dobradiça no modelo articulado (procura o filho "ChestLid").</summary>
        public static ChestLidHinge Setup(Transform hingedRoot)
        {
            if (hingedRoot == null) return null;
            var lid = FindDeep(hingedRoot, LidName);
            if (lid == null) return null;
            var h = hingedRoot.GetComponent<ChestLidHinge>();
            if (h == null) h = hingedRoot.gameObject.AddComponent<ChestLidHinge>();
            h.Lid = lid;
            // No FBX o forro é irmão da tampa com o mesmo pivô: prende na tampa (pose de repouso) para girar junto.
            var liner = FindDeep(hingedRoot, LinerName);
            if (liner != null && liner.parent != lid) liner.SetParent(lid, true);
            h._rest = lid.localRotation;
            h._sign = h.ResolveOpeningSign();
            h.Apply(0f);
            return h;
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>Escolhe o sentido do giro que LEVANTA a tampa (independe da conversão de eixos do FBX).</summary>
        private float ResolveOpeningSign()
        {
            var mf = Lid != null ? Lid.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return 1f;
            Vector3 c = mf.sharedMesh.bounds.center;
            float best = 1f, bestY = float.MinValue;
            foreach (float s in new[] { 1f, -1f })
            {
                Lid.localRotation = _rest * Quaternion.AngleAxis(60f * s, Vector3.right);
                float y = Lid.TransformPoint(c).y;
                if (y > bestY) { bestY = y; best = s; }
            }
            Lid.localRotation = _rest;
            return best;
        }

        public void SetOpenInstant(bool open)
        {
            _elapsed = -1f;
            Apply(open ? OpenAngleDegrees : 0f);
        }

        public void PlayOpen()
        {
            _elapsed = 0f;
            Apply(0f);
        }

        private void Update() => Step(UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);

        public void Step(float dt)
        {
            if (_elapsed < 0f) return;
            _elapsed += dt;
            Apply(EvaluateAngle(_elapsed));
            if (_elapsed >= OpenDurationSeconds) _elapsed = -1f;
        }

        private void Apply(float angle)
        {
            CurrentAngle = angle;
            if (Lid != null) Lid.localRotation = _rest * Quaternion.AngleAxis(angle * _sign, Vector3.right);
        }
    }
}
