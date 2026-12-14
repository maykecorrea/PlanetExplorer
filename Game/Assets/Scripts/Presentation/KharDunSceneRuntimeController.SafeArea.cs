using PlanetDiscover.Core;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Checkpoint inicial + Área Segura da Cratera da Nave (t673u). Reaproveita o sistema de checkpoint existente
    /// (Socket_Checkpoint_*: monólito 3D com brilho, ativação automática ao passar, banner "Checkpoint ativado", save e respawn
    /// via LastCheckpointSocketName) — aqui só cria o socket no começo do Cenário A, perto do spawn, em direção à nave.
    /// A área segura (raio <see cref="SafeAreaRules.DefaultRadiusMeters"/>) fica no ponto médio entre a nave e o spawn.
    /// </summary>
    public sealed partial class KharDunSceneRuntimeController
    {
        /// <summary>Nome do socket do checkpoint inicial (já tem rótulo "Checkpoint da Cratera" em SaveSlotTextFormatter).</summary>
        public const string StartCheckpointSocketName = "Socket_Checkpoint_A";

        private Transform _startCheckpointSocket;

        private bool TryResolveBaseAnchors(out Vector2 ship, out Vector2 spawn)
        {
            ship = spawn = Vector2.zero;
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave) return false;
            Transform shipSock = FindSocket("Socket_CrashedShip");
            Transform spawnSock = FindSocket("Socket_PlayerSpawn");
            Vector3 spawn3 = spawnSock != null ? spawnSock.position : ResolveDefaultSpawnPoint();
            if (shipSock == null) return false;
            ship = new Vector2(shipSock.position.x, shipSock.position.z);
            spawn = new Vector2(spawn3.x, spawn3.z);
            return true;
        }

        /// <summary>Centro (XZ) da área segura da base; falso fora do Cenário A ou sem a nave.</summary>
        public bool TryGetSafeAreaCenter(out Vector3 center)
        {
            center = Vector3.zero;
            if (!TryResolveBaseAnchors(out Vector2 ship, out Vector2 spawn)) return false;
            Vector2 c = SafeAreaRules.ComputeCenter(ship, spawn);
            center = new Vector3(c.x, 0f, c.y);
            return true;
        }

        /// <summary>Liga a área segura no combate (chamado logo após o Bind do combate).</summary>
        private void ConfigureSafeAreaForScene()
        {
            if (_worldCombat == null || !TryGetSafeAreaCenter(out Vector3 center)) return;
            _worldCombat.ConfigureSafeArea(center, SafeAreaRules.RadiusMeters);
        }

        /// <summary>Posição do checkpoint inicial no mundo (socket criado em runtime), se existir.</summary>
        public bool TryGetStartCheckpointWorldPosition(out float wx, out float wz)
        {
            wx = wz = 0f;
            if (SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave) return false;
            if (_startCheckpointSocket == null) _startCheckpointSocket = FindSocket(StartCheckpointSocketName);
            if (_startCheckpointSocket == null) return false;
            wx = _startCheckpointSocket.position.x; wz = _startCheckpointSocket.position.z;
            return true;
        }

        /// <summary>
        /// Cria o Socket_Checkpoint_A no começo do Cenário A (se a cena ainda não tem um). Deve rodar ANTES de
        /// EnsureOfficialCheckpointVisualsOnScene, que instala o monólito 3D, o colisor e o brilho nele.
        /// </summary>
        private void EnsureStartCheckpointSocket()
        {
            if (!TryResolveBaseAnchors(out Vector2 ship, out Vector2 spawn)) return;
            var root = GetSocketsRoot();
            if (root == null) return;
            var existing = root.transform.Find(StartCheckpointSocketName);
            if (existing != null) { _startCheckpointSocket = existing; return; }

            Vector2 p = SafeAreaRules.ComputeStartCheckpoint(spawn, ship, SafeAreaRules.StartCheckpointOffsetMeters);
            var want = new Vector3(p.x, ResolveDefaultSpawnPoint().y, p.y);
            HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(want, IsWorldPointStandable, out Vector3 valid, out float gridY);
            float y = HeroRuntimeSpawnAndLocomotion.SampleGroundY(valid, gridY);

            var go = new GameObject(StartCheckpointSocketName);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(valid.x, y, valid.z);
            _startCheckpointSocket = go.transform;
        }
    }
}
