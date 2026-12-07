using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Liga a arena final (<see cref="VaelArenaRig"/>, feat/phase3-arena) ao boss Vael (<see cref="IVaelArena"/>, feat/phase3-boss).
    /// Contrato do NOTES.md: MandalaFloor = Arena_Mandala; ArenaRings[i] = Rings[i] com faixas entre os pontos médios dos raios;
    /// NicheCrystals = só os 4 nichos ativos (45/135/225/315°, o design pede 4 feixes); BossSpawn = BossSpawnWorld/BossSpawnYaw;
    /// SetRingGlow(i,c,k) → rig.SetRingGlow(i,k,c); SetNicheGlow(k,c,i) → rig.SetActiveNicheLit(k,i,c).
    /// A câmera é só a VaelBossCamera do presenter (a arena não cria câmera).
    /// </summary>
    public sealed class VaelArenaRigAdapter : MonoBehaviour, IVaelArena
    {
        public VaelArenaRig Rig { get; private set; }
        private readonly List<VaelArenaRing> _rings = new List<VaelArenaRing>();
        private readonly List<Transform> _niches = new List<Transform>();
        private Transform _spawn;

        public Transform MandalaFloor => Rig != null && Rig.Mandala != null ? Rig.Mandala.transform : transform;
        public IReadOnlyList<VaelArenaRing> ArenaRings => _rings;
        public IReadOnlyList<Transform> NicheCrystals => _niches;
        public Transform BossSpawn => _spawn;

        /// <summary>true quando a arena final está montada (anéis + nichos ativos); senão o controller usa o proxy greybox.</summary>
        public static bool CanAdapt(VaelArenaRig rig) =>
            rig != null && rig.RingCount > 0 && rig.NicheCount > 0 && rig.ActiveNiches != null && rig.ActiveNiches.Length > 0;

        public static VaelArenaRigAdapter Attach(VaelArenaRig rig)
        {
            if (!CanAdapt(rig)) return null;
            var a = rig.GetComponent<VaelArenaRigAdapter>() ?? rig.gameObject.AddComponent<VaelArenaRigAdapter>();
            a.Bind(rig);
            return a;
        }

        private void Bind(VaelArenaRig rig)
        {
            Rig = rig;
            _rings.Clear();
            int n = rig.RingCount;
            for (int i = 0; i < n; i++)
            {
                float r = rig.RingRadius(i);
                float inner = i == 0 ? 0f : (rig.RingRadius(i - 1) + r) * 0.5f;
                float outer = i < n - 1 ? (r + rig.RingRadius(i + 1)) * 0.5f : r + (n > 1 ? (r - rig.RingRadius(i - 1)) * 0.5f : r * 0.5f);
                _rings.Add(new VaelArenaRing { InnerRadius = inner, OuterRadius = outer, Renderer = rig.Rings[i] });
            }
            _niches.Clear();
            for (int k = 0; k < rig.ActiveNiches.Length; k++) { var c = rig.ActiveNicheCrystal(k); if (c != null) _niches.Add(c); }
            if (_spawn == null)
            {
                _spawn = new GameObject("Vael_BossSpawn").transform;
                _spawn.SetParent(rig.transform, false);
            }
            _spawn.position = rig.transform.position + new Vector3(0f, VaelMoraWorldBuilder.ArenaDaisTop, 0f); // = BossSpawnWorld
            _spawn.rotation = Quaternion.Euler(0f, VaelMoraWorldBuilder.BossSpawnYaw, 0f);
        }

        public void SetRingGlow(int ring, Color color, float intensity) { if (Rig != null) Rig.SetRingGlow(ring, intensity, color); }

        public void SetNicheGlow(int niche, Color color, float intensity) { if (Rig != null) Rig.SetActiveNicheLit(niche, intensity, color); }
    }
}
