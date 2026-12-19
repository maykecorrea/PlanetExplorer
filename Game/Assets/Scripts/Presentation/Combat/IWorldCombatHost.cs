using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Contrato uniforme para alvos de combate em mundo aberto (Fases 3–6 e futuros capítulos),
    /// consumido pelo <see cref="UnifiedWorldCombatService"/> sem acoplamento a cena específica.
    /// </summary>
    public interface IWorldCombatTarget
    {
        string SpawnId { get; }
        string SpeciesId { get; }
        string DisplayName { get; }
        int Level { get; }
        bool IsMiniBoss { get; }
        bool IsFinalBoss { get; }
        bool IsBoss { get; }
        MonsterCombatRank Rank { get; }
        bool Alive { get; set; }
        float Hp { get; set; }
        float MaxHp { get; }
        float Defense { get; }
        float VisualHeightMeters { get; }
        int BossPhase { get; set; }
        Vector3 WorldPosition { get; }
        Vector3 HomePosition { get; }
        Transform Transform { get; }
        List<ActiveStatusEffect> Statuses { get; }
        void ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc = null);
        void ResetBossEncounterState();
    }

    /// <summary>
    /// Contrato de hospedeiro de combate em tempo real para cenas planetárias (Fases 3–6),
    /// delegando fluxo de combate, casting time, VFX de 24 arquétipos, status, respawn e recompensas
    /// ao <see cref="UnifiedWorldCombatService"/>.
    /// </summary>
    public interface IWorldCombatHost
    {
        GameSession Session { get; }
        CombatUnitState HeroUnit { get; }
        Transform HeroTransform { get; }
        HeroAnimationController HeroAnimator { get; }
        MonoBehaviour CoroutineHost { get; }
        Scene ActiveScene { get; }
        PlayerCastBarHud CastBarHud { get; }
        bool IsEnglish { get; }
        bool IsDeathRewinding { get; }
        float SampleGroundY(Vector3 worldPos, out bool walkable);
        void ShowCombatToast(string message, float durationSeconds);
        void RefreshCombatHud();
        void ResetAliveBossesAndTelegraphs();
        bool TryGetCurrentCombatTarget(float maxRange, out IWorldCombatTarget target);
        void CollectAliveCombatTargets(List<IWorldCombatTarget> output);
    }
}
