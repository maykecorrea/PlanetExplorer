using System;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Marca na malha de navegação as células ocupadas por props sólidos, para o A* do
    /// clique-para-mover contornar em vez de parar. Células de MeshCollider não-convexo
    /// (ex.: arcos e passagens abertas) só bloqueiam se a cápsula do herói no <b>centro</b>
    /// da célula colidir — o AABB do conjunto inteiro não fecha o vão.
    /// Conjuntos sólidos convexos (ex.: colunas de basalto) bloqueiam também no interior do casco.
    /// </summary>
    public static class WalkGridPropOccupancy
    {
        public static void Refresh(WalkGridNavGraph nav, params Transform[] ignore)
        {
            Refresh(nav, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                CharacterCollisionSweep.DefaultMaxStepUpMeters, (Func<float, float, float>)null, ignore);
        }

        public static void Refresh(
            WalkGridNavGraph nav, Func<float, float, float> sampleGroundY,
            params Transform[] ignore)
        {
            Refresh(nav, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight,
                CharacterCollisionSweep.DefaultMaxStepUpMeters, sampleGroundY, ignore);
        }

        public static void Refresh(
            WalkGridNavGraph nav, float heroRadius, float heroHeight, float maxStepUp,
            params Transform[] ignore)
        {
            Refresh(nav, heroRadius, heroHeight, maxStepUp, (Func<float, float, float>)null, ignore);
        }

        public static void Refresh(
            WalkGridNavGraph nav, float heroRadius, float heroHeight, float maxStepUp,
            Func<float, float, float> sampleGroundY, params Transform[] ignore)
        {
            if (nav == null) return;
            nav.ClearPropBlocks();
            Physics.SyncTransforms();
            for (int gy = 0; gy < nav.Height; gy++)
            {
                for (int gx = 0; gx < nav.Width; gx++)
                {
                    if (!nav.IsTerrainWalkable(gx, gy)) continue;
                    float cx = nav.CellCenterX(gx);
                    float cz = nav.CellCenterZ(gy);
                    float groundY = nav.CellWorldY(gx, gy);
                    if (sampleGroundY != null)
                    {
                        float sampledY = sampleGroundY(cx, cz);
                        if (!float.IsNaN(sampledY) && !float.IsInfinity(sampledY))
                            groundY = sampledY;
                    }
                    Vector3 center = new Vector3(cx, groundY, cz);
                    if (CharacterCollisionSweep.IsBlockedAt(
                            center, groundY, heroRadius, heroHeight, maxStepUp, ignore))
                        nav.SetPropBlocked(gx, gy, true);
                }
            }
        }
    }
}
