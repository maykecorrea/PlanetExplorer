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
        /// Idle puro de captura (Mixamo Humanoid oficial por gênero: <see cref="CharacterIdlePersonalityCatalog.IdleParadoMasculino"/>
        /// ou <see cref="CharacterIdlePersonalityCatalog.IdleParadoFeminino"/>). Quando true, o driver NÃO aplica nenhuma
        /// camada procedural de músculos, braços, punhos, olhar ou IK — reproduz o clip 100% fiel ao arquivo FBX.
        /// </summary>
        public bool PureClipIdle;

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
        /// <summary>Escala da camada viva procedural sobre clips autorados (1 = padrão; 0 = usa exclusivamente a animação Foot-IK do clip).</summary>
        public float LivingMotionScale = 1f;
        /// <summary>Personalidade procedural usada quando o clip autorado não está disponível (null = não há).</summary>
        public IdlePersonality Fallback;

        internal IdlePersonality CloneShallow() => (IdlePersonality)MemberwiseClone();

        internal IdlePersonality CloneWithOwnPosture()
        {
            var copy = new IdlePersonality
            {
                CharacterId = CharacterId,
                ClipName = ClipName,
                Speed = Speed,
                StartNormalized = StartNormalized,
                Mood = Mood,
                BladeCarry = BladeCarry,
                PoleCarry = PoleCarry,
                RifleCarry = RifleCarry,
                BreathPeriod = BreathPeriod,
                BreathAmount = BreathAmount,
                SwayPeriod = SwayPeriod,
                SwayAmount = SwayAmount,
                HeadLookPeriod = HeadLookPeriod,
                HeadLookAmount = HeadLookAmount,
                BounceMeters = BounceMeters,
                BouncePeriod = BouncePeriod,
                LevitateMeters = LevitateMeters,
                LevitatePeriod = LevitatePeriod,
                GlitchAmount = GlitchAmount,
                FreeHandHip = FreeHandHip,
                FacingFix = FacingFix,
                BladedDegrees = BladedDegrees,
                MaxArmOutDegrees = MaxArmOutDegrees,
                PureClipIdle = PureClipIdle,
                AuthoredPose = AuthoredPose,
                AuthoredGripOffsetMeters = AuthoredGripOffsetMeters,
                AuthoredGripTwistDegrees = AuthoredGripTwistDegrees,
                AuthoredGripRotation = AuthoredGripRotation,
                AuthoredHandIK = AuthoredHandIK,
                AuthoredRHandPos = AuthoredRHandPos,
                AuthoredRHandUp = AuthoredRHandUp,
                AuthoredRHandFwd = AuthoredRHandFwd,
                AuthoredBladeDir = AuthoredBladeDir,
                AuthoredLHandPos = AuthoredLHandPos,
                AuthoredLHandUp = AuthoredLHandUp,
                AuthoredLHandFwd = AuthoredLHandFwd,
                LivingMotionScale = LivingMotionScale,
                Fallback = null,
            };
            copy.Posture.AddRange(Posture);
            return copy;
        }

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
                if (PureClipIdle) sb.Append("|pure");
                if (AuthoredPose) sb.Append("|authored");
                foreach (var kv in Posture) sb.Append('|').Append(kv.Key).Append('=').Append(kv.Value.ToString("0.00", ci));
                return sb.ToString();
            }
        }

        internal IdlePersonality P(string muscle, float v) { Posture.Add(new KeyValuePair<string, float>(muscle, v)); return this; }
    }

    /// <summary>
    /// Mapa oficial personagem → idle parado por gênero (<see cref="IdleParadoMasculino"/> / <see cref="IdleParadoFeminino"/>),
    /// usado pelo palco 3D (criação de avatar, seleção de classe, ficha, party), pelo idle em jogo e na Nave-Mãe.
    /// Uso: <c>CharacterIdlePersonalityCatalog.Get(id)</c> / <c>GetIdleClip(id)</c>; no modelo: <c>HeroAnimationController.PlayPersonalityIdle(id)</c>.
    /// </summary>
    public static class CharacterIdlePersonalityCatalog
    {
        private static readonly Dictionary<string, IdlePersonality> _map = new Dictionary<string, IdlePersonality>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "hero_male", "hero_prince_anu" }, { "kael", "hero_prince_anu" }, { "ally_kael_anu", "hero_prince_anu" },
            { "hero_female", "hero_princess_anu" }, { "aelira", "hero_princess_anu" }, { "ally_aelira_anu", "hero_princess_anu" },
            { "angelica_solis", "paladina_solar" }, { "party_angelica", "paladina_solar" },
            { "aurelia", "paladina_solar" }, { "aurelia_solis", "paladina_solar" }, { "party_aurelia", "paladina_solar" }, { "party_aurelia_solis", "paladina_solar" },
            { "grao_arconte_lamina", "grao_arquiteto_lamina" }, { "valerius_korr", "grao_arquiteto_lamina" }, { "valeriuskorr", "grao_arquiteto_lamina" }, { "party_valerius", "grao_arquiteto_lamina" },
            { "dante_ferros", "engenheiro_balistico" }, { "party_dante", "engenheiro_balistico" },
            { "lucien_vey", "inquisidor_psionico" }, { "party_lucien", "inquisidor_psionico" },
            { "nyra_astria", "hibrida_draconica" }, { "party_nyra", "hibrida_draconica" },
            { "rhea_voss", "quebradora_sistemas" }, { "party_rhea", "quebradora_sistemas" },
            { "kieran_ashvale", "mercenario_dimensional" }, { "party_kieran", "mercenario_dimensional" },
            { "selene_vaelor", "gemea_celeste" }, { "party_selene", "gemea_celeste" },
            { "noxian_vaelor", "gemeo_abissal" }, { "party_noxian", "gemeo_abissal" },
            { "gemeos_anomalia", "gemea_celeste" },
            { "darian_locke", "corsario_estelar" }, { "party_darian", "corsario_estelar" },
            { "party_cibermonge", "cibermonge" },
            { "m01", "avatar_m01" }, { "avatar_m01", "avatar_m01" },
            { "m02", "avatar_m02" }, { "avatar_m02", "avatar_m02" },
            { "m03", "avatar_m03" }, { "avatar_m03", "avatar_m03" },
            { "m04", "avatar_m04" }, { "avatar_m04", "avatar_m04" },
            { "m05", "avatar_m05" }, { "avatar_m05", "avatar_m05" },
            { "m06", "avatar_m06" }, { "avatar_m06", "avatar_m06" },
            { "m07", "avatar_m07" }, { "avatar_m07", "avatar_m07" },
            { "f01", "avatar_f01" }, { "avatar_f01", "avatar_f01" },
            { "f02", "avatar_f02" }, { "avatar_f02", "avatar_f02" },
            { "f03", "avatar_f03" }, { "avatar_f03", "avatar_f03" },
            { "f04", "avatar_f04" }, { "avatar_f04", "avatar_f04" },
            { "f05", "avatar_f05" }, { "avatar_f05", "avatar_f05" },
            { "f06", "avatar_f06" }, { "avatar_f06", "avatar_f06" },
            { "f07", "avatar_f07" }, { "avatar_f07", "avatar_f07" },
        };

        /// <summary>IDs canônicos de todos os personagens femininos do jogo (avatares, protagonista, lendárias, classes e tripulantes).</summary>
        private static readonly HashSet<string> FemaleCanonicalIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "avatar_f01", "avatar_f02", "avatar_f03", "avatar_f04", "avatar_f05", "avatar_f06", "avatar_f07",
            "hero_princess_anu",
            "paladina_solar", "hibrida_draconica", "quebradora_sistemas", "gemea_celeste",
            "bio_alquimista", "luminar", "saqueador", "oraculo_quantico",
            "atirador_fotons", "tecela_neon", "invocador_cosmico", "nucleo_primordial",
            "koor_scavenger", "npc_koor_scavenger", "npc_koor_scavenger_b",
        };

        /// <summary>Idle parado limpo para personagens masculinos no menu/vitrine e desarmados (Resources/Animations/Hero/Pro_Melee_Axe_Pack_unarmed idle.fbx).</summary>
        public const string IdleParadoMasculino = "Pro_Melee_Axe_Pack_unarmed idle";
        /// <summary>Idle parado oficial para TODOS os personagens femininos (Resources/Animations/Hero/Idle_Parado_Feminino.fbx).</summary>
        public const string IdleParadoFeminino = "Idle_Parado_Feminino";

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
        /// <summary>Idle heroico legado do protagonista (Hero_HeroicIdle_Sword.fbx em Resources/Animations/Hero).</summary>
        public const string HeroicIdleSword = "Hero_HeroicIdle_Sword";
        /// <summary>Idle oficial AAA do Príncipe de ANU (Idle_Authored_hero_prince_anu.fbx em Resources/Animations/Hero).</summary>
        public const string IdleAuthoredHeroPrinceAnu = "Idle_Authored_hero_prince_anu";

        private static bool _init;

        public static IReadOnlyDictionary<string, IdlePersonality> All { get { Init(); return _map; } }

        public static string ResolveId(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return null;
            string id = characterId.Trim();
            return _alias.TryGetValue(id, out var a) ? a : id;
        }

        /// <summary>Determina se o identificador de personagem/avatar/classe/aliado corresponde a um personagem feminino.</summary>
        public static bool IsFemaleCharacterId(string characterId)
        {
            if (string.IsNullOrWhiteSpace(characterId)) return false;
            string resolved = ResolveId(characterId);
            if (!string.IsNullOrEmpty(resolved) && FemaleCanonicalIds.Contains(resolved))
                return true;

            string low = (resolved ?? characterId).Trim().ToLowerInvariant();
            if (low.Contains("avatar_f")
                || (low.Length == 3 && low[0] == 'f' && char.IsDigit(low[1]) && char.IsDigit(low[2]))
                || low.Contains("hero_female")
                || low.Contains("princess")
                || low.Contains("aelira")
                || low.Contains("angelica")
                || low.Contains("aurelia")
                || low.Contains("nyra")
                || low.Contains("rhea")
                || low.Contains("selene")
                || low.Contains("scavenger")
                || low.Contains("catadora")
                || low.Contains("bioalquimista")
                || low.Contains("luminar")
                || low.Contains("saqueador")
                || low.Contains("oraculoquantico")
                || low.Contains("atiradorfotons")
                || low.Contains("tecelaneon")
                || low.Contains("invocadorcosmico")
                || low.Contains("nucleoprimordial")
                || low.Contains("female"))
                return true;

            return false;
        }

        /// <summary>Retorna o clip oficial de idle parado conforme o gênero (<see cref="IdleParadoFeminino"/> ou <see cref="IdleParadoMasculino"/>).</summary>
        public static string GetGenderIdleClip(bool isFemale) => isFemale ? IdleParadoFeminino : IdleParadoMasculino;

        /// <summary>Retorna o clip oficial de idle parado para o personagem/avatar/classe informado.</summary>
        public static string GetGenderIdleClipForId(string characterId) => GetGenderIdleClip(IsFemaleCharacterId(characterId));

        /// <summary>Personalidade do personagem (null se o id não é um herói/classe/companheiro conhecido).</summary>
        public static IdlePersonality Get(string characterId)
        {
            Init();
            string id = ResolveId(characterId);
            if (id == null || !_map.TryGetValue(id, out var p)) return null;
            // Se o clip oficial/autorado não existir no projeto, cai no fallback procedural (nunca fica sem idle).
            if ((p.AuthoredPose || p.PureClipIdle) && p.Fallback != null && HeroAnimationController.LoadClipByResourceName(p.ClipName) == null)
                return p.Fallback;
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
                || p.Contains("paladina") || p.Contains("corsario") || p.Contains("tridente") || p.Contains("hibrida") || p.Contains("inquisidor"))
                return IdleWeaponFamily.Pole;
            if (p.Contains("2m") || p.Contains("greatsword") || p.Contains("grao_arquiteto") || p.Contains("mercenario") || p.Contains("void"))
                return IdleWeaponFamily.GreatBlade;
            if (p.Contains("espada") || p.Contains("sword") || p.Contains("lamina") || p.Contains("meialua") || p.Contains("gemeos"))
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
            // Príncipe de ANU (Hero_Male_Base em T-pose): idle soberano autorado à mão no Blender (204 frames @ 30 FPS,
            // 110 ossos incluindo 32 Dread_S*, Foot-IK exato com 0,0 mm de deslize, coluna nobre ereta sem corcunda,
            // mãos livres da faixa/quadril e dedos orgânicos — excelente desarmado no palco e armado em jogo).
            Add("hero_prince_anu", UnarmedLook2, 0.95f, 0.10f, "Herdeiro em vigília: peito aberto, queixo alto, braços livres e postura soberana").Cfg(c =>
            {
                c.BladeCarry = IdleWeaponCarry.BladeLowReady;
                c.PoleCarry = IdleWeaponCarry.PolePlanted;
                c.FreeHandHip = false;
                c.MaxArmOutDegrees = 0f;
                c.BreathPeriod = 4.8f;
                c.SwayAmount = 0.018f;
                c.HeadLookAmount = 0.08f;
                c.HeadLookPeriod = 10f;
                c.LivingMotionScale = 0f;
            })
                .Heroic(1.0f);
            MakeAuthored(_map["hero_prince_anu"], IdleAuthoredHeroPrinceAnu, UnityEngine.Vector3.zero, 0.0f,
                "Príncipe de ANU (Kael — pose autorada AAA): contrapposto atlético nobre, coluna ereta sem corcunda, ombros abertos, braços livres da faixa/quadril e olhar soberano");
            // Princesa de ANU (Hero_Female_Base V2 em T-pose): idle épico autorado à mão no Blender (204 frames @ 30 FPS,
            // Foot-IK exato com 0,0 mm de deslize, coluna 100% ereta sem corcunda, queixo erguido, olhar pelo horizonte e
            // braços em guarda heróica equilibrada fora da saia — épico desarmado no palco e pronto para espada/escudo em jogo).
            Add("hero_princess_anu", UnarmedLook1, 0.95f, 0.15f, "Princesa de ANU (Herói Épico): postura perfeitamente reta e altiva, respiração majestosa e olhar soberano").Cfg(c =>
            {
                c.BladeCarry = IdleWeaponCarry.BladeLowReady;
                c.PoleCarry = IdleWeaponCarry.PolePlanted;
                c.FreeHandHip = false;
                c.MaxArmOutDegrees = 0f;
                c.FacingFix = 0.85f;
                c.BladedDegrees = 8f;
                c.BreathPeriod = 4.6f;
                c.BreathAmount = 0.90f;
                c.SwayPeriod = 6.8f;
                c.SwayAmount = 0.014f;
                c.HeadLookAmount = 0.08f;
                c.HeadLookPeriod = 6.8f;
                c.LivingMotionScale = 0f;
            })
                .P("Left Shoulder Down-Up", -0.08f).P("Right Shoulder Down-Up", -0.08f)
                .P("Left Shoulder Front-Back", -0.06f).P("Right Shoulder Front-Back", -0.06f)
                .P("Left Arm Down-Up", 0.06f).P("Right Arm Down-Up", 0.08f)
                .P("Left Forearm Stretch", -0.10f).P("Right Forearm Stretch", -0.10f);
            MakeAuthored(_map["hero_princess_anu"], "Idle_Authored_hero_princess_anu", UnityEngine.Vector3.zero, 0.0f,
                "Princesa de ANU (Herói Épico — pose autorada): postura perfeitamente reta e altiva, peito aberto, queixo erguido, base firme e braços em guarda heróica equilibrada fora da saia")
                .HandTargets(
                    new UnityEngine.Vector3(0.2928f, 0.8565f, 0.0799f), new UnityEngine.Vector3(-0.0599f, -0.9690f, 0.2397f), new UnityEngine.Vector3(-0.9948f, 0.0779f, 0.0660f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2846f, 0.8978f, 0.1505f), new UnityEngine.Vector3(0.1396f, -0.8877f, 0.4388f), new UnityEngine.Vector3(0.9901f, 0.1304f, -0.0512f));

            // ===== 9 Lendários =====
            Add("paladina_solar", SsIdle, 0.85f, 0.2f, "Paladina solene: lança solar em pé, postura reta e altiva, base firme").Cfg(c =>
            {
                c.BladeCarry = IdleWeaponCarry.BladeSideRest;
                c.PoleCarry = IdleWeaponCarry.PolePlanted;
                c.BreathPeriod = 5.2f;
                c.SwayAmount = 0.012f;
                c.HeadLookAmount = 0.04f;
                c.LivingMotionScale = 0f;
            })
                .Heroic(0.9f);
            MakeAuthored(_map["paladina_solar"], "Idle_Authored_paladina_solar", UnityEngine.Vector3.zero, -5.0f,
                "Aurelia / Angelica Solis (Paladina Solar — pose autorada): postura perfeitamente reta, nobre e simétrica, capa real alinhada, pés firmes no chão e braços naturais fora da armadura")
                .HandTargets(
                    new UnityEngine.Vector3(0.3163f, 0.9025f, 0.0791f), new UnityEngine.Vector3(-0.0502f, -0.9740f, 0.2209f), new UnityEngine.Vector3(-0.9949f, 0.0682f, 0.0747f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3115f, 0.9360f, 0.1328f), new UnityEngine.Vector3(0.0998f, -0.9279f, 0.3592f), new UnityEngine.Vector3(0.9932f, 0.1147f, 0.0203f));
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
            Add("sucateiro", AxeLook2, 1.0f, 0.55f, "Sucateiro (O Louco): base ágil e inquieta, troca o peso com leveza e observa o horizonte").Cfg(c =>
            { c.MaxArmOutDegrees = 24f; c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FacingFix = 0.85f; c.BladedDegrees = 10f; c.SwayAmount = 0.02f; c.SwayPeriod = 5.2f; c.HeadLookAmount = 0.10f; c.HeadLookPeriod = 7.0f; c.BreathPeriod = 4.4f; c.LivingMotionScale = 0f; })
                .Heroic(0.8f);
            MakeAuthored(_map["sucateiro"], "Idle_Authored_sucateiro", UnityEngine.Vector3.zero, 0.0f,
                "Sucateiro (O Louco — Desarmado): base ágil centrada, mão esquerda erguida conferindo o bracelete, mão direita solta junto à bolsa e olhar curioso pelo horizonte")
                .HandTargets(
                    new UnityEngine.Vector3(0.2666f, 0.9877f, 0.1770f), new UnityEngine.Vector3(-0.2009f, -0.8841f, 0.4219f), new UnityEngine.Vector3(-0.9759f, 0.2179f, -0.0083f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2851f, 1.0555f, 0.2725f), new UnityEngine.Vector3(0.3218f, 0.0126f, 0.9467f), new UnityEngine.Vector3(0.6663f, 0.7074f, -0.2359f));
            Add("bio_alquimista", Parado, 0.9f, 0.45f, "Bio-Alquimista (O Mago): postura botânica graciosa, respiração orgânica e gesto de canalização viva").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PoleCradle; c.BreathPeriod = 3.8f; c.BreathAmount = 1.15f; c.SwayAmount = 0.022f; c.SwayPeriod = 5.4f; c.HeadLookAmount = 0.08f; c.HeadLookPeriod = 6.6f; c.LivingMotionScale = 0f; })
                .P("Head Tilt Left-Right", 0.05f).Heroic(0.85f);
            MakeAuthored(_map["bio_alquimista"], "Idle_Authored_bio_alquimista", UnityEngine.Vector3.zero, 0.0f,
                "Bio-Alquimista (O Mago — Desarmada): postura botânica centrada, mão direita erguida com palma aberta sentindo esporos luminosos e mão esquerda relaxada livre das pétalas")
                .HandTargets(
                    new UnityEngine.Vector3(0.2171f, 0.9930f, 0.2177f), new UnityEngine.Vector3(-0.4488f, -0.0441f, 0.8926f), new UnityEngine.Vector3(-0.5526f, 0.7987f, -0.2384f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2641f, 0.8958f, 0.1035f), new UnityEngine.Vector3(0.0805f, -0.9561f, 0.2818f), new UnityEngine.Vector3(0.9877f, 0.1146f, 0.1066f));
            Add("luminar", Parado, 0.8f, 0.05f, "Luminar (A Sacerdotisa): postura celestial régia, palmas abertas em bênção estelar e respiração luminosa").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.BreathPeriod = 4.6f; c.BreathAmount = 1.12f; c.SwayAmount = 0.014f; c.SwayPeriod = 6.4f; c.HeadLookAmount = 0.05f; c.HeadLookPeriod = 7.8f; c.LivingMotionScale = 0f; })
                .Heroic(1.0f);
            MakeAuthored(_map["luminar"], "Idle_Authored_luminar", UnityEngine.Vector3.zero, 0.0f,
                "Luminar (A Sacerdotisa — Desarmada): coluna altiva sob os halos dourados, mãos aproximadas à frente em bênção estelar serena com palmas abertas e respiração majestosa")
                .HandTargets(
                    new UnityEngine.Vector3(0.2272f, 1.0034f, 0.2549f), new UnityEngine.Vector3(-0.6026f, -0.1530f, 0.7833f), new UnityEngine.Vector3(-0.6646f, 0.6396f, -0.3863f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2378f, 1.0201f, 0.2653f), new UnityEngine.Vector3(0.5832f, -0.1288f, 0.8021f), new UnityEngine.Vector3(0.6863f, 0.6063f, -0.4017f));
            Add("terraformador", Soldier, 0.85f, 0.65f, "Terraformador (A Imperatriz): base ampla enraizada, coluna firme e palmas voltadas para a terra").Cfg(c =>
            { c.MaxArmOutDegrees = 24f; c.PoleCarry = IdleWeaponCarry.PoleLean; c.BreathPeriod = 5.0f; c.SwayAmount = 0.015f; c.HeadLookAmount = 0.05f; c.LivingMotionScale = 0f; })
                .P("Spine Left-Right", 0.04f).Heroic(0.85f);
            MakeAuthored(_map["terraformador"], "Idle_Authored_terraformador", UnityEngine.Vector3.zero, 0.0f,
                "Terraformador (A Imperatriz — Desarmado): base ampla enraizada, braços livres das folhas do quadril com palmas voltadas para o solo sentindo o pulso tectônico")
                .HandTargets(
                    new UnityEngine.Vector3(0.4325f, 1.0615f, 0.1533f), new UnityEngine.Vector3(0.3579f, -0.7212f, 0.5931f), new UnityEngine.Vector3(-0.4655f, -0.6885f, -0.5562f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.4349f, 1.0335f, 0.1500f), new UnityEngine.Vector3(-0.3451f, -0.7442f, 0.5719f), new UnityEngine.Vector3(0.4780f, -0.6638f, -0.5753f));
            Add("vanguarda", SsIdle, 1.1f, 0.55f, "Vanguarda (O Imperador): bastião imperial de base larga, peito firme e braços blindados em prontidão serena").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeGuard; c.FacingFix = 0.9f; c.BladedDegrees = 10f; c.BreathPeriod = 3.6f; c.BreathAmount = 1.2f; c.SwayAmount = 0.01f; c.MaxArmOutDegrees = 14f; c.LivingMotionScale = 0f; })
                .Heroic(0.8f);
            MakeAuthored(_map["vanguarda"], "Idle_Authored_vanguarda", UnityEngine.Vector3.zero, 0.0f,
                "Vanguarda (O Imperador — Desarmado): bastião imperial de base larga e peito solar desobstruído, braços blindados firmes nas laterais em punhos serenos e respiração sólida")
                .HandTargets(
                    new UnityEngine.Vector3(0.3537f, 0.9251f, 0.1307f), new UnityEngine.Vector3(0.0800f, -0.9505f, 0.3002f), new UnityEngine.Vector3(-0.9897f, -0.0400f, 0.1374f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3180f, 0.9434f, 0.1433f), new UnityEngine.Vector3(0.1000f, -0.9196f, 0.3798f), new UnityEngine.Vector3(0.9886f, 0.1351f, 0.0669f));
            Add("emissario", Negotiating, 0.9f, 0.3f, "Emissário (O Hierofante): postura diplomática imponente e gesto retórico vocal").Cfg(c =>
            { c.RifleCarry = IdleWeaponCarry.RifleShoulder; c.BreathPeriod = 4.0f; c.BreathAmount = 1.1f; c.SwayAmount = 0.018f; c.SwayPeriod = 5.8f; c.HeadLookAmount = 0.075f; c.HeadLookPeriod = 6.8f; c.LivingMotionScale = 0f; })
                .Heroic(0.85f);
            MakeAuthored(_map["emissario"], "Idle_Authored_emissario", UnityEngine.Vector3.zero, 0.0f,
                "Emissário (O Hierofante — Desarmado): coluna aristocrática centrada diante do ornamento dorsal ciano, mão direita elevada em gesto retórico expressivo e mão esquerda composta junto à faixa")
                .HandTargets(
                    new UnityEngine.Vector3(0.2701f, 1.0861f, 0.2422f), new UnityEngine.Vector3(-0.4350f, 0.1544f, 0.8871f), new UnityEngine.Vector3(-0.6528f, 0.6244f, -0.4288f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2633f, 0.9392f, 0.1442f), new UnityEngine.Vector3(0.1798f, -0.8989f, 0.3995f), new UnityEngine.Vector3(0.9609f, 0.2474f, 0.1242f));
            Add("sintetizador", UnarmedLook2, 1.05f, 0.85f, "Sintetizador (Os Enamorados): postura musical graciosa, marca o ritmo com a cabeça e o quadril").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.BreathPeriod = 4.4f; c.SwayAmount = 0.02f; c.SwayPeriod = 5.0f; c.BounceMeters = 0.004f; c.BouncePeriod = 1.3f; c.HeadLookAmount = 0.04f; c.LivingMotionScale = 0f; })
                .P("Head Tilt Left-Right", 0.04f).Heroic(0.85f);
            MakeAuthored(_map["sintetizador"], "Idle_Authored_sintetizador", UnityEngine.Vector3.zero, 0.0f,
                "Sintetizador (Os Enamorados — Desarmado): postura musical graciosa centrada sobre os saltos, ambas as mãos erguidas à frente em regência harmônica contrapontística e leve balanço rítmico")
                .HandTargets(
                    new UnityEngine.Vector3(0.3249f, 1.1110f, 0.2208f), new UnityEngine.Vector3(-0.5293f, -0.1434f, 0.8362f), new UnityEngine.Vector3(-0.7822f, 0.4642f, -0.4156f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3463f, 1.1064f, 0.1956f), new UnityEngine.Vector3(0.4882f, -0.2129f, 0.8463f), new UnityEngine.Vector3(0.8139f, 0.4611f, -0.3535f));
            Add("lancador_orbital", AxeLook1, 1.0f, 0.75f, "Lançador Orbital (O Carro): base aerodinâmica firme, pernas prontas para impulso e respiração controlada").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.FacingFix = 0.85f; c.BladedDegrees = 14f; c.BounceMeters = 0.008f; c.BouncePeriod = 1.2f; c.BreathPeriod = 4.4f; c.HeadLookAmount = 0.05f; c.LivingMotionScale = 0f; })
                .Heroic(0.8f);
            MakeAuthored(_map["lancador_orbital"], "Idle_Authored_lancador_orbital", UnityEngine.Vector3.zero, 0.0f,
                "Lançador Orbital (O Carro — Desarmado): base aerodinâmica centrada sobre botas niveladas, braços recuados como estabilizadores livres das asas dorsais e respiração firme")
                .HandTargets(
                    new UnityEngine.Vector3(0.3499f, 0.9774f, 0.0501f), new UnityEngine.Vector3(0.1400f, -0.9300f, 0.3400f), new UnityEngine.Vector3(-0.9769f, -0.0736f, 0.2008f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3515f, 0.9671f, 0.0578f), new UnityEngine.Vector3(-0.1403f, -0.9220f, 0.3608f), new UnityEngine.Vector3(0.9785f, -0.0735f, 0.1928f));
            Add("cibermonge", AxeBlock, 0.9f, 0.15f, "Cibermonge (A Força): guarda de punhos erguida, quica leve na base").Cfg(c =>
            { c.FacingFix = 0.8f; c.BladedDegrees = 22f; c.BounceMeters = 0.008f; c.BouncePeriod = 1.15f; c.BreathPeriod = 4.2f; c.BreathAmount = 1.15f; c.SwayAmount = 0.015f; c.MaxArmOutDegrees = 0f; c.FreeHandHip = false; })
                .Heroic(0.7f);
            MakeAuthored(_map["cibermonge"], "Idle_Authored_cibermonge", new UnityEngine.Vector3(0.0000f, -0.0000f, -0.0000f), 0.0f,
                "Cibermonge (A Força): guarda de punhos erguida à frente do peito, base de luta")
                .HandTargets(
                    new UnityEngine.Vector3(0.1046f, 1.0285f, 0.2615f), new UnityEngine.Vector3(-0.3841f, 0.7682f, 0.5121f), new UnityEngine.Vector3(-0.8711f, -0.1176f, -0.4769f),
                    new UnityEngine.Vector3(-0.3841f, 0.7682f, 0.5121f),
                    new UnityEngine.Vector3(-0.1046f, 1.0285f, 0.2615f), new UnityEngine.Vector3(0.3841f, 0.7682f, 0.5121f), new UnityEngine.Vector3(0.8711f, -0.1176f, -0.4769f));
            Add("psionico", LongbowIdle, 0.7f, 0.5f, "Psiônico (O Eremita): postura ereta e solene sob o capuz, respiração calma em concentração telecinética").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PoleCradle; c.BreathPeriod = 5.4f; c.SwayAmount = 0.012f; c.FacingFix = 0.9f; c.LivingMotionScale = 0f; })
                .Heroic(0.9f);
            MakeAuthored(_map["psionico"], "Idle_Authored_psionico", UnityEngine.Vector3.zero, 0.0f,
                "Psiônico (O Eremita — Desarmado): postura ereta e solene sob o capuz erguido, ambas as mãos abertas à altura do peito moldando esfera telecinética em órbita serena")
                .HandTargets(
                    new UnityEngine.Vector3(0.2590f, 1.1500f, 0.3110f), new UnityEngine.Vector3(-0.2940f, 0.3323f, 0.8962f), new UnityEngine.Vector3(-0.8196f, 0.3948f, -0.4152f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2622f, 1.1505f, 0.2799f), new UnityEngine.Vector3(0.2987f, 0.3494f, 0.8881f), new UnityEngine.Vector3(0.8275f, 0.3688f, -0.4234f));
            Add("cronomante_estelar", Parado, 0.55f, 0.35f, "Cronomante Estelar (A Roda da Fortuna): tempo dilatado em postura ereta, olhar atento ao mostrador temporal").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeUpright; c.PoleCarry = IdleWeaponCarry.PolePlanted; c.BreathPeriod = 6.5f; c.SwayAmount = 0.02f; c.SwayPeriod = 9f; c.HeadLookAmount = 0.09f; c.HeadLookPeriod = 13f; c.LivingMotionScale = 0f; })
                .P("Head Tilt Left-Right", -0.03f).Heroic(0.9f);
            MakeAuthored(_map["cronomante_estelar"], "Idle_Authored_cronomante_estelar", UnityEngine.Vector3.zero, 0.0f,
                "Cronomante Estelar (A Roda da Fortuna — Desarmado): coluna alinhada, mão esquerda elevada inspecionando mostrador temporal e mão direita em pêndulo lento ao lado do casaco")
                .HandTargets(
                    new UnityEngine.Vector3(0.2997f, 0.9565f, 0.1816f), new UnityEngine.Vector3(-0.0839f, -0.8933f, 0.4416f), new UnityEngine.Vector3(-0.9933f, 0.1102f, 0.0340f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2384f, 1.1559f, 0.3132f), new UnityEngine.Vector3(0.5154f, 0.3131f, 0.7977f), new UnityEngine.Vector3(0.5980f, 0.5354f, -0.5965f));
            Add("ronin_cristal", SsIdle4, 0.65f, 0.1f, "Ronin de Cristal (A Justiça): postura marcial zanshin centrada de mãos livres, imóvel e vigilante").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.BreathPeriod = 6.0f; c.BreathAmount = 1.3f; c.SwayAmount = 0.005f; c.HeadLookAmount = 0f; c.FacingFix = 0.9f; c.BladedDegrees = 8f; c.LivingMotionScale = 0f; })
                .Heroic(0.85f);
            MakeAuthored(_map["ronin_cristal"], "Idle_Authored_ronin_cristal", UnityEngine.Vector3.zero, 0.0f,
                "Ronin de Cristal (A Justiça — Desarmado): postura marcial zanshin centrada de mãos livres, braços baixos e firmes junto ao quadril em respiração profunda e vigilante")
                .HandTargets(
                    new UnityEngine.Vector3(0.3562f, 0.9990f, 0.1335f), new UnityEngine.Vector3(0.0599f, -0.9387f, 0.3395f), new UnityEngine.Vector3(-0.9928f, -0.0208f, 0.1177f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3334f, 1.0111f, 0.2113f), new UnityEngine.Vector3(-0.0598f, -0.8968f, 0.4384f), new UnityEngine.Vector3(0.9945f, -0.0157f, 0.1035f));
            Add("saqueador", AxeIdle, 0.78f, 0.6f, "Saqueador (O Enforcado): base ágil à espreita, peito aberto, mãos livres e olhos varrendo o terreno").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.FacingFix = 0.85f; c.BladedDegrees = 10f; c.BreathPeriod = 4.4f; c.HeadLookAmount = 0.12f; c.HeadLookPeriod = 6.0f; c.SwayAmount = 0.016f; c.MaxArmOutDegrees = 18f; c.LivingMotionScale = 0f; })
                .Heroic(0.9f);
            MakeAuthored(_map["saqueador"], "Idle_Authored_saqueador", UnityEngine.Vector3.zero, 0.0f,
                "Saqueador (O Enforcado — Desarmada): base ágil centrada sobre saltos nivelados, mão direita alta em prontidão de reconhecimento, esquerda em contrapeso e olhar rápido")
                .HandTargets(
                    new UnityEngine.Vector3(0.2828f, 1.1351f, 0.3127f), new UnityEngine.Vector3(-0.2692f, 0.3518f, 0.8965f), new UnityEngine.Vector3(-0.8156f, 0.4118f, -0.4065f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2982f, 1.1094f, 0.2277f), new UnityEngine.Vector3(0.1400f, -0.6100f, 0.7800f), new UnityEngine.Vector3(0.9626f, -0.1006f, -0.2515f));
            Add("cavaleiro_vazio", UnarmedIdle, 0.68f, 0.4f, "Cavaleiro do Vazio (A Morte): postura blindada ereta e imponente, manoplas livres e respiração pesada").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladePlanted2H; c.BreathPeriod = 4.6f; c.BreathAmount = 1.6f; c.SwayAmount = 0.01f; c.LivingMotionScale = 0f; })
                .Heroic(1.05f);
            MakeAuthored(_map["cavaleiro_vazio"], "Idle_Authored_cavaleiro_vazio", UnityEngine.Vector3.zero, 0.0f,
                "Cavaleiro do Vazio (A Morte — Desarmado): base blindada imponente de elmo erguido, manopla direita elevada pulsando gravidade abissal e braço esquerdo pesado livre da capa")
                .HandTargets(
                    new UnityEngine.Vector3(0.3392f, 1.0908f, 0.2782f), new UnityEngine.Vector3(-0.2196f, 0.0850f, 0.9719f), new UnityEngine.Vector3(-0.8516f, 0.4693f, -0.2334f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3330f, 0.9216f, 0.1134f), new UnityEngine.Vector3(-0.0599f, -0.9387f, 0.3395f), new UnityEngine.Vector3(0.9920f, -0.0182f, 0.1247f));
            Add("oraculo_quantico", UnarmedIdle, 0.75f, 0.2f, "Oráculo Quântico (A Temperança): postura meditativa equilibrada em quietude e respiração compassada").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeUpright; c.PoleCarry = IdleWeaponCarry.PoleCradle; c.BreathPeriod = 5.8f; c.SwayAmount = 0.008f; c.HeadLookAmount = 0.03f; c.LivingMotionScale = 0f; })
                .Heroic(0.9f);
            MakeAuthored(_map["oraculo_quantico"], "Idle_Authored_oraculo_quantico", UnityEngine.Vector3.zero, 0.0f,
                "Oráculo Quântico (A Temperança — Desarmado): postura meditativa equilibrada livre da capa dourada, palmas abertas em balança temporal antifásica e respiração calma")
                .HandTargets(
                    new UnityEngine.Vector3(0.2996f, 0.9810f, 0.2480f), new UnityEngine.Vector3(-0.2255f, -0.3393f, 0.9133f), new UnityEngine.Vector3(-0.7758f, 0.6296f, 0.0423f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3097f, 1.1190f, 0.2770f), new UnityEngine.Vector3(0.3845f, 0.1366f, 0.9130f), new UnityEngine.Vector3(0.7487f, 0.5324f, -0.3949f));
            Add("arcanista_plasma", DarkMage, 0.9f, 0.1f, "Arcanista de Plasma (O Diabo): base ampla de poder, mãos livres canalizando energia de plasma em gestos intensos").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.MaxArmOutDegrees = 0f; c.FreeHandHip = false; c.BreathPeriod = 4.4f; c.BreathAmount = 1.2f; c.SwayAmount = 0.012f; c.FacingFix = 0.9f; c.LivingMotionScale = 0f; })
                .Heroic(0.85f);
            MakeAuthored(_map["arcanista_plasma"], "Idle_Authored_arcanista_plasma", UnityEngine.Vector3.zero, 0.0f,
                "Arcanista de Plasma (O Diabo — Desarmado): base ampla de poder desarmada, mão direita à frente pulsando plasma elemental e braço esquerdo em contrapeso firme")
                .HandTargets(
                    new UnityEngine.Vector3(0.2517f, 1.0654f, 0.2603f), new UnityEngine.Vector3(-0.3311f, 0.0187f, 0.9434f), new UnityEngine.Vector3(-0.6727f, 0.6965f, -0.2498f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3216f, 0.9455f, 0.1188f), new UnityEngine.Vector3(0.0800f, -0.9296f, 0.3598f), new UnityEngine.Vector3(0.9930f, 0.1056f, 0.0521f));
            Add("atirador_fotons", SsIdle2, 0.95f, 0.2f, "Atirador de Fótons (A Torre): base quadrada precisa, braços relaxados e varredura calma do horizonte").Cfg(c =>
            { c.RifleCarry = IdleWeaponCarry.RifleLowReady; c.FacingFix = 0.9f; c.BladedDegrees = 10f; c.BreathPeriod = 4.8f; c.SwayAmount = 0.008f; c.HeadLookAmount = 0.05f; c.HeadLookPeriod = 8f; c.LivingMotionScale = 0f; })
                .Heroic(0.8f);
            MakeAuthored(_map["atirador_fotons"], "Idle_Authored_atirador_fotons", UnityEngine.Vector3.zero, 0.0f,
                "Atirador de Fótons (A Torre — Desarmado): postura quadrada de sentinela fotônica desarmada, braços livres relaxados, respiração controlada e varredura precisa do horizonte")
                .HandTargets(
                    new UnityEngine.Vector3(0.2819f, 0.9702f, 0.1490f), new UnityEngine.Vector3(-0.0603f, -0.8948f, 0.4424f), new UnityEngine.Vector3(-0.9981f, 0.0591f, -0.0165f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.2813f, 0.9628f, 0.1799f), new UnityEngine.Vector3(0.0699f, -0.8391f, 0.5394f), new UnityEngine.Vector3(0.9974f, 0.0688f, -0.0223f));
            Add("tecela_neon", Ginga3, 0.6f, 0.0f, "Tecelã Neon (A Estrela): dança hipnótica contínua de mãos livres preservando o balanço dos véus luminosos").Cfg(c =>
            { c.FacingFix = 0.6f; c.BreathPeriod = 4.0f; c.SwayAmount = 0.016f; c.MaxArmOutDegrees = 34f; c.FreeHandHip = false; c.LivingMotionScale = 0f; })
                .Heroic(0.55f);
            MakeAuthored(_map["tecela_neon"], "Idle_Authored_tecela_neon", UnityEngine.Vector3.zero, 0.0f,
                "Tecelã Neon (A Estrela — Desarmada): dança fluida centrada com os braços abertos em moldura baixa-média preservando os véus de fibra óptica em balanço contínuo")
                .HandTargets(
                    new UnityEngine.Vector3(0.4596f, 1.1424f, 0.2303f), new UnityEngine.Vector3(0.4278f, -0.4987f, 0.7538f), new UnityEngine.Vector3(-0.7315f, -0.6810f, -0.0353f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.4646f, 1.1146f, 0.2170f), new UnityEngine.Vector3(-0.4144f, -0.5432f, 0.7302f), new UnityEngine.Vector3(0.7634f, -0.6443f, -0.0459f));
            Add("espectro_fase", AxeIdle, 0.6f, 0.6f, "Espectro de Fase (A Lua): base atlética aterrada de mãos livres, oscila fora de fase com olhar atento").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.FacingFix = 0.85f; c.BladedDegrees = 12f; c.BreathPeriod = 4.0f; c.SwayAmount = 0.03f; c.GlitchAmount = 0.15f; c.LivingMotionScale = 0f; })
                .Heroic(0.8f);
            MakeAuthored(_map["espectro_fase"], "Idle_Authored_espectro_fase", UnityEngine.Vector3.zero, 0.0f,
                "Espectro de Fase (A Lua — Desarmado): base atlética aterrada de assassino lunar desarmado, mãos baixas à frente livres dos estojos dorsais e olhar atento")
                .HandTargets(
                    new UnityEngine.Vector3(0.3188f, 0.9760f, 0.2186f), new UnityEngine.Vector3(-0.1404f, -0.5515f, 0.8223f), new UnityEngine.Vector3(-0.9416f, -0.1823f, -0.2830f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3020f, 1.0370f, 0.1983f), new UnityEngine.Vector3(0.1802f, -0.5105f, 0.8408f), new UnityEngine.Vector3(0.9270f, -0.1977f, -0.3187f));
            Add("invocador_cosmico", UnarmedLook1, 0.85f, 0.6f, "Invocador Cósmico (O Sol): postura solar cerimonial de peito aberto e mão esquerda erguida para o céu").Cfg(c =>
            { c.PoleCarry = IdleWeaponCarry.PolePlanted; c.FreeHandHip = false; c.BreathPeriod = 5.2f; c.SwayAmount = 0.012f; c.HeadLookAmount = 0.03f; c.LivingMotionScale = 0f; })
                .Heroic(0.95f)
                .P("Left Arm Front-Back", 0.25f).P("Left Forearm Stretch", -0.35f).P("Left Forearm Twist In-Out", 0.4f);
            MakeAuthored(_map["invocador_cosmico"], "Idle_Authored_invocador_cosmico", UnityEngine.Vector3.zero, 0.0f,
                "Invocador Cósmico (O Sol — Desarmado): postura solar cerimonial altiva e centrada, mão esquerda erguida em bênção astral e braço direito aberto livre do manto")
                .HandTargets(
                    new UnityEngine.Vector3(0.3802f, 1.1491f, 0.2831f), new UnityEngine.Vector3(0.0836f, -0.3818f, 0.9205f), new UnityEngine.Vector3(-0.7298f, 0.6055f, 0.3174f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3758f, 1.2571f, 0.2629f), new UnityEngine.Vector3(0.3331f, 0.3259f, 0.8848f), new UnityEngine.Vector3(0.7690f, 0.4491f, -0.4550f));
            Add("holografico", UnarmedIdle, 0.95f, 0.3f, "Holográfico (O Julgamento): postura esguia de espelho quântico, calibração de mãos livres e tremida de holograma").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.Animated; c.GlitchAmount = 0.45f; c.BreathPeriod = 3.9f; c.SwayAmount = 0.02f; c.FacingFix = 0.9f; c.LivingMotionScale = 0f; })
                .Heroic(0.85f);
            MakeAuthored(_map["holografico"], "Idle_Authored_holografico", UnityEngine.Vector3.zero, 0.0f,
                "Holográfico (O Julgamento — Desarmado): postura esguia de espelho quântico desarmado, mão direita em varredura horizontal de calibração e inclinações curiosas da cabeça")
                .HandTargets(
                    new UnityEngine.Vector3(0.3209f, 1.1263f, 0.2918f), new UnityEngine.Vector3(0.1136f, -0.2219f, 0.9684f), new UnityEngine.Vector3(-0.4070f, -0.8996f, -0.1584f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.4397f, 1.1195f, 0.1486f), new UnityEngine.Vector3(-0.0465f, -0.8970f, 0.4396f), new UnityEngine.Vector3(0.9920f, 0.0103f, 0.1259f));
            Add("nucleo_primordial", AxeLook1, 0.8f, 0.4f, "Núcleo Primordial (O Mundo): presença soberana simétrica em base ampla, braços livres e respiração imperial").Cfg(c =>
            { c.MaxArmOutDegrees = 24f; c.BladeCarry = IdleWeaponCarry.BladeSideRest; c.FacingFix = 1f; c.BreathPeriod = 4.9f; c.SwayAmount = 0.012f; c.HeadLookAmount = 0.06f; c.HeadLookPeriod = 11f; c.LivingMotionScale = 0f; })
                .Heroic(0.9f);
            MakeAuthored(_map["nucleo_primordial"], "Idle_Authored_nucleo_primordial", UnityEngine.Vector3.zero, 0.0f,
                "Núcleo Primordial (O Mundo — Desarmado): presença soberana primordial simétrica em base ampla, braços abertos livres da capa e respiração imperial cadenciada")
                .HandTargets(
                    new UnityEngine.Vector3(0.3694f, 0.9693f, 0.1799f), new UnityEngine.Vector3(0.1400f, -0.8300f, 0.5400f), new UnityEngine.Vector3(-0.9840f, -0.0558f, 0.1693f),
                    UnityEngine.Vector3.zero,
                    new UnityEngine.Vector3(-0.3789f, 0.9576f, 0.1708f), new UnityEngine.Vector3(-0.1400f, -0.8300f, 0.5400f), new UnityEngine.Vector3(0.9840f, -0.0558f, 0.1693f));
            Add("arconte_eter", UnarmedLook2, 0.86f, 0.44f, "Arconte do Éter (Classe Secreta): postura etérea assimétrica em asas cósmicas sustentando meteoros orbitais").Cfg(c =>
            { c.MaxArmOutDegrees = 28f; c.PoleCarry = IdleWeaponCarry.PoleCradle; c.FacingFix = 0.95f; c.BreathPeriod = 5.0f; c.SwayAmount = 0.014f; c.HeadLookAmount = 0.05f; c.HeadLookPeriod = 10f; c.LivingMotionScale = 0f; })
                .Heroic(0.95f);
            MakeAuthored(_map["arconte_eter"], "Idle_Authored_arconte_eter", UnityEngine.Vector3.zero, 0.0f,
                "Arconte do Éter (Classe Secreta — Desarmado): postura etérea assimétrica com braço direito em coroa astral alta e braço esquerdo aberto sustentando esfera orbital");

            // ===== 14 Avatares Customizáveis (M01..M07 · F01..F07) — Idles Naturais, Orgânicos e Individuais =====
            // Cada corpo tem ritmo de respiração, contrapposto, caimento natural dos braços/ombros, olhar e presença próprios
            // (zero A-pose rígida, zero gesto de bracelete/escudo fantasma, pés sempre firmes no piso).
            Add("avatar_m01", UnarmedLook1, 0.88f, 0.06f, "M01 · Solariano: postura confiante e natural, peso leve à direita, ombros soltos e olhar atento ao horizonte").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 13f; c.FacingFix = 0.95f; c.BreathPeriod = 4.4f; c.BreathAmount = 0.95f; c.SwayPeriod = 6.2f; c.SwayAmount = 0.022f; c.HeadLookAmount = 0.11f; c.HeadLookPeriod = 9.2f; })
                .NaturalAvatar(poise: 0.72f, armDrop: 0.16f, elbowBend: 0.14f, legSpread: 0.09f)
                .P("Spine Left-Right", 0.035f).P("Chest Left-Right", -0.025f).P("Head Turn Left-Right", 0.04f).P("Left Upper Leg Front-Back", 0.03f);

            Add("avatar_m02", UnarmedIdle, 0.92f, 0.18f, "M02 · Boreal: postura calma e firme, peito aberto, braços naturais ao lado do corpo e respiração serena").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 12f; c.FacingFix = 0.98f; c.BreathPeriod = 4.8f; c.BreathAmount = 1.00f; c.SwayPeriod = 6.8f; c.SwayAmount = 0.018f; c.HeadLookAmount = 0.09f; c.HeadLookPeriod = 10.4f; })
                .NaturalAvatar(poise: 0.78f, armDrop: 0.18f, elbowBend: 0.12f, legSpread: 0.10f)
                .P("Spine Left-Right", -0.025f).P("Chest Left-Right", 0.02f).P("Head Tilt Left-Right", -0.025f).P("Right Upper Leg Front-Back", 0.03f);

            Add("avatar_m03", UnarmedLook2, 0.94f, 0.31f, "M03 · Maori: base atlética enraizada e solta, troca natural de peso, cabeça erguida e presença serena").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 14f; c.FacingFix = 0.92f; c.BladedDegrees = 6f; c.BreathPeriod = 4.1f; c.BreathAmount = 1.05f; c.SwayPeriod = 5.6f; c.SwayAmount = 0.025f; c.HeadLookAmount = 0.13f; c.HeadLookPeriod = 8.2f; })
                .NaturalAvatar(poise: 0.80f, armDrop: 0.15f, elbowBend: 0.17f, legSpread: 0.13f)
                .P("Spine Left-Right", 0.04f).P("Chest Left-Right", -0.03f).P("Left Forearm Stretch", -0.05f).P("Left Lower Leg Stretch", -0.03f);

            Add("avatar_m04", Parado, 0.86f, 0.42f, "M04 · Oriente: equilíbrio calmo e contido, coluna alinhada, ombros serenos e respiração profunda").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.FreeHandHip = false; c.MaxArmOutDegrees = 11f; c.FacingFix = 1.0f; c.BreathPeriod = 5.0f; c.BreathAmount = 0.92f; c.SwayPeriod = 7.2f; c.SwayAmount = 0.015f; c.HeadLookAmount = 0.08f; c.HeadLookPeriod = 11.0f; })
                .NaturalAvatar(poise: 0.74f, armDrop: 0.19f, elbowBend: 0.13f, legSpread: 0.07f)
                .P("Head Tilt Left-Right", 0.02f).P("Right Arm Front-Back", 0.03f).P("Left Arm Front-Back", 0.04f);

            Add("avatar_m05", Soldier, 0.89f, 0.55f, "M05 · Dunas: vigília tranquila de explorador, base estável, ombros relaxados e olhar atento").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 13f; c.FacingFix = 0.94f; c.BladedDegrees = 5f; c.BreathPeriod = 4.5f; c.BreathAmount = 0.98f; c.SwayPeriod = 6.4f; c.SwayAmount = 0.020f; c.HeadLookAmount = 0.10f; c.HeadLookPeriod = 8.8f; })
                .NaturalAvatar(poise: 0.70f, armDrop: 0.16f, elbowBend: 0.16f, legSpread: 0.11f)
                .P("Spine Left-Right", -0.035f).P("Chest Left-Right", 0.025f).P("Head Turn Left-Right", -0.04f).P("Right Forearm Stretch", -0.05f);

            Add("avatar_m06", UnarmedLook1, 0.82f, 0.67f, "M06 · Andino: postura firme e equilibrada, peito sereno, braços soltos e ritmo respiratório amplo").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeSideRest; c.FreeHandHip = false; c.MaxArmOutDegrees = 12f; c.FacingFix = 0.96f; c.BreathPeriod = 4.7f; c.BreathAmount = 1.04f; c.SwayPeriod = 6.6f; c.SwayAmount = 0.019f; c.HeadLookAmount = 0.09f; c.HeadLookPeriod = 9.8f; })
                .NaturalAvatar(poise: 0.76f, armDrop: 0.17f, elbowBend: 0.14f, legSpread: 0.10f)
                .P("Spine Left-Right", 0.025f).P("Head Tilt Left-Right", -0.02f).P("Left Upper Leg Front-Back", 0.04f).P("Right Lower Leg Stretch", -0.025f);

            Add("avatar_m07", UnarmedIdle, 0.84f, 0.79f, "M07 · Ébano: presença imponente e tranquila, base sólida, ombros relaxados e respiração controlada").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 14f; c.FacingFix = 0.96f; c.BreathPeriod = 5.2f; c.BreathAmount = 1.08f; c.SwayPeriod = 7.4f; c.SwayAmount = 0.015f; c.HeadLookAmount = 0.07f; c.HeadLookPeriod = 11.4f; })
                .NaturalAvatar(poise: 0.84f, armDrop: 0.15f, elbowBend: 0.15f, legSpread: 0.12f)
                .P("Spine Left-Right", -0.02f).P("Head Turn Left-Right", 0.03f).P("Right Upper Leg Front-Back", 0.035f);

            Add("avatar_f01", UnarmedLook2, 0.87f, 0.12f, "F01 · Solariana: postura graciosa em contrapposto suave, quadril solto, ombros leves e olhar caloroso").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 11f; c.FacingFix = 0.95f; c.BreathPeriod = 4.2f; c.BreathAmount = 0.88f; c.SwayPeriod = 5.8f; c.SwayAmount = 0.024f; c.HeadLookAmount = 0.12f; c.HeadLookPeriod = 8.6f; })
                .NaturalAvatar(poise: 0.68f, armDrop: 0.20f, elbowBend: 0.14f, legSpread: 0.05f)
                .P("Spine Left-Right", 0.045f).P("Chest Left-Right", -0.035f).P("Head Tilt Left-Right", 0.035f).P("Left Upper Leg Front-Back", 0.04f).P("Left Lower Leg Stretch", -0.03f);

            Add("avatar_f02", Parado, 0.93f, 0.26f, "F02 · Boreal: elegância serena e ereta, queixo suave, braços naturais e respiração calma").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeSideRest; c.FreeHandHip = false; c.MaxArmOutDegrees = 10f; c.FacingFix = 0.98f; c.BreathPeriod = 4.6f; c.BreathAmount = 0.85f; c.SwayPeriod = 6.5f; c.SwayAmount = 0.018f; c.HeadLookAmount = 0.09f; c.HeadLookPeriod = 9.6f; })
                .NaturalAvatar(poise: 0.74f, armDrop: 0.21f, elbowBend: 0.12f, legSpread: 0.04f)
                .P("Spine Left-Right", -0.035f).P("Chest Left-Right", 0.028f).P("Head Tilt Left-Right", -0.03f).P("Right Upper Leg Front-Back", 0.035f);

            Add("avatar_f03", UnarmedLook1, 0.97f, 0.38f, "F03 · Ruiva: energia viva e natural, balanço confiante, cabeça expressiva e braços soltos").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 12f; c.FacingFix = 0.92f; c.BladedDegrees = 5f; c.BreathPeriod = 3.9f; c.BreathAmount = 0.95f; c.SwayPeriod = 5.2f; c.SwayAmount = 0.026f; c.HeadLookAmount = 0.14f; c.HeadLookPeriod = 7.8f; })
                .NaturalAvatar(poise: 0.72f, armDrop: 0.18f, elbowBend: 0.16f, legSpread: 0.07f)
                .P("Spine Left-Right", 0.04f).P("Chest Left-Right", -0.03f).P("Head Turn Left-Right", -0.045f).P("Right Forearm Stretch", -0.06f);

            Add("avatar_f04", UnarmedIdle, 0.79f, 0.49f, "F04 · Oriente: quietude harmoniosa e polida, equilíbrio calmo, leve inclinação de cabeça e respiração fluida").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeTrail; c.FreeHandHip = false; c.MaxArmOutDegrees = 10f; c.FacingFix = 1.0f; c.BreathPeriod = 5.1f; c.BreathAmount = 0.84f; c.SwayPeriod = 7.0f; c.SwayAmount = 0.016f; c.HeadLookAmount = 0.08f; c.HeadLookPeriod = 10.6f; })
                .NaturalAvatar(poise: 0.70f, armDrop: 0.22f, elbowBend: 0.13f, legSpread: 0.04f)
                .P("Head Tilt Left-Right", 0.03f).P("Left Arm Front-Back", 0.04f).P("Right Arm Front-Back", 0.035f);

            Add("avatar_f05", UnarmedLook2, 0.81f, 0.62f, "F05 · Dunas: postura ágil e natural de viajante, peso leve e olhar curioso pelo horizonte").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 12f; c.FacingFix = 0.94f; c.BladedDegrees = 4f; c.BreathPeriod = 4.3f; c.BreathAmount = 0.90f; c.SwayPeriod = 6.0f; c.SwayAmount = 0.023f; c.HeadLookAmount = 0.11f; c.HeadLookPeriod = 8.9f; })
                .NaturalAvatar(poise: 0.69f, armDrop: 0.19f, elbowBend: 0.15f, legSpread: 0.06f)
                .P("Spine Left-Right", -0.04f).P("Chest Left-Right", 0.03f).P("Head Turn Left-Right", 0.04f).P("Left Forearm Stretch", -0.05f);

            Add("avatar_f06", Soldier, 0.83f, 0.73f, "F06 · Andina: presença serena e determinada, postura equilibrada, ombros soltos e respiração estável").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeSideRest; c.FreeHandHip = false; c.MaxArmOutDegrees = 11f; c.FacingFix = 0.96f; c.BreathPeriod = 4.5f; c.BreathAmount = 0.92f; c.SwayPeriod = 6.3f; c.SwayAmount = 0.020f; c.HeadLookAmount = 0.10f; c.HeadLookPeriod = 9.4f; })
                .NaturalAvatar(poise: 0.73f, armDrop: 0.20f, elbowBend: 0.14f, legSpread: 0.06f)
                .P("Spine Left-Right", 0.03f).P("Chest Left-Right", -0.022f).P("Head Tilt Left-Right", -0.025f).P("Right Upper Leg Front-Back", 0.035f);

            Add("avatar_f07", Parado, 0.77f, 0.86f, "F07 · Ébano: porte altivo e natural, contrapposto elegante, braços soltos com firmeza e olhar seguro").Cfg(c =>
            { c.BladeCarry = IdleWeaponCarry.BladeLowReady; c.FreeHandHip = false; c.MaxArmOutDegrees = 11f; c.FacingFix = 0.97f; c.BreathPeriod = 4.9f; c.BreathAmount = 0.94f; c.SwayPeriod = 6.9f; c.SwayAmount = 0.018f; c.HeadLookAmount = 0.09f; c.HeadLookPeriod = 10.8f; })
                .NaturalAvatar(poise: 0.78f, armDrop: 0.19f, elbowBend: 0.13f, legSpread: 0.05f)
                .P("Spine Left-Right", -0.042f).P("Chest Left-Right", 0.032f).P("Head Turn Left-Right", -0.03f).P("Left Upper Leg Front-Back", 0.04f);

            AssignDistinctProfileIdlesToAll();
        }

        /// <summary>Pool verificado (Humanoid, loopTime=1, em pé) para alternância/anti-duplicata entre membros do grupo.</summary>
        public static readonly string[] DistinctMaleStandingIdlePool =
        {
            IdleParadoMasculino,
            IdleAuthoredHeroPrinceAnu,
            UnarmedLook1,
            Soldier,
            UnarmedLook2,
            AxeLook1,
            Parado,
            UnarmedIdle,
            AxeLook2,
            AxeIdle,
            LongbowIdle,
            SsIdle,
            SsIdle2,
            SsIdle3,
            SsIdle4,
            Negotiating,
        };

        /// <summary>Pool verificado (Humanoid, loopTime=1, em pé) para personagens femininos e anti-duplicata no grupo.</summary>
        public static readonly string[] DistinctFemaleStandingIdlePool =
        {
            IdleParadoFeminino,
            "Idle_Authored_hero_princess_anu",
            UnarmedLook2,
            UnarmedLook1,
            UnarmedIdle,
            Parado,
            AxeLook2,
            LongbowIdle,
            Soldier,
            AxeLook1,
            Negotiating,
            SsIdle2,
            SsIdle3,
            Ginga3,
        };

        /// <summary>Clips exclusivos e distintos para os 14 avatares customizados (M01..M07, F01..F07).</summary>
        private static readonly Dictionary<string, string> AvatarDistinctIdleClips = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "avatar_m01", IdleParadoMasculino },
            { "avatar_m02", UnarmedLook1 },
            { "avatar_m03", Soldier },
            { "avatar_m04", UnarmedLook2 },
            { "avatar_m05", AxeLook1 },
            { "avatar_m06", Parado },
            { "avatar_m07", UnarmedIdle },
            { "avatar_f01", IdleParadoFeminino },
            { "avatar_f02", UnarmedLook2 },
            { "avatar_f03", UnarmedLook1 },
            { "avatar_f04", UnarmedIdle },
            { "avatar_f05", Parado },
            { "avatar_f06", AxeLook2 },
            { "avatar_f07", LongbowIdle },
        };

        /// <summary>
        /// Aplica um idle distinto e coerente com o perfil em TODOS os 48 personagens cadastrados:
        /// - Protagonistas, 9 Lendários e 21+ Classes usam seu próprio clip autorado único (34 clips distintos no disco);
        /// - Os 14 Avatares Customizados (M01..M07, F01..F07) recebem idles em pé distintos da biblioteca Mixamo;
        /// - Todos rodam em PureClipIdle (assentados no chão, sem deformação procedural) com Fallback procedural seguro
        ///   e offset de fase escalonado para movimento orgânico em grupo.
        /// </summary>
        private static void AssignDistinctProfileIdlesToAll()
        {
            int idx = 0;
            foreach (var kv in _map)
            {
                var p = kv.Value;
                if (p == null) continue;

                // Preserva o clip único/autorado já definido em Init() (34 personagens) ou o clip distinto do avatar (14 avatares)
                string distinctClip = p.ClipName;
                if (AvatarDistinctIdleClips.TryGetValue(p.CharacterId, out string avatarClip))
                    distinctClip = avatarClip;
                else if (string.IsNullOrWhiteSpace(distinctClip) || string.Equals(distinctClip, DarkMage, StringComparison.OrdinalIgnoreCase))
                    distinctClip = GetGenderIdleClipForId(p.CharacterId);

                IdlePersonality fb = (p.AuthoredPose && p.Fallback != null)
                    ? p.Fallback.CloneWithOwnPosture()
                    : p.CloneWithOwnPosture();
                fb.AuthoredPose = false;
                fb.PureClipIdle = false;
                fb.Fallback = null;
                fb.LevitateMeters = 0f;
                fb.LivingMotionScale = 0f;
                if (string.IsNullOrWhiteSpace(fb.ClipName) || string.Equals(fb.ClipName, DarkMage, StringComparison.OrdinalIgnoreCase))
                    fb.ClipName = GetGenderIdleClipForId(p.CharacterId);

                p.Fallback = fb;
                p.PureClipIdle = true;
                p.AuthoredPose = false;
                p.AuthoredHandIK = false;
                p.AuthoredGripOffsetMeters = UnityEngine.Vector3.zero;
                p.AuthoredGripTwistDegrees = 0f;
                p.AuthoredGripRotation = UnityEngine.Quaternion.identity;
                p.AuthoredBladeDir = UnityEngine.Vector3.zero;
                p.ClipName = distinctClip;
                p.Speed = 1f;
                // Offset de fase único por personagem para naturalidade em grupo e assinatura distinta.
                p.StartNormalized = (idx * 0.02f) % 0.98f;
                p.FreeHandHip = false;
                p.MaxArmOutDegrees = 0f;
                p.LevitateMeters = 0f;
                p.BounceMeters = 0f;
                p.GlitchAmount = 0f;
                p.LivingMotionScale = 0f;
                p.Posture.Clear();
                idx++;
            }
        }

        /// <summary>
        /// Garante que personagens lado a lado no palco 3D do Grupo NUNCA repitam o mesmo idle:
        /// começa pelo idle exclusivo do personagem e, se outro slot já estiver usando o mesmo clip,
        /// alterna deterministicamente pelo pool verificado compatível com o perfil/gênero.
        /// </summary>
        public static string ResolveDistinctPartySlotIdleClip(string characterId, int slotIndex, HashSet<string> usedClipsInParty)
        {
            string primary = GetIdleClip(characterId);
            bool isFemale = IsFemaleCharacterId(characterId);
            if (string.IsNullOrWhiteSpace(primary))
                primary = GetGenderIdleClip(isFemale);

            if (usedClipsInParty == null)
                return primary;

            if (usedClipsInParty.Add(primary))
                return primary;

            string[] pool = isFemale ? DistinctFemaleStandingIdlePool : DistinctMaleStandingIdlePool;
            int start = Math.Abs(slotIndex * 3 + (characterId != null ? characterId.Length : 0)) % pool.Length;
            for (int offset = 0; offset < pool.Length; offset++)
            {
                string cand = pool[(start + offset) % pool.Length];
                if (usedClipsInParty.Add(cand))
                    return cand;
            }

            // Fallback secundário cruzado caso todos do pool primário já estejam em uso
            string[] altPool = isFemale ? DistinctMaleStandingIdlePool : DistinctFemaleStandingIdlePool;
            for (int i = 0; i < altPool.Length; i++)
            {
                if (usedClipsInParty.Add(altPool[i]))
                    return altPool[i];
            }

            return primary;
        }

        /// <summary>
        /// Resolve o ID canônico de classe para busca da postura idle exclusiva (22 Classes Arcanas + Classe Secreta arconte_eter).
        /// Retorna null quando <paramref name="arcanaClassId"/> não corresponde a uma classe jogável com idle próprio
        /// (por exemplo, "herdeiro_anu" mantém a postura canônica do Príncipe/Princesa de ANU).
        /// </summary>
        public static string ResolveUniqueClassIdleId(string arcanaClassId)
        {
            if (string.IsNullOrWhiteSpace(arcanaClassId)) return null;
            Init();
            string clean = arcanaClassId.Trim().ToLowerInvariant().Replace("-", "_").Replace(" ", "_");
            string resolved = ResolveId(clean) ?? clean;
            if (!PlanetDiscover.Core.Characters.ArcanaClassAnimationProfileCatalog.IsKnownArcanaClass(resolved))
                return null;
            return _map.ContainsKey(resolved) ? resolved : null;
        }

        // ==================== REAÇÕES DE GUERREIRO / PERFIL (CLIQUE NO PALCO & ATITUDES DE IA — ZERO AJOELHAR/BLESSING) ====================

        public const string ReactionTauntBattlecry = "Pro_Melee_Axe_Pack_standing taunt battlecry";
        public const string ReactionTauntChestThump = "Pro_Melee_Axe_Pack_standing taunt chest thump";
        public const string ReactionSwordShieldPowerUp = "Sword_and_Shield_Pack_sword and shield power up";
        public const string ReactionSwordShieldBlock = "Sword_and_Shield_Pack_sword and shield block";
        public const string ReactionSwordShieldBlock2 = "Sword_and_Shield_Pack_sword and shield block (2)";
        public const string ReactionSwordShieldBlockIdle = "Sword_and_Shield_Pack_sword and shield block idle";
        public const string ReactionAxeBlockIdle = "Pro_Melee_Axe_Pack_standing block idle";
        public const string ReactionSwordShieldCast = "Sword_and_Shield_Pack_sword and shield casting";
        public const string ReactionSwordShieldCast2 = "Sword_and_Shield_Pack_sword and shield casting (2)";
        public const string ReactionEndBattleSwordsman = "ENDBATLEESPADAXIM";
        public const string ReactionTroopDrill1 = "TREINAMENTOTROPAS";
        public const string ReactionTroopDrill2 = "TREINAMENTOTROPAS2";
        public const string ReactionVictoryCelebrate = "COMEMORACAO";
        public const string ReactionCapoeiraKick = "Capoeira_Pack_bencao";
        public const string ReactionMonkStrike = "golpedaclassemonk";
        public const string ReactionEquipOverShoulder = "Pro_Melee_Axe_Pack_unarmed equip over shoulder";
        public const string ReactionEquipUnderarm = "Pro_Melee_Axe_Pack_unarmed equip underarm";
        public const string ReactionMagicCast = "magic cast 1";
        public const string ReactionSummonCast = "magiasummoner";

        private static readonly Dictionary<string, string> ClickReactionByProfile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Protagonistas & Lendários — cada um com uma atitude/postura de combate própria (NUNCA blessing/ajoelhado!)
            { "hero_prince_anu",        ReactionSwordShieldPowerUp },
            { "hero_princess_anu",      ReactionEndBattleSwordsman },
            { "grao_arquiteto_lamina",  ReactionTauntChestThump },
            { "paladina_solar",         ReactionSwordShieldCast },
            { "engenheiro_balistico",   ReactionTroopDrill1 },
            { "inquisidor_psionico",    ReactionSwordShieldCast2 },
            { "hibrida_draconica",      ReactionTauntBattlecry },
            { "quebradora_sistemas",    ReactionTroopDrill2 },
            { "mercenario_dimensional", ReactionEquipOverShoulder },
            { "gemea_celeste",          ReactionVictoryCelebrate },
            { "gemeo_abissal",          ReactionAxeBlockIdle },
            { "corsario_estelar",       ReactionEquipUnderarm },
            { "cibermonge",             ReactionMonkStrike },

            // 21 Classes Arcanas + Classe Secreta — compatíveis com o estilo marcial/tático/arcano de cada arquétipo
            { "vanguarda",              ReactionTauntChestThump },
            { "cavaleiro_vazio",        ReactionTauntBattlecry },
            { "ronin_cristal",          ReactionEndBattleSwordsman },
            { "saqueador",              ReactionCapoeiraKick },
            { "espectro_fase",          ReactionEquipUnderarm },
            { "atirador_fotons",        ReactionTroopDrill2 },
            { "sucateiro",              ReactionEquipOverShoulder },
            { "terraformador",          ReactionSwordShieldBlock },
            { "lancador_orbital",       ReactionTroopDrill1 },
            { "emissario",              ReactionVictoryCelebrate },
            { "bio_alquimista",         ReactionMagicCast },
            { "luminar",                ReactionSwordShieldCast },
            { "sintetizador",           ReactionSwordShieldCast2 },
            { "psionico",               ReactionMagicCast },
            { "cronomante_estelar",     ReactionSwordShieldCast2 },
            { "oraculo_quantico",       ReactionSummonCast },
            { "arcanista_plasma",       ReactionMagicCast },
            { "tecela_neon",            ReactionCapoeiraKick },
            { "invocador_cosmico",      ReactionSummonCast },
            { "holografico",            ReactionTroopDrill2 },
            { "nucleo_primordial",      ReactionSwordShieldPowerUp },
            { "arconte_eter",           ReactionSummonCast },

            // 14 Avatares customizados (M01..M07, F01..F07) — 1 postura de guerreiro distinta por corpo!
            { "avatar_m01", ReactionSwordShieldPowerUp },
            { "avatar_m02", ReactionTauntChestThump },
            { "avatar_m03", ReactionTauntBattlecry },
            { "avatar_m04", ReactionEndBattleSwordsman },
            { "avatar_m05", ReactionTroopDrill1 },
            { "avatar_m06", ReactionEquipOverShoulder },
            { "avatar_m07", ReactionSwordShieldBlock },
            { "avatar_f01", ReactionEndBattleSwordsman },
            { "avatar_f02", ReactionSwordShieldPowerUp },
            { "avatar_f03", ReactionTroopDrill2 },
            { "avatar_f04", ReactionEquipUnderarm },
            { "avatar_f05", ReactionCapoeiraKick },
            { "avatar_f06", ReactionSwordShieldCast },
            { "avatar_f07", ReactionVictoryCelebrate },
        };

        private static readonly string[] WarriorClickFallbackPool =
        {
            ReactionSwordShieldPowerUp,
            ReactionTauntChestThump,
            ReactionEndBattleSwordsman,
            ReactionTauntBattlecry,
            ReactionTroopDrill1,
            ReactionTroopDrill2,
            ReactionEquipOverShoulder,
            ReactionEquipUnderarm,
            ReactionMonkStrike,
            ReactionVictoryCelebrate,
        };

        private static readonly string[] AggressiveAttitudePool =
        {
            ReactionTauntBattlecry,
            ReactionTauntChestThump,
            ReactionSwordShieldPowerUp,
            ReactionEndBattleSwordsman,
            ReactionMonkStrike,
        };

        private static readonly string[] DefensiveAttitudePool =
        {
            ReactionSwordShieldBlock,
            ReactionSwordShieldBlock2,
            ReactionAxeBlockIdle,
            ReactionSwordShieldBlockIdle,
            "Idle_Combate_Guarda",
        };

        private static readonly string[] PassiveAttitudePool =
        {
            Negotiating,
            Soldier,
            Parado,
            UnarmedLook2,
            UnarmedLook1,
        };

        private static readonly string[] FollowAttitudePool =
        {
            ReactionTroopDrill1,
            ReactionTroopDrill2,
            ReactionVictoryCelebrate,
            ReactionEquipUnderarm,
            ReactionEquipOverShoulder,
        };

        /// <summary>
        /// Resolve a animação de reação de guerreiro/perfil ao clicar no personagem no palco 3D
        /// (ou ao equipar armadura). Nunca retorna <c>blessing</c> (ajoelhar/rezar).
        /// </summary>
        public static string ResolveShowcaseClickReactionClip(string characterId, string classId, int slotIndex, out float durationSeconds)
        {
            durationSeconds = 1.15f;
            string resolvedChar = ResolveId(characterId);
            if (!string.IsNullOrEmpty(resolvedChar) && ClickReactionByProfile.TryGetValue(resolvedChar, out string byChar))
                return byChar;

            string resolvedClass = ResolveId(classId);
            if (!string.IsNullOrEmpty(resolvedClass) && ClickReactionByProfile.TryGetValue(resolvedClass, out string byClass))
                return byClass;

            int hash = Math.Abs((characterId ?? classId ?? string.Empty).GetHashCode() + slotIndex * 7);
            return WarriorClickFallbackPool[hash % WarriorClickFallbackPool.Length];
        }

        /// <summary>
        /// Resolve uma postura de guerreiro distinta e coerente com a Atitude de IA escolhida
        /// (Agressivo, Defensivo, Passivo ou Seguir) — uma variação por personagem/slot, sem ajoelhar.
        /// </summary>
        public static string ResolveAttitudeReactionClip(string attitudeKey, string characterId, int slotIndex, out float durationSeconds)
        {
            string norm = (attitudeKey ?? string.Empty).Trim().ToLowerInvariant();
            string[] pool;
            if (norm.Contains("aggress") || norm.Contains("agress"))
            {
                pool = AggressiveAttitudePool;
                durationSeconds = 1.20f;
            }
            else if (norm.Contains("defens") || norm.Contains("guard"))
            {
                pool = DefensiveAttitudePool;
                durationSeconds = 1.10f;
            }
            else if (norm.Contains("passiv") || norm.Contains("aguard"))
            {
                pool = PassiveAttitudePool;
                durationSeconds = 1.05f;
            }
            else
            {
                pool = FollowAttitudePool;
                durationSeconds = 1.12f;
            }

            int seed = Math.Abs(slotIndex * 3 + (!string.IsNullOrEmpty(characterId) ? characterId.Length * 5 + characterId[0] : 0));
            return pool[seed % pool.Length];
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

        /// <summary>
        /// Postura humana natural para os 14 avatares base: ombros relaxados e baixos, braços caídos junto ao corpo
        /// sem rigidez de A-pose, cotovelos levemente soltos, coluna ereta e base confortável.
        /// </summary>
        private static IdlePersonality NaturalAvatar(this IdlePersonality p, float poise, float armDrop, float elbowBend, float legSpread)
        {
            return p.P("Left Shoulder Down-Up", -0.11f * poise).P("Right Shoulder Down-Up", -0.11f * poise)
                .P("Left Shoulder Front-Back", -0.06f * poise).P("Right Shoulder Front-Back", -0.06f * poise)
                .P("Chest Front-Back", -0.06f * poise).P("UpperChest Front-Back", -0.04f * poise)
                .P("Spine Front-Back", -0.025f * poise)
                .P("Head Nod Down-Up", -0.04f * poise).P("Neck Nod Down-Up", -0.02f * poise)
                .P("Left Arm Down-Up", -armDrop).P("Right Arm Down-Up", -armDrop)
                .P("Left Arm Front-Back", 0.04f).P("Right Arm Front-Back", 0.04f)
                .P("Left Forearm Stretch", -elbowBend).P("Right Forearm Stretch", -elbowBend)
                .P("Left Forearm Twist In-Out", 0.08f).P("Right Forearm Twist In-Out", 0.08f)
                .P("Left Upper Leg In-Out", legSpread).P("Right Upper Leg In-Out", legSpread);
        }
    }
}
