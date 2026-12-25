using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador Oficial de Acoplamento de Armas 3D & Escudos nas Mãos dos Personagens Mixamo (40 Modelos 3D = 23 Originais + 17 Alienígenas/Cósmicos):
    /// - Localiza os ossos reais mixamorig:RightHand / mixamorig:LeftHand / mixamorig:LeftForeArm (ou fallbacks).
    /// - Compensa automaticamente o lossyScale (0.01 vs 1.0) da Armature Mixamo para que TODA arma
    ///   tenha seu tamanho exato em metros na mão de qualquer um dos 31 personagens (Heróis, Lendários e Classes).
    /// - Acompanha 100% as animações de Idle, Corrida, Ataque/Golpe e Skill por ser filho direto do osso da mão!
    /// - Suporta Arma Principal (Mão Direita), Arcos com Corda de Energia VFX (Mão Esquerda),
    ///   Armas Duplas (Pistolas Quânticas / Leques / Luvas), Relíquias Flutuantes (Orbe / Grimório) e Escudos (Antebraço Esquerdo).
    /// </summary>
    public sealed class CharacterWeaponAttachmentController : MonoBehaviour
    {
        private GameObject _rightHandWeapon;
        private GameObject _leftHandWeaponOrShield;
        private WeaponSwingTrailController _rightTrail;
        private WeaponSwingTrailController _leftTrail;
        private WeaponSwingTrailController _fallbackHandTrail;
        private WeaponBladeAuraController _rightBladeAura;
        private WeaponBladeAuraController _leftBladeAura;
        private VolumetricBladeFlameController _rightBladeFlame;
        private VolumetricBladeFlameController _leftBladeFlame;
        private WeaponEnergyBowstringVfx _rightBowstring;
        private WeaponEnergyBowstringVfx _leftBowstring;
        private string _activeRightModelPath;
        private string _activeLeftModelPath;
        private bool _activeLeftIsShield;
        private string _activeProfileId;

        private struct WeaponMountSnapshot
        {
            public bool Valid;
            public bool CanHolster;
            public Transform DrawnBone;
            public Vector3 DrawnLocalPos;
            public Quaternion DrawnLocalRot;
            public Vector3 DrawnLocalScale;
            public Transform HolsterBone;
            public Vector3 HolsterLocalPos;
            public Quaternion HolsterLocalRot;
            public Vector3 HolsterLocalScale;
        }

        private WeaponMountSnapshot _rightMount;
        private WeaponMountSnapshot _leftMount;
        private bool _weaponsHolstered;

        public GameObject RightHandWeapon => _rightHandWeapon;
        public GameObject LeftHandWeaponOrShield => _leftHandWeaponOrShield;
        public WeaponSwingTrailController RightHandTrail => _rightTrail;
        public WeaponSwingTrailController LeftHandTrail => _leftTrail;
        public WeaponBladeAuraController RightBladeAura => _rightBladeAura;
        public WeaponBladeAuraController LeftBladeAura => _leftBladeAura;
        public VolumetricBladeFlameController RightBladeFlame => _rightBladeFlame;
        public VolumetricBladeFlameController LeftBladeFlame => _leftBladeFlame;
        public WeaponEnergyBowstringVfx RightBowstringVfx => _rightBowstring;
        public WeaponEnergyBowstringVfx LeftBowstringVfx => _leftBowstring;
        public string ActiveRightModelPath => _activeRightModelPath;
        public string ActiveLeftModelPath => _activeLeftModelPath;
        public bool ActiveLeftIsShield => _activeLeftIsShield;
        public string ActiveProfileId => _activeProfileId;

        /// <summary>True quando as armas estão embainhadas (quadril para 1M / costas para 2M e escudos) fora de combate.</summary>
        public bool AreWeaponsHolstered => _weaponsHolstered;

        /// <summary>Permite embainhar automaticamente em hubs/idle pacífico (desligado em vitrines de equipamento/Valerius).</summary>
        public bool AllowAutoHolster { get; set; } = true;

        /// <summary>True somente quando há arma realmente empunhada na mão direita (não embainhada no quadril/costas).</summary>
        public bool IsRightWeaponDrawnInHand =>
            _rightHandWeapon != null && _rightHandWeapon.activeInHierarchy && (!_weaponsHolstered || !_rightMount.CanHolster);

        /// <summary>True somente quando há arma/escudo realmente empunhado na mão/antebraço esquerdo (não embainhado).</summary>
        public bool IsLeftWeaponDrawnInHand =>
            _leftHandWeaponOrShield != null && _leftHandWeaponOrShield.activeInHierarchy && (!_weaponsHolstered || !_leftMount.CanHolster);

        /// <summary>
        /// Alterna instantaneamente entre empunhadura de combate (mãos fechadas na empunhadura) e embainhado AAA
        /// (adagas/espadas 1M/pistolas no quadril esquerdo/direito; armas 2M/cajados/arcos/rifles/escudos nas costas).
        /// Mantém mãos 100% livres durante os 23 idles autorais de classe fora de combate!
        /// </summary>
        public void SetWeaponsHolstered(bool holstered)
        {
            if (_weaponsHolstered == holstered) return;
            _weaponsHolstered = holstered;
            ApplyMountState(_rightHandWeapon, _rightMount, holstered);
            ApplyMountState(_leftHandWeaponOrShield, _leftMount, holstered);
        }

        private static void ApplyMountState(GameObject weaponGo, in WeaponMountSnapshot snap, bool holstered)
        {
            if (weaponGo == null || !snap.Valid) return;
            bool useHolster = holstered && snap.CanHolster && snap.HolsterBone != null;
            Transform targetBone = useHolster ? snap.HolsterBone : snap.DrawnBone;
            if (targetBone == null) return;
            Transform wt = weaponGo.transform;
            if (wt.parent != targetBone)
                wt.SetParent(targetBone, worldPositionStays: false);
            wt.localPosition = useHolster ? snap.HolsterLocalPos : snap.DrawnLocalPos;
            wt.localRotation = useHolster ? snap.HolsterLocalRot : snap.DrawnLocalRot;
            wt.localScale = useHolster ? snap.HolsterLocalScale : snap.DrawnLocalScale;
        }

        /// <summary>Indica se o <see cref="Renderer"/> pertence a uma arma ou escudo atualmente acoplado nas mãos/antebraços/bainha.</summary>
        public bool OwnsRenderer(Renderer r)
        {
            if (r == null) return false;
            Transform tr = r.transform;
            if (_rightHandWeapon != null && (tr == _rightHandWeapon.transform || tr.IsChildOf(_rightHandWeapon.transform)))
                return true;
            if (_leftHandWeaponOrShield != null && (tr == _leftHandWeaponOrShield.transform || tr.IsChildOf(_leftHandWeaponOrShield.transform)))
                return true;
            return false;
        }

        /// <summary>
        /// Dispara o efeito realista de rastro/eco da lâmina na arma equipada (ou punho se desarmado),
        /// aciona o disparo da corda de energia em arcos e inflama a aura viva da espada durante golpes e skills!
        /// </summary>
        public void TriggerWeaponSwingTrail(float durationSeconds = 0.36f, Color? tint = null, float intensity = 1.0f, float trailPersistence = 0.21f)
        {
            bool triggeredAny = false;
            if (_rightBowstring != null)
            {
                _rightBowstring.TriggerDrawAndRelease(intensity);
                triggeredAny = true;
            }
            if (_leftBowstring != null)
            {
                _leftBowstring.TriggerDrawAndRelease(intensity);
                triggeredAny = true;
            }
            if (_rightTrail != null)
            {
                _rightTrail.BeginSwing(durationSeconds, tint, intensity, trailPersistence);
                _rightBladeAura?.TriggerCombatAuraFlare(Mathf.Max(0.42f, durationSeconds * 1.15f), tint);
                triggeredAny = true;
            }
            if (_leftTrail != null && !_activeLeftIsShield)
            {
                _leftTrail.BeginSwing(durationSeconds, tint, intensity * 0.92f, trailPersistence);
                _leftBladeAura?.TriggerCombatAuraFlare(Mathf.Max(0.42f, durationSeconds * 1.15f), tint);
                triggeredAny = true;
            }
            if (!triggeredAny)
            {
                EnsureFallbackHandTrail();
                _fallbackHandTrail?.BeginSwing(durationSeconds, tint, intensity * 0.85f, trailPersistence);
            }
        }

        /// <summary>
        /// Acende a espada/arma 3D com chama volumétrica HDR na cor da <paramref name="palette"/>
        /// ANTES de soltar magias (pré-cast/carga) ou durante habilidades especiais.
        /// Reutilizável para Samurai, armas encantadas, chefes e habilidades futuras.
        /// </summary>
        public void IgniteWeaponFlame(VolumetricFlamePalette palette, float durationSeconds = 0.95f, bool isPreCastCharge = false)
        {
            SetWeaponsHolstered(false);
            bool ignitedAny = false;
            if (_rightHandWeapon != null)
            {
                EnsureBladeFlame(ref _rightBladeFlame, _rightHandWeapon, _activeRightModelPath);
                _rightBladeFlame?.Ignite(palette, durationSeconds, isPreCastCharge);
                ignitedAny = true;
            }
            if (_leftHandWeaponOrShield != null && !_activeLeftIsShield)
            {
                EnsureBladeFlame(ref _leftBladeFlame, _leftHandWeaponOrShield, _activeLeftModelPath);
                _leftBladeFlame?.Ignite(palette, durationSeconds, isPreCastCharge);
                ignitedAny = true;
            }
            if (!ignitedAny)
            {
                EnsureFallbackHandTrail();
                if (_fallbackHandTrail != null)
                {
                    EnsureBladeFlame(ref _rightBladeFlame, _fallbackHandTrail.gameObject, null);
                    _rightBladeFlame?.Ignite(palette, durationSeconds, isPreCastCharge);
                }
            }
        }

        /// <summary>Apaga suavemente a chama da arma (ex.: ao interromper/cancelar o cast de uma magia).</summary>
        public void ExtinguishWeaponFlame(float fadeSeconds = 0.22f)
        {
            _rightBladeFlame?.ExtinguishSmooth(fadeSeconds);
            _leftBladeFlame?.ExtinguishSmooth(fadeSeconds);
        }

        /// <summary>
        /// Acende a espada com fogo vivo E varre a Onda Flamejante Volumétrica em Crescente (3 camadas HDR)
        /// acompanhando o arco completo do golpe/magia na cor exata da <paramref name="palette"/>!
        /// </summary>
        public void TriggerVolumetricFlameSwing(VolumetricFlamePalette palette, float durationSeconds = 0.44f)
        {
            SetWeaponsHolstered(false);
            float igniteDur = Mathf.Max(durationSeconds + 0.36f, palette.PreCastIgniteSeconds + 0.32f);
            IgniteWeaponFlame(palette, igniteDur, isPreCastCharge: false);

            Color outerTint = VolumetricFlameVfxLibrary.ToOuterColor(palette, 0.96f);
            bool triggeredAny = false;
            if (_rightTrail != null)
            {
                _rightTrail.BeginVolumetricFlameSwing(palette, durationSeconds);
                _rightBladeAura?.TriggerCombatAuraFlare(Mathf.Max(0.48f, durationSeconds * 1.25f), outerTint);
                triggeredAny = true;
            }
            if (_leftTrail != null && !_activeLeftIsShield)
            {
                _leftTrail.BeginVolumetricFlameSwing(palette, durationSeconds);
                _leftBladeAura?.TriggerCombatAuraFlare(Mathf.Max(0.48f, durationSeconds * 1.25f), outerTint);
                triggeredAny = true;
            }
            if (!triggeredAny)
            {
                EnsureFallbackHandTrail();
                _fallbackHandTrail?.BeginVolumetricFlameSwing(palette, durationSeconds);
            }
        }

        private static void EnsureBladeFlame(ref VolumetricBladeFlameController ctrl, GameObject host, string weaponResourcePath)
        {
            if (host == null) return;
            if (ctrl != null && ctrl.gameObject == host) return;
            ctrl = host.GetComponent<VolumetricBladeFlameController>()
                ?? host.AddComponent<VolumetricBladeFlameController>();
            ctrl.ConfigureForWeapon(host.transform, weaponResourcePath);
        }

        private void EnsureFallbackHandTrail()
        {
            if (_fallbackHandTrail != null) return;
            Transform hand = FindHandBone(isLeftHand: false) ?? transform;
            _fallbackHandTrail = hand.gameObject.GetComponent<WeaponSwingTrailController>()
                ?? hand.gameObject.AddComponent<WeaponSwingTrailController>();
            _fallbackHandTrail.ConfigureForLimb(hand, 0.42f);
        }

        /// <summary>
        /// Lista oficial dos 23 modelos 3D originais calibrados em Resources/Models/Weapons/ (loadouts padrão das 33 classes/heróis).
        /// </summary>
        public static readonly string[] All23CalibratedWeaponResourcePaths =
        {
            // 9 Armas Únicas dos Heróis Lendários (Tier 6)
            "Models/Weapons/wpn_leg_paladina_solar",
            "Models/Weapons/wpn_leg_grao_arquiteto",
            "Models/Weapons/wpn_leg_engenheiro",
            "Models/Weapons/wpn_leg_inquisidor",
            "Models/Weapons/wpn_leg_hibrida",
            "Models/Weapons/wpn_leg_quebradora",
            "Models/Weapons/wpn_leg_mercenario",
            "Models/Weapons/wpn_leg_gemeos",
            "Models/Weapons/wpn_leg_corsario",
            // 6 Armas & Escudo Ultra Lendários (Tier 5)
            "Models/Weapons/wpn_ultra_foice_ampulheta",
            "Models/Weapons/wpn_ultra_foice_abissal",
            "Models/Weapons/wpn_ultra_espada_lira",
            "Models/Weapons/wpn_ultra_meialua_runica",
            "Models/Weapons/wpn_ultra_leques_eclipse",
            "Models/Weapons/eq_ultra_escudo_nacar",
            // 7 Armas, Luva & Escudo Lendários (Tier 4)
            "Models/Weapons/eq_t4_escudo_lendario",
            "Models/Weapons/wpn_t4_luva_lendaria",
            "Models/Weapons/wpn_t4_espada_2m",
            "Models/Weapons/wpn_t4_espada_1m",
            "Models/Weapons/wpn_t4_lanca_lendaria",
            "Models/Weapons/wpn_t4_rifle_lendario",
            "Models/Weapons/wpn_t4_cajado_lendario",
            // 1 Espada Cósmica Nova do Cavaleiro do Vazio (Black/Void Knight · normalizada no eixo canônico)
            "Models/Weapons/void_greatsword"
        };

        /// <summary>
        /// Lista oficial dos 17 novos modelos 3D alienígenas/cósmicos exclusivos do catálogo SixTierEquipmentCatalog.
        /// </summary>
        public static readonly string[] All17AlienEquipmentWeaponResourcePaths =
        {
            // Bloco 1 — Corpo a Corpo 1 Mão
            "Models/Weapons/w1m_t1_lamina_titanio",
            "Models/Weapons/w1m_t2_sabre_foton",
            "Models/Weapons/w1m_t3_katana_prisma",
            // Bloco 2 — À Distância / Mágicas 1 Mão
            "Models/Weapons/w1r_t1_pistola_pulso",
            "Models/Weapons/w1r_t2_orbe_safira",
            "Models/Weapons/w1r_t3_pistolas_quanticas",
            "Models/Weapons/w1r_t4_grimorio_singular",
            // Bloco 3 — Corpo a Corpo 2 Mãos
            "Models/Weapons/w2m_t1_machado_orbital",
            "Models/Weapons/w2m_t3_machado_plasma",
            // Bloco 4 — À Distância / Mágicas 2 Mãos
            "Models/Weapons/w2r_t1_arco_composto",
            "Models/Weapons/w2r_t2_cajado_eter",
            "Models/Weapons/w2r_t3_rifle_pulso_pesado",
            "Models/Weapons/w2r_t5_arco_nebula_eterna",
            // Bloco 5 — Escudos
            "Models/Weapons/esc_t1_broquel_titanio",
            "Models/Weapons/esc_t2_escudo_safira",
            "Models/Weapons/esc_t3_egide_obsidiana",
            "Models/Weapons/esc_t6_baluarte_eterno"
        };

        /// <summary>
        /// Catálogo completo unificado dos 40 modelos 3D calibrados em Resources/Models/Weapons/.
        /// </summary>
        public static readonly string[] All40CalibratedWeaponResourcePaths = CombineWeaponLists(
            All23CalibratedWeaponResourcePaths, All17AlienEquipmentWeaponResourcePaths);

        /// <summary>
        /// Lista oficial dos 39 novos modelos 3D calibrados do Arsenal Expandido (Tiers 1..5).
        /// </summary>
        public static readonly string[] All39ExpandedArsenalWeaponResourcePaths =
        {
            // Bloco A — Adagas & Espadas 1M
            "Models/Weapons/w1m_t1_adaga_obsidiana",
            "Models/Weapons/w1m_t2_adaga_veneno",
            "Models/Weapons/w1m_t2_adaga_ametista",
            "Models/Weapons/w1m_t2_espada_dente_marinho",
            "Models/Weapons/w1m_t3_espada_magma_quebrada",
            "Models/Weapons/w1m_t3_espada_coral_sangue",
            "Models/Weapons/w1m_t4_espada_esqueleto",
            // Bloco B — Maças & Machadinhas 1M
            "Models/Weapons/w1m_t1_maca_fungo_lunar",
            "Models/Weapons/w1m_t1_machadinha_mercurio",
            "Models/Weapons/w1m_t2_machadinha_fossil",
            "Models/Weapons/w1m_t3_maca_lagrimas_ouro",
            "Models/Weapons/w1m_t3_maca_sino_vazio",
            // Bloco C — Espadões, Machados & Marretas 2M
            "Models/Weapons/w2m_t1_marreta_forja_solar",
            "Models/Weapons/w2m_t2_marreta_gravidade",
            "Models/Weapons/w2m_t2_machado_gelo_glacial",
            "Models/Weapons/w2m_t3_espada_brasa_vulcanica",
            "Models/Weapons/w2m_t3_machado_presa_predador",
            "Models/Weapons/w2m_t4_machado_mariposa_eclipse",
            "Models/Weapons/w2m_t4_martelo_tubarao_abissal",
            "Models/Weapons/w2m_t4_totem_tres_senhores",
            // Bloco D — Pistolas, Grimórios & Cetro 1M
            "Models/Weapons/w1r_t1_pistola_caracol_acido",
            "Models/Weapons/w1r_t2_pistola_polvo_tinta",
            "Models/Weapons/w1r_t3_pistola_coracao_carmesim",
            "Models/Weapons/w1r_t1_grimorio_mumia",
            "Models/Weapons/w1r_t2_grimorio_colmeia_dourada",
            "Models/Weapons/w1r_t3_grimorio_olho_abissal",
            "Models/Weapons/w1r_t3_varinha_mao_luz",
            // Bloco E — Arcos, Rifles & Cajado 2M
            "Models/Weapons/w2r_t1_arco_ossos_primitivo",
            "Models/Weapons/w2r_t2_arco_galhada_ancestral",
            "Models/Weapons/w2r_t3_arco_escorpiao_veneno",
            "Models/Weapons/w2r_t1_rifle_repeticao_laton",
            "Models/Weapons/w2r_t2_rifle_sonoro_osso",
            "Models/Weapons/w2r_t3_rifle_arraia_estelar",
            "Models/Weapons/w2r_t3_cajado_mao_destruicao",
            // Bloco F — Escudos 3D (T1..T5)
            "Models/Weapons/esc_t1_escotilha_blindada",
            "Models/Weapons/esc_t2_casco_tartaruga_viva",
            "Models/Weapons/esc_t3_olho_observador",
            "Models/Weapons/esc_t4_sarcofago_farao",
            "Models/Weapons/esc_t5_baluarte_cranio_abissal"
        };

        /// <summary>Caminho oficial do Escudo Colossal de 2 Mãos (pedra escura com rosto humano e runas azuis).</summary>
        public const string MonolithTwoHandShieldResourcePath = "Models/Weapons/esc_2m_t5_monolito_runico";

        /// <summary>Lista oficial de escudos de 2 mãos calibrados em Resources/Models/Weapons/.</summary>
        public static readonly string[] AllTwoHandedShieldResourcePaths =
        {
            MonolithTwoHandShieldResourcePath
        };

        private static string[] CombineWeaponLists(string[] a, string[] b)
        {
            var merged = new string[a.Length + b.Length];
            Array.Copy(a, 0, merged, 0, a.Length);
            Array.Copy(b, 0, merged, a.Length, b.Length);
            return merged;
        }

        // Mapeamento oficial de TODAS as 23 Armas & Escudos 3D (Resources/Models/Weapons/*.fbx)
        // para Heróis Lendários, Protagonistas e todas as 22 Classes Arcanas (ZERO arma sem uso!)
        /// <summary>Modelo da espada canônica de Valerius Korr (mesmo de KneelingBladePoseDriver / ValeriusKnightIntroDirector).</summary>
        public const string ValeriusLavaBladeResourcePath = "Models/Weapons/void_greatsword";

        public static bool IsValeriusProfile(string profileOrUnitId)
        {
            if (string.IsNullOrEmpty(profileOrUnitId)) return false;
            switch (profileOrUnitId.Trim().ToLowerInvariant())
            {
                case "grao_arquiteto_lamina": case "grao_arconte_lamina": case "valerius_korr": case "party_valerius": return true;
                default: return false;
            }
        }

        /// <summary>Deixa a espada de lava com a mesma aparência/escala 1,15× do vídeo (idempotente).</summary>
        private void ApplyValeriusLavaLookIfNeeded()
        {
            if (_rightHandWeapon == null) return;
            bool isValeriusSwordItem = string.Equals(_loadoutWeaponId, "wpn_leg_grao_arquiteto", StringComparison.OrdinalIgnoreCase);
            if (!IsValeriusProfile(_activeProfileId) && !isValeriusSwordItem) return;
            if (_activeRightModelPath != NormalizeModelPath(ValeriusLavaBladeResourcePath)) return;
            if (_rightHandWeapon.GetComponent<LavaBladeLook>() != null) return;
            _rightHandWeapon.transform.localScale *= 1.15f;
            LavaBladeLook.Apply(_rightHandWeapon);
        }

        public static void ResolveDefaultLoadoutForProfile(
            string profileOrClassId,
            out string mainHandResourcePath,
            out string offHandResourcePath,
            out bool dualWieldMainOnLeft)
        {
            mainHandResourcePath = "Models/Weapons/wpn_t4_espada_2m";
            offHandResourcePath = null;
            dualWieldMainOnLeft = false;

            if (string.IsNullOrEmpty(profileOrClassId))
                return;

            string id = profileOrClassId.Trim().ToLowerInvariant();
            switch (id)
            {
                // ===== PROTAGONISTAS =====
                case "hero_prince_anu":
                case "hero_male":
                case "kael":
                case "party_kael":
                case "ally_kael_anu":
                    // Espada canônica do Kael: lâmina alada de borboleta (ESPADA PRINCIPAL.glb).
                    mainHandResourcePath = "Models/Weapons/wpn_kael_asa_borboleta";
                    return;
                case "hero_princess_anu":
                case "hero_female":
                case "aelira":
                case "party_aelira":
                case "ally_aelira_anu":
                case "herdeiro_anu":
                    // Espada do Destino + Escudo do Destino canônicos do ItemCatalog (Kael recebe override da lâmina-borboleta).
                    mainHandResourcePath = "Models/Weapons/wpn_t4_espada_2m";
                    offHandResourcePath = "Models/Weapons/eq_escudo_do_destino";
                    return;

                // ===== 9 HERÓIS LENDÁRIOS (SUAS 9 ARMAS ÚNICAS TIER 6) =====
                case "paladina_solar":
                case "angelica_solis":
                case "party_angelica":
                case "aurelia":
                case "aurelia_solis":
                case "party_aurelia":
                case "party_aurelia_solis":
                    // Arma Única de 2 Mãos de Aurelia / Angelica Solis: Lança Solar de Solis (ocupa ambas as mãos, sem escudo).
                    mainHandResourcePath = "Models/Weapons/wpn_leg_paladina_solar";
                    offHandResourcePath = null;
                    return;
                case "grao_arquiteto_lamina":
                case "grao_arconte_lamina":
                case "valerius_korr":
                case "party_valerius":
                    // Arma canônica de Valerius Korr (vídeo de intro, Cenários A/B/C e item wpn_leg_grao_arquiteto): Espada de Fogo/Lava (void_greatsword + LavaBladeLook).
                    mainHandResourcePath = ValeriusLavaBladeResourcePath;
                    return;
                case "engenheiro_balistico":
                case "dante_ferros":
                case "party_dante":
                    mainHandResourcePath = "Models/Weapons/wpn_leg_engenheiro";
                    return;
                case "inquisidor_psionico":
                case "lucien_vey":
                case "party_lucien":
                    mainHandResourcePath = "Models/Weapons/wpn_leg_inquisidor";
                    return;
                case "hibrida_draconica":
                case "nyra_astria":
                case "party_nyra":
                    mainHandResourcePath = "Models/Weapons/wpn_leg_hibrida";
                    return;
                case "quebradora_sistemas":
                case "rhea_voss":
                case "party_rhea":
                    mainHandResourcePath = "Models/Weapons/wpn_ultra_espada_lira";
                    return;
                case "mercenario_dimensional":
                case "kieran_ashvale":
                case "party_kieran":
                    mainHandResourcePath = "Models/Weapons/wpn_leg_mercenario";
                    return;
                case "gemeos_anomalia":
                case "gemea_celeste":
                case "gemeo_abissal":
                case "selene_vaelor":
                case "noxian_vaelor":
                case "party_selene":
                case "party_noxian":
                    mainHandResourcePath = "Models/Weapons/wpn_leg_gemeos";
                    return;
                case "corsario_estelar":
                case "darian_locke":
                case "party_darian":
                    mainHandResourcePath = "Models/Weapons/wpn_leg_corsario";
                    return;

                // ===== 22 CLASSES ARCANAS (USANDO AS 6 ULTRA LENDÁRIAS + 7 LENDÁRIAS + VOID GREATSWORD) =====
                case "sucateiro":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_espada_1m";
                    return;
                case "bio_alquimista":
                    mainHandResourcePath = "Models/Weapons/wpn_leg_hibrida";
                    return;
                case "luminar":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_cajado_lendario";
                    return;
                case "terraformador":
                    mainHandResourcePath = "Models/Weapons/wpn_ultra_foice_abissal";
                    return;
                case "vanguarda":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_espada_1m";
                    offHandResourcePath = "Models/Weapons/eq_t4_escudo_lendario";
                    return;
                case "emissario":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_rifle_lendario";
                    return;
                case "sintetizador":
                    mainHandResourcePath = "Models/Weapons/wpn_ultra_espada_lira";
                    return;
                case "lancador_orbital":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_lanca_lendaria";
                    return;
                case "cibermonge":
                case "party_cibermonge":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_luva_lendaria";
                    dualWieldMainOnLeft = true;
                    return;
                case "psionico":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_cajado_lendario";
                    return;
                case "cronomante_estelar":
                case "oraculo_quantico":
                    mainHandResourcePath = "Models/Weapons/wpn_ultra_foice_ampulheta";
                    return;
                case "ronin_cristal":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_espada_2m";
                    return;
                case "saqueador":
                case "espectro_fase":
                    mainHandResourcePath = "Models/Weapons/wpn_ultra_meialua_runica";
                    return;
                case "cavaleiro_vazio":
                    mainHandResourcePath = "Models/Weapons/void_greatsword";
                    return;
                case "arcanista_plasma":
                case "invocador_cosmico":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_cajado_lendario";
                    return;
                case "atirador_fotons":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_rifle_lendario";
                    return;
                case "tecela_neon":
                    mainHandResourcePath = "Models/Weapons/wpn_ultra_leques_eclipse";
                    dualWieldMainOnLeft = true;
                    return;
                case "holografico":
                    mainHandResourcePath = "Models/Weapons/wpn_leg_gemeos";
                    return;
                case "nucleo_primordial":
                    mainHandResourcePath = "Models/Weapons/wpn_t4_espada_2m";
                    offHandResourcePath = "Models/Weapons/eq_ultra_escudo_nacar";
                    return;
            }
        }

        /// <summary>
        /// Resolve a arma/escudo a partir de um CombatUnitState (se equipado) ou cai no perfil da classe/herói,
        /// sincronizando automaticamente o brilho da lâmina ao nível de encantamento (+2 → +11)!
        /// </summary>
        public void ApplyLoadoutForUnit(CombatUnitState unit, string fallbackProfileId, WeaponEnchantProgressState weaponEnchants = null)
        {
            var it = ApplyLoadoutForUnitCore(unit, fallbackProfileId, weaponEnchants, sliced: false);
            while (it.MoveNext()) { }
        }

        /// <summary>
        /// Mesma montagem de <see cref="ApplyLoadoutForUnit"/>, mas fatiada em frames (corrotina): o modelo da arma é
        /// pré-carregado com Resources.LoadAsync e instanciar / rastro / aura / estilo de movimento caem em frames separados.
        /// O estado final é idêntico ao do caminho síncrono (o caminho síncrono roda este mesmo código sem pausas).
        /// </summary>
        public IEnumerator ApplyLoadoutForUnitSliced(CombatUnitState unit, string fallbackProfileId, WeaponEnchantProgressState weaponEnchants = null)
        {
            return ApplyLoadoutForUnitCore(unit, fallbackProfileId, weaponEnchants, sliced: true);
        }

        public static bool IsProtagonistProfile(string profileOrUnitId)
        {
            if (string.IsNullOrEmpty(profileOrUnitId)) return false;
            string low = profileOrUnitId.Trim().ToLowerInvariant();
            switch (low)
            {
                case "hero_captain":
                case "hero_avatar":
                case "ally_kael_anu":
                case "ally_aelira_anu":
                case "hero_prince_anu":
                case "hero_princess_anu":
                case "hero_male":
                case "hero_female":
                case "kael":
                case "aelira":
                    return true;
                default:
                    return low.StartsWith("avatar_m", StringComparison.Ordinal)
                        || low.StartsWith("avatar_f", StringComparison.Ordinal)
                        || PlanetDiscover.Core.Characters.AvatarPresetCatalog.Exists(low);
            }
        }

        /// <summary>
        /// Resolve um modelo 3D calibrado (do catálogo oficial de 40 modelos) quando uma arma clássica (ex.: eq_sword_iron,
        /// eq_bow_cosmic, eq_rifle_pulse) não possui ResourceModelPath explícito no ItemCatalog.
        /// </summary>
        public static string ResolveFallbackModelPathForWeaponKind(ItemDefinition wDef)
        {
            if (wDef == null) return null;
            string idLow = (wDef.Id ?? string.Empty).ToLowerInvariant();
            switch (wDef.WeaponKind)
            {
                case WeaponKind.Sword:
                    if (EquipmentManager.IsTwoHandedItem(wDef))
                        return "Models/Weapons/void_greatsword";
                    return idLow.Contains("plasma")
                        ? "Models/Weapons/w1m_t2_sabre_foton"
                        : "Models/Weapons/w1m_t1_lamina_titanio";
                case WeaponKind.Axe:
                    return idLow.Contains("plasma")
                        ? "Models/Weapons/w2m_t3_machado_plasma"
                        : "Models/Weapons/w2m_t1_machado_orbital";
                case WeaponKind.Bow:
                    return "Models/Weapons/w2r_t1_arco_composto";
                case WeaponKind.Rifle:
                    return "Models/Weapons/w2r_t3_rifle_pulso_pesado";
                case WeaponKind.DualPistols:
                    return wDef.AttachToBothSides
                        ? "Models/Weapons/w1r_t3_pistolas_quanticas"
                        : "Models/Weapons/w1r_t1_pistola_pulso";
                case WeaponKind.Staff:
                    return "Models/Weapons/w2r_t2_cajado_eter";
                case WeaponKind.Spellbook:
                    return "Models/Weapons/w1r_t4_grimorio_singular";
                case WeaponKind.AntimatterOrb:
                    return "Models/Weapons/w1r_t2_orbe_safira";
                case WeaponKind.Scythe:
                    return "Models/Weapons/wpn_ultra_foice_abissal";
                case WeaponKind.WarFans:
                    return "Models/Weapons/wpn_ultra_leques_eclipse";
                case WeaponKind.Chakram:
                    return "Models/Weapons/wpn_ultra_meialua_runica";
                case WeaponKind.Rapier:
                    return "Models/Weapons/wpn_leg_inquisidor";
                case WeaponKind.Whip:
                    return "Models/Weapons/wpn_leg_hibrida";
                case WeaponKind.Trident:
                    return "Models/Weapons/wpn_leg_corsario";
                case WeaponKind.AnchorBlade:
                    return "Models/Weapons/wpn_leg_mercenario";
                case WeaponKind.Shield:
                    return "Models/Weapons/esc_t1_broquel_titanio";
                default:
                    return null;
            }
        }

        /// <summary>Resolve (sem efeitos colaterais) quais modelos de arma <see cref="ApplyLoadoutForUnit"/> vai montar.</summary>
        public static void ResolveLoadoutForUnit(CombatUnitState unit, string fallbackProfileId, WeaponEnchantProgressState weaponEnchants,
            out string activeProfileId, out string mainPath, out string offPath, out bool dualWield, out int mainEnhanceLv)
        {
            ResolveLoadoutForUnit(unit, fallbackProfileId, weaponEnchants,
                out activeProfileId, out mainPath, out offPath, out dualWield, out mainEnhanceLv, out _, out _);
        }

        /// <summary>
        /// Resolve (sem efeitos colaterais) quais modelos de arma/escudo <see cref="ApplyLoadoutForUnit"/> vai montar,
        /// distinguindo com precisão se a Mão Esquerda empunha um Escudo (<paramref name="offIsShield"/> = true)
        /// ou uma 2ª Arma de 1 Mão (<paramref name="offIsShield"/> = false, com nível próprio <paramref name="offEnhanceLv"/>).
        /// </summary>
        public static void ResolveLoadoutForUnit(CombatUnitState unit, string fallbackProfileId, WeaponEnchantProgressState weaponEnchants,
            out string activeProfileId, out string mainPath, out string offPath, out bool dualWield, out int mainEnhanceLv,
            out bool offIsShield, out int offEnhanceLv)
        {
            activeProfileId = fallbackProfileId;
            ResolveDefaultLoadoutForProfile(fallbackProfileId, out mainPath, out offPath, out dualWield);
            mainEnhanceLv = 0;
            offIsShield = !dualWield && !string.IsNullOrEmpty(offPath);
            offEnhanceLv = 0;

            if (unit != null)
            {
                bool isProtagonistOrCustomAvatar = IsProtagonistProfile(unit.UnitId)
                    || IsProtagonistProfile(fallbackProfileId)
                    || !string.IsNullOrWhiteSpace(unit.BodyPresetId)
                    || unit.IsCanonicalAlly;

                // Para o protagonista / Avatar PT1 / Aliado Canônico PT2, as mãos refletem EXATAMENTE o que está equipado:
                // equipado -> mostra o modelo 3D; desequipado -> remove sem arma nem escudo fantasma!
                if (isProtagonistOrCustomAvatar)
                {
                    offPath = null;
                    offIsShield = false;
                    if (string.IsNullOrEmpty(unit.EquippedWeaponId))
                    {
                        mainPath = null;
                        dualWield = false;
                    }
                }
                else
                {
                    if (unit.WeaponManuallyUnequipped && string.IsNullOrEmpty(unit.EquippedWeaponId))
                    {
                        mainPath = null;
                        dualWield = false;
                    }
                    if (unit.OffhandManuallyUnequipped && string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId))
                    {
                        offPath = null;
                        offIsShield = false;
                        offEnhanceLv = 0;
                    }
                }

                bool mainOccupiesBoth = false;
                if (!string.IsNullOrEmpty(unit.EquippedWeaponId))
                {
                    if (weaponEnchants != null)
                        mainEnhanceLv = weaponEnchants.GetEnhanceLevel(unit.EquippedWeaponId);

                    var wDef = ItemCatalog.Get(unit.EquippedWeaponId);
                    if (wDef != null)
                    {
                        string resolvedWeaponModel = !string.IsNullOrEmpty(wDef.ResourceModelPath)
                            ? wDef.ResourceModelPath
                            : ResolveFallbackModelPathForWeaponKind(wDef);
                        // Espada do Destino: lâmina-borboleta só na mão do Kael (Aelira/herói criado mantêm o modelo padrão).
                        string kaelSword = KaelButterflySwordVisual.ResolveModelOverride(unit.EquippedWeaponId, unit);
                        if (!string.IsNullOrEmpty(kaelSword)) resolvedWeaponModel = kaelSword;
                        if (!string.IsNullOrEmpty(resolvedWeaponModel))
                        {
                            mainPath = resolvedWeaponModel;
                            dualWield = wDef.AttachToBothSides;
                            mainOccupiesBoth = EquipmentManager.OccupiesBothHands(wDef);
                            if (mainOccupiesBoth)
                            {
                                offPath = null;
                                offIsShield = false;
                            }
                        }
                    }
                }

                if (!mainOccupiesBoth && !string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId))
                {
                    var sDef = ItemCatalog.Get(unit.EquippedShieldOrOffhandId);
                    if (sDef != null)
                    {
                        if (EquipmentManager.IsOneHandWeapon(sDef))
                        {
                            string offWeaponModel = !string.IsNullOrEmpty(sDef.ResourceModelPath)
                                ? sDef.ResourceModelPath
                                : ResolveFallbackModelPathForWeaponKind(sDef);
                            string kaelOffSword = KaelButterflySwordVisual.ResolveModelOverride(unit.EquippedShieldOrOffhandId, unit);
                            if (!string.IsNullOrEmpty(kaelOffSword)) offWeaponModel = kaelOffSword;
                            if (!string.IsNullOrEmpty(offWeaponModel))
                            {
                                offPath = offWeaponModel;
                                offIsShield = false;
                                dualWield = false;
                                if (weaponEnchants != null)
                                    offEnhanceLv = weaponEnchants.GetEnhanceLevel(unit.EquippedShieldOrOffhandId);
                            }
                        }
                        else
                        {
                            string shieldModel = !string.IsNullOrEmpty(sDef.ResourceModelPath)
                                ? sDef.ResourceModelPath
                                : (sDef.RarityTier >= EquipmentRarityTier.UltraLegendary
                                    ? "Models/Weapons/eq_ultra_escudo_nacar"
                                    : "Models/Weapons/eq_t4_escudo_lendario");
                            offPath = shieldModel;
                            offIsShield = true;
                            offEnhanceLv = 0;
                            dualWield = false;
                            // Escudo Colossal de 2 Mãos ocupa ambas as mãos: nenhuma arma fantasma na mão direita!
                            if (EquipmentManager.IsTwoHandedItem(sDef))
                                mainPath = null;
                        }
                    }
                }
            }

            // Valerius Korr tem UMA arma canônica (Espada de Fogo/Lava do vídeo de intro). Quando está sem arma
            // ou com a espada única dele (wpn_leg_grao_arquiteto), garante sempre void_greatsword + LavaBladeLook
            // (desde que não tenha sido explicitamente desequipada nem substituída por outra arma do jogador).
            bool unitIsValerius = unit != null && (IsValeriusProfile(unit.UnitId) || IsValeriusProfile(unit.ArcanaClassId));
            bool holdsValeriusOwnSword = unit != null && string.Equals(unit.EquippedWeaponId, "wpn_leg_grao_arquiteto", StringComparison.OrdinalIgnoreCase);
            bool valeriusUsesCanonicalEmpty = unit == null || (!unit.WeaponManuallyUnequipped && string.IsNullOrEmpty(unit.EquippedWeaponId) && string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId));
            if ((IsValeriusProfile(fallbackProfileId) || unitIsValerius) && (valeriusUsesCanonicalEmpty || holdsValeriusOwnSword))
            {
                activeProfileId = "party_valerius";
                mainPath = ValeriusLavaBladeResourcePath;
                offPath = null;
                offIsShield = false;
                offEnhanceLv = 0;
                dualWield = false;
            }
        }

        /// <summary>Caminhos normalizados de Resources dos modelos de arma do loadout (para pré-carregar com LoadAsync).</summary>
        public static List<string> PredictLoadoutModelPaths(CombatUnitState unit, string fallbackProfileId)
        {
            ResolveLoadoutForUnit(unit, fallbackProfileId, null, out _, out string main, out string off, out bool dual, out _, out _, out _);
            var list = new List<string>(2);
            string r = NormalizeModelPath(main), l = NormalizeModelPath(dual ? main : off);
            if (!string.IsNullOrEmpty(r)) list.Add(r);
            if (!string.IsNullOrEmpty(l) && l != r) list.Add(l);
            return list;
        }

        /// <summary>Estilo de movimento que o loadout vai aplicar (mesma regra do fim de AttachWeapons).</summary>
        public static WeaponMotionStyle PredictMotionStyle(CombatUnitState unit, string fallbackProfileId)
        {
            ResolveLoadoutForUnit(unit, fallbackProfileId, null, out _, out string main, out string off, out bool dual, out _, out bool offIsShield, out _);
            string left = NormalizeModelPath(dual ? main : off);
            bool shield = !dual && offIsShield && !string.IsNullOrEmpty(left);
            string primaryMotionPath = !string.IsNullOrEmpty(main) ? main : (!shield ? off : null);
            return WeaponMotionStyleCatalog.ResolveStyleForWeapon(NormalizeModelPath(primaryMotionPath), shield);
        }

        /// <summary>Unidade do último loadout aplicado (id/nome da arma equipada para escolher o conjunto de animação).</summary>
        private CombatUnitState _loadoutUnit;
        private string _loadoutWeaponId, _loadoutOffhandId;
        private WeaponEnchantProgressState _boundWeaponEnchants;
        private bool _lastDualWield;
        private int _lastAppliedRightEnhanceLevel = -1;
        private int _lastAppliedLeftEnhanceLevel = -1;
        private float _enchantSyncTimer;

        /// <summary>As mãos já mostram o loadout atual desta unidade (mesma unidade, mesma arma, mesmo escudo/offhand e mesmos níveis de encantamento).</summary>
        public bool IsShowingLoadoutOf(CombatUnitState unit)
            => IsShowingLoadoutOf(unit, _boundWeaponEnchants);

        /// <summary>Verifica se o loadout e os níveis de encantamento atualmente montados correspondem à unidade e ao progresso informado.</summary>
        public bool IsShowingLoadoutOf(CombatUnitState unit, WeaponEnchantProgressState weaponEnchants)
        {
            if (unit == null || !ReferenceEquals(_loadoutUnit, unit)) return false;
            if (!string.Equals(_loadoutWeaponId ?? "", unit.EquippedWeaponId ?? "", StringComparison.Ordinal)) return false;
            if (!string.Equals(_loadoutOffhandId ?? "", unit.EquippedShieldOrOffhandId ?? "", StringComparison.Ordinal)) return false;

            if (weaponEnchants != null)
            {
                int expectedRight = !string.IsNullOrEmpty(unit.EquippedWeaponId)
                    ? weaponEnchants.GetEnhanceLevel(unit.EquippedWeaponId)
                    : 0;
                int expectedLeft = _activeLeftIsShield
                    ? 0
                    : (_lastDualWield
                        ? expectedRight
                        : (!string.IsNullOrEmpty(unit.EquippedShieldOrOffhandId)
                            ? weaponEnchants.GetEnhanceLevel(unit.EquippedShieldOrOffhandId)
                            : 0));
                if (expectedRight != _lastAppliedRightEnhanceLevel || expectedLeft != _lastAppliedLeftEnhanceLevel)
                    return false;
            }
            return true;
        }

        private IEnumerator ApplyLoadoutForUnitCore(CombatUnitState unit, string fallbackProfileId, WeaponEnchantProgressState weaponEnchants, bool sliced)
        {
            _loadoutUnit = unit;
            _loadoutWeaponId = unit?.EquippedWeaponId;
            _loadoutOffhandId = unit?.EquippedShieldOrOffhandId;
            _boundWeaponEnchants = weaponEnchants;
            ResolveLoadoutForUnit(unit, fallbackProfileId, weaponEnchants,
                out _activeProfileId, out string mainPath, out string offPath, out bool dualWield, out int mainEnhanceLv,
                out bool offIsShield, out int offEnhanceLv);
            _lastDualWield = dualWield;
            bool leftIsShield = !dualWield && offIsShield && !string.IsNullOrEmpty(offPath);
            int leftEnhance = dualWield ? mainEnhanceLv : offEnhanceLv;
            var att = AttachWeaponsCore(mainPath, dualWield ? mainPath : offPath, leftIsShield, mainEnhanceLv, sliced, leftEnhance);
            while (att.MoveNext()) yield return att.Current;
            ApplyValeriusLavaLookIfNeeded();

            // Cristais do Destino engastados na Espada do Destino tingem e acendem a aura da lâmina
            SyncDestinyResonance(unit);
        }

        private void SyncDestinyResonance(CombatUnitState unit)
        {
            if (_rightBladeAura != null)
            {
                if (unit != null && DestinyCrystalGems.TryGetAuraResonance(unit, out float cr, out float cg, out float cb, out int crystalCount))
                    _rightBladeAura.ApplyDestinyResonance(new Color(cr, cg, cb, 1f), crystalCount);
                else if (_rightBladeAura.DestinyResonanceCount > 0)
                    _rightBladeAura.ApplyDestinyResonance(Color.white, 0);
            }
            if (_leftBladeAura != null && !_activeLeftIsShield && _lastDualWield)
            {
                if (unit != null && DestinyCrystalGems.TryGetAuraResonance(unit, out float cr, out float cg, out float cb, out int crystalCount))
                    _leftBladeAura.ApplyDestinyResonance(new Color(cr, cg, cb, 1f), crystalCount);
                else if (_leftBladeAura.DestinyResonanceCount > 0)
                    _leftBladeAura.ApplyDestinyResonance(Color.white, 0);
            }
        }

        /// <summary>
        /// Re-sincroniza ao vivo os níveis de encantamento (+0..+17) nas auras 3D das mãos direita e esquerda
        /// usando o <see cref="WeaponEnchantProgressState"/> vinculado — garante atualização imediata após Forja,
        /// Pó de Estrela, evolução por XP de combate ou regressão em qualquer cena.
        /// </summary>
        public bool RefreshBoundWeaponEnchants(WeaponEnchantProgressState overrideEnchants = null)
        {
            var enchants = overrideEnchants ?? _boundWeaponEnchants;
            if (enchants == null || _loadoutUnit == null) return false;
            if (overrideEnchants != null) _boundWeaponEnchants = overrideEnchants;

            int rightLv = !string.IsNullOrEmpty(_loadoutWeaponId)
                ? enchants.GetEnhanceLevel(_loadoutWeaponId)
                : 0;
            int leftLv = _activeLeftIsShield
                ? 0
                : (_lastDualWield
                    ? rightLv
                    : (!string.IsNullOrEmpty(_loadoutOffhandId)
                        ? enchants.GetEnhanceLevel(_loadoutOffhandId)
                        : 0));

            bool changed = rightLv != _lastAppliedRightEnhanceLevel || leftLv != _lastAppliedLeftEnhanceLevel;
            if (!changed) return false;

            SyncWeaponEnhanceLevels(rightLv, leftLv);
            return true;
        }

        private void Update()
        {
            if (!Application.isPlaying || _boundWeaponEnchants == null || _loadoutUnit == null) return;
            _enchantSyncTimer += Time.deltaTime;
            if (_enchantSyncTimer < 0.25f) return;
            _enchantSyncTimer = 0f;
            RefreshBoundWeaponEnchants();
        }

        public void ApplyLoadoutForProfile(string profileOrClassId, int enhanceLevel = 0)
        {
            _loadoutUnit = null;
            _loadoutWeaponId = null;
            _loadoutOffhandId = null;
            _boundWeaponEnchants = null;
            _activeProfileId = profileOrClassId;
            ResolveDefaultLoadoutForProfile(profileOrClassId, out string mainPath, out string offPath, out bool dualWield);
            _lastDualWield = dualWield;
            if (IsValeriusProfile(profileOrClassId))
            {
                mainPath = ValeriusLavaBladeResourcePath;
                offPath = null;
                dualWield = false;
                _lastDualWield = false;
            }
            AttachWeapons(mainPath, dualWield ? mainPath : offPath, isOffhandShield: !dualWield && !string.IsNullOrEmpty(offPath), enhanceLevel);
            ApplyValeriusLavaLookIfNeeded();
        }

        public void SyncWeaponEnhanceLevel(int enhanceLevel)
            => SyncWeaponEnhanceLevels(enhanceLevel, _activeLeftIsShield ? 0 : enhanceLevel);

        public void SyncWeaponEnhanceLevels(int rightEnhanceLevel, int leftEnhanceLevel)
        {
            int clampedRight = Mathf.Clamp(rightEnhanceLevel, 0, WeaponBladeAuraController.MaxGlowEnhanceLevel);
            int clampedLeft = _activeLeftIsShield ? 0 : Mathf.Clamp(leftEnhanceLevel, 0, WeaponBladeAuraController.MaxGlowEnhanceLevel);
            _lastAppliedRightEnhanceLevel = clampedRight;
            _lastAppliedLeftEnhanceLevel = clampedLeft;
            _rightBladeAura?.SetEnhanceLevel(clampedRight);
            if (!_activeLeftIsShield)
                _leftBladeAura?.SetEnhanceLevel(clampedLeft);
        }

        public void AttachWeapons(string rightHandResourcePath, string leftHandResourcePath = null, bool isOffhandShield = false, int enhanceLevel = 0)
        {
            var it = AttachWeaponsCore(rightHandResourcePath, leftHandResourcePath, isOffhandShield, enhanceLevel, sliced: false);
            while (it.MoveNext()) { }
        }

        private float _gloveOuterRadiusOffset;
        private float _activeShieldBackWallDepth = 0.032f;
        private float _activeShieldScale = 0.78f;
        private float _activeShieldForearmYOffset;
        private float _activeShieldClearance = 0.015f;
        public float GloveOuterRadiusOffset => _gloveOuterRadiusOffset;

        /// <summary>
        /// Soma a espessura radial externa da manopla modular (medida via Mesh.bounds.extents)
        /// ao afastamento lateral do escudo no antebraço esquerdo em tempo real, mantendo a orientação calibrada.
        /// </summary>
        public void SetGloveOuterRadiusOffset(float offsetMeters)
        {
            float clamped = Mathf.Clamp(offsetMeters, 0f, 0.08f);
            if (Mathf.Approximately(_gloveOuterRadiusOffset, clamped)) return;
            _gloveOuterRadiusOffset = clamped;
            RepositionEquippedShieldForGloveOffset();
        }

        private void RepositionEquippedShieldForGloveOffset()
        {
            if (!_activeLeftIsShield || _leftHandWeaponOrShield == null) return;
            Transform bone = _leftMount.Valid && _leftMount.DrawnBone != null
                ? _leftMount.DrawnBone
                : _leftHandWeaponOrShield.transform.parent;
            if (bone == null) return;
            if (_weaponsHolstered && _leftMount.Valid && _leftMount.CanHolster)
            {
                // Calcula a nova posição desenhada sem tirar o escudo das costas enquanto embainhado
                Transform prevParent = _leftHandWeaponOrShield.transform.parent;
                Vector3 prevPos = _leftHandWeaponOrShield.transform.localPosition;
                ApplyEquippedShieldLocalPosition(_leftHandWeaponOrShield.transform, bone);
                _leftMount.DrawnLocalPos = _leftHandWeaponOrShield.transform.localPosition;
                if (prevParent != null) _leftHandWeaponOrShield.transform.localPosition = prevPos;
                return;
            }
            ApplyEquippedShieldLocalPosition(_leftHandWeaponOrShield.transform, bone);
            if (_leftMount.Valid)
                _leftMount.DrawnLocalPos = _leftHandWeaponOrShield.transform.localPosition;
        }

        private void ApplyEquippedShieldLocalPosition(Transform shieldTransform, Transform bone)
        {
            if (shieldTransform == null || bone == null) return;

            Vector3 parentLossy = bone.lossyScale;
            float invX = Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / parentLossy.x : 1f;
            float invY = Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / parentLossy.y : 1f;
            float invZ = Mathf.Abs(parentLossy.z) > 0.0001f ? 1f / parentLossy.z : 1f;
            float rootScale = Mathf.Max(0.1f, transform.lossyScale.y);

            bool isFemaleFrame = IsFemaleProtagonistFrame();
            string rigId = ResolveForearmRigId();
            ResolveLeftForearmMetrics(rigId, isFemaleFrame, out float armCenterX, out float armAttachY, out float armOuterNegZ);

            // Parede traseira interna do escudo (por dentro das alças de couro/metal) encostada rente à face dorsal (-Z) do antebraço:
            // as alças 3D modeladas na parte traseira abraçam o antebraço em vez de empurrar o escudo flutuando para longe do corpo!
            float totalOutZ = -(armOuterNegZ + _gloveOuterRadiusOffset + _activeShieldBackWallDepth * _activeShieldScale + _activeShieldClearance);
            float finalY = armAttachY + _activeShieldForearmYOffset;

            shieldTransform.localPosition = new Vector3(
                armCenterX * invX * rootScale,
                finalY * invY * rootScale,
                totalOutZ * invZ * rootScale);
        }

        /// <summary>Remove completamente qualquer arma ou escudo acoplado nas mãos/antebraços do personagem.</summary>
        public void ClearWeapons()
        {
            AttachWeapons(null, null, isOffhandShield: false, enhanceLevel: 0);
        }

        // Pré-carrega o modelo (LoadAsync) para que o Resources.Load dentro de InstantiateOnHandBone vire acerto de cache.
        private static IEnumerator PrefetchModelAsync(string resourcePath, List<UnityEngine.Object> keep)
        {
            if (string.IsNullOrEmpty(resourcePath) || !Application.isPlaying) yield break;
            var rq = Resources.LoadAsync<GameObject>(resourcePath);
            // t563u: as texturas que PreserveOrUpgradeWeaponMaterials vai pedir saem junto (o Load síncrono vira cache)
            var tex = new List<ResourceRequest>(5);
            foreach (var t in PredictWeaponTexturePaths(resourcePath)) tex.Add(Resources.LoadAsync<Texture2D>(t));
            while (!rq.isDone) yield return null;
            if (rq.asset != null) keep.Add(rq.asset);
            foreach (var t in tex) { while (!t.isDone) yield return null; if (t.asset != null) keep.Add(t.asset); }
        }

        /// <summary>Caminhos de textura que <see cref="PreserveOrUpgradeWeaponMaterials"/> consulta para o modelo.</summary>
        public static List<string> PredictWeaponTexturePaths(string resourcePath)
        {
            var list = new List<string>(5);
            string key = ExtractWeaponBaseName(NormalizeModelPath(resourcePath));
            if (string.IsNullOrEmpty(key)) return list;
            list.Add($"Textures/Weapons/{key}_albedo"); list.Add($"Textures/Weapons/{key}_texture_diffuse");
            list.Add($"Textures/Weapons/{key}_normal"); list.Add($"Textures/Weapons/{key}_texture_normal");
            list.Add($"Textures/Weapons/{key}_emissive");
            return list;
        }

        private IEnumerator AttachWeaponsCore(string rightHandResourcePath, string leftHandResourcePath, bool isOffhandShield, int enhanceLevel, bool sliced, int leftEnhanceLevel = -1)
        {
            int resolvedLeftEnhance = leftEnhanceLevel >= 0 ? leftEnhanceLevel : enhanceLevel;
            var keep = sliced ? new List<UnityEngine.Object>(2) : null;
            var aw = System.Diagnostics.Stopwatch.StartNew(); var at = new System.Text.StringBuilder();
            void AM(string k) { at.Append(k).Append('=').Append(aw.Elapsed.TotalMilliseconds.ToString("0.0")).Append(' '); aw.Restart(); }
            string normRight = NormalizeModelPath(rightHandResourcePath);
            string normLeft = NormalizeModelPath(leftHandResourcePath);

            if (_activeRightModelPath != normRight)
            {
                DetachAndDestroy(_rightHandWeapon);
                _rightHandWeapon = null;
                _rightMount = default;
                _rightTrail = null;
                _rightBladeAura = null;
                _rightBladeFlame = null;
                _rightBowstring = null;
                _activeRightModelPath = normRight;
                if (!string.IsNullOrEmpty(normRight))
                {
                    if (sliced) { var pf = PrefetchModelAsync(normRight, keep); while (pf.MoveNext()) yield return pf.Current; }
                    aw.Restart();
                    _rightHandWeapon = InstantiateOnHandBone(normRight, isLeftHand: false, isShield: false, deferMaterials: sliced);
                    AM("r.inst"); at.Append('{').Append(LastInstantiateTimings).Append("} ");
                    if (_rightHandWeapon != null)
                    {
                        var rightDef = _loadoutUnit != null && !string.IsNullOrEmpty(_loadoutWeaponId)
                            ? ItemCatalog.Get(_loadoutWeaponId)
                            : null;
                        _rightMount = CaptureWeaponMountSnapshot(
                            _rightHandWeapon,
                            normRight,
                            isLeftHand: false,
                            isShield: false,
                            itemIsTwoHanded: rightDef != null ? (bool?)EquipmentManager.IsTwoHandedItem(rightDef) : null,
                            isAttachToBothSides: rightDef != null && rightDef.AttachToBothSides);
                        if (_weaponsHolstered)
                            ApplyMountState(_rightHandWeapon, _rightMount, holstered: true);
                    }
                    if (sliced && _rightHandWeapon != null)
                    {
                        // materiais no frame seguinte — nada entre a instância e este ponto lê os materiais
                        yield return null; aw.Restart();
                        PreserveOrUpgradeWeaponMaterials(_rightHandWeapon, normRight);
                        AM("r.mats");
                    }
                    if (sliced) yield return null;
                    aw.Restart();
                    if (_rightHandWeapon != null)
                    {
                        if (WeaponEnergyBowstringVfx.IsBowWeaponPath(normRight))
                        {
                            _rightBowstring = _rightHandWeapon.AddComponent<WeaponEnergyBowstringVfx>();
                            _rightBowstring.ConfigureForBow(_rightHandWeapon.transform, normRight);
                        }
                        if (sliced && !WeaponSwingTrailController.SharedReady)
                        {
                            WeaponSwingTrailController.PrewarmShared(); AM("r.trailwarm");
                            yield return null; aw.Restart();
                        }
                        _rightTrail = _rightHandWeapon.AddComponent<WeaponSwingTrailController>();
                        _rightTrail.ConfigureForWeapon(_rightHandWeapon.transform, normRight);
                        AM("r.trail");
                        if (sliced) yield return null;
                        aw.Restart();
                        _rightBladeAura = _rightHandWeapon.AddComponent<WeaponBladeAuraController>();
                        _rightBladeAura.ConfigureForWeapon(_rightHandWeapon.transform, normRight, enhanceLevel);
                        AM("r.aura");
                    }
                }
            }
            else if (_rightHandWeapon != null)
            {
                if (_rightBladeAura == null)
                {
                    _rightBladeAura = _rightHandWeapon.GetComponent<WeaponBladeAuraController>()
                        ?? _rightHandWeapon.AddComponent<WeaponBladeAuraController>();
                    _rightBladeAura.ConfigureForWeapon(_rightHandWeapon.transform, normRight, enhanceLevel);
                }
                else
                {
                    _rightBladeAura.SetEnhanceLevel(enhanceLevel);
                }
            }
            _lastAppliedRightEnhanceLevel = !string.IsNullOrEmpty(normRight)
                ? Mathf.Clamp(enhanceLevel, 0, WeaponBladeAuraController.MaxGlowEnhanceLevel)
                : 0;

            if (_activeLeftModelPath != normLeft || _activeLeftIsShield != isOffhandShield)
            {
                DetachAndDestroy(_leftHandWeaponOrShield);
                _leftHandWeaponOrShield = null;
                _leftMount = default;
                _leftTrail = null;
                _leftBladeAura = null;
                _leftBladeFlame = null;
                _leftBowstring = null;
                _activeLeftModelPath = normLeft;
                _activeLeftIsShield = isOffhandShield;
                if (!string.IsNullOrEmpty(normLeft))
                {
                    if (sliced) { yield return null; var pf = PrefetchModelAsync(normLeft, keep); while (pf.MoveNext()) yield return pf.Current; }
                    _leftHandWeaponOrShield = InstantiateOnHandBone(normLeft, isLeftHand: true, isShield: isOffhandShield, deferMaterials: sliced);
                    if (_leftHandWeaponOrShield != null)
                    {
                        string leftItemId = _lastDualWield ? _loadoutWeaponId : _loadoutOffhandId;
                        var leftDef = _loadoutUnit != null && !string.IsNullOrEmpty(leftItemId)
                            ? ItemCatalog.Get(leftItemId)
                            : null;
                        _leftMount = CaptureWeaponMountSnapshot(
                            _leftHandWeaponOrShield,
                            normLeft,
                            isLeftHand: true,
                            isShield: isOffhandShield,
                            itemIsTwoHanded: leftDef != null ? (bool?)EquipmentManager.IsTwoHandedItem(leftDef) : null,
                            isAttachToBothSides: leftDef != null && leftDef.AttachToBothSides);
                        if (_weaponsHolstered)
                            ApplyMountState(_leftHandWeaponOrShield, _leftMount, holstered: true);
                    }
                    if (sliced && _leftHandWeaponOrShield != null) { yield return null; PreserveOrUpgradeWeaponMaterials(_leftHandWeaponOrShield, normLeft); }
                    if (sliced) yield return null;
                    if (_leftHandWeaponOrShield != null && !isOffhandShield)
                    {
                        if (WeaponEnergyBowstringVfx.IsBowWeaponPath(normLeft))
                        {
                            _leftBowstring = _leftHandWeaponOrShield.AddComponent<WeaponEnergyBowstringVfx>();
                            _leftBowstring.ConfigureForBow(_leftHandWeaponOrShield.transform, normLeft);
                        }
                        _leftTrail = _leftHandWeaponOrShield.AddComponent<WeaponSwingTrailController>();
                        _leftTrail.ConfigureForWeapon(_leftHandWeaponOrShield.transform, normLeft);
                        if (sliced) yield return null;
                        _leftBladeAura = _leftHandWeaponOrShield.AddComponent<WeaponBladeAuraController>();
                        _leftBladeAura.ConfigureForWeapon(_leftHandWeaponOrShield.transform, normLeft, resolvedLeftEnhance);
                    }
                }
            }
            else if (!isOffhandShield && _leftHandWeaponOrShield != null)
            {
                if (_leftBladeAura == null)
                {
                    _leftBladeAura = _leftHandWeaponOrShield.GetComponent<WeaponBladeAuraController>()
                        ?? _leftHandWeaponOrShield.AddComponent<WeaponBladeAuraController>();
                    _leftBladeAura.ConfigureForWeapon(_leftHandWeaponOrShield.transform, normLeft, resolvedLeftEnhance);
                }
                else
                {
                    _leftBladeAura.SetEnhanceLevel(resolvedLeftEnhance);
                }
            }
            else if (isOffhandShield)
            {
                RepositionEquippedShieldForGloveOffset();
            }
            _lastAppliedLeftEnhanceLevel = (!isOffhandShield && !string.IsNullOrEmpty(normLeft))
                ? Mathf.Clamp(resolvedLeftEnhance, 0, WeaponBladeAuraController.MaxGlowEnhanceLevel)
                : 0;

            if (sliced) yield return null;
            aw.Restart();
            // Sincroniza automaticamente a biomecânica de movimento (combo 3-hits, pulo, agachar, bloqueio,
            // locomoção 8-direções e sacar/guardar) com a categoria exata da arma 3D equipada na mão!
            var heroAnim = GetComponent<HeroAnimationController>();
            if (heroAnim != null)
            {
                bool hasShield = !string.IsNullOrEmpty(_activeLeftModelPath) && _activeLeftIsShield;
                string motionWeaponPath = !string.IsNullOrEmpty(_activeRightModelPath)
                    ? _activeRightModelPath
                    : (!hasShield ? _activeLeftModelPath : null);
                var style = WeaponMotionStyleCatalog.ResolveStyleForWeapon(motionWeaponPath, hasShield);
                string primaryEqId = _loadoutUnit != null
                    ? (!string.IsNullOrEmpty(_loadoutUnit.EquippedWeaponId) ? _loadoutUnit.EquippedWeaponId : _loadoutUnit.EquippedShieldOrOffhandId)
                    : null;
                var equippedDef = !string.IsNullOrEmpty(primaryEqId)
                    ? PlanetDiscover.Core.Items.ItemCatalog.Get(primaryEqId) : null;
                bool hasOffhandWeapon = !string.IsNullOrEmpty(_activeLeftModelPath) && !_activeLeftIsShield;
                heroAnim.SetEquippedWeaponModelPath(motionWeaponPath, equippedDef?.Id, equippedDef?.Name, hasOffhandWeapon);
                heroAnim.ApplyWeaponMotionStyle(style, refreshCurrentClip: true);
            }
            AM("style");
            LastAttachTimings = at.ToString().Trim();
        }

        /// <summary>Tempos (ms) das etapas do último AttachWeapons — diagnóstico (r.inst/r.trail/r.aura/style).</summary>
        public static string LastAttachTimings { get; private set; } = "";

        public static string LastInstantiateTimings { get; private set; } = "";

        private GameObject InstantiateOnHandBone(string resourcePath, bool isLeftHand, bool isShield, bool deferMaterials = false)
        {
            var iw = System.Diagnostics.Stopwatch.StartNew(); var it = new System.Text.StringBuilder();
            void IM(string k) { it.Append(k).Append('=').Append(iw.Elapsed.TotalMilliseconds.ToString("0.0")).Append(' '); iw.Restart(); }
            try { return InstantiateOnHandBoneCore(resourcePath, isLeftHand, isShield, deferMaterials, IM); }
            finally { LastInstantiateTimings = it.ToString().Trim(); }
        }

        private GameObject InstantiateOnHandBoneCore(string resourcePath, bool isLeftHand, bool isShield, bool deferMaterials, Action<string> IM)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            IM("load");
            if (prefab == null) return null;

            bool isBow = !isShield && WeaponEnergyBowstringVfx.IsBowWeaponPath(resourcePath);

            // - Escudos são afivelados no antebraço esquerdo (mixamorig:LeftForeArm) para não girarem com o pulso durante golpes Slash!
            // - Arcos são empunhados na mão esquerda (mixamorig:LeftHand) combinando com o pack Longbow/Shooting Arrow enquanto a direita puxa a corda de energia!
            Transform bone = isShield
                ? (FindForearmBone(isLeftHand: true) ?? FindHandBone(isLeftHand: true))
                : (isBow ? (FindHandBone(isLeftHand: true) ?? FindHandBone(isLeftHand: false)) : FindHandBone(isLeftHand));
            if (bone == null) bone = transform;

            IM("bone");
            var inst = Instantiate(prefab, bone, false);
            inst.name = isBow
                ? "EquippedBow_L"
                : (isLeftHand ? (isShield ? "EquippedShield_L" : "EquippedWeapon_L") : "EquippedWeapon_R");
            IM("inst");

            // Desativa e remove imediatamente qualquer componente físico/Animator que possa interferir no raycast/física
            // (em PlayMode, Destroy só efetiva no fim do frame — desabilitar antes elimina glitches de física no mesmo frame)
            var anims = inst.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < anims.Length; i++)
            {
                if (anims[i] == null) continue;
                anims[i].enabled = false;
                SafeDestroy(anims[i]);
            }
            var joints = inst.GetComponentsInChildren<Joint>(true);
            for (int i = 0; i < joints.Length; i++) SafeDestroy(joints[i]);
            var rbs = inst.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rbs.Length; i++)
            {
                if (rbs[i] == null) continue;
                rbs[i].isKinematic = true;
                rbs[i].detectCollisions = false;
                SafeDestroy(rbs[i]);
            }
            var cols = inst.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null) continue;
                cols[i].enabled = false;
                SafeDestroy(cols[i]);
            }
            IM("cols");

            // Compensa a escala do osso pai (ex: Armature Mixamo com scale 0.01) para manter 1.0m = 1.0m real!
            Vector3 parentLossy = bone.lossyScale;
            float invX = Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / parentLossy.x : 1f;
            float invY = Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / parentLossy.y : 1f;
            float invZ = Mathf.Abs(parentLossy.z) > 0.0001f ? 1f / parentLossy.z : 1f;
            // Mantém escala relativa ao root do personagem (se o personagem inteiro foi escalado no mundo)
            float rootScale = Mathf.Max(0.1f, transform.lossyScale.y);
            Vector3 targetScale = new Vector3(invX * rootScale, invY * rootScale, invZ * rootScale);

            // Offset & rotação calibrados sobre os eixos reais Mixamo em Unity (v2 Heroes + Rig Humanoid):
            // - Todos os 40 FBXs têm pivô (0,0,0) na empunhadura e +Y local = direção do cabo até a ponta da lâmina / topo do escudo / boca do cano.
            // - Em mixamorig:RightHand (Unity LH): +Y = ao longo dos dedos, +Z = para dentro da palma, -X = polegar/frente natural!
            //   (Em mixamorig:LeftHand: +X = polegar/frente natural.)
            //   Euler(0, 0, +78°) na mão direita (e -78° na esquerda) projeta +Y da lâmina saindo pelo lado do polegar,
            //   apontando naturalmente para frente (zero espada atravessada lateralmente para fora!).
            // - Em mixamorig:LeftForeArm: +Y = ao longo do antebraço, -Z = face externa do antebraço, +X = frente.
            bool isFemaleFrame = IsFemaleProtagonistFrame();
            bool isGlove = resourcePath.IndexOf("luva", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isPistol = !isShield && resourcePath.IndexOf("pistola", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isTwinOrbs = !isShield && resourcePath.IndexOf("gemeos", StringComparison.OrdinalIgnoreCase) >= 0;
            // Gêmeos (esfera armilar ~40cm): antes era empunhada como cajado e a mão ficava DENTRO da esfera -> flutua como o orbe.
            bool isFloatingOrb = !isShield && (isTwinOrbs || resourcePath.IndexOf("orbe_safira", StringComparison.OrdinalIgnoreCase) >= 0);
            bool isFloatingGrimoire = !isShield && resourcePath.IndexOf("grimorio", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isShield)
            {
                ShieldMountCalibration cal = ResolveShieldMountCalibration(resourcePath, isFemaleFrame);
                float shieldScale = cal.Scale;
                inst.transform.localScale = targetScale * shieldScale;

                // Para os 12 escudos oficiais, usa a profundidade exata da parede interna traseira (por dentro das alças 3D,
                // medida por raycast no Blender) para que as alças abracem o antebraço sem flutuar.
                // Para qualquer futuro escudo não catalogado, transforma Mesh.bounds para o espaço local de 'inst' (imune a eixos Z-up!).
                float backWallDepth = cal.UsesMeasuredBackWall
                    ? cal.BackWallDepthMeters
                    : ComputeInstLocalShieldHalfDepth(inst);

                _activeShieldBackWallDepth = backWallDepth;
                _activeShieldScale = shieldScale;
                _activeShieldForearmYOffset = cal.ForearmYOffsetMeters;
                _activeShieldClearance = cal.ClearanceMeters;

                ApplyEquippedShieldLocalPosition(inst.transform, bone);
                // Inclinação anatômica de +7° em X no espaço do osso acompanha o afilamento natural cotovelo→punho:
                // afasta a borda traseira do bíceps/cotovelo flexionado na corrida mantendo a borda frontal rente ao punho!
                inst.transform.localRotation = Quaternion.Euler(7f, 0f, 0f) * Quaternion.Euler(cal.LocalEulerDegrees);
            }
            else if (isBow)
            {
                // Empunhadura vertical de arquearia na mão esquerda:
                // +Y do arco (haste superior) aponta para cima ao longo do polegar (+X de LeftHand),
                // curva frontal (-X Unity do arco) aponta para frente ao longo dos dedos (+Y) e corda de energia fica voltada para o arqueiro!
                float bowScale = isFemaleFrame ? 0.84f : 0.92f;
                inst.transform.localScale = targetScale * bowScale;
                inst.transform.localPosition = new Vector3(
                    0.010f * invX * rootScale,
                    0.048f * invY * rootScale,
                    0.026f * invZ * rootScale);
                inst.transform.localRotation = Quaternion.Euler(0f, 0f, -82f);
                WeaponGripCalibration.ApplyGripCenter(inst.transform, resourcePath);
            }
            else if (isFloatingOrb || isFloatingGrimoire)
            {
                // Relíquias arcanas 1M (Orbe Flutuante Safira & Grimório da Singularidade):
                // flutuam suavemente logo acima da palma aberta com levitação e pulso arcano!
                float relicScale = isFemaleFrame ? 0.86f : 0.94f;
                inst.transform.localScale = targetScale * relicScale;
                Vector3 baseLocalPos = new Vector3(
                    (isLeftHand ? 0.035f : -0.035f) * invX * rootScale,
                    (isTwinOrbs ? 0.215f : 0.155f) * invY * rootScale,
                    0.075f * invZ * rootScale);
                inst.transform.localPosition = baseLocalPos;
                inst.transform.localRotation = Quaternion.Euler(14f, isFloatingGrimoire ? (isLeftHand ? -24f : 24f) : 0f, isLeftHand ? -16f : 16f);
                WeaponGripCalibration.ApplyGripCenter(inst.transform, resourcePath);
                baseLocalPos = inst.transform.localPosition;
                var hover = inst.AddComponent<WeaponRelicHoverAnimator>();
                hover.Configure(baseLocalPos, bobAmplitude: 0.028f * invY * rootScale, spinDegPerSec: isFloatingOrb ? 38f : 12f, spinAroundY: isFloatingOrb);
            }
            else if (isGlove)
            {
                // Manopla lendária (42cm, pulso em z=+0.06 do FBX, garras na ponta estreita): estava invertida (punho do lado
                // dos dedos) e ao lado da mão. Euler Z 180 leva o punho da peça ao punho da mão, cano sobre o antebraço e
                // garras sobre os nós dos dedos; escala ajustada ao antebraço M/F (auditoria de grip).
                float gloveScale = isFemaleFrame ? 0.80f : 0.90f;
                Vector3 gs = targetScale * gloveScale;
                inst.transform.localScale = isLeftHand ? new Vector3(-Mathf.Abs(gs.x), gs.y, gs.z) : gs;
                inst.transform.localPosition = new Vector3(0f, 0.05f * invY * rootScale, 0f);
                inst.transform.localRotation = Quaternion.Euler(0f, isLeftHand ? 180f : 0f, 0f) * Quaternion.Euler(0f, 0f, 180f);
            }
            else if (isPistol)
            {
                // Pistolas alienígenas (1M ou Gêmeas): coronha atravessando o punho fechado e cano (+Y) ao longo dos dedos
                // (Euler 0): no idle aponta para o chão junto à coxa e no disparo (mão na altura do rosto) aponta para o alvo.
                // O antigo +78° (cano saindo pelo polegar, como espada) cravava o corpo da pistola na coxa/quadril.
                float pistolScale = isFemaleFrame ? 0.88f : 0.96f;
                Vector3 s = targetScale * pistolScale;
                if (isLeftHand) s.x = -Mathf.Abs(s.x);
                inst.transform.localScale = s;
                // Calibração anatômica verificada no Blender com FBX real (w1r_t1_pistola_pulso) + 30 ossos de dedos:
                // encaixa o cabo/coronha no centro da palma fechada (médio/anelar/mindinho abraçando o cabo, indicador no gatilho, polegar lateral).
                float px = isFemaleFrame ? 0.078f : 0.095f;
                float py = isFemaleFrame ? 0.098f : 0.118f;
                float pz = isFemaleFrame ? 0.020f : 0.022f;
                inst.transform.localPosition = new Vector3(
                    (isLeftHand ? px : -px) * invX * rootScale,
                    py * invY * rootScale,
                    pz * invZ * rootScale);
                // v107: cano (+Y) ao longo dos dedos, mas com a coronha descendo pelo mindinho e o ferrolho do lado do polegar.
                // Identidade deixava a coronha virada para o polegar = pistola de cabeça para baixo na mão (auditoria Blender).
                inst.transform.localRotation = WeaponHandOrientationRules.ResolveHandRotation(isFirearm: true, isLeftHand);
            }
            else
            {
                // Empunhadura anatômica cravada no sulco médio da palma (Y=0.076m entre punho e nós dos dedos, Z=0.026m):
                // lâmina sai limpa pelo lado do polegar com os 5 dedos fechados abraçando o cabo (zero arma no pulso!).
                bool isDagger = WeaponMotionStyleCatalog.IsDaggerModelOrItemPath(resourcePath);
                float weaponScale = isDagger
                    ? (isFemaleFrame ? 0.64f : 0.70f)
                    : (isFemaleFrame ? 0.76f : 0.84f);
                inst.transform.localScale = targetScale * weaponScale;
                inst.transform.localPosition = new Vector3(
                    (isLeftHand ? 0.006f : -0.006f) * invX * rootScale,
                    0.076f * invY * rootScale,
                    0.026f * invZ * rootScale);
                // Rifles/canhões: cano ao longo dos dedos (como a pistola) para mirar no disparo e descansar apontado ao chão;
                // lâminas/adagas/cajados/2 mãos: lâmina saindo pelo polegar (+78°).
                inst.transform.localRotation = WeaponHandOrientationRules.ResolveHandRotation(IsLongGunPath(resourcePath), isLeftHand);
                WeaponGripCalibration.ApplyGripCenter(inst.transform, resourcePath);
            }

            IM("pose");
            if (deferMaterials) return inst; // o chamador fatiado aplica no frame seguinte
            PreserveOrUpgradeWeaponMaterials(inst, resourcePath);
            IM("mats");
            return inst;
        }

        /// <summary>
        /// Calibração anatômica AAA de acoplamento de escudo no osso mixamorig:LeftForeArm:
        /// - Em LeftForeArm (Unity LH): +Y = cotovelo→punho, +X = polegar (para cima em guarda/bloqueio/corrida), -Z = dorso externo do antebraço.
        /// - BackWallDepthMeters representa a parede traseira SÓLIDA do escudo (por dentro das alças 3D, medida via raycast no Blender),
        ///   evitando que alças ocas (+8..19 cm) empurrem o escudo flutuando para longe do braço.
        /// - LocalEulerDegrees gira o topo (+Y) do escudo para a diagonal anatômica das alças (+X/-Y, -118° Z ou +118° Z com Y=180°),
        ///   mantendo o escudo em pé e legível tanto na corrida quanto em Idle, guarda e bloqueio.
        /// </summary>
        public readonly struct ShieldMountCalibration
        {
            public readonly float Scale;
            public readonly float BackWallDepthMeters;
            public readonly float ForearmYOffsetMeters;
            public readonly float ClearanceMeters;
            public readonly Vector3 LocalEulerDegrees;
            public readonly bool UsesMeasuredBackWall;

            public ShieldMountCalibration(
                float scale,
                float backWallDepthMeters,
                float forearmYOffsetMeters,
                float clearanceMeters,
                Vector3 localEulerDegrees,
                bool usesMeasuredBackWall)
            {
                Scale = scale;
                BackWallDepthMeters = backWallDepthMeters;
                ForearmYOffsetMeters = forearmYOffsetMeters;
                ClearanceMeters = clearanceMeters;
                LocalEulerDegrees = localEulerDegrees;
                UsesMeasuredBackWall = usesMeasuredBackWall;
            }
        }

        /// <summary>
        /// Resolve a calibração anatômica exata para qualquer um dos 12 escudos 3D oficiais (ou fallback seguro para futuros FBXs).
        /// </summary>
        public static ShieldMountCalibration ResolveShieldMountCalibration(string resourcePath, bool isFemaleFrame)
        {
            string key = ExtractWeaponBaseName(NormalizeModelPath(resourcePath));
            if (string.IsNullOrEmpty(key)) key = (resourcePath ?? string.Empty).Trim();
            string low = key.ToLowerInvariant();

            const float defaultClearance = 0.015f;
            Vector3 standardFrontNegZ = new Vector3(0f, -4f, -112f);
            // eq_t4_escudo_lendario tem face ornamentada em +Z: Ry(180°) espelha X, então Rz(+112°) aponta +Y para a mesma direção +X/-Y!
            Vector3 kiteFrontPosZ = new Vector3(0f, 180f, 112f);

            switch (low)
            {
                case "esc_t1_broquel_titanio":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.70f : 0.80f, 0.015f, 0f, defaultClearance, standardFrontNegZ, true);
                case "esc_t1_escotilha_blindada":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.65f : 0.74f, 0.032f, 0f, defaultClearance, standardFrontNegZ, true);
                case "esc_t2_casco_tartaruga_viva":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.68f : 0.78f, 0.018f, 0f, defaultClearance, standardFrontNegZ, true);
                case "esc_t2_escudo_safira":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.68f : 0.78f, 0.034f, 0f, defaultClearance, standardFrontNegZ, true);
                case "esc_t3_egide_obsidiana":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.66f : 0.76f, 0.038f, 0f, defaultClearance, standardFrontNegZ, true);
                case "esc_t3_olho_observador":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.65f : 0.74f, 0.012f, 0f, defaultClearance, standardFrontNegZ, true);
                case "esc_t4_sarcofago_farao":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.63f : 0.72f, 0.068f, 0.006f, defaultClearance, standardFrontNegZ, true);
                case "eq_t4_escudo_lendario":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.68f : 0.78f, 0.054f, 0.004f, defaultClearance, kiteFrontPosZ, true);
                case "eq_ultra_escudo_nacar":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.66f : 0.76f, 0.045f, 0f, defaultClearance, standardFrontNegZ, true);
                case "esc_t5_baluarte_cranio_abissal":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.62f : 0.70f, 0.096f, 0.005f, defaultClearance, standardFrontNegZ, true);
                case "esc_t6_baluarte_eterno":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.65f : 0.74f, 0.012f, 0.004f, defaultClearance, standardFrontNegZ, true);
                case "eq_escudo_do_destino":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.68f : 0.78f, 0.036f, 0f, defaultClearance, standardFrontNegZ, true);
                case "eq_shield_aegis":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.66f : 0.76f, 0.022f, 0f, defaultClearance, standardFrontNegZ, true);
                case "esc_2m_t5_monolito_runico":
                    return new ShieldMountCalibration(isFemaleFrame ? 0.76f : 0.86f, 0.128f, 0.018f, defaultClearance, standardFrontNegZ, true);
            }

            bool isTwoHanded = low.IndexOf("esc_2m_", StringComparison.Ordinal) >= 0
                || low.IndexOf("monolito_runico", StringComparison.Ordinal) >= 0;
            bool isFrontPosZ = low.IndexOf("eq_t4_escudo", StringComparison.Ordinal) >= 0;
            return new ShieldMountCalibration(
                scale: isTwoHanded ? (isFemaleFrame ? 0.76f : 0.86f) : (isFemaleFrame ? 0.66f : 0.76f),
                backWallDepthMeters: 0.036f,
                forearmYOffsetMeters: isTwoHanded ? 0.018f : 0f,
                clearanceMeters: defaultClearance,
                localEulerDegrees: isFrontPosZ ? kiteFrontPosZ : standardFrontNegZ,
                usesMeasuredBackWall: false);
        }

        /// <summary>
        /// Fallback seguro de meia-espessura no espaço local de 'inst' (transformando bounds filhos pela cadeia local TRS):
        /// jamais confunde altura com espessura mesmo em FBXs exportados Z-up com rotação -90° X no nó filho!
        /// </summary>
        private static float ComputeInstLocalShieldHalfDepth(GameObject inst)
        {
            if (inst == null) return 0.036f;
            var shieldMfs = inst.GetComponentsInChildren<MeshFilter>(true);
            float minZ = float.MaxValue;
            float maxZ = float.MinValue;
            bool foundAny = false;

            for (int i = 0; i < shieldMfs.Length; i++)
            {
                var mf = shieldMfs[i];
                if (mf == null || mf.sharedMesh == null) continue;

                Matrix4x4 toInst = Matrix4x4.identity;
                Transform cur = mf.transform;
                while (cur != null && cur != inst.transform)
                {
                    toInst = Matrix4x4.TRS(cur.localPosition, cur.localRotation, cur.localScale) * toInst;
                    cur = cur.parent;
                }

                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 pt = toInst.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                    if (pt.z < minZ) minZ = pt.z;
                    if (pt.z > maxZ) maxZ = pt.z;
                    foundAny = true;
                }
            }

            if (!foundAny) return 0.036f;
            float halfDepth = Mathf.Max(0f, (maxZ - minZ) * 0.5f);
            // Escudos com alças traseiras têm profundidade útil da parede traseira em ~35% da meia-profundidade total
            return Mathf.Clamp(halfDepth * 0.35f, 0.015f, 0.095f);
        }

        /// <summary>
        /// Detecta o corpo 3D real instanciado (ex: AvatarBody_M01..M07, AvatarBody_F01..F07, Hero_Male/Female) antes de cair em _activeProfileId.
        /// Impede que um Avatar Customizado M01/F01 usando classe pesada (ex: Vanguarda) herde o raio de manopla de Class_04_Vanguarda.fbx!
        /// </summary>
        private string ResolveForearmRigId()
        {
            if (gameObject != null)
            {
                var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null) continue;
                    string detected = TryExtractAvatarOrHeroRigId(smr.name)
                        ?? (smr.sharedMesh != null ? TryExtractAvatarOrHeroRigId(smr.sharedMesh.name) : null);
                    if (!string.IsNullOrEmpty(detected))
                        return detected;
                }

                string fromGo = TryExtractAvatarOrHeroRigId(gameObject.name);
                if (!string.IsNullOrEmpty(fromGo))
                    return fromGo;
            }
            return _activeProfileId;
        }

        private static string TryExtractAvatarOrHeroRigId(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return null;
            int idx = rawName.IndexOf("AvatarBody_", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0 && idx + 14 <= rawName.Length)
            {
                string code = rawName.Substring(idx + 11, 3).ToLowerInvariant(); // ex: "m01", "f04"
                if ((code[0] == 'm' || code[0] == 'f') && char.IsDigit(code[1]) && char.IsDigit(code[2]))
                    return "avatar_" + code;
            }
            idx = rawName.IndexOf("Avatar_", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0 && idx + 10 <= rawName.Length)
            {
                string code = rawName.Substring(idx + 7, 3).ToLowerInvariant();
                if ((code[0] == 'm' || code[0] == 'f') && char.IsDigit(code[1]) && char.IsDigit(code[2]))
                    return "avatar_" + code;
            }
            if (rawName.IndexOf("Hero_Female", StringComparison.OrdinalIgnoreCase) >= 0) return "hero_female";
            if (rawName.IndexOf("Hero_Male", StringComparison.OrdinalIgnoreCase) >= 0) return "hero_male";
            return null;
        }

        /// <summary>
        /// Retorna o centro lateral (X local), o ponto de apoio médio-distal ao longo do antebraço (Y local)
        /// e a distância dorsal real (-Z local, valor positivo em metros, percentil p02 medido diretamente no Blender)
        /// da malha do antebraço esquerdo em relação a mixamorig:LeftForeArm para cada um dos 48 rigs do jogo.
        /// </summary>
        public static void ResolveLeftForearmMetrics(string rigOrProfileId, bool isFemaleFrame, out float centerX, out float forearmAttachY, out float outerNegZ)
        {
            centerX = isFemaleFrame ? -0.002f : -0.022f;
            forearmAttachY = isFemaleFrame ? 0.148f : 0.160f;
            outerNegZ = isFemaleFrame ? 0.038f : 0.048f;
            if (string.IsNullOrEmpty(rigOrProfileId)) return;

            string low = rigOrProfileId.Trim().ToLowerInvariant();
            if (low.Length == 3 && (low[0] == 'm' || low[0] == 'f') && char.IsDigit(low[1]) && char.IsDigit(low[2]))
                low = "avatar_" + low;

            switch (low)
            {
                // 7 Avatars Masculinos Customizados (medidos diretamente em Blender, boneLen = 0.259m)
                case "avatar_m01": centerX = -0.024f; forearmAttachY = 0.160f; outerNegZ = 0.049f; return;
                case "avatar_m02": centerX = -0.015f; forearmAttachY = 0.160f; outerNegZ = 0.029f; return;
                case "avatar_m03": centerX = -0.026f; forearmAttachY = 0.160f; outerNegZ = 0.052f; return;
                case "avatar_m04": centerX = -0.022f; forearmAttachY = 0.160f; outerNegZ = 0.045f; return;
                case "avatar_m05": centerX = -0.015f; forearmAttachY = 0.160f; outerNegZ = 0.029f; return;
                case "avatar_m06": centerX = -0.030f; forearmAttachY = 0.160f; outerNegZ = 0.026f; return;
                case "avatar_m07": centerX = 0.001f;  forearmAttachY = 0.160f; outerNegZ = 0.025f; return;

                // 7 Avatars Femininos Customizados (medidos diretamente em Blender, boneLen = 0.240m)
                case "avatar_f01": centerX = -0.007f; forearmAttachY = 0.148f; outerNegZ = 0.041f; return;
                case "avatar_f02": centerX = 0.003f;  forearmAttachY = 0.148f; outerNegZ = 0.024f; return;
                case "avatar_f03": centerX = -0.020f; forearmAttachY = 0.148f; outerNegZ = 0.045f; return;
                case "avatar_f04": centerX = 0.004f;  forearmAttachY = 0.148f; outerNegZ = 0.026f; return;
                case "avatar_f05": centerX = 0.001f;  forearmAttachY = 0.148f; outerNegZ = 0.033f; return;
                case "avatar_f06": centerX = -0.002f; forearmAttachY = 0.148f; outerNegZ = 0.031f; return;
                case "avatar_f07": centerX = 0.007f;  forearmAttachY = 0.148f; outerNegZ = 0.042f; return;

                // Protagonistas Canônicos (Kael boneLen=0.292m, Aelira boneLen=0.202m)
                case "hero_prince_anu": case "hero_male": case "kael": case "ally_kael_anu":
                    centerX = -0.019f; forearmAttachY = 0.170f; outerNegZ = 0.053f; return;
                case "hero_princess_anu": case "hero_female": case "aelira": case "ally_aelira_anu":
                    centerX = 0.001f;  forearmAttachY = 0.128f; outerNegZ = 0.048f; return;

                // 22 Classes Arcanas (p02 dorsal -Z exato medido em Blender)
                case "sucateiro":          centerX = 0.005f;  forearmAttachY = 0.148f; outerNegZ = 0.047f; return;
                case "bio_alquimista":     centerX = -0.008f; forearmAttachY = 0.146f; outerNegZ = 0.070f; return;
                case "luminar":            centerX = 0.036f;  forearmAttachY = 0.144f; outerNegZ = 0.037f; return;
                case "terraformador":      centerX = -0.025f; forearmAttachY = 0.150f; outerNegZ = 0.085f; return;
                case "vanguarda":          centerX = -0.031f; forearmAttachY = 0.150f; outerNegZ = 0.129f; return;
                case "emissario":          centerX = 0.004f;  forearmAttachY = 0.148f; outerNegZ = 0.076f; return;
                case "sintetizador":       centerX = -0.012f; forearmAttachY = 0.148f; outerNegZ = 0.075f; return;
                case "lancador_orbital":   centerX = 0.001f;  forearmAttachY = 0.146f; outerNegZ = 0.070f; return;
                case "cibermonge": case "party_cibermonge":
                    centerX = -0.042f; forearmAttachY = 0.166f; outerNegZ = 0.075f; return;
                case "psionico":           centerX = -0.028f; forearmAttachY = 0.148f; outerNegZ = 0.053f; return;
                case "cronomante_estelar": centerX = -0.011f; forearmAttachY = 0.148f; outerNegZ = 0.113f; return;
                case "ronin_cristal":      centerX = -0.012f; forearmAttachY = 0.150f; outerNegZ = 0.074f; return;
                case "saqueador":          centerX = 0.028f;  forearmAttachY = 0.148f; outerNegZ = 0.047f; return;
                case "cavaleiro_vazio":    centerX = 0.003f;  forearmAttachY = 0.148f; outerNegZ = 0.128f; return;
                case "oraculo_quantico":   centerX = -0.017f; forearmAttachY = 0.148f; outerNegZ = 0.037f; return;
                case "arcanista_plasma":   centerX = -0.045f; forearmAttachY = 0.152f; outerNegZ = 0.097f; return;
                case "atirador_fotons":    centerX = 0.002f;  forearmAttachY = 0.152f; outerNegZ = 0.062f; return;
                case "tecela_neon":        centerX = -0.042f; forearmAttachY = 0.150f; outerNegZ = 0.067f; return;
                case "espectro_fase":      centerX = -0.004f; forearmAttachY = 0.150f; outerNegZ = 0.081f; return;
                case "invocador_cosmico":  centerX = 0.009f;  forearmAttachY = 0.152f; outerNegZ = 0.024f; return;
                case "holografico":        centerX = -0.008f; forearmAttachY = 0.154f; outerNegZ = 0.050f; return;
                case "nucleo_primordial":  centerX = -0.032f; forearmAttachY = 0.148f; outerNegZ = 0.035f; return;

                // 10 Heróis Lendários (p02 dorsal -Z exato medido em Blender)
                case "paladina_solar": case "angelica_solis": case "party_angelica":
                case "aurelia": case "aurelia_solis": case "party_aurelia": case "party_aurelia_solis":
                    centerX = -0.028f; forearmAttachY = 0.158f; outerNegZ = 0.034f; return;
                case "valerius_korr": case "party_valerius": case "grao_arquiteto_lamina": case "grao_arconte_lamina":
                    centerX = -0.003f; forearmAttachY = 0.164f; outerNegZ = 0.116f; return;
                case "engenheiro_balistico": case "dante_ferros": case "party_dante":
                    centerX = -0.022f; forearmAttachY = 0.160f; outerNegZ = 0.064f; return;
                case "inquisidor_psionico": case "lucien_vey": case "party_lucien":
                    centerX = -0.001f; forearmAttachY = 0.162f; outerNegZ = 0.083f; return;
                case "hibrida_draconica": case "nyra_astria": case "party_nyra":
                    centerX = -0.010f; forearmAttachY = 0.148f; outerNegZ = 0.039f; return;
                case "quebradora_sistemas": case "rhea_voss": case "party_rhea":
                    centerX = -0.010f; forearmAttachY = 0.166f; outerNegZ = 0.046f; return;
                case "mercenario_dimensional": case "kieran_ashvale": case "party_kieran":
                    centerX = -0.024f; forearmAttachY = 0.158f; outerNegZ = 0.063f; return;
                case "gemea_celeste": case "selene_vaelor":
                    centerX = -0.008f; forearmAttachY = 0.150f; outerNegZ = 0.035f; return;
                case "gemeo_abissal": case "noxian_vaelor": case "gemeos_anomalia":
                    centerX = -0.015f; forearmAttachY = 0.158f; outerNegZ = 0.069f; return;
                case "corsario_estelar": case "darian_locke": case "party_darian":
                    centerX = -0.034f; forearmAttachY = 0.158f; outerNegZ = 0.057f; return;
            }

            if (low.StartsWith("avatar_f", StringComparison.Ordinal))
            {
                centerX = -0.002f; forearmAttachY = 0.148f; outerNegZ = 0.038f;
            }
            else if (low.StartsWith("avatar_m", StringComparison.Ordinal))
            {
                centerX = -0.022f; forearmAttachY = 0.160f; outerNegZ = 0.048f;
            }
        }

        private static readonly Dictionary<string, Material> SharedUpgradedWeaponMaterialCache =
            new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public static void PreserveOrUpgradeWeaponMaterials(GameObject inst, string resourcePath)
        {
            if (inst == null) return;

            string weaponKey = ExtractWeaponBaseName(resourcePath);
            Texture2D albedoTex = null;
            Texture2D normalTex = null;
            Texture2D metallicTex = null;
            Texture2D emissiveTex = null;
            if (!string.IsNullOrEmpty(weaponKey))
            {
                albedoTex = Resources.Load<Texture2D>($"Textures/Weapons/{weaponKey}_albedo")
                    ?? Resources.Load<Texture2D>($"Textures/Weapons/{weaponKey}_texture_diffuse");
                normalTex = Resources.Load<Texture2D>($"Textures/Weapons/{weaponKey}_normal")
                    ?? Resources.Load<Texture2D>($"Textures/Weapons/{weaponKey}_texture_normal");
                metallicTex = Resources.Load<Texture2D>($"Textures/Weapons/{weaponKey}_metallic");
                emissiveTex = Resources.Load<Texture2D>($"Textures/Weapons/{weaponKey}_emissive");
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            bool needsFallbackUpgrade = false;
            int validEmbeddedCount = 0;

            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                ren.receiveShadows = true;

                var mats = ren.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    needsFallbackUpgrade = true;
                    continue;
                }

                bool replacedAnySlot = false;
                var newMats = new Material[mats.Length];

                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    newMats[i] = m;

                    bool brokenShader = m == null || m.shader == null
                        || m.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isUrp = !brokenShader
                        && m.shader.name.IndexOf("Universal Render Pipeline", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool hasBaseTex = !brokenShader && ((m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null)
                        || (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null));
                    bool hasEmissionMap = !brokenShader && m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap") != null;
                    bool hasBlankWhiteEmission = !brokenShader && !hasEmissionMap
                        && m.IsKeywordEnabled("_EMISSION")
                        && m.HasProperty("_EmissionColor")
                        && IsNearWhiteColor(m.GetColor("_EmissionColor"));

                    // When an extracted PBR texture exists (fixes FBXs whose embedded PNG/JPG had empty RelativeFilename
                    // and previously rendered flat unshaded white due to missing _BaseMap + white _EmissionColor!):
                    // Cacheado por weaponKey+slot para ZERO vazamento de Material em trocas repetidas de equipamento!
                    if (albedoTex != null && (!hasBaseTex || hasBlankWhiteEmission || brokenShader))
                    {
                        string cacheKey = $"{weaponKey}|PBR|{i}";
                        if (!SharedUpgradedWeaponMaterialCache.TryGetValue(cacheKey, out var matInst) || matInst == null)
                        {
                            matInst = (!brokenShader && isUrp)
                                ? new Material(m)
                                : (urpLit != null ? new Material(urpLit) : new Material(Shader.Find("Standard")));
                            matInst.name = $"{weaponKey}_PBR_{i}";
                            if (matInst.HasProperty("_BaseMap")) matInst.SetTexture("_BaseMap", albedoTex);
                            if (matInst.HasProperty("_MainTex")) matInst.SetTexture("_MainTex", albedoTex);
                            if (matInst.HasProperty("_BaseColor")) matInst.SetColor("_BaseColor", Color.white);
                            if (matInst.HasProperty("_Color")) matInst.SetColor("_Color", Color.white);
                            if (metallicTex != null && matInst.HasProperty("_MetallicGlossMap"))
                            {
                                matInst.SetTexture("_MetallicGlossMap", metallicTex);
                                matInst.EnableKeyword("_METALLICSPECGLOSSMAP");
                                if (matInst.HasProperty("_Metallic")) matInst.SetFloat("_Metallic", 1.0f);
                                if (matInst.HasProperty("_Smoothness")) matInst.SetFloat("_Smoothness", 0.90f);
                            }
                            else
                            {
                                if (matInst.HasProperty("_Metallic")) matInst.SetFloat("_Metallic", 0.56f);
                                if (matInst.HasProperty("_Smoothness")) matInst.SetFloat("_Smoothness", 0.62f);
                            }

                            if (normalTex != null && matInst.HasProperty("_BumpMap"))
                            {
                                matInst.SetTexture("_BumpMap", normalTex);
                                if (matInst.HasProperty("_BumpScale")) matInst.SetFloat("_BumpScale", 1.0f);
                                matInst.EnableKeyword("_NORMALMAP");
                            }

                            if (emissiveTex != null && matInst.HasProperty("_EmissionMap"))
                            {
                                matInst.SetTexture("_EmissionMap", emissiveTex);
                                if (matInst.HasProperty("_EmissionColor")) matInst.SetColor("_EmissionColor", new Color(0.95f, 0.95f, 0.95f, 1f));
                                matInst.EnableKeyword("_EMISSION");
                            }
                            else
                            {
                                if (matInst.HasProperty("_EmissionMap")) matInst.SetTexture("_EmissionMap", null);
                                if (matInst.HasProperty("_EmissionColor")) matInst.SetColor("_EmissionColor", Color.black);
                                matInst.DisableKeyword("_EMISSION");
                            }
                            SharedUpgradedWeaponMaterialCache[cacheKey] = matInst;
                        }

                        newMats[i] = matInst;
                        replacedAnySlot = true;
                        validEmbeddedCount++;
                        continue;
                    }

                    // Even without external albedo, kill accidental blank-white emission on untextured single-slot FBXs.
                    if (hasBlankWhiteEmission && !hasBaseTex && mats.Length == 1)
                    {
                        string cacheKey = $"{weaponKey}|FixedNoEmis|{m.name}";
                        if (!SharedUpgradedWeaponMaterialCache.TryGetValue(cacheKey, out var matInst) || matInst == null)
                        {
                            matInst = new Material(m);
                            matInst.name = $"{m.name}_FixedPBR";
                            if (matInst.HasProperty("_EmissionColor")) matInst.SetColor("_EmissionColor", Color.black);
                            matInst.DisableKeyword("_EMISSION");
                            SharedUpgradedWeaponMaterialCache[cacheKey] = matInst;
                        }
                        newMats[i] = matInst;
                        replacedAnySlot = true;
                        validEmbeddedCount++;
                        continue;
                    }

                    if (brokenShader)
                    {
                        needsFallbackUpgrade = true;
                        continue;
                    }

                    bool isNamedPbrSlot = !string.IsNullOrEmpty(m.name)
                        && !string.Equals(m.name, "No Name", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(m.name, "Default-Material", StringComparison.OrdinalIgnoreCase);

                    if (isUrp && (hasBaseTex || isNamedPbrSlot))
                        validEmbeddedCount++;
                    else
                        needsFallbackUpgrade = true;
                }

                if (replacedAnySlot)
                    ren.sharedMaterials = newMats;
            }

            if (needsFallbackUpgrade && validEmbeddedCount == 0)
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, resourcePath);
        }

        /// <summary>Armas de fogo longas (rifle/canhão/engenheiro) seguram o cano ao longo dos dedos.</summary>
        public static bool IsLongGunPath(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return false;
            return resourcePath.IndexOf("rifle", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("canhao", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("engenheiro", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ExtractWeaponBaseName(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return null;
            string p = resourcePath.Trim().Replace("\\", "/");
            int slash = p.LastIndexOf('/');
            if (slash >= 0) p = p.Substring(slash + 1);
            if (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                p = p.Substring(0, p.Length - 4);
            return p;
        }

        private static bool IsNearWhiteColor(Color c)
        {
            return c.r > 0.85f && c.g > 0.85f && c.b > 0.85f;
        }

        public bool IsFemaleProtagonistFrame()
        {
            if (!string.IsNullOrEmpty(_activeProfileId))
            {
                string id = _activeProfileId.Trim().ToLowerInvariant();
                if (id == "hero_female" || id == "hero_princess_anu" || id == "aelira" || id == "ally_aelira_anu"
                    || id.StartsWith("avatar_f", StringComparison.Ordinal)
                    || (id.Length == 3 && id[0] == 'f' && char.IsDigit(id[1])))
                    return true;
            }
            if (gameObject != null)
            {
                string n = gameObject.name;
                if (n.IndexOf("Female", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Princess", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Avatar_F", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;

                // Detecta corpo feminino dos 7 Avatars (AvatarBody_F01..F07) mesmo quando instanciado como StageHero3D / HeroPlayer
                var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length; i++)
                {
                    var smr = smrs[i];
                    if (smr == null) continue;
                    if (IsFemaleMeshOrObjectName(smr.name))
                        return true;
                    if (smr.sharedMesh != null && IsFemaleMeshOrObjectName(smr.sharedMesh.name))
                        return true;
                }
            }
            return false;
        }

        private static bool IsFemaleMeshOrObjectName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("AvatarBody_F", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Avatar_F", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Hero_Female", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private Transform FindForearmBone(bool isLeftHand)
        {
            string[] candidates = isLeftHand
                ? new[] { "mixamorig:LeftForeArm", "LeftForeArm", "ForeArm_L", "Bip01 L Forearm" }
                : new[] { "mixamorig:RightForeArm", "RightForeArm", "ForeArm_R", "Bip01 R Forearm" };

            for (int i = 0; i < candidates.Length; i++)
            {
                var t = FindRecursive(transform, candidates[i]);
                if (t != null) return t;
            }

            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                var hBone = anim.GetBoneTransform(isLeftHand ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                if (hBone != null) return hBone;
            }
            return null;
        }

        private Transform FindHandBone(bool isLeftHand)
        {
            string[] candidates = isLeftHand
                ? new[] { "mixamorig:LeftHand", "LeftHand", "Hand_L", "Bip01 L Hand", "mixamorig:LeftForeArm" }
                : new[] { "mixamorig:RightHand", "RightHand", "Hand_R", "Bip01 R Hand", "mixamorig:RightForeArm" };

            for (int i = 0; i < candidates.Length; i++)
            {
                var t = FindRecursive(transform, candidates[i]);
                if (t != null) return t;
            }

            // Fallback via Animator Humanoid (funciona em 100% dos 31 Avatars Humanoid!)
            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                var hBone = anim.GetBoneTransform(isLeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                if (hBone != null) return hBone;
            }
            return null;
        }

        private Transform FindHipsBone()
        {
            string[] candidates = { "mixamorig:Hips", "Hips", "Pelvis", "Bip01 Pelvis" };
            for (int i = 0; i < candidates.Length; i++)
            {
                var t = FindRecursive(transform, candidates[i]);
                if (t != null) return t;
            }
            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                var hBone = anim.GetBoneTransform(HumanBodyBones.Hips);
                if (hBone != null) return hBone;
            }
            return null;
        }

        private Transform FindChestBackBone()
        {
            string[] candidates = { "mixamorig:Spine2", "Spine2", "UpperChest", "mixamorig:Spine1", "Spine1", "Chest" };
            for (int i = 0; i < candidates.Length; i++)
            {
                var t = FindRecursive(transform, candidates[i]);
                if (t != null) return t;
            }
            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                var hBone = anim.GetBoneTransform(HumanBodyBones.UpperChest)
                    ?? anim.GetBoneTransform(HumanBodyBones.Chest)
                    ?? anim.GetBoneTransform(HumanBodyBones.Spine);
                if (hBone != null) return hBone;
            }
            return null;
        }

        private Transform FindLeftUpLegBone()
        {
            string[] candidates = { "mixamorig:LeftUpLeg", "LeftUpLeg", "Thigh_L", "Bip01 L Thigh" };
            for (int i = 0; i < candidates.Length; i++)
            {
                var t = FindRecursive(transform, candidates[i]);
                if (t != null) return t;
            }
            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
                return anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            return null;
        }

        /// <summary>Armas 2M, cajados, lanças, foices, machados pesados, rifles e espadas-lira embainham nas costas (Spine2).</summary>
        public static bool IsTwoHandedOrBackHolsterWeaponPath(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return false;
            string p = resourcePath.ToLowerInvariant();
            if (p.Contains("machadinha")) return false; // Machadinhas 1M vão para a cintura (Hips)
            return p.Contains("w2m_") || p.Contains("w2r_")
                || p.Contains("espada_2m") || p.Contains("espada_lira") || p.Contains("void_greatsword")
                || p.Contains("cajado") || p.Contains("staff")
                || p.Contains("lanca") || p.Contains("trident") || p.Contains("paladina_solar")
                || p.Contains("foice") || p.Contains("marreta") || p.Contains("totem")
                || p.Contains("machado") || p.Contains("axe")
                || p.Contains("grao_arquiteto") || p.Contains("quebradora")
                || p.Contains("mercenario") || p.Contains("corsario");
        }

        /// <summary>
        /// Regra única de bainha: escudos e toda arma de 2 mãos (cajado, machado 2M, marreta, rifle, arco, espadão, lança,
        /// foice, tridente, âncora, espada-lira) vão para as COSTAS (<c>Spine2</c>); toda arma de 1 mão (inclusive pares
        /// duplos de pistolas/leques, um em cada quadril) vai para a CINTURA (<c>Hips</c>).
        /// </summary>
        public static bool ShouldHolsterOnBack(
            string resourcePath,
            bool isShield,
            bool? itemIsTwoHanded = null,
            bool isAttachToBothSides = false)
        {
            if (isShield) return true;
            if (isAttachToBothSides) return false; // Ex.: Pistolas Quânticas Gêmeas / Leques Gêmeos -> 1 em cada quadril
            if (itemIsTwoHanded.HasValue) return itemIsTwoHanded.Value;
            bool isBow = WeaponEnergyBowstringVfx.IsBowWeaponPath(resourcePath);
            return isBow || IsLongGunPath(resourcePath) || IsTwoHandedOrBackHolsterWeaponPath(resourcePath);
        }

        /// <summary>
        /// Rotação canônica nas costas (<c>Spine2</c>): mantém o eixo <c>+Y</c> da arma (cabo → ponta/cabeça)
        /// inclinado em diagonal plana sobre as escápulas — NUNCA em <c>X = 90°</c> atravessando a lombar na horizontal!
        /// Ponta sobe acima do ombro direito (saque natural com a mão direita); <paramref name="backSignZ"/> inclina o topo
        /// levemente para trás afastando-o da nuca/cabelo.
        /// </summary>
        public static Quaternion ResolveBackHolsterRotation(bool isLeftHand, bool isBow, float backSignZ, float rightSignX)
        {
            float rollDeg = isBow ? 26f : 32f;
            float pitchX = 4f * (backSignZ <= 0f ? -1f : 1f);
            float rollZ = (isLeftHand ? rollDeg : -rollDeg) * (rightSignX >= 0f ? 1f : -1f);
            return Quaternion.Euler(pitchX, 0f, rollZ);
        }

        /// <summary>Rotação canônica na cintura (<c>Hips</c>): pistolas pendem quase verticais; lâminas/machadinhas descem para trás ao longo da coxa.</summary>
        public static Quaternion ResolveHipHolsterRotation(bool isPistol, float sideSign, float fwdSignZ)
        {
            float f = fwdSignZ >= 0f ? 1f : -1f;
            if (isPistol)
                return Quaternion.Euler(-162f * f, 0f, -8f * sideSign);
            return Quaternion.Euler(-142f * f, 16f * -sideSign, -12f * sideSign);
        }

        private static bool ComputeInstLocalBounds(GameObject inst, out Vector3 centerLocal, out Vector3 sizeLocal)
        {
            centerLocal = Vector3.zero;
            sizeLocal = Vector3.zero;
            if (inst == null) return false;
            var mfs = inst.GetComponentsInChildren<MeshFilter>(true);
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool found = false;
            for (int i = 0; i < mfs.Length; i++)
            {
                var mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Matrix4x4 toInst = Matrix4x4.identity;
                Transform cur = mf.transform;
                while (cur != null && cur != inst.transform)
                {
                    toInst = Matrix4x4.TRS(cur.localPosition, cur.localRotation, cur.localScale) * toInst;
                    cur = cur.parent;
                }
                Bounds b = mf.sharedMesh.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 pt = toInst.MultiplyPoint3x4(new Vector3(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z));
                    min = Vector3.Min(min, pt);
                    max = Vector3.Max(max, pt);
                    found = true;
                }
            }
            if (!found) return false;
            centerLocal = (min + max) * 0.5f;
            sizeLocal = max - min;
            return true;
        }

        private WeaponMountSnapshot CaptureWeaponMountSnapshot(
            GameObject inst,
            string resourcePath,
            bool isLeftHand,
            bool isShield,
            bool? itemIsTwoHanded = null,
            bool isAttachToBothSides = false)
        {
            if (inst == null) return default;
            Transform drawnBone = inst.transform.parent;
            var snap = new WeaponMountSnapshot
            {
                Valid = drawnBone != null,
                CanHolster = false,
                DrawnBone = drawnBone,
                DrawnLocalPos = inst.transform.localPosition,
                DrawnLocalRot = inst.transform.localRotation,
                DrawnLocalScale = inst.transform.localScale,
            };
            if (!snap.Valid || string.IsNullOrEmpty(resourcePath)) return snap;

            bool isGlove = resourcePath.IndexOf("luva", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isTwinOrbs = !isShield && resourcePath.IndexOf("gemeos", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isFloatingOrb = !isShield && (isTwinOrbs || resourcePath.IndexOf("orbe_safira", StringComparison.OrdinalIgnoreCase) >= 0);
            bool isFloatingGrimoire = !isShield && resourcePath.IndexOf("grimorio", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isGlove || isFloatingOrb || isFloatingGrimoire)
                return snap; // Manoplas vestidas e relíquias flutuantes nunca vão para bainha

            bool isFemaleFrame = IsFemaleProtagonistFrame();
            bool isBow = !isShield && WeaponEnergyBowstringVfx.IsBowWeaponPath(resourcePath);
            bool isPistol = !isShield && resourcePath.IndexOf("pistola", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isBackMount = ShouldHolsterOnBack(resourcePath, isShield, itemIsTwoHanded, isAttachToBothSides);

            Transform holsterBone = isBackMount
                ? (FindChestBackBone() ?? FindHipsBone())
                : (FindHipsBone() ?? FindChestBackBone());
            if (holsterBone == null) return snap;

            // Compensa exatamente a escala do osso de destino (Hips / Spine2) mantendo o tamanho real em metros da arma
            Vector3 drawnParentLossy = drawnBone.lossyScale;
            Vector3 weaponWorldScale = new Vector3(
                Mathf.Abs(snap.DrawnLocalScale.x * drawnParentLossy.x),
                Mathf.Abs(snap.DrawnLocalScale.y * drawnParentLossy.y),
                Mathf.Abs(snap.DrawnLocalScale.z * drawnParentLossy.z));
            Vector3 hLossy = holsterBone.lossyScale;
            float hInvX = Mathf.Abs(hLossy.x) > 0.0001f ? 1f / hLossy.x : 1f;
            float hInvY = Mathf.Abs(hLossy.y) > 0.0001f ? 1f / hLossy.y : 1f;
            float hInvZ = Mathf.Abs(hLossy.z) > 0.0001f ? 1f / hLossy.z : 1f;
            float rootScale = Mathf.Max(0.1f, transform.lossyScale.y);

            Vector3 holsterScale = new Vector3(
                weaponWorldScale.x * hInvX * 0.96f,
                weaponWorldScale.y * hInvY * 0.96f,
                weaponWorldScale.z * hInvZ * 0.96f);
            if (snap.DrawnLocalScale.x < 0f) holsterScale.x = -Mathf.Abs(holsterScale.x);

            snap.CanHolster = true;
            snap.HolsterBone = holsterBone;
            snap.HolsterLocalScale = holsterScale;

            if (isBackMount)
            {
                // Direção real das costas e direita no espaço local de Spine2 (imune a variações de eixo do rig)
                Vector3 backLocal = holsterBone.InverseTransformDirection(-transform.forward);
                float backSignZ = backLocal.z <= 0f ? -1f : 1f;
                Vector3 rightLocal = holsterBone.InverseTransformDirection(transform.right);
                float rightSignX = rightLocal.x >= 0f ? 1f : -1f;

                if (isShield)
                {
                    bool kiteFrontPosZ = resourcePath.IndexOf("eq_t4_escudo_lendario", StringComparison.OrdinalIgnoreCase) >= 0;
                    float outBack = (isFemaleFrame ? 0.175f : 0.195f) * backSignZ;
                    snap.HolsterLocalPos = new Vector3(0f, 0.055f * hInvY * rootScale, outBack * hInvZ * rootScale);
                    snap.HolsterLocalRot = Quaternion.Euler(8f, kiteFrontPosZ ? 180f : 0f, 0f);
                }
                else
                {
                    // Centraliza automaticamente o centro geométrico da arma (cajado, machado 2M, rifle, arco, espadão...)
                    // no meio das costas (Spine2) com inclinação diagonal plana — zero travessia horizontal na lombar!
                    bool hasBounds = ComputeInstLocalBounds(inst, out Vector3 centerLocal, out Vector3 sizeLocal);
                    float scaleFactor = 0.96f;
                    float halfDepthMeters = hasBounds
                        ? Mathf.Clamp(sizeLocal.z * 0.5f * weaponWorldScale.z * scaleFactor, 0.015f, 0.065f)
                        : 0.032f * rootScale;
                    float worldLenMeters = hasBounds ? sizeLocal.y * weaponWorldScale.y * scaleFactor : 1.30f * rootScale;
                    float outBack = ((isFemaleFrame ? 0.145f : 0.165f) * rootScale + halfDepthMeters) * backSignZ;
                    float lateral = (isLeftHand ? -0.020f : 0.020f) * rightSignX * rootScale;
                    float anchorY = (worldLenMeters > 1.85f * rootScale ? -0.060f : -0.010f) * rootScale;

                    Quaternion holsterRot = ResolveBackHolsterRotation(isLeftHand, isBow, backSignZ, rightSignX);
                    float xCenterWeight = (isBow || IsLongGunPath(resourcePath)) ? 1.0f : 0.35f;
                    Vector3 scaledCenterMeters = hasBounds
                        ? new Vector3(
                            centerLocal.x * weaponWorldScale.x * scaleFactor * xCenterWeight * (holsterScale.x < 0f ? -1f : 1f),
                            centerLocal.y * weaponWorldScale.y * scaleFactor,
                            centerLocal.z * weaponWorldScale.z * scaleFactor)
                        : Vector3.zero;
                    Vector3 finalPosMeters = new Vector3(lateral, anchorY, outBack) - (holsterRot * scaledCenterMeters);

                    snap.HolsterLocalPos = new Vector3(
                        finalPosMeters.x * hInvX,
                        finalPosMeters.y * hInvY,
                        finalPosMeters.z * hInvZ);
                    snap.HolsterLocalRot = holsterRot;
                }
            }
            else
            {
                // Bainha lateral na cintura (mixamorig:Hips):
                // Arma da mão direita vai no QUADRIL ESQUERDO (pronta para saque cruzado); offhand/par duplo no QUADRIL DIREITO.
                Transform leftLeg = FindLeftUpLegBone();
                float leftHipSignX = (leftLeg != null && holsterBone.InverseTransformPoint(leftLeg.position).x >= 0f) ? 1f : -1f;
                float sideSign = isLeftHand ? -leftHipSignX : leftHipSignX;
                Vector3 fwdLocal = holsterBone.InverseTransformDirection(transform.forward);
                float fwdSignZ = fwdLocal.z >= 0f ? 1f : -1f;

                float hipOutX = (isFemaleFrame ? (isPistol ? 0.175f : 0.180f) : (isPistol ? 0.200f : 0.205f)) * sideSign;
                float hipY = isPistol ? -0.010f : -0.020f;
                float hipZ = (isPistol ? 0.020f : 0.025f) * fwdSignZ;

                snap.HolsterLocalPos = new Vector3(
                    hipOutX * hInvX * rootScale,
                    hipY * hInvY * rootScale,
                    hipZ * hInvZ * rootScale);
                snap.HolsterLocalRot = ResolveHipHolsterRotation(isPistol, sideSign, fwdSignZ);
            }

            return snap;
        }

        private static Transform FindRecursive(Transform root, string exactName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, exactName, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindRecursive(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }

        private static string NormalizeModelPath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string p = raw.Trim().Replace("\\", "/");
            if (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                p = p.Substring(0, p.Length - 4);
            if (!p.StartsWith("Models/", StringComparison.OrdinalIgnoreCase))
                p = "Models/" + p;
            return p;
        }

        private void OnDestroy()
        {
            DetachAndDestroy(_rightHandWeapon);
            DetachAndDestroy(_leftHandWeaponOrShield);
            _rightHandWeapon = null;
            _leftHandWeaponOrShield = null;
            _rightMount = default;
            _leftMount = default;
        }

        private static void DetachAndDestroy(GameObject go)
        {
            if (go == null) return;
            // Desativa e desvincula no mesmo frame para que cálculos de bounds/câmera em PlayMode jamais enxerguem a arma antiga
            go.SetActive(false);
            go.transform.SetParent(null, false);
            SafeDestroy(go);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
