using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Calibração de empunhadura por arma: vários FBX têm o pivô fora do eixo do cabo (machados, arcos, foices, rifles...),
    /// o que deixava a mão fechando no vazio ao lado do cabo. O centro real do cabo perto do pivô foi medido no Blender
    /// (BlenderSource/Scripts/measure_weapon_grip_centers.py: fatias em torno de Y=0, componente conexo mais próximo do eixo)
    /// e é devolvido aqui em metros no espaço local Unity do FBX (x, z; y = 0). O controller desloca a arma para que esse
    /// ponto caia exatamente no ponto de empunhadura da palma. Armas com cabo já centrado (&lt; 12 mm) não aparecem na tabela.
    /// Escudos, grimórios, luvas e pistolas usam montagens próprias; a esfera dos Gêmeos flutua centrada (entrada própria).
    /// </summary>
    public static class WeaponGripCalibration
    {
        private static readonly Dictionary<string, Vector2> GripCenterXZ = new Dictionary<string, Vector2>(StringComparer.OrdinalIgnoreCase)
        {
            { "w1m_t1_maca_fungo_lunar", new Vector2(0.0089f, 0.0243f) },
            { "w1m_t1_machadinha_mercurio", new Vector2(0.0985f, -0.0063f) },
            { "w1m_t2_adaga_veneno", new Vector2(0.0148f, 0.0018f) },
            { "w1m_t2_machadinha_fossil", new Vector2(0.0524f, -0.0014f) },
            { "w1m_t3_maca_lagrimas_ouro", new Vector2(0.0146f, -0.0004f) },
            { "w1m_t3_maca_sino_vazio", new Vector2(-0.0008f, 0.0199f) },
            { "w2m_t1_marreta_forja_solar", new Vector2(0.0222f, -0.0014f) },
            { "w2m_t2_machado_gelo_glacial", new Vector2(0.1529f, 0.0021f) },
            { "w2m_t2_marreta_gravidade", new Vector2(0.0216f, -0.0267f) },
            { "w2m_t3_machado_presa_predador", new Vector2(0.1456f, -0.0020f) },
            { "w2m_t4_totem_tres_senhores", new Vector2(-0.0032f, -0.0130f) },
            { "w2r_t1_arco_ossos_primitivo", new Vector2(-0.1403f, -0.0014f) },
            { "w2r_t2_arco_galhada_ancestral", new Vector2(-0.0322f, 0.0001f) },
            { "w2r_t2_rifle_sonoro_osso", new Vector2(-0.0530f, -0.0001f) },
            { "w2r_t3_arco_escorpiao_veneno", new Vector2(-0.1423f, -0.0001f) },
            { "w2r_t3_cajado_mao_destruicao", new Vector2(0.0118f, 0.0302f) },
            { "w2r_t3_rifle_arraia_estelar", new Vector2(-0.0292f, -0.0017f) },
            { "w2r_t3_rifle_pulso_pesado", new Vector2(-0.0415f, 0.0047f) },
            { "wpn_leg_corsario", new Vector2(0.0090f, 0.0096f) },
            { "wpn_leg_engenheiro", new Vector2(0.0388f, -0.0138f) },
            { "wpn_leg_gemeos", new Vector2(0.0470f, 0.0290f) },
            { "wpn_kael_asa_borboleta", new Vector2(-0.0420f, -0.0042f) },
            { "wpn_leg_hibrida", new Vector2(0.1300f, 0.0000f) },
            { "wpn_leg_mercenario", new Vector2(0.0693f, 0.0183f) },
            { "wpn_leg_paladina_solar", new Vector2(0.0769f, 0.0001f) },
            { "wpn_t4_espada_2m", new Vector2(-0.0353f, 0.0141f) },
            { "wpn_t4_rifle_lendario", new Vector2(0.0338f, 0.0005f) },
            { "wpn_ultra_foice_abissal", new Vector2(-0.1033f, 0.0019f) },
            { "wpn_ultra_foice_ampulheta", new Vector2(0.0002f, -0.0305f) },
            { "wpn_ultra_leques_eclipse", new Vector2(-0.0204f, 0.0027f) },
            { "wpn_ultra_meialua_runica", new Vector2(-0.1300f, 0.0000f) },
        };

        public static int CalibratedCount => GripCenterXZ.Count;

        /// <summary>Centro do cabo no espaço local do FBX (Unity), ou zero quando o pivô já está no cabo.</summary>
        public static Vector3 ResolveGripCenterLocal(string resourcePath)
        {
            string key = BaseName(resourcePath);
            return key != null && GripCenterXZ.TryGetValue(key, out var c) ? new Vector3(c.x, 0f, c.y) : Vector3.zero;
        }

        /// <summary>Move a arma (já com escala/rotação locais finais) para que o centro do cabo caia na posição local atual.</summary>
        public static void ApplyGripCenter(Transform inst, string resourcePath)
        {
            if (inst == null) return;
            Vector3 c = ResolveGripCenterLocal(resourcePath);
            if (c == Vector3.zero) return;
            inst.localPosition -= inst.localRotation * Vector3.Scale(inst.localScale, c);
        }

        private static string BaseName(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            string p = resourcePath.Replace('\\', '/');
            int slash = p.LastIndexOf('/');
            if (slash >= 0) p = p.Substring(slash + 1);
            int dot = p.LastIndexOf('.');
            if (dot > 0) p = p.Substring(0, dot);
            return p;
        }
    }
}
