using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PlanetDiscover.Presentation
{
    /// <summary>Como a arma da mão principal é carregada no idle (o tipo de arma vem do modelo equipado).</summary>
    public enum IdleWeaponCarry
    {
        /// <summary>Mantém a mão do clip; só fecha o punho e põe a arma atravessando o punho (sem arma pendurada).</summary>
        Animated,
        /// <summary>Lâmina baixa à frente (ponta para frente/baixo, punho firme).</summary>
        BladeLowReady,
        /// <summary>Lâmina baixa recuada (ponta para trás/baixo, pronta para subir — zanshin).</summary>
        BladeTrail,
        /// <summary>Lâmina com a ponta apoiada no chão ao lado do pé, uma mão no punho.</summary>
        BladeSideRest,
        /// <summary>Lâmina cravada no chão à frente, as duas mãos no pomo.</summary>
        BladePlanted2H,
        /// <summary>Lâmina deitada no ombro direito.</summary>
        BladeShoulder,
        /// <summary>Lâmina erguida em guarda (ponta para frente/cima).</summary>
        BladeGuard,
        /// <summary>Cajado/lança/foice em pé ao lado do corpo, base no chão, uma mão.</summary>
        PolePlanted,
        /// <summary>Cajado/foice inclinado para o corpo, base no chão, as duas mãos apoiadas.</summary>
        PoleLean,
        /// <summary>Haste atravessada na diagonal à frente do corpo, as duas mãos (sem tocar o chão).</summary>
        PoleCradle,
        /// <summary>Rifle baixo atravessado à frente do corpo, as duas mãos.</summary>
        RifleLowReady,
        /// <summary>Rifle apoiado no ombro, cano para cima, uma mão.</summary>
        RifleShoulder,
        /// <summary>Arma de mão de duas lâminas (empunhadura central) erguida em pé ao lado do corpo, sem tocar o chão.</summary>
        BladeUpright,
        /// <summary>Sem arma longa (luvas/leques): só postura.</summary>
        None,
    }

    /// <summary>Família física da arma equipada (decide qual estilo de carregar vale).</summary>
    public enum IdleWeaponFamily { None, Blade, GreatBlade, Pole, Rifle }

    /// <summary>
    /// Idle único de um personagem: clip base (Mixamo/catálogo, Humanoid) + camada procedural própria
    /// (postura em músculos Humanoid, respiração, troca de peso, olhar, levitação, pés no chão) + como segura a arma.
    /// </summary>
    public sealed class IdlePersonality
    {
        public string CharacterId;
        public string ClipName;
        public float Speed = 1f;
        /// <summary>Início do loop (0..1) para personagens lado a lado não respirarem em uníssono.</summary>
        public float StartNormalized;
        public string Mood;

        public IdleWeaponCarry BladeCarry = IdleWeaponCarry.BladeLowReady;
        public IdleWeaponCarry PoleCarry = IdleWeaponCarry.PolePlanted;
        public IdleWeaponCarry RifleCarry = IdleWeaponCarry.RifleLowReady;

        /// <summary>Ajuste aditivo de postura em músculos Humanoid (-1..1), somado ao clip.</summary>
        public readonly List<KeyValuePair<string, float>> Posture = new List<KeyValuePair<string, float>>();

        public float BreathPeriod = 4.6f;
        public float BreathAmount = 1f;
        public float SwayPeriod = 6f;
        /// <summary>Troca de peso (coluna/peito de lado e quadril), em unidades de músculo.</summary>
        public float SwayAmount = 0.018f;
        public float HeadLookPeriod = 9f;
        public float HeadLookAmount;
        /// <summary>Balanço vertical curto (inquieto/ritmo), metros.</summary>
        public float BounceMeters;
        public float BouncePeriod = 0.9f;
        /// <summary>Levitação (psiônico/espectro), metros acima do chão.</summary>
        public float LevitateMeters;
        public float LevitatePeriod = 3.2f;
        /// <summary>Tremidas holográficas curtas (0 = nada).</summary>
        public float GlitchAmount;
        /// <summary>Mão livre (sem arma/escudo) vai à cintura com punho fechado. false = deixa o gesto do clip (dança, guarda, canalização).</summary>
        public bool FreeHandHip = true;
        /// <summary>0..1 quanto o tronco é virado para frente (clips de guarda gravados de lado).</summary>
        public float FacingFix = 1f;
        /// <summary>Ângulo de base lateral mantido de propósito (guarda de lutador), graus.</summary>
        public float BladedDegrees;
        /// <summary>Abertura máxima do braço livre pendente (graus no plano frontal); 0 = não limita (dança, guarda).</summary>
        public float MaxArmOutDegrees = 16f;

        /// <summary>
        /// Pose AUTORADA à mão (Blender → FBX Humanoid com dedos): o clip já traz coluna, ombros, braços, mão livre e dedos no lugar.
        /// O driver NÃO aplica nenhuma camada procedural (postura/respiração/olhar/pés/braço/punho/IK da arma) enquanto este clip toca;
        /// só reposiciona a arma na palma com <see cref="AuthoredGripOffsetMeters"/>. Se o clip não existir no projeto, vale <see cref="Fallback"/>.
        /// </summary>
        public bool AuthoredPose;
        /// <summary>Deslocamento (metros, eixos locais da mão em Unity) somado ao encaixe padrão da espada: leva o cabo para baixo dos nós dos dedos (rotação de 52° mantida).</summary>
        public UnityEngine.Vector3 AuthoredGripOffsetMeters;
        /// <summary>Giro (graus) da espada em torno do eixo dos dedos da mão: compensa só PARTE da torção de ~12° que o Humanoid introduz no punho do clip importado (medido Blender × Unity: -11° leva a ponta a 2,7 cm do Blender mas desencaixa o cabo da palma; -5° mantém o cabo na palma).</summary>
        public float AuthoredGripTwistDegrees;
        /// <summary>Rotação extra da arma (referencial da mão, Unity) para o encaixe livre do Blender (mão modelada aberta, arma de outra família); identidade = não usa.</summary>
        public UnityEngine.Quaternion AuthoredGripRotation = UnityEngine.Quaternion.identity;
        /// <summary>
        /// Alvos de mão medidos no Blender (espaço local da raiz do personagem, Unity, metros): o Humanoid desloca a mão ~3 cm e torce o punho ~12°
        /// ao retargetar o clip; com isto o driver faz IK de 2 ossos até a posição posada, alinha o "up" da mão e gira em torno dele até a lâmina
        /// apontar como no Blender (independe da convenção de eixos). Zero = sem IK.
        /// </summary>
        public bool AuthoredHandIK;
        public UnityEngine.Vector3 AuthoredRHandPos, AuthoredRHandUp, AuthoredRHandFwd, AuthoredBladeDir;
        public UnityEngine.Vector3 AuthoredLHandPos, AuthoredLHandUp, AuthoredLHandFwd;
        /// <summary>Personalidade procedural usada quando o clip autorado não está disponível (null = não há).</summary>
        public IdlePersonality Fallback;

        internal IdlePersonality CloneShallow() => (IdlePersonality)MemberwiseClone();

        public IdleWeaponCarry CarryFor(IdleWeaponFamily f)
        {
            switch (f)
            {
                case IdleWeaponFamily.Blade:
                case IdleWeaponFamily.GreatBlade: return BladeCarry;
                case IdleWeaponFamily.Pole: return PoleCarry;
                case IdleWeaponFamily.Rifle: return RifleCarry;
                default: return IdleWeaponCarry.None;
            }
        }

        /// <summary>Assinatura completa (clip + camada + estilo): duas personalidades nunca têm a mesma.</summary>
        public string Signature
        {
            get
            {
                var sb = new StringBuilder();
                var ci = CultureInfo.InvariantCulture;
                sb.Append(ClipName).Append('|').Append(Speed.ToString("0.00", ci)).Append('|').Append(StartNormalized.ToString("0.00", ci))
                  .Append('|').Append(BladeCarry).Append('/').Append(PoleCarry).Append('/').Append(RifleCarry)
                  .Append('|').Append(BreathPeriod.ToString("0.0", ci)).Append('x').Append(BreathAmount.ToString("0.0", ci))
                  .Append('|').Append(SwayPeriod.ToString("0.0", ci)).Append('x').Append(SwayAmount.ToString("0.000", ci))
                  .Append('|').Append(HeadLookAmount.ToString("0.00", ci)).Append('|').Append(BounceMeters.ToString("0.000", ci)).Append('|').Append(FreeHandHip ? "hip" : "clip")
                  .Append('|').Append(LevitateMeters.ToString("0.000", ci)).Append('|').Append(GlitchAmount.ToString("0.00", ci))
                  .Append('|').Append(FacingFix.ToString("0.00", ci)).Append('/').Append(BladedDegrees.ToString("0", ci)).Append('/').Append(MaxArmOutDegrees.ToString("0", ci));
                if (AuthoredPose) sb.Append("|authored");
                foreach (var kv in Posture) sb.Append('|').Append(kv.Key).Append('=').Append(kv.Value.ToString("0.00", ci));
                return sb.ToString();
            }
        }

        internal IdlePersonality P(string muscle, float v) { Posture.Add(new KeyValuePair<string, float>(muscle, v)); return this; }
    }

    /// <summary>
    /// Mapa oficial personagem → idle único (clip + camada procedural), usado pelo palco 3D (seleção de classe, ficha, party),
    /// pelo idle em jogo e pelo posicionamento dos personagens na Nave-Mãe.
    /// Uso: <c>CharacterIdlePersonalityCatalog.Get(id)</c> / <c>GetIdleClip(id)</c>; no modelo: <c>HeroAnimationController.PlayPersonalityIdle(id)</c>.
    /// </summary>
    public static class CharacterIdlePersonalityCatalog
    {
        private static readonly Dictionary<string, IdlePersonality> _map = new Dictionary<string, IdlePersonality>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "hero_male", "hero_prince_anu" }, { "kael", "hero_prince_anu" },
            { "hero_female", "hero_princess_anu" }, { "aelira", "hero_princess_anu" },
            { "angelica_solis", "paladina_solar" }, { "party_angelica", "paladina_solar" },
            { "grao_arconte_lamina", "grao_arquiteto_lamina" }, { "valerius_korr", "grao_arquiteto_lamina" }, { "party_valerius", "grao_arquiteto_lamina" },
            { "dante_ferros", "engenheiro_balistico" }, { "party_dante", "engenheiro_balistico" },
            { "lucien_vey", "inquisidor_psionico" }, { "party_lucien", "inquisidor_psionico" },
            { "nyra_astria", "hibrida_draconica" }, { "party_nyra", "hibrida_draconica" },
            { "rhea_voss", "quebradora_sistemas" }, { "party_rhea", "quebradora_sistemas" },
            { "kieran_ashvale", "mercenario_dimensional" }, { "party_kieran", "mercenario_dimensional" },
            { "selene_vaelor", "gemea_celeste" }, { "noxian_vaelor", "gemeo_abissal" }, { "gemeos_anomalia", "gemea_celeste" },
            { "darian_locke", "corsario_estelar" }, { "party_darian", "corsario_estelar" },
            { "party_cibermonge", "cibermonge" },
        };

        public const string UnarmedIdle = "Pro_Melee_Axe_Pack_unarmed idle";
        public const string UnarmedLook1 = "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1";
        public const string UnarmedLook2 = "Pro_Melee_Axe_Pack_unarmed idle looking ver. 2";
        public const string AxeIdle = "Pro_Melee_Axe_Pack_standing idle";
        public const string AxeLook1 = "Pro_Melee_Axe_Pack_standing idle looking ver. 1";
        public const string AxeLook2 = "Pro_Melee_Axe_Pack_standing idle looking ver. 2";
        public const string AxeBlock = "Pro_Melee_Axe_Pack_standing block idle";
        public const string AxeCrouch = "Pro_Melee_Axe_Pack_crouch idle";
        public const string SsIdle = "Sword_and_Shield_Pack_sword and shield idle";
        public const string SsIdle2 = "Sword_and_Shield_Pack_sword and shield idle (2)";
        public const string SsIdle3 = "Sword_and_Shield_Pack_sword and shield idle (3)";
        public const string SsIdle4 = "Sword_and_Shield_Pack_sword and shield idle (4)";
        public const string SsBlock = "Sword_and_Shield_Pack_sword and shield block idle";
        public const string LongbowIdle = "Longbow_Locomotion_Pack_standing idle 01";
        public const string Soldier = "IdleSOLDADOPARADO";
        public const string Parado = "parado";
        public const string Monster = "MONSTROPARADO";
        public const string Monster2 = "MONSTROPARADO2";
        public const string DarkMage = "MAGONEGRO";
        public const string Negotiating = "negociando";
        public const string Ginga3 = "Capoeira_Pack_ginga variation 3";
        /// <summary>Idle heroico do protagonista, posado à mão no Blender (Hero_HeroicIdle_Sword.fbx em Resources/Animations/Hero).</summary>
        public const string HeroicIdleSword = "Hero_HeroicIdle_Sword";

        private static bool _init;

        public static IReadOnlyDictionary<string, IdlePersonality> All { get { Init(); return _map; } }

        public static string ResolveId(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return null;
            string id = characterId.Trim();
            return _alias.TryGetValue(id, out var a) ? a : id;
        }

        /// <summary>Personalidade do personagem (null se o id não é um herói/classe/companheiro conhecido).</summary>
        public static IdlePersonality Get(string characterId)
        {
            Init();
            string id = ResolveId(characterId);
            if (id == null || !_map.TryGetValue(id, out var p)) return null;
            // Pose autorada sem o FBX no projeto: cai no idle procedural de antes (nunca fica sem idle).
            if (p.AuthoredPose && p.Fallback != null && HeroAnimationController.LoadClipByResourceName(p.ClipName) == null) return p.Fallback;
            return p;
        }

        /// <summary>Clip de idle do personagem (nome do recurso em Resources/Animations/Hero), ou null.</summary>
        public static string GetIdleClip(string characterId) => Get(characterId)?.ClipName;

        /// <summary>Família da arma pelo caminho do modelo (com o comprimento medido como desempate para modelos novos).</summary>
        public static IdleWeaponFamily ClassifyWeapon(string resourcePath, float lengthMeters = -1f)
        {
            if (string.IsNullOrEmpty(resourcePath)) return IdleWeaponFamily.None;
            string p = resourcePath.ToLowerInvariant();
            if (p.Contains("escudo") || p.Contains("shield") || p.Contains("luva") || p.Contains("glove") || p.Contains("leques") || p.Contains("fan"))
                return IdleWeaponFamily.None;
            // Foice-ampulheta: arma de mão de duas lâminas (empunhadura na ampulheta central), não uma haste longa.
            if (p.Contains("foice_ampulheta")) return IdleWeaponFamily.Blade;
            if (p.Contains("rifle") || p.Contains("engenheiro") || p.Contains("gun") || p.Contains("arma_fogo") || p.Contains("atirador") || p.Contains("fotons"))
                return IdleWeaponFamily.Rifle;
            if (p.Contains("cajado") || p.Contains("staff") || p.Contains("foice") || p.Contains("scythe") || p.Contains("lanca") || p.Contains("spear")
                || p.Contains("corsario") || p.Contains("tridente") || p.Contains("hibrida") || p.Contains("inquisidor"))
                return IdleWeaponFamily.Pole;
            if (p.Contains("2m") || p.Contains("greatsword") || p.Contains("grao_arquiteto") || p.Contains("mercenario") || p.Contains("void"))
                return IdleWeaponFamily.GreatBlade;
            if (p.Contains("espada") || p.Contains("sword") || p.Contains("lamina") || p.Contains("meialua") || p.Contains("gemeos") || p.Contains("paladina"))
                return IdleWeaponFamily.Blade;
            if (lengthMeters > 1.45f) return IdleWeaponFamily.Pole;
            if (lengthMeters > 1.0f) return IdleWeaponFamily.GreatBlade;
            return IdleWeaponFamily.Blade;
        }

        /// <summary>Hastes cuja cabeça (lâmina/ornamento, a ponta mais larga medida na malha) fica no -Y local do modelo:
        /// em pé, o modelo é virado para a cabeça ficar em cima e a ponta fina tocar o chão.</summary>
        public static bool PoleHeadAtNegativeY(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return false;
            string p = resourcePath.ToLowerInvariant();
            return p.Contains("wpn_leg_inquisidor");
        }

        private static IdlePersonality Add(string id, string clip, float speed, float start, string mood)
        {
            var p = new IdlePersonality { CharacterId = id, ClipName = clip, Speed = speed, StartNormalized = start, Mood = mood };
            _map[id] = p;
            return p;
        }

        // Convenção dos músculos Humanoid (medida nas capturas): Arm Down-Up >0 abre o braço; Forearm Stretch <0 dobra o cotovelo;
        // Shoulder Down-Up <0 baixa o ombro; Shoulder Front-Back <0 leva o ombro para trás;
        // Spine/Chest Front-Back >0 curva para frente (corcunda); Head/Neck Nod Down-Up >0 baixa o queixo.
        // Postura ÉPICA (nunca zumbi): peito aberto, ombros baixos e atrás, queixo alto, arco heróico, base larga.
        private static void Init()
        {
            if (_init) return;
            _init = true;

            // ===== Protagonistas =====
            Add("hero_prince_anu", UnarmedLook2, 0.95f, 0.10f, "Herdeiro em vigília: peito aberto, queixo alto, espada baixa pronta").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.BreathPeriod = 4.8f; c.SwayAmount = 0.018f; c.HeadLookAmount = 0.08f; c.HeadLookPeriod = 10f; })
                .Heroic(1.0f);
            MakeAuthored(_map["hero_prince_anu"], HeroicIdleSword, new UnityEngine.Vector3(0.0473f, 0.0271f, 0.0062f), 0f,
                "Herdeiro épico (pose autorada): coluna ereta, peito aberto, ombros atrás e baixos, mão livre no quadril, espada baixa na palma com dedos fechados")
                .HandTargets(new UnityEngine.Vector3(0.3243f, 0.9742f, 0.0167f), new UnityEngine.Vector3(-0.1090f, -0.9837f, 0.1433f), new UnityEngine.Vector3(-0.9668f, 0.1384f, 0.2148f), new UnityEngine.Vector3(0.1150f, -0.5149f, 0.8495f),
                    new UnityEngine.Vector3(-0.2550f, 1.1500f, 0.0300f), new UnityEngine.Vector3(0.3015f, -0.9045f, 0.3015f), new UnityEngine.Vector3(0.8780f, 0.1401f, -0.4577f));;
            // Princesa de ANU (Hero_Female_Base V2 em T-pose): idle vivo e fluido em loop (11,3 s com troca de peso,
            // respiração e olhar natural — sem o antigo Idle_Authored do rig A-pose que travava o corpo e torcia o braço
            // para trás das costas). BladeLowReady mantém o braço livre na animação com a espada à frente/fora da saia.
            Add("hero_princess_anu", UnarmedLook1, 0.95f, 0.15f, "Graça estelar viva: postura ereta, movimento natural contínuo, espada baixa à frente fora da saia e escudo limpo no antebraço").Cfg(c =>
            {
                c.BladeCarry = IdleWeaponCarry.BladeLowReady;
                c.PoleCarry = IdleWeaponCarry.PolePlanted;
                c.FreeHandHip = false;
                c.MaxArmOutDegrees = 0f;
                c.FacingFix = 0.85f;
                c.BladedDegrees = 8f;
                c.BreathPeriod = 4.6f;
                c.BreathAmount = 0.85f;
                c.SwayPeriod = 5.6f;
                c.SwayAmount = 0.016f;
                c.HeadLookAmount = 0f; // o próprio clip já olha ao redor com naturalidade (~35°)
            })
                .P("Left Shoulder Down-Up", -0.08f).P("Right Shoulder Down-Up", -0.08f)
                .P("Left Shoulder Front-Back", -0.06f).P("Right Shoulder Front-Back", -0.06f)
                .P("Chest Front-Back", -0.06f).P("UpperChest Front-Back", -0.04f).P("Spine Front-Back", -0.03f)
                .P("Head Nod Down-Up", -0.04f).P("Neck Nod Down-Up", -0.02f)
                .P("Left Arm Down-Up", 0.06f).P("Right Arm Down-Up", 0.08f)
                .P("Left Arm Front-Back", 0.04f).P("Right Arm Front-Back", 0.06f)
                .P("Left Forearm Stretch", -0.10f).P("Right Forearm Stretch", -0.10f);

            // ===== 9 Lendários =====
            Add("paladina_solar", SsIdle, 0.85f, 0.2f, "Paladina solene: ponta da espada no chão ao lado do pé, escudo firme").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeSideRest; c.BreathPeriod = 5.2f; c.SwayAmount = 0.012f; c.HeadLookAmount = 0.04f; })
                .Heroic(0.9f);
            MakeAuthored(_map["paladina_solar"], "Idle_Authored_paladina_solar", new UnityEngine.Vector3(-0.0408f, -0.0148f, -0.0117f), 0.0f,
                "Paladina solene: base quadrada, ponta da espada à frente do pé, escudo firme no antebraço, queixo erguido")
                .HandTargets(
                    new UnityEngine.Vector3(0.1957f, 0.8953f, 0.0994f), new UnityEngine.Vector3(0.3597f, -0.7184f, 0.5955f), new UnityEngine.Vector3(0.7140f, -0.1990f, -0.6713f),
                    new UnityEngine.Vector3(0.0403f, -0.9455f, 0.3231f),
                    new UnityEngine.Vector3(-0.2176f, 0.8702f, 0.0870f), new UnityEngine.Vector3(0.1541f, 0.1541f, 0.9760f), new UnityEngine.Vector3(0.9687f, 0.1710f, -0.1800f))
                .GripRotation(0.00000f, 0.00000f, -0.21125f, 0.97743f);
            Add("grao_arquiteto_lamina", UnarmedIdle, 0.8f, 0.5f, "Mestre estoico: lâmina cravada à frente, as duas mãos no pomo, respiração longa").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladePlanted2H; c.PoleCarry = IdleWeaponCarry.PoleLean; c.BreathPeriod = 5.8f; c.BreathAmount = 1.2f; c.SwayAmount = 0.01f; })
                .Heroic(0.85f);
            MakeAuthored(_map["grao_arquiteto_lamina"], "Idle_Authored_grao_arquiteto_lamina", new UnityEngine.Vector3(-0.0035f, 0.0794f, 0.0176f), 0.0f,
                "Mestre estoico: lâmina cravada à frente, as duas mãos no pomo, respiração lenta")
                .HandTargets(
                    new UnityEngine.Vector3(0.0406f, 1.0063f, 0.2069f), new UnityEngine.Vector3(-0.4772f, -0.7155f, 0.5103f), new UnityEngine.Vector3(0.6752f, 0.0732f, 0.7340f),
                    new UnityEngine.Vector3(-0.0002f, -0.9950f, 0.0994f),
                    new UnityEngine.Vector3(0.0077f, 0.9625f, 0.1457f), new UnityEngine.Vector3(-0.7781f, 0.0626f, 0.6250f), new UnityEngine.Vector3(0.6281f, 0.0772f, 0.7743f))
                .GripRotation(0.00000f, 0.00000f, -0.10199f, 0.99479f);
            Add("engenheiro_balistico", AxeLook1, 0.9f, 0.15f, "Engenheiro atento: arma baixa nas duas mãos, olhar varrendo o campo").Cfg(c =>
            { c.MaxArmOutDegrees = 24f; c.RifleCarry = IdleWeaponCarry.RifleLowReady; c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FacingFix = 0.85f; c.BladedDegrees = 12f; c.BreathPeriod = 3.8f; c.HeadLookAmount = 0.12f; c.HeadLookPeriod = 7f; })
                .Heroic(0.8f);
            MakeAuthored(_map["engenheiro_balistico"], "Idle_Authored_engenheiro_balistico", new UnityEngine.Vector3(-0.0539f, -0.0170f, -0.0011f), 0.0f,
                "Engenheiro atento: arma baixa nas duas mãos, olhar varrendo o campo")
                .HandTargets(
                    new UnityEngine.Vector3(0.2098f, 0.9213f, 0.1022f), new UnityEngine.Vector3(-0.3418f, -0.7723f, 0.5354f), new UnityEngine.Vector3(-0.6309f, -0.2336f, -0.7398f),
                    new UnityEngine.Vector3(-0.7123f, -0.2036f, 0.6717f),
                    new UnityEngine.Vector3(-0.0330f, 0.9833f, 0.2557f), new UnityEngine.Vector3(-0.4401f, -0.6160f, -0.6534f), new UnityEngine.Vector3(0.5468f, -0.7610f, 0.3492f))
                .GripRotation(-0.00000f, -0.00000f, -0.10016f, 0.99497f);
            Add("inquisidor_psionico", SsIdle4, 0.75f, 0.6f, "Inquisidor frio: haste atravessada à frente, queixo alto, leve inclinação, olhar fixo").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PoleCradle; c.BladeCarry = IdleWeaponCarry.BladeTrail; c.BreathPeriod = 5.0f; c.SwayAmount = 0.012f; c.HeadLookAmount = 0f; })
                .P("Head Tilt Left-Right", -0.05f).Heroic(0.85f);
            MakeAuthored(_map["inquisidor_psionico"], "Idle_Authored_inquisidor_psionico", new UnityEngine.Vector3(0.4418f, 0.0127f, 0.0020f), 0.0f,
                "Inquisidor frio: haste atravessada à frente, queixo alto, inclinação de julgamento")
                .HandTargets(
                    new UnityEngine.Vector3(0.2501f, 0.9087f, 0.1226f), new UnityEngine.Vector3(-0.3664f, -0.6793f, 0.6359f), new UnityEngine.Vector3(-0.4927f, -0.4380f, -0.7519f),
                    new UnityEngine.Vector3(-0.7742f, 0.6151f, 0.1490f),
                    new UnityEngine.Vector3(-0.0194f, 1.1371f, 0.2028f), new UnityEngine.Vector3(-0.6273f, -0.7146f, -0.3095f), new UnityEngine.Vector3(-0.0839f, -0.3331f, 0.9392f))
                .GripRotation(0.00000f, 0.00000f, 0.34413f, 0.93892f);
            Add("hibrida_draconica", AxeLook2, 0.9f, 0.4f, "Dragoa em guarda: lança em pé, base lateral, inquieta").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.FacingFix = 0.8f; c.BladedDegrees = 15f; c.BreathPeriod = 4.2f; c.BounceMeters = 0.006f; c.BouncePeriod = 1.25f; c.HeadLookAmount = 0.08f; })
                .Heroic(0.8f);
            MakeAuthored(_map["hibrida_draconica"], "Idle_Authored_hibrida_draconica", new UnityEngine.Vector3(-0.1024f, -0.1085f, 0.0308f), 0.0f,
                "Dragoa em guarda: base larga, haste viva atravessada à frente nas duas mãos, pronta a investir")
                .HandTargets(
                    new UnityEngine.Vector3(0.2735f, 0.9227f, 0.1367f), new UnityEngine.Vector3(-0.4243f, -0.5458f, 0.7225f), new UnityEngine.Vector3(-0.5284f, -0.4988f, -0.6870f),
                    new UnityEngine.Vector3(-0.7742f, 0.6151f, 0.1489f),
                    new UnityEngine.Vector3(0.0608f, 1.0830f, 0.1845f), new UnityEngine.Vector3(-0.6309f, -0.7315f, -0.2587f), new UnityEngine.Vector3(-0.0502f, -0.2942f, 0.9544f))
                .GripRotation(-0.00000f, -0.00000f, 0.27767f, 0.96068f);
            Add("quebradora_sistemas", AxeIdle, 1.05f, 0.1f, "Quebradora elétrica: pula na ponta dos pés, ombros soltos").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeShoulder; c.PoleCarry = IdleWeaponCarry.PoleCradle; c.FacingFix = 0.8f; c.BladedDegrees = 18f; c.BounceMeters = 0.012f; c.BouncePeriod = 1.15f; c.BreathPeriod = 4.2f; c.HeadLookAmount = 0.05f; })
                .Heroic(0.75f);
            MakeAuthored(_map["quebradora_sistemas"], "Idle_Authored_quebradora_sistemas", new UnityEngine.Vector3(0.0085f, 0.0230f, 0.0413f), 0.0f,
                "Quebradora: lâmina pesada no ombro, ombros soltos, punho livre cerrado")
                .HandTargets(
                    new UnityEngine.Vector3(0.2363f, 1.1635f, 0.1190f), new UnityEngine.Vector3(-0.2364f, -0.7160f, 0.6569f), new UnityEngine.Vector3(-0.7470f, 0.5663f, 0.3484f),
                    new UnityEngine.Vector3(0.1224f, 0.6322f, -0.7651f),
                    new UnityEngine.Vector3(-0.2523f, 0.9772f, 0.0839f), new UnityEngine.Vector3(-0.0000f, -0.9578f, 0.2873f), new UnityEngine.Vector3(1.0000f, 0.0000f, -0.0000f))
                .GripRotation(-0.00000f, -0.00000f, 0.93426f, 0.35660f);
            Add("mercenario_dimensional", UnarmedLook1, 1.0f, 0.25f, "Mercenário confiante: lâmina larga no ombro, quadril solto, olha ao redor").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeShoulder; c.BreathPeriod = 4.6f; c.SwayAmount = 0.02f; c.SwayPeriod = 6.5f; c.HeadLookAmount = 0.05f; })
                .P("Spine Left-Right", 0.04f).Heroic(0.85f);
            MakeAuthored(_map["mercenario_dimensional"], "Idle_Authored_mercenario_dimensional", new UnityEngine.Vector3(0.0455f, -0.4629f, 0.0239f), 0.0f,
                "Mercenário confiante: lâmina larga no ombro, quadril solto, mão na cintura, olha de lado")
                .HandTargets(
                    new UnityEngine.Vector3(0.2017f, 1.0286f, 0.1234f), new UnityEngine.Vector3(-0.2036f, -0.4973f, 0.8433f), new UnityEngine.Vector3(-0.8714f, -0.3007f, -0.3877f),
                    new UnityEngine.Vector3(0.1223f, 0.6322f, -0.7651f),
                    new UnityEngine.Vector3(-0.2233f, 1.0071f, 0.0263f), new UnityEngine.Vector3(0.3015f, -0.9045f, 0.3015f), new UnityEngine.Vector3(0.8780f, 0.1401f, -0.4577f))
                .GripRotation(-0.00000f, 0.00000f, 0.85677f, 0.51570f);
            Add("gemea_celeste", UnarmedLook2, 0.85f, 0.7f, "Gêmea celeste: flutua um palmo, lâmina baixa, serena").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.LevitateMeters = 0.05f; c.LevitatePeriod = 3.6f; c.BreathPeriod = 4.6f; c.SwayAmount = 0.02f; })
                .P("Head Tilt Left-Right", 0.05f).Heroic(0.9f);
            MakeAuthored(_map["gemea_celeste"], "Idle_Authored_gemea_celeste", new UnityEngine.Vector3(0.0100f, 0.0041f, 0.1576f), 0.0f,
                "Gêmea celeste: serena, astrolábio flutuando sobre a palma direita erguida, a esquerda aberta abaixo, peso leve")
                .HandTargets(
                    new UnityEngine.Vector3(0.1548f, 0.9630f, 0.2580f), new UnityEngine.Vector3(-0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(0.0613f, 0.9869f, -0.1489f),
                    new UnityEngine.Vector3(0.0000f, 1.0000f, -0.0000f),
                    new UnityEngine.Vector3(-0.1753f, 0.9051f, 0.2035f), new UnityEngine.Vector3(0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(-0.0613f, 0.9869f, -0.1489f))
                .GripRotation(0.50624f, 0.41142f, -0.21468f, 0.72689f);
            Add("gemeo_abissal", AxeLook2, 0.8f, 0.3f, "Gêmeo abissal: ameaça ereta, peito aberto, lâmina recuada, respiração funda").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.BreathPeriod = 4.6f; c.BreathAmount = 1.5f; c.SwayAmount = 0.016f; })
                .Heroic(0.9f);
            MakeAuthored(_map["gemeo_abissal"], "Idle_Authored_gemeo_abissal", new UnityEngine.Vector3(0.0100f, -0.0821f, 0.1468f), 0.0f,
                "Gêmeo abissal: ameaça ereta, peito aberto, astrolábio baixo ao lado do quadril, braço livre pendente e tenso")
                .HandTargets(
                    new UnityEngine.Vector3(0.2549f, 0.8492f, 0.0744f), new UnityEngine.Vector3(0.1010f, -0.4041f, 0.9091f), new UnityEngine.Vector3(0.0446f, 0.9147f, 0.4016f),
                    new UnityEngine.Vector3(0.0000f, 1.0000f, 0.0000f),
                    new UnityEngine.Vector3(-0.2280f, 0.8378f, 0.0280f), new UnityEngine.Vector3(-0.0494f, -0.9877f, 0.1482f), new UnityEngine.Vector3(0.9798f, -0.0191f, 0.1990f))
                .GripRotation(0.76516f, 0.33960f, -0.28057f, 0.46956f);
            Add("corsario_estelar", UnarmedLook2, 1.0f, 0.05f, "Capitão corsário: tridente em pé, quadril caído para um lado, olhar malandro").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.BreathPeriod = 4.1f; c.SwayAmount = 0.04f; c.SwayPeriod = 7.5f; c.HeadLookAmount = 0.06f; })
                .P("Spine Left-Right", -0.05f).P("Head Tilt Left-Right", -0.04f).Heroic(0.85f);
            MakeAuthored(_map["corsario_estelar"], "Idle_Authored_corsario_estelar", new UnityEngine.Vector3(0.6762f, 0.1825f, 0.0184f), 0.0f,
                "Capitão corsário: tridente em pé, quadril caído para um lado, mão na cintura")
                .HandTargets(
                    new UnityEngine.Vector3(0.3099f, 0.9929f, -0.0377f), new UnityEngine.Vector3(0.3969f, -0.3616f, 0.8436f), new UnityEngine.Vector3(-0.8925f, 0.0624f, 0.4466f),
                    new UnityEngine.Vector3(0.0994f, 0.9932f, 0.0598f),
                    new UnityEngine.Vector3(-0.2213f, 0.9978f, 0.0260f), new UnityEngine.Vector3(0.3015f, -0.9045f, 0.3015f), new UnityEngine.Vector3(0.8780f, 0.1401f, -0.4577f))
                .GripRotation(0.00000f, 0.00000f, 0.45104f, 0.89250f);

            // ===== 22 Classes Arcanas =====
            Add("sucateiro", AxeLook2, 1.0f, 0.55f, "Sucateiro (O Louco): troca o peso o tempo todo, olha tudo ao redor").Cfg(c =>
            { c.MaxArmOutDegrees = 24f; c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FacingFix = 0.85f; c.BladedDegrees = 10f; c.SwayAmount = 0.02f; c.SwayPeriod = 5.2f; c.HeadLookAmount = 0.10f; c.HeadLookPeriod = 7.0f; c.BreathPeriod = 4.4f; })
                .Heroic(0.8f);
            MakeAuthored(_map["sucateiro"], "Idle_Authored_sucateiro", new UnityEngine.Vector3(0.0024f, 0.0068f, 0.0193f), 0.0f,
                "Sucateiro (O Louco): peso numa perna, espada baixa e solta, cabeça virada curiosa, braço livre pendente")
                .HandTargets(
                    new UnityEngine.Vector3(0.2745f, 0.8492f, -0.0128f), new UnityEngine.Vector3(0.0799f, -0.9963f, -0.0309f), new UnityEngine.Vector3(-0.9531f, -0.0855f, 0.2905f),
                    new UnityEngine.Vector3(0.2520f, -0.7558f, 0.6044f),
                    new UnityEngine.Vector3(-0.2238f, 0.8315f, 0.0308f), new UnityEngine.Vector3(-0.0494f, -0.9877f, 0.1482f), new UnityEngine.Vector3(0.9798f, -0.0191f, 0.1990f))
                .GripRotation(-0.00000f, 0.00000f, -0.09561f, 0.99542f);
            Add("bio_alquimista", Parado, 0.9f, 0.45f, "Bio-Alquimista (O Mago): postura botânica graciosa, respiração orgânica e gesto de canalização viva").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PoleCradle; c.BreathPeriod = 3.8f; c.BreathAmount = 1.15f; c.SwayAmount = 0.022f; c.SwayPeriod = 5.4f; c.HeadLookAmount = 0.08f; c.HeadLookPeriod = 6.6f; })
                .P("Head Tilt Left-Right", 0.05f).Heroic(0.85f);
            MakeAuthored(_map["bio_alquimista"], "Idle_Authored_bio_alquimista", new UnityEngine.Vector3(0.0212f, -0.0721f, 0.0176f), 0.0f,
                "Bio-Alquimista (O Mago — Desarmada): contrapposto botânico gracioso, mão direita canalizando esporos vivos, cabeça inclinada com curiosidade serena")
                .HandTargets(
                    new UnityEngine.Vector3(0.2915f, 1.0324f, 0.2492f), new UnityEngine.Vector3(0.1980f, -0.0527f, 0.9788f), new UnityEngine.Vector3(-0.6605f, -0.7450f, 0.0934f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3387f, 0.8842f, 0.0905f), new UnityEngine.Vector3(-0.4833f, -0.8099f, 0.3323f), new UnityEngine.Vector3(0.8588f, -0.5124f, 0.0001f))
                .GripRotation(-0.00000f, 0.00000f, 0.41074f, 0.91175f);
            Add("luminar", Parado, 0.8f, 0.05f, "Luminar (A Sacerdotisa): postura celestial régia, palmas abertas em bênção estelar e respiração luminosa").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.BreathPeriod = 4.6f; c.BreathAmount = 1.12f; c.SwayAmount = 0.014f; c.SwayPeriod = 6.4f; c.HeadLookAmount = 0.05f; c.HeadLookPeriod = 7.8f; c.LevitateMeters = 0.012f; c.LevitatePeriod = 4.6f; })
                .Heroic(1.0f);
            MakeAuthored(_map["luminar"], "Idle_Authored_luminar", new UnityEngine.Vector3(0.2700f, 0.1863f, 0.0208f), 0.0f,
                "Luminar (A Sacerdotisa — Desarmada): coluna altiva sob os halos dourados, braços em bênção estelar com palmas abertas e olhar sereno")
                .HandTargets(
                    new UnityEngine.Vector3(0.4317f, 0.9465f, 0.1012f), new UnityEngine.Vector3(0.7874f, -0.4254f, 0.4461f), new UnityEngine.Vector3(-0.4501f, -0.8913f, -0.0555f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.4057f, 0.9292f, 0.1066f), new UnityEngine.Vector3(-0.7185f, -0.5157f, 0.4666f), new UnityEngine.Vector3(0.5210f, -0.8436f, -0.1301f))
                .GripRotation(0.00000f, 0.00000f, 0.58683f, 0.80971f);
            Add("terraformador", Soldier, 0.85f, 0.65f, "Terraformador (A Imperatriz): apoiado no cajado com as duas mãos, enraizado").Cfg(c =>
            { c.MaxArmOutDegrees = 24f; c.PoleCarry = IdleWeaponCarry.PoleLean; c.BreathPeriod = 5.0f; c.SwayAmount = 0.015f; c.HeadLookAmount = 0.05f; })
                .P("Spine Left-Right", 0.04f).Heroic(0.85f);
            MakeAuthored(_map["terraformador"], "Idle_Authored_terraformador", new UnityEngine.Vector3(-0.0120f, 0.4560f, 0.0197f), 0.0f,
                "Terraformador (A Imperatriz): apoiado na foice em pé com as duas mãos, base enraizada")
                .HandTargets(
                    new UnityEngine.Vector3(0.2254f, 0.8745f, 0.1433f), new UnityEngine.Vector3(-0.0007f, -0.9920f, 0.1259f), new UnityEngine.Vector3(-0.8815f, 0.0601f, 0.4683f),
                    new UnityEngine.Vector3(0.0993f, 0.9933f, 0.0594f),
                    new UnityEngine.Vector3(0.0990f, 0.9498f, 0.0544f), new UnityEngine.Vector3(-0.5022f, -0.0015f, 0.8647f), new UnityEngine.Vector3(0.8590f, -0.1156f, 0.4987f))
                .GripRotation(-0.00000f, -0.00000f, 0.84783f, 0.53026f);
            Add("vanguarda", SsIdle, 1.1f, 0.55f, "Vanguarda (O Imperador): escudo junto ao corpo, lâmina em guarda, peito firme").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeGuard; c.FacingFix = 0.9f; c.BladedDegrees = 10f; c.BreathPeriod = 3.6f; c.BreathAmount = 1.2f; c.SwayAmount = 0.01f; c.MaxArmOutDegrees = 14f; })
                .Heroic(0.8f);
            MakeAuthored(_map["vanguarda"], "Idle_Authored_vanguarda", new UnityEngine.Vector3(0.0030f, 0.0068f, 0.0196f), 0.0f,
                "Vanguarda (O Imperador): escudo junto ao peito, lâmina em guarda alta, peito aberto")
                .HandTargets(
                    new UnityEngine.Vector3(0.2374f, 0.9432f, 0.2040f), new UnityEngine.Vector3(-0.3067f, -0.3844f, 0.8707f), new UnityEngine.Vector3(-0.9505f, 0.1720f, -0.2589f),
                    new UnityEngine.Vector3(-0.1542f, 0.4624f, 0.8731f),
                    new UnityEngine.Vector3(-0.1462f, 0.9344f, 0.2333f), new UnityEngine.Vector3(0.9197f, 0.3066f, 0.2453f), new UnityEngine.Vector3(0.0197f, 0.5879f, -0.8087f))
                .GripRotation(-0.00000f, -0.00000f, -0.00903f, 0.99996f);
            Add("emissario", Negotiating, 0.9f, 0.3f, "Emissário (O Hierofante): postura diplomática imponente e gesto retórico vocal").Cfg(c =>
            { c.RifleCarry = IdleWeaponCarry.RifleShoulder; c.BreathPeriod = 4.0f; c.BreathAmount = 1.1f; c.SwayAmount = 0.018f; c.SwayPeriod = 5.8f; c.HeadLookAmount = 0.075f; c.HeadLookPeriod = 6.8f; })
                .Heroic(0.85f);
            MakeAuthored(_map["emissario"], "Idle_Authored_emissario", new UnityEngine.Vector3(-0.0101f, 0.0398f, 0.0121f), 0.0f,
                "Emissário (O Hierofante — Desarmado): coluna aristocrática diante do leque ciano, mão direita em regência vocal expressiva e olhar analítico")
                .HandTargets(
                    new UnityEngine.Vector3(0.3568f, 1.1135f, 0.2658f), new UnityEngine.Vector3(0.4273f, 0.1393f, 0.8933f), new UnityEngine.Vector3(-0.6121f, -0.6826f, 0.3992f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3424f, 0.8988f, 0.1010f), new UnityEngine.Vector3(-0.4327f, -0.7682f, 0.4718f), new UnityEngine.Vector3(0.8587f, -0.5106f, -0.0439f))
                .GripRotation(0.00000f, -0.00000f, 0.54094f, 0.84106f);
            Add("sintetizador", UnarmedLook2, 1.05f, 0.85f, "Sintetizador (Os Enamorados): marca o ritmo com a cabeça e o quadril").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.BreathPeriod = 4.4f; c.SwayAmount = 0.02f; c.SwayPeriod = 5.0f; c.BounceMeters = 0.004f; c.BouncePeriod = 1.3f; c.HeadLookAmount = 0.04f; })
                .P("Head Tilt Left-Right", 0.04f).Heroic(0.85f);
            MakeAuthored(_map["sintetizador"], "Idle_Authored_sintetizador", new UnityEngine.Vector3(0.0290f, -0.0402f, 0.0193f), 0.0f,
                "Sintetizador (Os Enamorados): espada-lira em pé ao lado, quadril marcado, mão livre aberta baixa")
                .HandTargets(
                    new UnityEngine.Vector3(0.3106f, 0.9063f, 0.0226f), new UnityEngine.Vector3(-0.1231f, -0.4967f, 0.8591f), new UnityEngine.Vector3(-0.9924f, 0.0603f, -0.1074f),
                    new UnityEngine.Vector3(0.0496f, 0.9938f, 0.0996f),
                    new UnityEngine.Vector3(-0.2600f, 0.8369f, 0.1021f), new UnityEngine.Vector3(0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(-0.0613f, 0.9869f, -0.1489f))
                .GripRotation(-0.00000f, 0.00000f, 0.51852f, 0.85507f);
            Add("lancador_orbital", AxeLook1, 1.0f, 0.75f, "Lançador Orbital (O Carro): lança em pé, molas nas pernas, pronto para saltar").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.FacingFix = 0.85f; c.BladedDegrees = 14f; c.BounceMeters = 0.008f; c.BouncePeriod = 1.2f; c.BreathPeriod = 4.4f; c.HeadLookAmount = 0.05f; })
                .Heroic(0.8f);
            MakeAuthored(_map["lancador_orbital"], "Idle_Authored_lancador_orbital", new UnityEngine.Vector3(0.6073f, -0.0714f, 0.0182f), 0.0f,
                "Lançador Orbital (O Carro): lança em pé com o braço alto, joelhos carregados, punho livre baixo")
                .HandTargets(
                    new UnityEngine.Vector3(0.3249f, 1.0966f, -0.0157f), new UnityEngine.Vector3(0.3029f, 0.0512f, 0.9517f), new UnityEngine.Vector3(-0.9513f, 0.0772f, 0.2986f),
                    new UnityEngine.Vector3(0.0994f, 0.9932f, 0.0598f),
                    new UnityEngine.Vector3(-0.2280f, 0.8171f, 0.0336f), new UnityEngine.Vector3(-0.0494f, -0.9877f, 0.1482f), new UnityEngine.Vector3(0.9798f, -0.0191f, 0.1990f))
                .GripRotation(-0.00000f, -0.00000f, 0.25943f, 0.96576f);
            Add("cibermonge", AxeBlock, 0.9f, 0.15f, "Cibermonge (A Força): guarda de punhos erguida, quica leve na base").Cfg(c =>
            { c.FacingFix = 0.8f; c.BladedDegrees = 22f; c.BounceMeters = 0.008f; c.BouncePeriod = 1.15f; c.BreathPeriod = 4.2f; c.BreathAmount = 1.15f; c.SwayAmount = 0.015f; c.MaxArmOutDegrees = 0f; c.FreeHandHip = false; })
                .Heroic(0.7f);
            MakeAuthored(_map["cibermonge"], "Idle_Authored_cibermonge", new UnityEngine.Vector3(0.0000f, -0.0000f, -0.0000f), 0.0f,
                "Cibermonge (A Força): guarda de punhos erguida à frente do peito, base de luta")
                .HandTargets(
                    new UnityEngine.Vector3(0.1046f, 1.0285f, 0.2615f), new UnityEngine.Vector3(-0.3841f, 0.7682f, 0.5121f), new UnityEngine.Vector3(-0.8711f, -0.1176f, -0.4769f),
                    new UnityEngine.Vector3(-0.3841f, 0.7682f, 0.5121f),
                    new UnityEngine.Vector3(-0.1046f, 1.0285f, 0.2615f), new UnityEngine.Vector3(0.3841f, 0.7682f, 0.5121f), new UnityEngine.Vector3(0.8711f, -0.1176f, -0.4769f));
            Add("psionico", LongbowIdle, 0.7f, 0.5f, "Psiônico (O Eremita): levita de leve, haste atravessada, cabeça baixa contemplativa").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PoleCradle; c.LevitateMeters = 0.07f; c.LevitatePeriod = 4.2f; c.BreathPeriod = 5.4f; c.SwayAmount = 0.012f; c.FacingFix = 0.9f; })
                .Heroic(0.9f);
            MakeAuthored(_map["psionico"], "Idle_Authored_psionico", new UnityEngine.Vector3(0.0061f, 0.0076f, 0.0132f), 0.0f,
                "Psiônico (O Eremita): haste atravessada nas duas mãos, cabeça baixa recolhida")
                .HandTargets(
                    new UnityEngine.Vector3(0.2529f, 0.8997f, 0.1273f), new UnityEngine.Vector3(-0.3978f, -0.6421f, 0.6553f), new UnityEngine.Vector3(-0.4504f, -0.4856f, -0.7492f),
                    new UnityEngine.Vector3(-0.8531f, 0.4815f, 0.2008f),
                    new UnityEngine.Vector3(-0.0416f, 1.0724f, 0.2276f), new UnityEngine.Vector3(-0.5175f, -0.7317f, -0.4436f), new UnityEngine.Vector3(-0.0667f, -0.4824f, 0.8734f))
                .GripRotation(-0.00000f, -0.00000f, 0.24777f, 0.96882f);
            Add("cronomante_estelar", Parado, 0.55f, 0.35f, "Cronomante (A Roda da Fortuna): tempo dilatado — tudo em câmera lenta, foice-ampulheta erguida em pé ao lado").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeUpright; c.PoleCarry = IdleWeaponCarry.PolePlanted; c.BreathPeriod = 6.5f; c.SwayAmount = 0.02f; c.SwayPeriod = 9f; c.HeadLookAmount = 0.09f; c.HeadLookPeriod = 13f; })
                .P("Head Tilt Left-Right", -0.03f).Heroic(0.9f);
            MakeAuthored(_map["cronomante_estelar"], "Idle_Authored_cronomante_estelar", new UnityEngine.Vector3(0.0078f, 0.0058f, 0.0725f), 0.0f,
                "Cronomante (A Roda da Fortuna): foice-ampulheta erguida em pé, mão livre aberta à frente, tempo dilatado")
                .HandTargets(
                    new UnityEngine.Vector3(0.2810f, 0.9230f, 0.0672f), new UnityEngine.Vector3(0.0307f, -0.4807f, 0.8763f), new UnityEngine.Vector3(-0.9973f, 0.0439f, 0.0590f),
                    new UnityEngine.Vector3(-0.0497f, -0.9938f, -0.0996f),
                    new UnityEngine.Vector3(-0.1921f, 0.9780f, 0.2620f), new UnityEngine.Vector3(0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(-0.0613f, 0.9869f, -0.1489f))
                .GripRotation(-0.00000f, 0.00000f, -0.86213f, 0.50668f);
            Add("ronin_cristal", SsIdle4, 0.65f, 0.1f, "Ronin de Cristal (A Justiça): zanshin — lâmina recuada, imóvel, respiração profunda").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.BreathPeriod = 6.0f; c.BreathAmount = 1.3f; c.SwayAmount = 0.005f; c.HeadLookAmount = 0f; c.FacingFix = 0.9f; c.BladedDegrees = 8f; })
                .Heroic(0.85f);
            MakeAuthored(_map["ronin_cristal"], "Idle_Authored_ronin_cristal", new UnityEngine.Vector3(0.0284f, -0.0110f, 0.0079f), 0.0f,
                "Ronin de Cristal (A Justiça): zanshin, lâmina longa recuada e baixa, braço livre pendente, imóvel")
                .HandTargets(
                    new UnityEngine.Vector3(0.2524f, 0.8481f, -0.0221f), new UnityEngine.Vector3(0.5209f, -0.8525f, -0.0434f), new UnityEngine.Vector3(-0.8468f, -0.5225f, 0.0997f),
                    new UnityEngine.Vector3(0.3055f, -0.6312f, -0.7129f),
                    new UnityEngine.Vector3(-0.2278f, 0.8501f, 0.0271f), new UnityEngine.Vector3(-0.0494f, -0.9877f, 0.1482f), new UnityEngine.Vector3(0.9798f, -0.0191f, 0.1990f))
                .GripRotation(0.00000f, 0.00000f, -0.73886f, 0.67386f);
            Add("saqueador", AxeIdle, 0.78f, 0.6f, "Saqueador (O Enforcado): base larga à espreita, peito aberto, lâmina recuada, olhos varrendo").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.FacingFix = 0.85f; c.BladedDegrees = 10f; c.BreathPeriod = 4.4f; c.HeadLookAmount = 0.12f; c.HeadLookPeriod = 6.0f; c.SwayAmount = 0.016f; c.MaxArmOutDegrees = 18f; })
                .Heroic(0.9f);
            MakeAuthored(_map["saqueador"], "Idle_Authored_saqueador", new UnityEngine.Vector3(0.1357f, 0.1108f, 0.0241f), 0.0f,
                "Saqueador (O Enforcado): base larga à espreita, lâmina curta baixa à frente, punho livre à frente")
                .HandTargets(
                    new UnityEngine.Vector3(0.3004f, 1.0072f, 0.0859f), new UnityEngine.Vector3(-0.1539f, -0.9241f, 0.3498f), new UnityEngine.Vector3(-0.9867f, 0.1622f, -0.0056f),
                    new UnityEngine.Vector3(-0.1005f, -0.5839f, 0.8056f),
                    new UnityEngine.Vector3(-0.2534f, 1.0134f, 0.1621f), new UnityEngine.Vector3(-0.0000f, -0.9578f, 0.2873f), new UnityEngine.Vector3(1.0000f, 0.0000f, -0.0000f))
                .GripRotation(-0.00000f, 0.00000f, -0.16338f, 0.98656f);
            Add("cavaleiro_vazio", UnarmedIdle, 0.68f, 0.4f, "Cavaleiro do Vazio (A Morte): ereto e ameaçador, espada cravada, as duas mãos no pomo, respiração pesada").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladePlanted2H; c.BreathPeriod = 4.6f; c.BreathAmount = 1.6f; c.SwayAmount = 0.01f; })
                .Heroic(1.05f);
            MakeAuthored(_map["cavaleiro_vazio"], "Idle_Authored_cavaleiro_vazio", new UnityEngine.Vector3(0.0058f, 0.0095f, 0.0165f), 0.0f,
                "Cavaleiro do Vazio (A Morte): espada negra cravada à frente, as duas mãos no pomo, cabeça baixa ameaçadora")
                .HandTargets(
                    new UnityEngine.Vector3(0.0546f, 0.9427f, 0.1846f), new UnityEngine.Vector3(-0.6893f, -0.2847f, 0.6662f), new UnityEngine.Vector3(0.6773f, 0.0733f, 0.7320f),
                    new UnityEngine.Vector3(-0.0001f, -0.9950f, 0.0997f),
                    new UnityEngine.Vector3(0.0101f, 0.9265f, 0.1431f), new UnityEngine.Vector3(-0.7817f, 0.0622f, 0.6205f), new UnityEngine.Vector3(0.6236f, 0.0778f, 0.7779f))
                .GripRotation(-0.00000f, -0.00000f, 0.15235f, 0.98833f);
            Add("oraculo_quantico", UnarmedIdle, 0.75f, 0.2f, "Oráculo Quântico (A Temperança): foice-ampulheta erguida em equilíbrio, quietude").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeUpright; c.PoleCarry = IdleWeaponCarry.PoleCradle; c.BreathPeriod = 5.8f; c.SwayAmount = 0.008f; c.HeadLookAmount = 0.03f; c.LevitateMeters = 0.02f; c.LevitatePeriod = 5.5f; })
                .Heroic(0.9f);
            MakeAuthored(_map["oraculo_quantico"], "Idle_Authored_oraculo_quantico", new UnityEngine.Vector3(0.0069f, 0.0139f, 0.0722f), 0.0f,
                "Oráculo Quântico (A Temperança): foice-ampulheta em guarda alta e equilibrada, palma livre aberta")
                .HandTargets(
                    new UnityEngine.Vector3(0.2177f, 0.9334f, 0.1892f), new UnityEngine.Vector3(-0.0755f, -0.3926f, 0.9166f), new UnityEngine.Vector3(-0.9951f, 0.0889f, -0.0439f),
                    new UnityEngine.Vector3(0.0501f, 0.8324f, 0.5519f),
                    new UnityEngine.Vector3(-0.1907f, 0.9707f, 0.2600f), new UnityEngine.Vector3(0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(-0.0613f, 0.9869f, -0.1489f))
                .GripRotation(-0.00000f, 0.00000f, 0.24115f, 0.97049f);
            Add("arcanista_plasma", DarkMage, 0.9f, 0.1f, "Arcanista de Plasma (O Diabo): cajado em pé, a mão livre canaliza em gestos intensos").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.MaxArmOutDegrees = 0f; c.FreeHandHip = false; c.BreathPeriod = 4.4f; c.BreathAmount = 1.2f; c.SwayAmount = 0.012f; c.FacingFix = 0.9f; })
                .Heroic(0.85f);
            MakeAuthored(_map["arcanista_plasma"], "Idle_Authored_arcanista_plasma", new UnityEngine.Vector3(0.3529f, 0.1521f, 0.0207f), 0.0f,
                "Arcanista de Plasma (O Diabo): cajado em pé, mão livre baixa à frente canalizando, ombros largos")
                .HandTargets(
                    new UnityEngine.Vector3(0.3217f, 1.0035f, -0.0261f), new UnityEngine.Vector3(0.1517f, -0.4522f, 0.8789f), new UnityEngine.Vector3(-0.9737f, 0.0847f, 0.2116f),
                    new UnityEngine.Vector3(0.0994f, 0.9932f, 0.0598f),
                    new UnityEngine.Vector3(-0.2501f, 0.9114f, 0.1506f), new UnityEngine.Vector3(0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(-0.0613f, 0.9869f, -0.1489f))
                .GripRotation(0.00000f, -0.00000f, 0.50321f, 0.86416f);
            Add("atirador_fotons", SsIdle2, 0.95f, 0.2f, "Atirador de Fótons (A Torre): rifle baixo nas duas mãos, cano à frente-baixo, imóvel e preciso").Cfg(c =>
            { c.RifleCarry = IdleWeaponCarry.RifleLowReady; c.FacingFix = 0.9f; c.BladedDegrees = 10f; c.BreathPeriod = 4.8f; c.SwayAmount = 0.008f; c.HeadLookAmount = 0.05f; c.HeadLookPeriod = 8f; })
                .Heroic(0.8f);
            MakeAuthored(_map["atirador_fotons"], "Idle_Authored_atirador_fotons", new UnityEngine.Vector3(0.0340f, 0.0307f, 0.0191f), 0.0f,
                "Atirador de Fótons (A Torre): rifle baixo nas duas mãos com o cano à frente, base quadrada")
                .HandTargets(
                    new UnityEngine.Vector3(0.2354f, 0.8913f, 0.1016f), new UnityEngine.Vector3(-0.3482f, -0.7898f, 0.5049f), new UnityEngine.Vector3(-0.9366f, 0.3161f, -0.1515f),
                    new UnityEngine.Vector3(-0.2502f, -0.3003f, 0.9204f),
                    new UnityEngine.Vector3(0.0126f, 1.0007f, 0.2437f), new UnityEngine.Vector3(-0.6260f, -0.6750f, -0.3905f), new UnityEngine.Vector3(0.7386f, -0.6739f, -0.0191f))
                .GripRotation(-0.00000f, -0.00000f, -0.12272f, 0.99244f);
            Add("tecela_neon", Ginga3, 0.6f, 0.0f, "Tecelã Neon (A Estrela): dança hipnótica contínua com os leques, gestos junto ao corpo").Cfg(c =>
            { c.FacingFix = 0.6f; c.BreathPeriod = 4.0f; c.SwayAmount = 0.016f; c.MaxArmOutDegrees = 34f; c.FreeHandHip = false; })
                .Heroic(0.55f);
            MakeAuthored(_map["tecela_neon"], "Idle_Authored_tecela_neon", new UnityEngine.Vector3(0.0000f, 0.0000f, -0.0000f), 0.0f,
                "Tecelã Neon (A Estrela): um leque aberto erguido, o outro braço solto, quadril em contrapeso")
                .HandTargets(
                    new UnityEngine.Vector3(0.2623f, 1.2065f, 0.1749f), new UnityEngine.Vector3(-0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(0.0613f, 0.9869f, -0.1489f),
                    new UnityEngine.Vector3(0.4973f, 0.0992f, 0.8619f),
                    new UnityEngine.Vector3(-0.2385f, 0.8173f, 0.0312f), new UnityEngine.Vector3(-0.0494f, -0.9877f, 0.1482f), new UnityEngine.Vector3(0.9798f, -0.0191f, 0.1990f));
            Add("espectro_fase", AxeIdle, 0.6f, 0.6f, "Espectro de Fase (A Lua): flutua sem peso, lâmina recuada, oscila fora de fase").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.LevitateMeters = 0.11f; c.LevitatePeriod = 2.7f; c.FacingFix = 0.85f; c.BladedDegrees = 12f; c.BreathPeriod = 4.0f; c.SwayAmount = 0.03f; c.GlitchAmount = 0.15f; })
                .Heroic(0.8f);
            MakeAuthored(_map["espectro_fase"], "Idle_Authored_espectro_fase", new UnityEngine.Vector3(0.1040f, -0.1138f, 0.0041f), 0.0f,
                "Espectro de Fase (A Lua): leve, lâmina recuada, mão livre aberta flutuando")
                .HandTargets(
                    new UnityEngine.Vector3(0.2422f, 0.8393f, -0.0225f), new UnityEngine.Vector3(0.4627f, -0.8862f, -0.0235f), new UnityEngine.Vector3(-0.8805f, -0.4625f, 0.1036f),
                    new UnityEngine.Vector3(0.2006f, -0.5616f, -0.8027f),
                    new UnityEngine.Vector3(-0.1905f, 0.9699f, 0.2598f), new UnityEngine.Vector3(0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(-0.0613f, 0.9869f, -0.1489f))
                .GripRotation(0.00000f, -0.00000f, -0.79045f, 0.61253f);
            Add("invocador_cosmico", UnarmedLook1, 0.85f, 0.6f, "Invocador Cósmico (O Sol): cajado em pé, peito aberto, mão livre aberta para o céu").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.FreeHandHip = false; c.BreathPeriod = 5.2f; c.SwayAmount = 0.012f; c.HeadLookAmount = 0.03f; })
                .Heroic(0.95f)
                .P("Left Arm Front-Back", 0.25f).P("Left Forearm Stretch", -0.35f).P("Left Forearm Twist In-Out", 0.4f);
            MakeAuthored(_map["invocador_cosmico"], "Idle_Authored_invocador_cosmico", new UnityEngine.Vector3(0.3515f, 0.1589f, 0.0207f), 0.0f,
                "Invocador Cósmico (O Sol): cajado em pé, peito aberto, mão livre aberta erguida ao lado")
                .HandTargets(
                    new UnityEngine.Vector3(0.3223f, 1.0060f, -0.0256f), new UnityEngine.Vector3(0.1494f, -0.4681f, 0.8710f), new UnityEngine.Vector3(-0.9735f, 0.0847f, 0.2125f),
                    new UnityEngine.Vector3(0.0995f, 0.9932f, 0.0598f),
                    new UnityEngine.Vector3(-0.3661f, 1.1769f, 0.0872f), new UnityEngine.Vector3(0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(-0.0613f, 0.9869f, -0.1489f))
                .GripRotation(0.00000f, -0.00000f, 0.51094f, 0.85961f);
            Add("holografico", UnarmedIdle, 0.95f, 0.3f, "Holográfico (O Julgamento): orbe na mão, tremida de holograma no corpo (sem estalo de membro)").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.Animated; c.GlitchAmount = 0.45f; c.BreathPeriod = 3.9f; c.SwayAmount = 0.02f; c.FacingFix = 0.9f; })
                .Heroic(0.85f);
            MakeAuthored(_map["holografico"], "Idle_Authored_holografico", new UnityEngine.Vector3(0.0100f, 0.0048f, 0.1580f), 0.0f,
                "Holográfico (O Julgamento): orbe estendido à frente, mão livre na cintura")
                .HandTargets(
                    new UnityEngine.Vector3(0.2153f, 0.9619f, 0.2921f), new UnityEngine.Vector3(-0.3758f, 0.1610f, 0.9126f), new UnityEngine.Vector3(0.0613f, 0.9869f, -0.1489f),
                    new UnityEngine.Vector3(-0.0000f, 1.0000f, 0.0000f),
                    new UnityEngine.Vector3(-0.2231f, 1.0060f, 0.0262f), new UnityEngine.Vector3(0.3015f, -0.9045f, 0.3015f), new UnityEngine.Vector3(0.8780f, 0.1401f, -0.4577f))
                .GripRotation(0.50624f, 0.41142f, -0.21468f, 0.72689f);
            Add("nucleo_primordial", AxeLook1, 0.8f, 0.4f, "Núcleo Primordial (O Mundo): soberano, ponta da espada no chão, escudo ao lado").Cfg(c =>
            { c.MaxArmOutDegrees = 24f; c.BladeCarry = IdleWeaponCarry.BladeSideRest; c.FacingFix = 1f; c.BreathPeriod = 4.9f; c.SwayAmount = 0.012f; c.HeadLookAmount = 0.06f; c.HeadLookPeriod = 11f; })
                .Heroic(0.9f);
            MakeAuthored(_map["nucleo_primordial"], "Idle_Authored_nucleo_primordial", new UnityEngine.Vector3(0.0312f, 0.0272f, 0.0021f), 0.0f,
                "Núcleo Primordial (O Mundo): soberano, ponta da espada à frente ao centro, escudo erguido junto ao corpo")
                .HandTargets(
                    new UnityEngine.Vector3(0.1459f, 0.9770f, 0.1447f), new UnityEngine.Vector3(0.3006f, -0.6952f, 0.6529f), new UnityEngine.Vector3(0.7488f, -0.2520f, -0.6131f),
                    new UnityEngine.Vector3(-0.0929f, -0.9557f, 0.2794f),
                    new UnityEngine.Vector3(-0.1465f, 0.9398f, 0.2187f), new UnityEngine.Vector3(0.9197f, 0.3066f, 0.2453f), new UnityEngine.Vector3(0.0197f, 0.5879f, -0.8087f))
                .GripRotation(-0.00000f, 0.00000f, -0.14756f, 0.98905f);
        }

        /// <summary>Transforma a personalidade procedural em pose autorada; a versão procedural original vira o Fallback.</summary>
        private static IdlePersonality MakeAuthored(IdlePersonality p, string clip, UnityEngine.Vector3 gripOffsetMeters, float gripTwistDegrees, string mood)
        {
            var fb = p.CloneShallow(); fb.Fallback = null; fb.AuthoredPose = false;
            p.Fallback = fb; p.AuthoredPose = true; p.ClipName = clip; p.Speed = 1f; p.StartNormalized = 0f;
            p.AuthoredGripOffsetMeters = gripOffsetMeters; p.AuthoredGripTwistDegrees = gripTwistDegrees; p.Mood = mood;
            return p;
        }

        /// <summary>Alvos de IK das mãos exportados do Blender (dump_bl.py): posição, up (eixo dos dedos), forward (palma) e direção da lâmina.</summary>
        private static IdlePersonality HandTargets(this IdlePersonality p, UnityEngine.Vector3 rPos, UnityEngine.Vector3 rUp, UnityEngine.Vector3 rFwd, UnityEngine.Vector3 blade,
            UnityEngine.Vector3 lPos, UnityEngine.Vector3 lUp, UnityEngine.Vector3 lFwd)
        {
            p.AuthoredHandIK = true; p.AuthoredRHandPos = rPos; p.AuthoredRHandUp = rUp; p.AuthoredRHandFwd = rFwd; p.AuthoredBladeDir = blade;
            p.AuthoredLHandPos = lPos; p.AuthoredLHandUp = lUp; p.AuthoredLHandFwd = lFwd; return p;
        }

        /// <summary>Rotação do encaixe livre exportada do Blender (report "unity.R.rot", x,y,z,w).</summary>
        private static IdlePersonality GripRotation(this IdlePersonality p, float x, float y, float z, float w)
        { p.AuthoredGripRotation = new UnityEngine.Quaternion(x, y, z, w).normalized; return p; }

        private static IdlePersonality Cfg(this IdlePersonality p, Action<IdlePersonality> a) { a(p); return p; }

        /// <summary>Postura épica de herói (nunca zumbi): peito aberto, ombros baixos e atrás, queixo alto,
        /// arco heróico leve, base um pouco mais larga, braços com intenção (não pendurados).</summary>
        private static IdlePersonality Heroic(this IdlePersonality p, float k)
        {
            return p.P("Left Shoulder Down-Up", -0.12f * k).P("Right Shoulder Down-Up", -0.12f * k)
                .P("Left Shoulder Front-Back", -0.08f * k).P("Right Shoulder Front-Back", -0.08f * k)
                .P("Chest Front-Back", -0.08f * k).P("UpperChest Front-Back", -0.05f * k)
                .P("Spine Front-Back", -0.04f * k)
                .P("Head Nod Down-Up", -0.06f * k).P("Neck Nod Down-Up", -0.03f * k)
                .P("Left Arm Down-Up", -0.08f * k).P("Right Arm Down-Up", -0.08f * k)
                .P("Left Arm Front-Back", 0.08f * k).P("Right Arm Front-Back", 0.08f * k)
                .P("Left Forearm Stretch", -0.16f * k).P("Right Forearm Stretch", -0.16f * k)
                .P("Left Upper Leg In-Out", 0.12f * k).P("Right Upper Leg In-Out", 0.12f * k);
        }
    }
}
