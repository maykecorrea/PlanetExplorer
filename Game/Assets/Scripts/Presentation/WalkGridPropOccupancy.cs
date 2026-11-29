using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Marca na malha de navegação as células ocupadas por props sólidos, para o A* do
    /// clique-para-mover contornar em vez de parar. Células de MeshCollider não-convexo
    /// (ex.: colunas de basalto com vão) só bloqueiam se a cápsula do herói no <b>centro</b>
    /// da célula colidir — o AABB do conjunto inteiro não fecha o vão.
    /// </summary>
    public static class WalkGridPropOccupancy
    {
        public static void Refresh(WalkGridNavGraph nav, params Transform[] ignore)
        {
            Refresh(nav, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                CharacterCollisionSweep.DefaultMaxStepUpMeters, ignore);
        }

        public static void Refresh(
            WalkGridNavGraph nav, float heroRadius, float heroHeight, float maxStepUp,
            params Transform[] ignore)
        {
            if (nav == null) return;
            nav.ClearPropBlocks();
            Physics.SyncTransforms();
            for (int gy = 0; gy < nav.Height; gy++)
            {
                for (int gx = 0; gx < nav.Width; gx++)
                {
                    if (!nav.IsTerrainWalkable(gx, gy)) continue;
                    float groundY = nav.CellWorldY(gx, gy);
                    Vector3 center = new Vector3(nav.CellCenterX(gx), groundY, nav.CellCenterZ(gy));
                    if (CharacterCollisionSweep.IsBlockedAt(
                            center, groundY, heroRadius, heroHeight, maxStepUp, ignore))
                        nav.SetPropBlocked(gx, gy, true);
                }
            }
        }
    }
}
