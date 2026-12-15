using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public sealed class PartyMemberSpec
    {
        public string MemberId;
        public string DisplayName;
        public string ArcanaClassId = "vanguarda";
        public string ModelResourcePath = "Models/Characters/Hero_Male_Base";
        public TrustAiRole Role = TrustAiRole.DamageDealer;
        public int Level = 1; // Ao entrar na Party, sempre sincronizado em MainHeroLevel ± 1!
        public bool IsLeader;
        public bool IsRanged;
        public bool IsMonkOrMartialArtist;
        public float AttackRange = 2.8f;
        public float JumpHeight = 1.6f;
        public PhysicalDamageType PhysicalWeaponType = PhysicalDamageType.Slashing;
        public string PreferredWeaponSkillId = "ws_savage_blade";
        public int BaseMaxHp = 1650;
        public int BaseMaxMp = 550;
        public int Str = 96;
        public int Dex = 94;
        public int Vit = 92;
        public int Int = 96;
        public int Mnd = 96;
        public int Attack = 920;
        public int Defense = 820;
        public int WeaponDamage = 142;
        public int WeaponDelay = 250;

        public PartyMemberSpec Clone() => (PartyMemberSpec)MemberwiseClone();
    }

    /// <summary>
    /// Catálogo oficial dos membros recrutáveis para a Party de até 5 integrantes (1 Líder + até 4 Aliados).
    /// </summary>
    public static class PartyRosterCatalog
    {
        private static readonly List<PartyMemberSpec> _catalog = new List<PartyMemberSpec>
        {
            new PartyMemberSpec
            {
                MemberId = "party_leader",
                DisplayName = "Herói (Líder)",
                ArcanaClassId = "vanguarda",
                ModelResourcePath = "Models/Characters/Hero_Male_Base",
                Role = TrustAiRole.PlayerControlled,
                IsLeader = true,
                IsRanged = false,
                AttackRange = 2.8f,
                JumpHeight = 1.8f,
                PhysicalWeaponType = PhysicalDamageType.Slashing,
                PreferredWeaponSkillId = "ws_savage_blade",
                BaseMaxHp = 2200, BaseMaxMp = 620, Str = 112, Dex = 104, Vit = 102, Int = 102, Mnd = 96,
                Attack = 1120, Defense = 920, WeaponDamage = 168, WeaponDelay = 240
            },
            new PartyMemberSpec
            {
                MemberId = "party_valerius",
                DisplayName = "Valerius Korr (Tank)",
                ArcanaClassId = "grao_arquiteto_lamina",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_02_ValeriusKorr",
                Role = TrustAiRole.Tank,
                IsRanged = false,
                AttackRange = 2.8f,
                JumpHeight = 1.5f,
                PhysicalWeaponType = PhysicalDamageType.Slashing,
                PreferredWeaponSkillId = "ws_savage_blade",
                BaseMaxHp = 2650, BaseMaxMp = 480, Str = 100, Dex = 90, Vit = 128, Int = 82, Mnd = 92,
                Attack = 920, Defense = 1120, WeaponDamage = 138, WeaponDelay = 260
            },
            new PartyMemberSpec
            {
                MemberId = "party_angelica",
                DisplayName = "Angelica Solis (Healer)",
                ArcanaClassId = "paladina_solar",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_01_AngelicaSolis",
                Role = TrustAiRole.Healer,
                IsRanged = true,
                AttackRange = 12.0f,
                JumpHeight = 1.5f,
                PhysicalWeaponType = PhysicalDamageType.Blunt,
                PreferredWeaponSkillId = "ws_requiescat",
                BaseMaxHp = 1600, BaseMaxMp = 720, Str = 80, Dex = 86, Vit = 92, Int = 104, Mnd = 122,
                Attack = 780, Defense = 820, WeaponDamage = 118, WeaponDelay = 270
            },
            new PartyMemberSpec
            {
                MemberId = "party_kieran",
                DisplayName = "Kieran Ashvale (DD · Salto 3.2m)",
                ArcanaClassId = "mercenario_dimensional",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_07_KieranAshvale",
                Role = TrustAiRole.DamageDealer,
                IsRanged = false,
                AttackRange = 2.9f,
                JumpHeight = 3.2f,
                PhysicalWeaponType = PhysicalDamageType.Piercing,
                PreferredWeaponSkillId = "ws_blade_shun",
                BaseMaxHp = 1580, BaseMaxMp = 460, Str = 106, Dex = 118, Vit = 86, Int = 88, Mnd = 82,
                Attack = 1040, Defense = 760, WeaponDamage = 150, WeaponDelay = 225
            },
            new PartyMemberSpec
            {
                MemberId = "party_rhea",
                DisplayName = "Rhea Voss (Magic Burster)",
                ArcanaClassId = "quebradora_sistemas",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_06_RheaVoss",
                Role = TrustAiRole.MagicBurster,
                IsRanged = true,
                AttackRange = 12.8f,
                JumpHeight = 1.6f,
                PhysicalWeaponType = PhysicalDamageType.Blunt,
                PreferredWeaponSkillId = "ws_cataclysm",
                BaseMaxHp = 1480, BaseMaxMp = 760, Str = 76, Dex = 92, Vit = 82, Int = 126, Mnd = 108,
                Attack = 760, Defense = 720, WeaponDamage = 120, WeaponDelay = 275
            },
            new PartyMemberSpec
            {
                MemberId = "party_cibermonge",
                DisplayName = "Cibermonge (Monk · Crít 3.5m+)",
                ArcanaClassId = "cibermonge",
                ModelResourcePath = "Models/Characters/Classes/Class_08_Cibermonge",
                Role = TrustAiRole.DamageDealer,
                IsRanged = false,
                IsMonkOrMartialArtist = true,
                AttackRange = 2.7f,
                JumpHeight = 2.6f,
                PhysicalWeaponType = PhysicalDamageType.Blunt,
                PreferredWeaponSkillId = "ws_victory_smite",
                BaseMaxHp = 1880, BaseMaxMp = 420, Str = 120, Dex = 108, Vit = 104, Int = 80, Mnd = 86,
                Attack = 1080, Defense = 860, WeaponDamage = 158, WeaponDelay = 220
            },
            new PartyMemberSpec
            {
                MemberId = "party_dante",
                DisplayName = "Dante Ferros (Sniper)",
                ArcanaClassId = "engenheiro_balistico",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_03_DanteFerros",
                Role = TrustAiRole.DamageDealer,
                IsRanged = true,
                AttackRange = 13.5f,
                JumpHeight = 1.6f,
                PhysicalWeaponType = PhysicalDamageType.Piercing,
                PreferredWeaponSkillId = "ws_leaden_salute",
                BaseMaxHp = 1560, BaseMaxMp = 520, Str = 96, Dex = 114, Vit = 88, Int = 98, Mnd = 86,
                Attack = 1020, Defense = 780, WeaponDamage = 152, WeaponDelay = 265
            },
            new PartyMemberSpec
            {
                MemberId = "party_lucien",
                DisplayName = "Lucien Vey (Support · Haste II)",
                ArcanaClassId = "inquisidor_psionico",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_04_LucienVey",
                Role = TrustAiRole.Support,
                IsRanged = true,
                AttackRange = 11.5f,
                JumpHeight = 1.8f,
                PhysicalWeaponType = PhysicalDamageType.Blunt,
                PreferredWeaponSkillId = "ws_cataclysm",
                BaseMaxHp = 1540, BaseMaxMp = 700, Str = 82, Dex = 94, Vit = 86, Int = 118, Mnd = 112,
                Attack = 820, Defense = 780, WeaponDamage = 126, WeaponDelay = 265
            },
            new PartyMemberSpec
            {
                MemberId = "party_nyra",
                DisplayName = "Nyra Astria (Dracônica)",
                ArcanaClassId = "hibrida_draconica",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_05_NyraAstria",
                Role = TrustAiRole.DamageDealer,
                IsRanged = false,
                AttackRange = 3.0f,
                JumpHeight = 3.0f,
                PhysicalWeaponType = PhysicalDamageType.Slashing,
                PreferredWeaponSkillId = "ws_savage_blade",
                BaseMaxHp = 1920, BaseMaxMp = 540, Str = 112, Dex = 100, Vit = 102, Int = 98, Mnd = 92,
                Attack = 1040, Defense = 880, WeaponDamage = 154, WeaponDelay = 245
            },
            new PartyMemberSpec
            {
                MemberId = "party_selene",
                DisplayName = "Selene Vaelor (Celeste)",
                ArcanaClassId = "gemea_celeste",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor",
                Role = TrustAiRole.Healer,
                IsRanged = true,
                AttackRange = 12.2f,
                JumpHeight = 2.0f,
                PhysicalWeaponType = PhysicalDamageType.Blunt,
                PreferredWeaponSkillId = "ws_requiescat",
                BaseMaxHp = 1520, BaseMaxMp = 740, Str = 78, Dex = 92, Vit = 84, Int = 116, Mnd = 124,
                Attack = 780, Defense = 760, WeaponDamage = 122, WeaponDelay = 265
            },
            new PartyMemberSpec
            {
                MemberId = "party_noxian",
                DisplayName = "Noxian Vaelor (Abissal)",
                ArcanaClassId = "gemeo_abissal",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor",
                Role = TrustAiRole.DamageDealer,
                IsRanged = false,
                AttackRange = 3.0f,
                JumpHeight = 2.2f,
                PhysicalWeaponType = PhysicalDamageType.Slashing,
                PreferredWeaponSkillId = "ws_torcleaver",
                BaseMaxHp = 1780, BaseMaxMp = 560, Str = 116, Dex = 102, Vit = 94, Int = 106, Mnd = 86,
                Attack = 1080, Defense = 820, WeaponDamage = 160, WeaponDelay = 250
            },
            new PartyMemberSpec
            {
                MemberId = "party_darian",
                DisplayName = "Darian Locke (Corsário)",
                ArcanaClassId = "corsario_estelar",
                ModelResourcePath = "Models/Characters/Legendaries/Legendary_09_DarianLocke",
                Role = TrustAiRole.Support,
                IsRanged = true,
                AttackRange = 11.8f,
                JumpHeight = 2.2f,
                PhysicalWeaponType = PhysicalDamageType.Piercing,
                PreferredWeaponSkillId = "ws_leaden_salute",
                BaseMaxHp = 1640, BaseMaxMp = 560, Str = 96, Dex = 112, Vit = 90, Int = 100, Mnd = 96,
                Attack = 960, Defense = 800, WeaponDamage = 144, WeaponDelay = 250
            },
            // Protagonista oficial da história (companheiro permanente da PT desde o Nv. 1; ver GameSession.EnsureProtagonistInParty)
            new PartyMemberSpec
            {
                MemberId = "party_kael",
                DisplayName = "Kael (Príncipe de ANU)",
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                ModelResourcePath = "Models/Characters/Hero_Male_Base",
                Role = TrustAiRole.DamageDealer,
                IsRanged = false,
                AttackRange = 2.8f,
                JumpHeight = 1.8f,
                PhysicalWeaponType = PhysicalDamageType.Slashing,
                PreferredWeaponSkillId = "ws_savage_blade",
                BaseMaxHp = 2200, BaseMaxMp = 620, Str = 112, Dex = 104, Vit = 102, Int = 102, Mnd = 96,
                Attack = 1120, Defense = 920, WeaponDamage = 168, WeaponDelay = 240
            },
            new PartyMemberSpec
            {
                MemberId = "party_aelira",
                DisplayName = "Aelira (Princesa de ANU)",
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                ModelResourcePath = "Models/Characters/Hero_Female_Base",
                Role = TrustAiRole.DamageDealer,
                IsRanged = false,
                AttackRange = 2.8f,
                JumpHeight = 1.8f,
                PhysicalWeaponType = PhysicalDamageType.Slashing,
                PreferredWeaponSkillId = "ws_savage_blade",
                BaseMaxHp = 2200, BaseMaxMp = 620, Str = 112, Dex = 104, Vit = 102, Int = 102, Mnd = 96,
                Attack = 1120, Defense = 920, WeaponDamage = 168, WeaponDelay = 240
            }
        };

        public static IReadOnlyList<PartyMemberSpec> All => _catalog;

        public static PartyMemberSpec Get(string memberId)
        {
            if (string.IsNullOrEmpty(memberId)) return null;
            return _catalog.Find(m => string.Equals(m.MemberId, memberId, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Sistema Oficial de Party (Grupo de até 5 Membros: 1 Líder + até 4 Aliados).
    /// Controla adição, remoção, limite estrito de 5 membros, troca de papéis IA e composição na Arena!
    /// </summary>
    public sealed class PartyGroupState
    {
        public const int MaxPartySize = 5;
        public const int MinPartySize = 1;

        public readonly List<PartyMemberSpec> Members = new List<PartyMemberSpec>();

        public int Count => Members.Count;
        public bool IsFull => Members.Count >= MaxPartySize;
        public PartyMemberSpec Leader => Members.Count > 0 ? Members[0] : null;

        public PartyGroupState()
        {
            ResetToDefaultFiveMemberParty();
        }

        public void ResetToDefaultFiveMemberParty()
        {
            Members.Clear();
            string[] defaults = { "party_leader", "party_valerius", "party_kieran", "party_angelica", "party_rhea" };
            foreach (var id in defaults)
            {
                var spec = PartyRosterCatalog.Get(id);
                if (spec != null) Members.Add(spec.Clone());
            }
        }

        public bool Contains(string memberId) =>
            Members.Exists(m => string.Equals(m.MemberId, memberId, StringComparison.OrdinalIgnoreCase));

        public bool TryAddMember(string memberId, out string message)
        {
            int heroLv = Leader != null ? Math.Max(1, Leader.Level) : 1;
            return TryAddMember(memberId, heroLv, out message, null);
        }

        /// <summary>
        /// Recruta um membro (Herói Lendário ou Classe) para a Party sincronizando o nível dele
        /// sempre na média do Personagem Principal (MainHeroLevel - 1, MainHeroLevel ou MainHeroLevel + 1).
        /// </summary>
        public bool TryAddMember(string memberId, int mainHeroLevel, out string message, Random rng = null)
        {
            if (Members.Count >= MaxPartySize)
            {
                message = $"Party cheia! O limite máximo é de {MaxPartySize} membros no grupo.";
                return false;
            }
            var tpl = PartyRosterCatalog.Get(memberId);
            if (tpl == null)
            {
                message = $"Membro '{memberId}' não encontrado no catálogo da Party.";
                return false;
            }
            if (Contains(memberId))
            {
                message = $"{tpl.DisplayName} já está no grupo.";
                return false;
            }
            var clone = tpl.Clone();
            clone.Level = UniqueWeaponScalingSystem.ResolveRecruitedAllyLevel(mainHeroLevel, memberId, rng);
            Members.Add(clone);
            message = $"{clone.DisplayName} (Lv. {clone.Level}) entrou na Party ({Members.Count}/{MaxPartySize})!";
            return true;
        }

        public bool TryAddNextAvailableMember(out string message)
        {
            if (Members.Count >= MaxPartySize)
            {
                message = $"Party já está completa ({MaxPartySize}/{MaxPartySize})!";
                return false;
            }
            foreach (var cand in PartyRosterCatalog.All)
            {
                if (!Contains(cand.MemberId))
                    return TryAddMember(cand.MemberId, out message);
            }
            message = "Todos os recrutáveis disponíveis já estão na Party.";
            return false;
        }

        public bool TryRemoveMember(string memberId, out string message)
        {
            if (Members.Count <= MinPartySize)
            {
                message = "A Party precisa ter ao menos o Líder (mínimo 1 membro).";
                return false;
            }
            int idx = Members.FindIndex(m => string.Equals(m.MemberId, memberId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0)
            {
                message = $"Membro '{memberId}' não está na Party.";
                return false;
            }
            if (Members[idx].IsLeader || idx == 0)
            {
                message = "Não é possível remover o Líder da Party.";
                return false;
            }
            string removedName = Members[idx].DisplayName;
            Members.RemoveAt(idx);
            message = $"{removedName} saiu da Party ({Members.Count}/{MaxPartySize}).";
            return true;
        }

        public bool TryRemoveLastAlly(out string message)
        {
            if (Members.Count <= MinPartySize)
            {
                message = "Apenas o Líder está na Party (1/5).";
                return false;
            }
            return TryRemoveMember(Members[Members.Count - 1].MemberId, out message);
        }

        public bool TryCycleAllyRole(string memberId, out string message)
        {
            var m = Members.Find(x => string.Equals(x.MemberId, memberId, StringComparison.OrdinalIgnoreCase));
            if (m == null || m.IsLeader)
            {
                message = "Selecione um aliado da Party para trocar o papel de IA.";
                return false;
            }
            int next = ((int)m.Role % 5) + 1; // Tank(1)..MagicBurster(5)
            m.Role = (TrustAiRole)next;
            message = $"{m.DisplayName} agora atua como [{m.Role}].";
            return true;
        }

        public void SetPartySizeQuick(int desiredSize)
        {
            int clamped = Math.Max(MinPartySize, Math.Min(MaxPartySize, desiredSize));
            while (Members.Count > clamped)
                TryRemoveLastAlly(out _);
            while (Members.Count < clamped)
            {
                if (!TryAddNextAvailableMember(out _)) break;
            }
        }

        public string BuildSummaryLine()
        {
            var names = new List<string>(Members.Count);
            for (int i = 0; i < Members.Count; i++)
                names.Add($"{i + 1}.{Members[i].DisplayName.Split('(')[0].Trim()}[{Members[i].Role}]");
            return $"Party ({Members.Count}/{MaxPartySize}): " + string.Join(" · ", names);
        }
    }
}
