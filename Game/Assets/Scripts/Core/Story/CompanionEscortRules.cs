using System;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Onde o herói está: no mundo o pet e o parceiro seguem; na Nave-Mãe cada um fica no próprio posto.
    /// </summary>
    public enum CompanionEscortLocation
    {
        Exploration = 0,
        MotherShipInterior = 1
    }

    /// <summary>
    /// Motivo de um reposicionamento. A morte NÃO é um caminho especial: todos passam pelo mesmo serviço.
    /// </summary>
    public enum CompanionRelocateReason
    {
        SceneInit = 0,
        MapTransition = 1,
        Teleport = 2,
        SaveLoad = 3,
        CutsceneEnd = 4,
        DeathRespawn = 5,
        LeaveShip = 6,
        StuckOrNoPath = 7
    }

    /// <summary>
    /// Regras puras do serviço único de acompanhantes (pet + parceiro Valerius Korr / "Koor" no HUD).
    /// O pet já nascia ao lado do herói em toda troca de mapa e em <c>NotifyHeroTeleported</c>;
    /// o parceiro só era forçado para o lado do herói em <c>RespawnHeroAtLastSafePoint</c> (morte).
    /// Por isso, ao sair da caverna (Cenário B/C → A), ele ficava no morro/placeholder da cena nova
    /// e só "aparecia" quando o herói morria.
    ///
    /// Pontos de contato no merge:
    /// - fix/dilemma-abandon-exit: depois de teletransportar o herói para a saída da caverna, chamar
    ///   <c>KharDunSceneRuntimeController.NotifyCompanionsHeroRelocated(MapTransition)</c>.
    /// - fix/boss-arena-no-checkpoint: a barreira do Colosso corta o grafo de nav; com
    ///   <see cref="ShouldSoftTeleport"/> (sem caminho, ou &gt; 25 m) o parceiro atravessa com o herói.
    ///   Ao fechar a barreira (<c>OnPlayerEnteredArena</c>), chamar o mesmo relocate para ele nascer dentro.
    /// </summary>
    public static class CompanionEscortRules
    {
        /// <summary>Além desta distância plana o acompanhante teleporta para trás do herói (fora da câmera de perto).</summary>
        public const float SoftTeleportMeters = 25f;

        /// <summary>Sem caminho navegável e mais longe que isto: teleporte imediato (não espera o timer de "preso").</summary>
        public const float NoPathTeleportMeters = 2f;

        public const float BehindHeroMeters = 1.6f;
        public const float LateralOffsetMeters = 1.2f;

        public static bool ShouldFollow(CompanionEscortLocation location) =>
            location != CompanionEscortLocation.MotherShipInterior;

        /// <summary>Pet segue em todo lugar, inclusive na nave (já era o comportamento). O parceiro, não.</summary>
        public static bool PetFollowsOn(CompanionEscortLocation location) => true;

        public static bool ShouldSoftTeleport(float flatDistanceMeters, bool hasNavigablePath)
        {
            if (flatDistanceMeters > SoftTeleportMeters) return true;
            if (!hasNavigablePath && flatDistanceMeters > NoPathTeleportMeters) return true;
            return false;
        }

        public static float FlatDistance(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Ponto atrás do herói, ligeiramente à direita, para nascer em chão andável (a apresentação ainda faz o snap de parede).</summary>
        public static void ComputeEscortSlot(float heroX, float heroZ, float fwdX, float fwdZ, out float slotX, out float slotZ)
        {
            float len = (float)Math.Sqrt(fwdX * fwdX + fwdZ * fwdZ);
            if (len < 1e-4f) { fwdX = 0f; fwdZ = 1f; len = 1f; }
            fwdX /= len; fwdZ /= len;
            float rightX = fwdZ, rightZ = -fwdX;
            slotX = heroX - fwdX * BehindHeroMeters + rightX * LateralOffsetMeters;
            slotZ = heroZ - fwdZ * BehindHeroMeters + rightZ * LateralOffsetMeters;
        }

        /// <summary>Todos os motivos de relocate (incluindo morte) usam o mesmo serviço — a morte não é exclusiva.</summary>
        public static bool SharesEscortService(CompanionRelocateReason reason) => true;
    }
}
