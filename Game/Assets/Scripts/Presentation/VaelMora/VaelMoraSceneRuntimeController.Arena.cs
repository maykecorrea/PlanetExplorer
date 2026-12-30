using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Luta do Guardião do Cristal (greybox jogável) na arena circular: entrada pelo portal sul, estrado central,
    /// 6 pilares de cristal como cobertura do Feixe Prismático, raízes vivas (Gigante em paz), escudo dissolvido pela
    /// onda ácida (Slime em paz), Anel = Desacelerar o Guardião com recarga reduzida (Serpente em paz / amuleto).
    /// Dano do herói pela fórmula real (HeroHitOn); ataques do Guardião em "por mil" do HP máx. (Hazard).
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public const float ArenaRainRadius = 3.5f, ArenaBeamHalfWidth = 1.4f, ArenaBeamLength = 34f, ArenaWaveRadius = 12f, ArenaGuardianBodyRadius = 3f;
        public CrystalGuardianFight ArenaFight { get; private set; }
        private readonly List<CrystalGuardianEvent> _arenaEvents = new List<CrystalGuardianEvent>();
        private readonly List<GameObject> _arenaTelegraphs = new List<GameObject>();
        private readonly List<Vector3> _rainTargets = new List<Vector3>();
        private Vector3 _beamDir;
        private bool _arenaDone;
        /// <summary>Modelo 3D animado do boss final (null = só o placeholder procedural).</summary>
        public VaelMoraCrystalGuardianBoss GuardianBoss { get; private set; }

        private void BeginArenaFight(CrystalGuardianFightModifiers mods)
        {
            ArenaFight = new CrystalGuardianFight(mods) { AmuletEquipped = AbyssAmuletRules.IsEquipped(_heroUnit != null ? _heroUnit.EquippedNecklaceId : null) };
            for (int i = 0; i < World.ArenaRootCovers.Count; i++) World.ArenaRootCovers[i].gameObject.SetActive(mods.LivingRootCoverAndHealPulses);
            if (Progress.VaelDefeated)
            {
                _arenaDone = true;
                SealArena(false);
                if (World.CrystalGuardian != null) World.CrystalGuardian.gameObject.SetActive(false);
                if (World.ArenaVictoryReturnPortal != null) World.ArenaVictoryReturnPortal.gameObject.SetActive(true);
                return;
            }
            _arenaDone = false;
            if (World.ArenaVictoryReturnPortal != null) World.ArenaVictoryReturnPortal.gameObject.SetActive(false);
            if (World.CrystalGuardian != null) World.CrystalGuardian.gameObject.SetActive(true);
            if (!TryBeginVael(mods) && World.CrystalGuardian != null) GuardianBoss = VaelMoraCrystalGuardianBoss.AttachTo(World.CrystalGuardian);
        }

        private void TickArena(float dt, Vector3 feet)
        {
            if (_arenaDone)
            {
                TickArenaVictoryPortal(dt);
                return;
            }
            var f = ArenaFight;
            if (f == null) return;
            if (Vael != null) { TickVael(dt, feet); return; }
            var c = World.GuardianArenaCenter;
            if (!f.Started && Vector3.Distance(Flat(feet), Flat(c)) < VaelMoraWorldBuilder.ArenaPillarRing + 3f) { f.Begin(); SealArena(true); _hud.Banner(Ui("vaelmora.ui.crystal_guardian"), 2.5f); if (GuardianBoss != null) GuardianBoss.PlayIntro(); }
            if (ArenaSealed && World.ArenaBarrier != null) // pulso da barreira
            {
                var mr = World.ArenaBarrier.GetComponent<MeshRenderer>();
                if (mr != null) { _barrierMpb ??= new MaterialPropertyBlock(); float k = 0.75f + 0.25f * Mathf.Sin(Time.time * 3.1f); _barrierMpb.SetColor("_EmissionColor", new Color(0.2f, 0.14f, 0.5f) * k); /* sem estourar o tonemap */ mr.SetPropertyBlock(_barrierMpb); }
            }
            f.Tick(dt, _arenaEvents);
            foreach (var e in _arenaEvents)
            {
                switch (e.Kind)
                {
                    case CrystalGuardianEventKind.Telegraph: ArenaTelegraph(e.Attack, feet); if (GuardianBoss != null) GuardianBoss.PlayAttack(e.Attack, f.TelegraphRemaining); break;
                    case CrystalGuardianEventKind.AttackLands: ArenaLand(e, feet); break;
                    case CrystalGuardianEventKind.AcidWaveDissolvesShield: _hud.Toast(Ui("vaelmora.ui.mod_acid_wave"), 2f); _audio.Play(_audio.AcidHiss, 0.7f); break;
                    case CrystalGuardianEventKind.RootHealPulse: _heroHp = Mathf.Min(HeroMaxHp, _heroHp + HeroMaxHp * e.Value); _hud.RadialFlash(new Color(0.3f, 1f, 0.4f), 0.25f); break;
                    case CrystalGuardianEventKind.StageTwo: _hud.Banner(Ui("vaelmora.ui.guardian_stage2"), 2.5f); if (GuardianBoss != null) GuardianBoss.PlayCast(); break;
                    case CrystalGuardianEventKind.ShieldReformed: _audio.Play(_audio.Chime, 0.5f, 0.6f); if (GuardianBoss != null) GuardianBoss.PlayCast(1.6f); break;
                }
            }
            // visuais: escudo, giro dos fragmentos, desaceleração
            if (World.CrystalGuardianShield != null) World.CrystalGuardianShield.gameObject.SetActive(f.ShieldUp);
            if (World.CrystalGuardian != null)
            {
                var sh = World.CrystalGuardian.Find("Shards");
                if (sh != null) sh.Rotate(0f, (f.SlowRemaining > 0f ? 12f : 40f) * dt, 0f, Space.Self);
                var toHero = Flat(feet - c);
                if (toHero.sqrMagnitude > 0.1f && (GuardianBoss == null || !GuardianBoss.IsDead)) World.CrystalGuardian.rotation = Quaternion.Slerp(World.CrystalGuardian.rotation, Quaternion.LookRotation(toHero), 1f - Mathf.Exp(-2f * dt));
            }
            _hud.SetProgress(f.Hp / (float)f.MaxHp, LocalizationCatalog.T("Guardião do Cristal", "Crystal Guardian", Lang) + (f.ShieldUp ? $"  [{Mathf.CeilToInt(f.Shield)}]" : ""));
        }

        private void TickArenaVictoryPortal(float dt)
        {
            if (World == null || World.ArenaVictoryReturnPortal == null || !World.ArenaVictoryReturnPortal.gameObject.activeSelf) return;
            var crystal = World.ArenaVictoryReturnPortal.Find("VictoryPortal_SolarFlameCrystal");
            if (crystal != null)
            {
                crystal.Rotate(0f, 38f * dt, 0f, Space.World);
                var lp = crystal.localPosition;
                lp.y = 2.2f + Mathf.Sin(Time.time * 2.1f) * 0.18f;
                crystal.localPosition = lp;
            }
        }

        private GameObject ArenaDecal(string name, Vector3 pos, float radius, Color col)
        {
            var go = VaelMoraVisuals.Prim(PrimitiveType.Cylinder, name, World.GuardianArenaRoot, World.GuardianArenaRoot.InverseTransformPoint(pos) + Vector3.up * 0.05f, new Vector3(radius * 2f, 0.02f, radius * 2f),
                VaelMoraVisuals.Transparent("arena_telegraph_" + name, col, new Color(col.r * 1.5f, col.g * 0.6f, col.b * 0.4f)), false);
            _arenaTelegraphs.Add(go);
            return go;
        }

        private void ClearArenaTelegraphs() { foreach (var g in _arenaTelegraphs) if (g != null) Destroy(g); _arenaTelegraphs.Clear(); }

        private void ArenaTelegraph(CrystalGuardianAttack a, Vector3 feet)
        {
            ClearArenaTelegraphs();
            var c = World.GuardianArenaCenter;
            var red = new Color(1f, 0.25f, 0.2f, 0.35f);
            switch (a)
            {
                case CrystalGuardianAttack.ChuvaDeCristais:
                    _rainTargets.Clear();
                    _rainTargets.Add(Flat(feet) + Vector3.up * c.y);
                    var side = Vector3.Cross(Vector3.up, Flat(feet - c).normalized);
                    _rainTargets.Add(_rainTargets[0] + side * 6f); _rainTargets.Add(_rainTargets[0] - side * 6f);
                    foreach (var t in _rainTargets) ArenaDecal("Rain", t, ArenaRainRadius, red);
                    break;
                case CrystalGuardianAttack.FeixePrismatico:
                    _beamDir = Flat(feet - c); _beamDir = _beamDir.sqrMagnitude > 0.01f ? _beamDir.normalized : Vector3.back;
                    var beam = VaelMoraVisuals.Prim(PrimitiveType.Cube, "Beam", World.GuardianArenaRoot, World.GuardianArenaRoot.InverseTransformPoint(c + _beamDir * (ArenaBeamLength * 0.5f)) + Vector3.up * 0.05f,
                        new Vector3(ArenaBeamHalfWidth * 2f, 0.02f, ArenaBeamLength), VaelMoraVisuals.Transparent("arena_telegraph_beam", red, new Color(1.5f, 0.3f, 0.2f)), false, Quaternion.LookRotation(_beamDir));
                    _arenaTelegraphs.Add(beam);
                    break;
                case CrystalGuardianAttack.OndaDeChoque:
                    ArenaDecal("Wave", c, ArenaWaveRadius, new Color(1f, 0.6f, 0.15f, 0.25f));
                    break;
            }
            _audio.Play(_audio.Deny, 0.5f, 0.6f);
        }

        /// <summary>Regra pura do feixe (testável): dentro do corredor à frente do Guardião.</summary>
        public static bool InsideBeam(Vector3 center, Vector3 dir, Vector3 feet, float halfWidth, float length)
        {
            var to = new Vector3(feet.x - center.x, 0f, feet.z - center.z);
            float along = Vector3.Dot(to, dir);
            if (along < 0f || along > length) return false;
            return (to - dir * along).magnitude <= halfWidth;
        }

        private void ArenaLand(CrystalGuardianEvent e, Vector3 feet)
        {
            var c = World.GuardianArenaCenter;
            bool hit = false;
            if (_invulnT <= 0f)
                switch (e.Attack)
                {
                    case CrystalGuardianAttack.ChuvaDeCristais:
                        foreach (var t in _rainTargets) if (Vector3.Distance(Flat(feet), Flat(t)) < ArenaRainRadius) { hit = true; break; }
                        break;
                    case CrystalGuardianAttack.FeixePrismatico:
                        hit = InsideBeam(c, _beamDir, feet, ArenaBeamHalfWidth, ArenaBeamLength) && !ArenaCoverBetween(c + Vector3.up * 4.5f, feet);
                        break;
                    case CrystalGuardianAttack.OndaDeChoque:
                        hit = Vector3.Distance(Flat(feet), Flat(c)) < ArenaWaveRadius;
                        break;
                }
            if (hit) DamageHero(Hazard(e.Value), c);
            _audio.Play(_audio.DeepImpact, 0.9f, 0.7f);
            ClearArenaTelegraphs();
        }

        /// <summary>Pilares de cristal e raízes vivas bloqueiam o feixe.</summary>
        private bool ArenaCoverBetween(Vector3 from, Vector3 feet)
        {
            var to = feet + Vector3.up * 1f;
            var dir = to - from;
            int n = Physics.RaycastNonAlloc(from, dir.normalized, _hits, dir.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = _hits[i].collider.transform;
                for (var p = t; p != null; p = p.parent)
                    if (p.name.StartsWith("Arena_Pillar_") || p.name.StartsWith("Arena_RootCover_")) return true;
            }
            return false;
        }

        private void ResolveArenaStrike(Vector3 feet, bool heavy, float reach, ref bool hitAny)
        {
            var f = ArenaFight;
            if (Mode != VmMode.Arena || f == null || _arenaDone) return;
            if (Vael != null)
            {
                if (Vael.HeroStrike(HeroHitOn(VaelMoraCombatRules.CrystalGuardianLevel, VaelMoraCombatRules.CrystalGuardianDef), heavy, feet, reach, reach > 6f)) hitAny = true;
                return;
            }
            if (World.CrystalGuardian == null) return;
            if (Vector3.Distance(Flat(feet), Flat(World.CrystalGuardian.position)) > reach + ArenaGuardianBodyRadius) return;
            if (ApplyHeroDamageToBoss(VmBossTargetKind.ArenaBoss, 0, _curPower, heavy, heavy, ElementType.Physical, isRanged: reach >= 6f, reachMeters: reach) > 0)
                hitAny = true;
        }

        private void ArenaRingSlow()
        {
            if (Vael != null && !Vael.Defeated)
            {
                if (!Vael.TryRingSlow()) { _hud.Toast(Ui("vaelmora.ui.ring_cooldown"), 1.2f); _audio.Play(_audio.Deny); return; }
                _hud.RadialFlash(new Color(0.5f, 0.8f, 1f), 0.3f);
                _hud.Toast(string.Format(Ui("vaelmora.ui.ring_slow"), Vael.RingCooldownSeconds.ToString("0.0")), 2f);
                return;
            }
            var f = ArenaFight;
            if (f == null || !f.TryRingSlow()) { _hud.Toast(Ui("vaelmora.ui.ring_cooldown"), 1.2f); _audio.Play(_audio.Deny); return; }
            _hud.RadialFlash(new Color(0.5f, 0.8f, 1f), 0.3f);
            _hud.Toast(string.Format(Ui("vaelmora.ui.ring_slow"), f.RingCooldownSeconds.ToString("0.0")), 2f);
        }

        private void OnArenaGuardianDefeated()
        {
            if (_arenaDone) return;
            _arenaDone = true;
            if (_lockedBossKind == VmBossTargetKind.ArenaBoss) ClearLockedBossTarget();
            SealArena(false);
            ClearArenaTelegraphs();
            _hud?.SetProgress(-1f, null);
            if (World.CrystalGuardian != null && Vael == null)
            {
                if (Application.isPlaying)
                {
                    PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene)
                        .TriggerDeathFluidExplosionByArchetype(
                            World.CrystalGuardian.position, 4.8f,
                            PlanetDiscover.Core.Combat.EnemyBloodArchetype.CrystalAndAlien,
                            isBoss: true, isElite: true,
                            hitDirection: _hero != null ? (World.CrystalGuardian.position - _hero.position) : Vector3.forward,
                            groundYSampler: (pt, defY) => { float gy = ProbeGround(pt + Vector3.up * 3f, out bool hit); return hit ? gy : defY; });
                }
                if (GuardianBoss != null)
                {   // o corpo fica na arena e tomba (Death = ClampForever); escudo e fragmentos somem
                    GuardianBoss.PlayDeath();
                    var sh = World.CrystalGuardian.Find("Shards"); if (sh != null) sh.gameObject.SetActive(false);
                    if (World.CrystalGuardianShield != null) World.CrystalGuardianShield.gameObject.SetActive(false);
                    foreach (var c in World.CrystalGuardian.GetComponentsInChildren<Collider>()) c.enabled = false;
                }
                else World.CrystalGuardian.gameObject.SetActive(false);
            }
            // Recompensas de abate do Chefe Único Vael (XP + JP escalado com spillover único + Pó de Estrela + Bestiário + drops no chão)
            if (Session != null)
            {
                const string VaelBossSpeciesId = "vaelmora_boss_vael";
                const int vaelLevel = VaelMoraCombatRules.CrystalGuardianLevel;
                var bossRank = PlanetDiscover.Core.Monsters.MonsterCombatRank.UniqueBoss;
                var bossSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(vaelLevel, bossRank);
                Vector3 bossPos = World.CrystalGuardian != null
                    ? World.CrystalGuardian.position
                    : (_hero != null ? _hero.position + _hero.forward * 2.5f : Vector3.zero);

                var squad = Session.PlayerSquad;
                if (squad != null && squad.Count > 0)
                {
                    bool spilloverApplied = false;
                    for (int i = 0; i < squad.Count; i++)
                    {
                        var member = squad[i];
                        if (member == null || !member.IsAlive) continue;
                        bool grantSpillover = !spilloverApplied && (_heroUnit == null || ReferenceEquals(member, _heroUnit));
                        if (grantSpillover) spilloverApplied = true;
                        ExperienceSystem.AwardExperience(member, bossSnap.XpReward, bossSnap.JobPointsReward, grantSpillover ? squad : null);
                    }
                }

                Session.AwardCombatKillWeaponMasteryXp(bossSnap.XpReward);

                float dustMult = _heroUnit != null ? _heroUnit.PotionCrystalDustMultiplier : 1.0f;
                int crystalDust = System.Math.Max(1, Mathf.RoundToInt(bossSnap.CrystalDustReward * dustMult));
                Session.CrystalDust += crystalDust;
                if (Application.isPlaying)
                {
                    FloatingDamageNumberSystem.SpawnDiscreetNotice(
                        bossPos + Vector3.up * 3.2f,
                        $"+{crystalDust} Pó de Estrela");
                }

                var vaelDrops = PlanetDiscover.Core.Monsters.KillDropRules.Roll(
                    VaelBossSpeciesId,
                    Session.LootRng ?? Session.Rng,
                    _heroUnit,
                    _heroUnit,
                    vaelLevel,
                    bossRank);
                int bossGold = Mathf.Max(950, bossSnap.SovereignsReward);
                var lootMgr = WorldLootDropManager.EnsureForScene(gameObject.scene);
                lootMgr.SpawnMonsterLootDrops(
                    bossPos,
                    bossGold,
                    vaelDrops,
                    groundYSampler: (pt, defY) =>
                    {
                        float gy = ProbeGround(pt + Vector3.up * 3f, out bool hit);
                        return hit ? gy : defY;
                    });
                Session.Bestiary?.RecordKill(VaelBossSpeciesId, 1);
            }

            // Conclusão oficial do Capítulo II (Vael-Mora): Fragmento 2/7 (Cristal da Chama Solar) + save + portal de extração
            Progress.MarkVaelDefeated();
            Session?.CompleteChapter02VaelMora(out _);
            SaveVaelMoraProgressToSession();
            Session?.RememberCheckpointSnapshot("VaelMora_Victory");

            if (World.ArenaVictoryReturnPortal != null)
            {
                World.ArenaVictoryReturnPortal.gameObject.SetActive(true);
                _interactables.Clear(); // força rediscover imediato do Portal de Extração
            }

            RefreshWorldFromProgress();
            SyncVaelMoraBgmTrack(force: true);
            _hud?.RadialFlash(new Color(1.00f, 0.82f, 0.32f), 0.75f);
            _hud?.Banner(Ui("vaelmora.ui.chapter2_complete"), 5f);
            _audio?.Play(_audio.Chime, 1f, 0.85f);

            void NotifyNewDwarfForgeMission()
            {
                SaveVaelMoraProgressToSession();
                if (Session?.Journey != null && Session.Journey.IsDwarfForgeMissionActive)
                    _hud?.Toast(LocalizationCatalog.T(
                        "NOVA MISSÃO: Retorne à Nave-Mãe (Deck 2), fale com o Anão e clique no Shopping de Itens!",
                        "NEW MISSION: Return to the MotherShip (Deck 2), speak with the Dwarf and open the Item Shop!",
                        Lang), 6f);
            }

            if (!Progress.SeenDialogueIds.Contains(VaelMoraDialogueCatalog.Cena7VitoriaVael.Id))
            {
                PlayLines(VaelMoraDialogueCatalog.CenaVaelDerrotaLines, () =>
                {
                    PlayScene(VaelMoraDialogueCatalog.Cena7VitoriaVael, false, NotifyNewDwarfForgeMission);
                });
            }
            else
            {
                NotifyNewDwarfForgeMission();
            }
        }

        // ---- arena sem checkpoint (padrão fix/boss-arena-no-checkpoint): entrada selada durante a luta, retorno no vestíbulo
        private MaterialPropertyBlock _barrierMpb;
        /// <summary>Barreira da passagem sul ativa (colisor sólido + véu): ninguém sai/entra enquanto a luta corre.</summary>
        public bool ArenaSealed => World != null && World.ArenaBarrier != null && World.ArenaBarrier.gameObject.activeSelf;

        /// <summary>Entrada da arena: vestíbulo (checkpoint fora da câmara) quando a arena final existe; senão a entrada greybox.</summary>
        public Vector3 ArenaEntryLocal => VaelMoraWorldBuilder.ArenaArtActive ? VaelMoraWorldBuilder.ArenaCheckpointLocal : VaelMoraWorldBuilder.ArenaEntranceLocal;

        private void SealArena(bool sealedOn)
        {
            if (World == null || World.ArenaBarrier == null) return;
            World.ArenaBarrier.gameObject.SetActive(sealedOn);
            if (sealedOn) _audio?.Play(_audio.DeepImpact, 0.8f, 0.6f);
        }

        /// <summary>Queda na luta: volta ao vestíbulo, barreira abre e o boss reinicia com vida cheia (sem checkpoint na câmara).</summary>
        private void RespawnOutsideArena()
        {
            ClearArenaTelegraphs();
            SealArena(false);
            var c = World.GuardianArenaCenter; var entry = ArenaEntryLocal;
            _hero.position = c + entry + new Vector3(0f, _heroFoot, 0f); _hero.rotation = Quaternion.identity; _camYaw = 0f;
            _respawn = _hero.position;
            _heroAnim?.SetCombatStance(false, false);
            _heroAnim?.SetExplorationLocomotion(0f, false, _hero.position.y - _heroFoot, 0.1f, 0f);
            if (IsAureliaActiveInParty && _aurelia != null) { _aurelia.position = c + entry + new Vector3(-2.5f, _aurFoot, -2f); PlaceOnGround(_aurelia, _aurFoot); }
            if (IsValeriusActiveInParty && _valerius != null) { _valerius.position = c + entry + new Vector3(2.5f, _valFoot, -2f); PlaceOnGround(_valerius, _valFoot); }
            _vy = 0f; _valVy = 0f; _aurVy = 0f;
            if (_camPivot != null) _camPivot.position = _hero.position;
            Mode = VmMode.Arena;
            SnapSurfaceCameraToHero();
            _petController?.NotifyHeroTeleported();
            UpdatePetCompanion(0f, visible: true);
            if (!_arenaDone) BeginArenaFight(Progress.BuildCrystalGuardianModifiers());
        }

        public void DebugSealArena(bool on) => SealArena(on);
        public void DebugArenaAtmosphere(bool on) => SetArenaAtmosphere(on);

        private bool _arenaAtmo;
        /// <summary>Noite cósmica da arena de Vael: sem o sol/ambiente/neblina verdes da superfície (piso escuro nas bordas como a ref.).</summary>
        private void SetArenaAtmosphere(bool on)
        {
            if (on == _arenaAtmo || (on && !VaelMoraWorldBuilder.ArenaArtActive)) return;
            _arenaAtmo = on;
            if (_sunLight != null) _sunLight.intensity = on ? 0.18f : 1.25f;
            if (on)
            {
                RenderSettings.ambientSkyColor = new Color(0.16f, 0.16f, 0.30f);
                RenderSettings.ambientEquatorColor = new Color(0.07f, 0.07f, 0.14f);
                RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.04f);
                RenderSettings.fogColor = new Color(0.03f, 0.03f, 0.07f); RenderSettings.fogStartDistance = 80f; RenderSettings.fogEndDistance = 400f;
            }
            else
            {
                RenderSettings.ambientSkyColor = new Color(0.55f, 0.72f, 0.66f);
                RenderSettings.ambientEquatorColor = new Color(0.36f, 0.48f, 0.40f);
                RenderSettings.ambientGroundColor = new Color(0.16f, 0.2f, 0.16f);
                RenderSettings.fogColor = new Color(0.55f, 0.70f, 0.60f); RenderSettings.fogStartDistance = 120f; RenderSettings.fogEndDistance = 920f;
            }
        }
        public void DebugKillHero() { bool g = DebugGodMode; DebugGodMode = false; _invulnT = 0f; DamageHero(HeroMaxHp * 10f, _hero.position); DebugGodMode = g; }

        // ---- ganchos de teste/depuração
        public void DebugEnterArena() { Progress.GateOpened = true; EnterGate(); }
        public void DebugGrantItem(string itemId) => OnItemGranted(itemId);
    }
}
