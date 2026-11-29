using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>DS-11 etapa a: pool de VFX (sem Instantiate/Destroy no combate) + escala do modo leve.</summary>
    public sealed class VfxPoolTests
    {
        [SetUp]
        public void SetUp()
        {
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = true;
            VfxQuality.ForceLowSpec = false;
        }

        [TearDown]
        public void TearDown()
        {
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = false;
            VfxQuality.ForceLowSpec = null;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (go != null && go.transform.parent == null && (go.name.StartsWith("Skill") || go.name.StartsWith("AAA_") || go.name.StartsWith("pool_test")))
                    Object.DestroyImmediate(go);
        }

        [Test]
        public void Acquire_Release_Acquire_ReusesSameObject()
        {
            var a = VfxPool.Acquire("pool_test", () => new GameObject("pool_test"));
            VfxPool.Release(a);
            Assert.IsFalse(a.gameObject.activeSelf, "devolvido fica inativo");
            Assert.AreEqual(1, VfxPool.FreeCount("pool_test"));
            var b = VfxPool.Acquire("pool_test", () => new GameObject("pool_test"));
            Assert.AreSame(a, b);
            Assert.IsTrue(b.gameObject.activeSelf);
            Assert.AreEqual(1, VfxPool.Created);
            Assert.AreEqual(1, VfxPool.Reused);
            Assert.AreEqual(1, VfxPool.Active);
        }

        [Test]
        public void Release_Twice_IsIgnored_And_OnReleasedRunsOnce()
        {
            int calls = 0;
            var a = VfxPool.Acquire("pool_test", () => new GameObject("pool_test"));
            a.OnReleased = () => calls++;
            VfxPool.Release(a);
            VfxPool.Release(a);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, VfxPool.FreeCount("pool_test"));
            Assert.AreEqual(0, VfxPool.Active);
        }

        [Test]
        public void Prewarm_FillsFreeList_WithoutLeavingActives()
        {
            VfxPool.Prewarm("pool_test", 5, () => new GameObject("pool_test"));
            Assert.AreEqual(5, VfxPool.FreeCount("pool_test"));
            Assert.AreEqual(0, VfxPool.Active);
            for (int i = 0; i < 5; i++) VfxPool.Acquire("pool_test", null);
            Assert.AreEqual(5, VfxPool.Created, "acquire depois do prewarm não cria nada novo");
        }

        [Test]
        public void FreeList_IsCapped()
        {
            var list = new System.Collections.Generic.List<PooledVfx>();
            for (int i = 0; i < VfxPool.MaxFreePerKey + 6; i++) list.Add(VfxPool.Acquire("pool_test", () => new GameObject("pool_test")));
            foreach (var p in list) VfxPool.Release(p);
            Assert.AreEqual(VfxPool.MaxFreePerKey, VfxPool.FreeCount("pool_test"));
        }

        [Test]
        public void Tick_ReleaseAfter_And_SafetyLifetime_ReturnToPool()
        {
            var a = VfxPool.Acquire("pool_test", () => new GameObject("pool_test"));
            a.ReleaseAfter(0.5f);
            a.Tick(0.3f);
            Assert.IsFalse(a.InPool);
            a.Tick(0.3f);
            Assert.IsTrue(a.InPool);

            var b = VfxPool.Acquire("pool_test", null);
            Assert.AreSame(a, b, "o relógio zera no reuso");
            b.SetSafetyLifetime(1f);
            b.Tick(0.9f);
            Assert.IsFalse(b.InPool);
            b.Tick(0.2f);
            Assert.IsTrue(b.InPool);
        }

        [Test]
        public void VfxQuality_LowSpec_ScalesCountsAndLights()
        {
            VfxQuality.ForceLowSpec = false;
            Assert.AreEqual(20, VfxQuality.Count(20));
            Assert.AreEqual(3, VfxQuality.MaxTransientLights);
            Assert.IsTrue(VfxQuality.ExtraLayers);
            VfxQuality.ForceLowSpec = true;
            Assert.AreEqual(9, VfxQuality.Count(20));
            Assert.AreEqual(1, VfxQuality.Count(1), "nunca zera um burst que existia");
            Assert.AreEqual(0, VfxQuality.Count(0));
            Assert.AreEqual(1, VfxQuality.MaxTransientLights);
            Assert.IsFalse(VfxQuality.ExtraLayers);
        }

        [Test]
        public void Projectile_EndThenSpawn_ReusesRoot_AndTurnsLightOff()
        {
            var r1 = SkillWorldVfx.SpawnProjectile(Vector3.zero, Vector3.forward, Color.cyan, Color.blue, 1f);
            Assert.IsNotNull(r1);
            int created = VfxPool.Created;
            SkillWorldVfx.EndProjectile(r1);
            var light = r1.GetComponentInChildren<Light>(true);
            Assert.IsFalse(light.gameObject.activeSelf, "luz apaga na hora do fim");
            r1.GetComponent<PooledVfx>().Tick(0.7f);
            Assert.IsFalse(r1.activeSelf, "volta ao pool depois do rastro");
            var r2 = SkillWorldVfx.SpawnProjectile(Vector3.one, Vector3.right, Color.red, Color.yellow, 1f);
            Assert.AreSame(r1, r2, "segundo projétil reusa a mesma raiz");
            Assert.AreEqual(Vector3.one, r2.transform.position);
            Assert.IsTrue(r2.GetComponentInChildren<TrailRenderer>().emitting);
        }

        [Test]
        public void Impact_Twice_DoesNotGrowCreatedCount_AfterRelease()
        {
            SkillWorldVfx.Impact(Vector3.zero, 0f, Color.white, Color.gray, 1f, 0f);
            int firstCreated = VfxPool.Created;
            Assert.Greater(firstCreated, 0, "o impacto usa o pool");
            // devolve tudo que está ativo (simula o fim dos sistemas)
            foreach (var p in Object.FindObjectsByType<PooledVfx>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) VfxPool.Release(p);
            SkillWorldVfx.Impact(Vector3.one, 0f, Color.white, Color.gray, 1f, 0f);
            Assert.AreEqual(firstCreated, VfxPool.Created, "segundo impacto só reusa");
            Assert.Greater(VfxPool.Reused, 0);
        }

        [Test]
        public void HdrSparks_LowSpec_EmitsFewerParticles()
        {
            VfxQuality.ForceLowSpec = true;
            var ps = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, Vector3.zero, Color.white, 20);
            Assert.IsNotNull(ps.GetComponent<PooledVfx>(), "sem pai = do pool");
            Assert.AreEqual(9f, ps.emission.GetBurst(0).count.constant);
        }
    }

    /// <summary>DS-11 etapa b: camadas presas aos eventos de animação + hit-stop/tremor sem o rig (Khar-Dûn).</summary>
    public sealed class SkillVfxEventHookTests
    {
        private GameObject _hero;
        private SkillVfxLayers _layers;
        private float _ts;

        [SetUp]
        public void SetUp()
        {
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = true;
            CombatCameraFeel.AllowEditModeForTests = true;
            VfxQuality.ForceLowSpec = false;
            _ts = Time.timeScale;
            _hero = new GameObject("pool_test_hero");
            _layers = _hero.AddComponent<SkillVfxLayers>();
        }

        [TearDown]
        public void TearDown()
        {
            CombatCameraFeel.ResetAll();
            Time.timeScale = _ts;
            if (_hero != null) Object.DestroyImmediate(_hero);
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = false;
            CombatCameraFeel.AllowEditModeForTests = false;
            VfxQuality.ForceLowSpec = null;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (go != null && go.transform.parent == null && (go.name.StartsWith("Skill") || go.name.StartsWith("AAA_")))
                    Object.DestroyImmediate(go);
        }

        [Test]
        public void WindupStart_OnSkill_CreatesCharge_End_ReleasesIt()
        {
            _layers.Handle(HeroAnimationController.ActionEventKind.WindupStart, "fire_bolt");
            Assert.IsTrue(_layers.HasCharge, "carga na mão no início da preparação");
            Assert.AreEqual("fire_bolt", _layers.ChargeTag);
            Assert.AreEqual(2, VfxPool.Active, "partículas de carga + luz de carga");
            _layers.Handle(HeroAnimationController.ActionEventKind.End, "fire_bolt");
            Assert.IsFalse(_layers.HasCharge);
            Assert.AreEqual(1, VfxPool.FreeCount(SkillVfxLayers.ChargePoolKey), "carga volta ao pool");
            Assert.AreEqual(1, VfxPool.FreeCount(SkillVfxLayers.LightPoolKey), "luz de carga devolvida");
            Assert.AreEqual(0, VfxPool.Active);
        }

        [Test]
        public void WindupStart_OnBasicOrDodge_DoesNothing()
        {
            _layers.Handle(HeroAnimationController.ActionEventKind.WindupStart, "basic_1");
            Assert.IsFalse(_layers.HasCharge);
            _layers.Handle(HeroAnimationController.ActionEventKind.WindupStart, "dodge");
            Assert.IsFalse(_layers.HasCharge);
            Assert.AreEqual(0, VfxPool.Created);
        }

        [Test]
        public void Impact_ReleasesCharge_WithCastFlash()
        {
            _layers.Handle(HeroAnimationController.ActionEventKind.WindupStart, "fire_bolt");
            _layers.Handle(HeroAnimationController.ActionEventKind.Impact, "fire_bolt");
            Assert.IsFalse(_layers.HasCharge, "a carga é solta no impacto");
            Assert.Greater(VfxPool.FreeCount(SkillVfxLayers.ChargePoolKey) + VfxPool.Active, 0);
        }

        [Test]
        public void NewWindup_ReplacesPreviousCharge_NoLeak()
        {
            _layers.Handle(HeroAnimationController.ActionEventKind.WindupStart, "a_skill");
            _layers.Handle(HeroAnimationController.ActionEventKind.WindupStart, "b_skill");
            Assert.AreEqual("b_skill", _layers.ChargeTag);
            _layers.Handle(HeroAnimationController.ActionEventKind.End, "b_skill");
            Assert.AreEqual(2, VfxPool.Created, "a segunda carga reusou partículas e luz da primeira");
        }

        [Test]
        public void LowSpec_SkipsCharge_And_GroundMark()
        {
            VfxQuality.ForceLowSpec = true;
            _layers.Handle(HeroAnimationController.ActionEventKind.WindupStart, "fire_bolt");
            Assert.IsFalse(_layers.HasCharge, "modo leve: sem carga");
            SkillVfxLayers.NoteSkillElement("earth_slam", ElementType.Earth);
            SkillVfxLayers.PlayResidue("earth_slam", Vector3.zero, 0f, 3f, 1f);
            Assert.AreEqual(0, VfxPool.FreeCount(SkillWorldVfx.PoolKeyFor("SkillResidueMark")) + CountActive("SkillResidueMark"), "modo leve: sem marca no chão");
            Assert.AreEqual(1, CountActive("SkillResidueEmbers"), "brasas continuam (contagem reduzida)");
        }

        [Test]
        public void Residue_Earth_HasGroundMark_Wind_DoesNot()
        {
            SkillVfxLayers.NoteSkillElement("earth_slam", ElementType.Earth);
            SkillVfxLayers.NoteSkillElement("gust", ElementType.Wind);
            SkillVfxLayers.PlayResidue("earth_slam", Vector3.zero, 0f, 3f, 1f);
            Assert.AreEqual(1, CountActive("SkillResidueMark"));
            SkillVfxLayers.PlayResidue("gust", Vector3.one, 0f, 0f, 1f);
            Assert.AreEqual(1, CountActive("SkillResidueMark"), "vento não deixa marca");
            Assert.AreEqual(2, CountActive("SkillResidueEmbers"));
        }

        [Test]
        public void ElementStyles_FireRises_EarthFalls_EarthShakesMore()
        {
            Assert.Less(SkillVfxElementStyle.For(ElementType.Fire).EmberGravity, 0f);
            Assert.Greater(SkillVfxElementStyle.For(ElementType.Earth).EmberGravity, 0f);
            Assert.Greater(SkillVfxElementStyle.For(ElementType.Earth).ShakeScale, SkillVfxElementStyle.For(ElementType.Wind).ShakeScale);
        }

        [Test]
        public void HitStop_WithoutRig_FreezesThenRestoresTimeScale()
        {
            Time.timeScale = 1f;
            HD2DCameraRig.TriggerGlobalHitStop(0.04f);
            Assert.IsTrue(HD2DCameraRig.IsGlobalHitStopActive, "o fallback conta como hit-stop ativo (a cena não força 1x)");
            Assert.Less(Time.timeScale, 0.1f);
            CombatCameraFeel.Tick(0.05f);
            Assert.IsFalse(HD2DCameraRig.IsGlobalHitStopActive);
            Assert.AreEqual(1f, Time.timeScale, 1e-4);
        }

        [Test]
        public void HitStop_RestoresPreviousSlowMo_NotOne()
        {
            Time.timeScale = 0.25f;
            CombatCameraFeel.TriggerHitStop(0.03f);
            CombatCameraFeel.Tick(0.1f);
            Assert.AreEqual(0.25f, Time.timeScale, 1e-4);
        }

        [Test]
        public void Shake_WithoutRig_DecaysToZero()
        {
            HD2DCameraRig.TriggerGlobalMicroShake(0.3f, 0.2f);
            Assert.IsTrue(CombatCameraFeel.IsShaking);
            Assert.LessOrEqual(CombatCameraFeel.CurrentShakeOffset(1.234f).magnitude, 0.3f * 1.8f);
            CombatCameraFeel.Tick(0.25f);
            Assert.IsFalse(CombatCameraFeel.IsShaking);
            Assert.AreEqual(Vector3.zero, CombatCameraFeel.CurrentShakeOffset(2f));
        }

        private static int CountActive(string name)
        {
            int n = 0;
            foreach (var p in Object.FindObjectsByType<PooledVfx>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (p.Key == SkillWorldVfx.PoolKeyFor(name)) n++;
            return n;
        }
    }

    /// <summary>DS-11 etapa c: flash no material do alvo, sem mexer no material compartilhado.</summary>
    public sealed class TargetHitFlashTests
    {
        private GameObject _go;
        private Material _mat;
        private MeshRenderer _r;

        [SetUp]
        public void SetUp()
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) Assert.Ignore("URP Lit indisponível neste editor");
            _mat = new Material(sh);
            _mat.SetColor("_BaseColor", new Color(0.4f, 0.3f, 0.2f, 1f));
            _go = new GameObject("pool_test_target");
            var child = GameObject.CreatePrimitive(PrimitiveType.Cube);
            child.transform.SetParent(_go.transform, false);
            _r = child.GetComponent<MeshRenderer>();
            _r.sharedMaterial = _mat;
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            if (_mat != null) Object.DestroyImmediate(_mat);
        }

        [Test]
        public void Flash_BrightensViaPropertyBlock_ThenClears()
        {
            var f = TargetHitFlash.Flash(_go.transform, TargetHitFlash.EnemyHitColor, 0.1f);
            Assert.AreEqual(1, f.SlotCount);
            Assert.IsTrue(f.IsFlashing);
            Assert.IsTrue(_r.HasPropertyBlock());
            var mpb = new MaterialPropertyBlock();
            _r.GetPropertyBlock(mpb, 0);
            Color c = mpb.GetColor("_BaseColor");
            Assert.Greater(c.r, 0.4f * 1.5f, "brilho acima da cor base");
            f.Tick(0.05f);
            Assert.IsTrue(f.IsFlashing);
            f.Tick(0.06f);
            Assert.IsFalse(f.IsFlashing);
            Assert.IsFalse(_r.HasPropertyBlock(), "bloco esvaziado no fim (volta ao SRP Batcher)");
        }

        [Test]
        public void Flash_DoesNotTouchSharedMaterial_NorEnableEmission()
        {
            bool emBefore = _mat.IsKeywordEnabled("_EMISSION");
            var f = TargetHitFlash.Flash(_go.transform, TargetHitFlash.HeroHurtColor, 0.14f);
            f.Tick(0.05f);
            Color mc = _mat.GetColor("_BaseColor");
            Assert.AreEqual(0.4f, mc.r, 1e-3); Assert.AreEqual(0.3f, mc.g, 1e-3); Assert.AreEqual(0.2f, mc.b, 1e-3);
            Assert.AreEqual(emBefore, _mat.IsKeywordEnabled("_EMISSION"));
            Assert.AreSame(_mat, _r.sharedMaterial, "sem instanciar material");
        }

        [Test]
        public void Flash_UsesExistingEmission_WhenMaterialHasIt()
        {
            _mat.EnableKeyword("_EMISSION");
            _mat.SetColor("_EmissionColor", new Color(0.1f, 0f, 0f));
            var f = TargetHitFlash.Flash(_go.transform, TargetHitFlash.EnemyHitColor, 0.1f);
            var mpb = new MaterialPropertyBlock();
            _r.GetPropertyBlock(mpb, 0);
            Assert.Greater(mpb.GetColor("_EmissionColor").g, 0.5f, "emissão somada ao flash");
            f.Tick(1f);
            Assert.IsFalse(_r.HasPropertyBlock());
        }

        [Test]
        public void Flash_SkipsRenderersOwnedByOtherPropertyBlocks()
        {
            var other = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            other.transform.SetParent(_go.transform, false);
            var orr = other.GetComponent<MeshRenderer>();
            orr.sharedMaterial = _mat;
            var mine = new MaterialPropertyBlock();
            mine.SetFloat("_Smoothness", 0.2f);
            orr.SetPropertyBlock(mine);
            var f = TargetHitFlash.Flash(_go.transform, Color.white, 0.1f);
            Assert.AreEqual(1, f.SlotCount, "o renderer com bloco de outro sistema fica de fora");
        }
    }

    /// <summary>Build: o shader aditivo dos flipbooks tem de estar referenciado por um asset (senão vira quadrado preto no player).</summary>
    public sealed class SkillVfxAdditiveShaderTests
    {
        [Test]
        public void AdditiveTemplate_InResources_UsesUrpParticlesUnlitTransparent()
        {
            var m = Resources.Load<Material>(SkillWorldVfx.AdditiveTemplateResource);
            Assert.IsNotNull(m, "Resources/VFX/SkillVfxAdditive.mat precisa existir para o shader entrar no build");
            Assert.AreEqual("Universal Render Pipeline/Particles/Unlit", m.shader.name);
            Assert.IsTrue(m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"), "a variante transparente tem de ir para o build");
        }

        [Test]
        public void AdditiveShader_ComesFromTemplate_NotSpritesDefault()
        {
            var sh = SkillWorldVfx.AdditiveParticleShader();
            Assert.IsNotNull(sh);
            Assert.AreNotEqual("Sprites/Default", sh.name, "Sprites/Default tem blend alfa fixo: fundo preto dos JPG apareceria");
        }
    }

    /// <summary>Pendências DS-11: feixe canalizado no pool (reset completo) + fumaça residual (sheet 4×4) por elemento.</summary>
    public sealed class ChannelBeamPoolAndResidueSmokeTests
    {
        private Texture2D _tex;

        [SetUp]
        public void SetUp()
        {
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = true;
            VfxQuality.ForceLowSpec = false;
            SkillVfxResidueSmoke.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SkillVfxResidueSmoke.ResetForTests();
            VfxPool.Clear();
            SkillWorldVfx.AllowEditModeForTests = false;
            VfxQuality.ForceLowSpec = null;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (go != null && go.transform.parent == null && (go.name.StartsWith("Skill") || go.name.StartsWith("AAA_")))
                    Object.DestroyImmediate(go);
            if (_tex != null) Object.DestroyImmediate(_tex);
            _tex = null;
        }

        private Texture2D UseTestSheet()
        {
            _tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            SkillVfxResidueSmoke.OverrideTextureForTests = true;
            SkillVfxResidueSmoke.TestTexture = _tex;
            return _tex;
        }

        private static void UseMissingSheet()
        {
            SkillVfxResidueSmoke.OverrideTextureForTests = true;
            SkillVfxResidueSmoke.TestTexture = null;
        }

        private static PooledVfx SpawnSmoke(ElementType e = ElementType.Fire)
            => SkillVfxResidueSmoke.Spawn(e, Color.white, Vector3.zero, 0f, 0f, 1f, 1f);

        // ---------------- Feixe canalizado ----------------

        [Test]
        public void ChannelBeam_Stop_ReturnsToPool_WithFullReset()
        {
            var r = SkillWorldVfx.ChannelBeam(Vector3.zero, new Vector3(0f, 0f, 6f), Color.cyan, 0.5f);
            Assert.IsTrue(r.IsValid);
            var beam = r.Beam;
            Assert.AreEqual(12, beam.Line.positionCount);
            Assert.IsTrue(beam.Line.enabled);
            Assert.IsTrue(beam.HasLight, "qualidade normal: luz na ponta");
            Assert.IsTrue(beam.EndLight.enabled);
            beam.Tick(0.2f);
            Assert.Greater(beam.EndLight.intensity, 0f);
            Assert.Greater(beam.Line.widthMultiplier, 0f);
            beam.EndSparks.Emit(5);

            r.Stop();
            var pooled = beam.GetComponent<PooledVfx>();
            Assert.IsTrue(pooled.InPool);
            Assert.IsFalse(beam.gameObject.activeSelf);
            Assert.AreEqual(1, VfxPool.FreeCount(SkillWorldVfx.ChannelBeamPoolKey));
            Assert.AreEqual(0, beam.Line.positionCount, "pontos zerados");
            Assert.AreEqual(0f, beam.Line.widthMultiplier, "largura zerada");
            Assert.IsFalse(beam.Line.enabled);
            Assert.IsFalse(beam.EndSparks.isPlaying);
            Assert.AreEqual(0, beam.EndSparks.particleCount, "faíscas paradas e limpas");
            Assert.IsFalse(beam.SourceGlow.isPlaying);
            Assert.AreEqual(0, beam.SourceGlow.particleCount);
            Assert.AreEqual(0f, beam.EndLight.intensity, "luz zerada");
            Assert.IsFalse(beam.EndLight.enabled);
            Assert.IsFalse(beam.EndLight.gameObject.activeSelf, "luz fora do orçamento");
            Assert.IsFalse(r.IsValid);
        }

        [Test]
        public void ChannelBeam_SecondCast_ReusesSameInstance_OldRefIsInert()
        {
            var r1 = SkillWorldVfx.ChannelBeam(Vector3.zero, Vector3.forward * 5f, Color.cyan, 0.5f);
            var b1 = r1.Beam;
            r1.Stop();
            var r2 = SkillWorldVfx.ChannelBeam(Vector3.one, Vector3.one + Vector3.right * 4f, Color.red, 0.3f);
            Assert.AreSame(b1, r2.Beam, "mesma instância do pool");
            Assert.AreEqual(1, VfxPool.Created);
            Assert.AreEqual(1, VfxPool.Reused);

            // tick atrasado da canalização antiga não mexe na nova
            Assert.IsFalse(r1.IsValid);
            r1.SetLifetime(0.01f);
            r1.Stop();
            Assert.IsTrue(r2.IsValid);
            r2.Beam.Tick(0.05f);
            Assert.IsTrue(r2.IsValid, "a nova continua viva");
            Assert.IsTrue(r2.Beam.Line.enabled);
            Assert.AreEqual(12, r2.Beam.Line.positionCount);
            Assert.AreEqual(Vector3.one, r2.Beam.Line.GetPosition(0));
        }

        [Test]
        public void ChannelBeam_Lifetime_EndsAndReturnsToPool()
        {
            var r = SkillWorldVfx.ChannelBeam(Vector3.zero, Vector3.forward * 5f, Color.cyan, 0.5f);
            var beam = r.Beam;
            r.SetLifetime(0.3f);
            beam.Tick(0.2f);
            Assert.IsTrue(r.IsValid);
            Assert.Less(beam.Envelope(), 1f, "entra na saída suave antes do fim");
            beam.Tick(0.15f);
            Assert.IsTrue(beam.GetComponent<PooledVfx>().InPool);
            Assert.AreEqual(0, VfxPool.Active);
        }

        [Test]
        public void ChannelBeam_LowSpec_NoLight_FewerSparks()
        {
            VfxQuality.ForceLowSpec = true;
            var r = SkillWorldVfx.ChannelBeam(Vector3.zero, Vector3.forward * 5f, Color.cyan, 0.5f);
            var beam = r.Beam;
            Assert.IsFalse(beam.HasLight);
            Assert.IsFalse(beam.EndLight.gameObject.activeSelf);
            Assert.AreEqual(0f, beam.EndLight.intensity);
            float rate = beam.EndSparks.emission.rateOverTime.constant;
            Assert.AreEqual(VfxQuality.Rate(SkillVfxBeam.ChannelSparkRate), rate, 1e-4);
            Assert.Less(rate, SkillVfxBeam.ChannelSparkRate);
        }

        // ---------------- Fumaça residual ----------------

        [Test]
        public void Smoke_MissingTexture_SpawnsNothing()
        {
            UseMissingSheet();
            Assert.IsFalse(SkillVfxResidueSmoke.Enabled);
            Assert.IsNull(SpawnSmoke());
            Assert.IsNull(SpawnSmoke(), "segunda tentativa também não spawna (e não repete o aviso)");
            Assert.AreEqual(0, SkillVfxResidueSmoke.ActiveCount);
            Assert.AreEqual(0, VfxPool.FreeCount(SkillVfxResidueSmoke.PoolKey));
            Assert.AreEqual(0, VfxPool.Created, "sem fallback visual: nenhum objeto criado");

            SkillVfxLayers.NoteSkillElement("earth_slam", ElementType.Earth);
            SkillVfxLayers.PlayResidue("earth_slam", Vector3.zero, 0f, 3f, 1f);
            Assert.AreEqual(0, SkillVfxResidueSmoke.ActiveCount, "o resíduo segue sem fumaça");
            Assert.AreEqual(0, VfxPool.FreeCount(SkillVfxResidueSmoke.PoolKey));
        }

        [Test]
        public void Smoke_LowSpec_IsOff()
        {
            UseTestSheet();
            VfxQuality.ForceLowSpec = true;
            Assert.AreEqual(0, VfxQuality.MaxResidueSmoke);
            Assert.IsFalse(SkillVfxResidueSmoke.Enabled);
            Assert.IsNull(SpawnSmoke());
            SkillVfxLayers.NoteSkillElement("earth_slam", ElementType.Earth);
            SkillVfxLayers.PlayResidue("earth_slam", Vector3.zero, 0f, 3f, 1f);
            Assert.AreEqual(0, SkillVfxResidueSmoke.ActiveCount);
        }

        [Test]
        public void Smoke_CapPerQuality_RecyclesOldest_WithoutCreating()
        {
            UseTestSheet();
            int cap = VfxQuality.MaxResidueSmoke;
            Assert.AreEqual(VfxQuality.ResidueSmokeMaxNormal, cap);
            var first = SpawnSmoke();
            for (int i = 1; i < cap + 3; i++) SpawnSmoke();
            Assert.AreEqual(cap, SkillVfxResidueSmoke.ActiveCount, "nunca passa do teto");
            Assert.AreEqual(cap, VfxPool.Created, "acima do teto recicla, não cria");
            Assert.GreaterOrEqual(VfxPool.Reused, 3);
            Assert.IsFalse(first.InPool, "a mais antiga foi reciclada e voltou como uma das novas");
        }

        [Test]
        public void Smoke_FadeDuration_InRange_ThenReturnsCleared()
        {
            for (int i = 0; i < 200; i++)
            {
                float f = SkillVfxResidueSmoke.RollFadeSeconds();
                Assert.GreaterOrEqual(f, 1.5f);
                Assert.LessOrEqual(f, 2.5f);
            }
            UseTestSheet();
            var p = SpawnSmoke();
            float fade = SkillVfxResidueSmoke.LastFadeSeconds;
            Assert.GreaterOrEqual(fade, 1.5f);
            Assert.LessOrEqual(fade, 2.5f);
            var ps = p.GetComponent<ParticleSystem>();
            var life = ps.main.startLifetime;
            Assert.GreaterOrEqual(life.constantMin, 1.5f - 1e-4f);
            Assert.LessOrEqual(life.constantMax, 2.5f + 1e-4f);
            Assert.AreEqual(fade, life.constantMax, 1e-4);

            p.Tick(fade);
            Assert.IsFalse(p.InPool, "ainda some");
            p.Tick(0.2f);
            Assert.IsTrue(p.InPool, "devolvida depois do fade");
            Assert.AreEqual(0, ps.particleCount);
            Assert.AreEqual(0, SkillVfxResidueSmoke.ActiveCount);
        }

        [Test]
        public void Smoke_UsesSheet4x4_AlphaBlend()
        {
            var tex = UseTestSheet();
            var ps = SpawnSmoke().GetComponent<ParticleSystem>();
            var tsa = ps.textureSheetAnimation;
            Assert.IsTrue(tsa.enabled);
            Assert.AreEqual(4, tsa.numTilesX);
            Assert.AreEqual(4, tsa.numTilesY);
            Assert.IsTrue(ps.colorOverLifetime.enabled, "fade por alfa");
            Assert.IsTrue(ps.sizeOverLifetime.enabled, "expansão");
            Assert.IsTrue(ps.rotationOverLifetime.enabled, "rotação lenta");
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r.sharedMaterial != null)
            {
                Assert.AreSame(tex, r.sharedMaterial.mainTexture);
                Assert.IsFalse(r.sharedMaterial.IsKeywordEnabled("_BLENDMODE_ADD"), "fumaça não é aditiva");
            }
        }

        [Test]
        public void Smoke_ElementStyles_AndTintApplied()
        {
            Assert.Less(SkillVfxSmokeStyle.For(ElementType.Fire).Tint.grayscale, SkillVfxSmokeStyle.For(ElementType.Water).Tint.grayscale, "fogo = carvão, água = vapor");
            var ice = SkillVfxSmokeStyle.For(ElementType.Ice);
            Assert.Greater(ice.Tint.b, ice.Tint.r, "gelo puxa para o azul");
            Assert.Less(ice.Rise, SkillVfxSmokeStyle.For(ElementType.Fire).Rise, "bruma fria fica rente ao chão");
            Assert.Greater(SkillVfxSmokeStyle.For(ElementType.Earth).Alpha, SkillVfxSmokeStyle.For(ElementType.Wind).Alpha);
            float dark = SkillVfxSmokeStyle.For(ElementType.Dark).Tint.grayscale;
            foreach (ElementType e in System.Enum.GetValues(typeof(ElementType)))
            {
                var st = SkillVfxSmokeStyle.For(e);
                Assert.Greater(st.Grow, 1f, e + ": expande");
                Assert.Greater(st.Alpha, 0f);
                Assert.LessOrEqual(st.Alpha, 1f);
                if (e != ElementType.Dark) Assert.Greater(st.Tint.grayscale, dark, e + ": sombrio é o mais escuro");
            }

            UseTestSheet();
            var c = SpawnSmoke(ElementType.Ice).GetComponent<ParticleSystem>().main.startColor.color;
            Assert.Greater(c.b, c.r, "a cor do elemento chega na partícula");
        }

        [Test]
        public void Residue_WithSheet_AddsOneSmoke()
        {
            UseTestSheet();
            SkillVfxLayers.NoteSkillElement("earth_slam", ElementType.Earth);
            SkillVfxLayers.PlayResidue("earth_slam", Vector3.zero, 0f, 3f, 1f);
            Assert.AreEqual(1, SkillVfxResidueSmoke.ActiveCount);
        }
    }
}
