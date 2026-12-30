using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Modelos reais dos Guardiões e dos soldados da clareira (Serpente/Glob nos parciais BossModels.Serpent/.Glob): liga eventos da luta → clipes
    /// (cada skill/especial tem o seu; revanche e 12x usam os mesmos clipes com escala/tinta), reação a golpe e morte.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        /// <summary>Revanche: mesmos clipes, casca mais fria/escura e veios mais acesos.</summary>
        public static readonly Color RematchTint = new Color(0.72f, 0.78f, 0.95f);
        public const float RematchEmission = 1.8f;

        public VaelMoraBossModel TreeModel => World != null && World.GiantTree != null ? World.GiantTree.GetComponentInChildren<VaelMoraBossModel>(true) : null;

        // ---------------------------------------------------------------- Árvore
        private void TreeModelBegin()
        {
            var m = TreeModel; if (m == null) return;
            m.Revive();
            if (TreeRematch) m.SetTint(RematchTint, RematchEmission); else m.SetTint(null);
            m.Play("Intro", 0.1f);
        }

        private void TreeModelEvent(TreeEvent e)
        {
            var m = TreeModel; if (m == null) return;
            switch (e.Kind)
            {
                case TreeEventKind.SkillStart:
                    if (e.Skill == TreeSkill.MilInvernos) break; // o especial começa em SpecialStart
                    m.PlaySkill(VaelMoraBossModels.ClipFor(e.Skill), e.Skill == TreeSkill.ErupcaoRaizes ? AncestralTreeFight.RootTelegraphSeconds : 0f);
                    break;
                case TreeEventKind.SpecialStart: m.PlaySkill("MilInvernos"); break;
                case TreeEventKind.BranchFree: m.Play("AcoiteSolta", 0.15f); break;     // Açoite segura o galho cravado (ClampForever) até soltar
                case TreeEventKind.CoreOpen: m.Play(VaelMoraBossModels.CoreOpen, 0.25f); break;
                case TreeEventKind.CoreClose: m.Play(VaelMoraBossModels.Idle, 0.4f); break;
            }
        }

        // ---------------------------------------------------------------- soldados (lanceiro / arqueiro-mago)
        private readonly Dictionary<int, float> _soldierDeadT = new Dictionary<int, float>();
        private readonly Dictionary<int, Vector3> _soldierLast = new Dictionary<int, Vector3>();
        private static Mesh _glassWardDiscMesh;
        private static Mesh _glassWardRimMesh;
        private static Material _glassWardDiscMat;
        private static Material _glassWardRimMat;

        private const int GlassWardSides = 6;

        /// <summary>Malha hexagonal chanfrada e levemente convexa (frente +Z) usada pelo escudo de vidro dos soldados.</summary>
        private static Mesh GetOrBuildGlassWardDiscMesh()
        {
            if (_glassWardDiscMesh != null) return _glassWardDiscMesh;
            const int n = GlassWardSides;
            const float rx = 0.66f, ry = 0.78f;
            const float innerRatio = 0.58f, outerBevelRatio = 0.94f;
            const float zFrontApex = 0.11f, zFrontInner = 0.085f, zFrontBevel = 0.03f, zEdge = 0.0f, zBackBevel = -0.025f, zBackApex = -0.045f;

            // Vertices: 0=frontCenter, 1..6=frontInner, 7..12=frontBevel, 13..18=edge, 19..24=backBevel, 25=backCenter
            var verts = new Vector3[2 + n * 4];
            var uvs = new Vector2[verts.Length];
            verts[0] = new Vector3(0f, 0f, zFrontApex);
            uvs[0] = new Vector2(0.5f, 0.5f);
            int backCenter = verts.Length - 1;
            verts[backCenter] = new Vector3(0f, 0f, zBackApex);
            uvs[backCenter] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < n; i++)
            {
                // Rotate 30 deg so points align vertically at top/bottom like a hex-kite buckler
                float ang = (30f + i * (360f / n)) * Mathf.Deg2Rad;
                float cx = Mathf.Cos(ang) * rx;
                float cy = Mathf.Sin(ang) * ry;
                verts[1 + i] = new Vector3(cx * innerRatio, cy * innerRatio, zFrontInner);
                verts[1 + n + i] = new Vector3(cx * outerBevelRatio, cy * outerBevelRatio, zFrontBevel);
                verts[1 + n * 2 + i] = new Vector3(cx, cy, zEdge);
                verts[1 + n * 3 + i] = new Vector3(cx * outerBevelRatio, cy * outerBevelRatio, zBackBevel);

                uvs[1 + i] = new Vector2(0.5f + cx * innerRatio / (rx * 2f), 0.5f + cy * innerRatio / (ry * 2f));
                uvs[1 + n + i] = new Vector2(0.5f + cx * outerBevelRatio / (rx * 2f), 0.5f + cy * outerBevelRatio / (ry * 2f));
                uvs[1 + n * 2 + i] = new Vector2(0.5f + cx / (rx * 2f), 0.5f + cy / (ry * 2f));
                uvs[1 + n * 3 + i] = new Vector2(0.5f + cx * outerBevelRatio / (rx * 2f), 0.5f + cy * outerBevelRatio / (ry * 2f));
            }

            var tris = new List<int>(n * 24);
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                // Front apex -> inner (Unity LH outward +Z)
                tris.Add(0); tris.Add(1 + i); tris.Add(1 + next);
                // Front inner -> bevel
                AddQuad(tris, 1 + i, 1 + n + i, 1 + n + next, 1 + next);
                // Front bevel -> edge
                AddQuad(tris, 1 + n + i, 1 + n * 2 + i, 1 + n * 2 + next, 1 + n + next);
                // Edge -> back bevel (outward -Z)
                AddQuad(tris, 1 + n * 2 + i, 1 + n * 3 + i, 1 + n * 3 + next, 1 + n * 2 + next);
                // Back bevel -> back apex (outward -Z)
                tris.Add(backCenter); tris.Add(1 + n * 3 + next); tris.Add(1 + n * 3 + i);
            }

            _glassWardDiscMesh = new Mesh { name = "VM_HexGlassWardDisc" };
            _glassWardDiscMesh.vertices = verts;
            _glassWardDiscMesh.uv = uvs;
            _glassWardDiscMesh.triangles = tris.ToArray();
            _glassWardDiscMesh.RecalculateNormals();
            _glassWardDiscMesh.RecalculateBounds();
            return _glassWardDiscMesh;
        }

        /// <summary>Aro chanfrado fino ao redor do escudo hexagonal para leitura nitida em luz forte ou crepusculo.</summary>
        private static Mesh GetOrBuildGlassWardRimMesh()
        {
            if (_glassWardRimMesh != null) return _glassWardRimMesh;
            const int n = GlassWardSides;
            const float rx = 0.66f, ry = 0.78f;
            const float rIn = 0.94f, rOut = 1.05f, halfZ = 0.036f;

            // 4 rings: front-inner, front-outer, back-outer, back-inner
            var verts = new Vector3[n * 4];
            var uvs = new Vector2[n * 4];
            for (int i = 0; i < n; i++)
            {
                float ang = (30f + i * (360f / n)) * Mathf.Deg2Rad;
                float cx = Mathf.Cos(ang) * rx;
                float cy = Mathf.Sin(ang) * ry;
                float u = i / (float)n;
                verts[i] = new Vector3(cx * rIn, cy * rIn, halfZ);
                verts[n + i] = new Vector3(cx * rOut, cy * rOut, halfZ * 0.65f);
                verts[n * 2 + i] = new Vector3(cx * rOut, cy * rOut, -halfZ * 0.65f);
                verts[n * 3 + i] = new Vector3(cx * rIn, cy * rIn, -halfZ);
                uvs[i] = new Vector2(u, 0f);
                uvs[n + i] = new Vector2(u, 0.33f);
                uvs[n * 2 + i] = new Vector2(u, 0.66f);
                uvs[n * 3 + i] = new Vector2(u, 1f);
            }

            var tris = new List<int>(n * 24);
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                // Front (+Z), outer (+radial), back (-Z), inner (-radial)
                AddQuad(tris, i, n + i, n + next, next);
                AddQuad(tris, n + i, n * 2 + i, n * 2 + next, n + next);
                AddQuad(tris, n * 2 + i, n * 3 + i, n * 3 + next, n * 2 + next);
                AddQuad(tris, n * 3 + i, i, next, n * 3 + next);
            }

            _glassWardRimMesh = new Mesh { name = "VM_HexGlassWardRim" };
            _glassWardRimMesh.vertices = verts;
            _glassWardRimMesh.uv = uvs;
            _glassWardRimMesh.triangles = tris.ToArray();
            _glassWardRimMesh.RecalculateNormals();
            _glassWardRimMesh.RecalculateBounds();
            return _glassWardRimMesh;
        }

        private static void AddQuad(List<int> tris, int a, int b, int c, int d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }

        private static void ConfigureUrpTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }

        private static Material GetGlassWardDiscMaterial()
        {
            if (_glassWardDiscMat != null) return _glassWardDiscMat;
            var hexTex = Resources.Load<Texture2D>("Textures/VFX/vfx_hex_shield_alpha")
                      ?? Resources.Load<Texture2D>("Textures/VFX/vfx_hex_shield");
            var hexShader = Resources.Load<Shader>("Shaders/VFX/VFX_SpaceHexShield")
                         ?? Shader.Find("PlanetDiscover/VFX/SpaceHexShield");
            if (hexShader != null)
            {
                _glassWardDiscMat = new Material(hexShader) { name = "VM_GlassWard_HexShield" };
                if (hexTex != null && _glassWardDiscMat.HasProperty("_HexTex"))
                    _glassWardDiscMat.SetTexture("_HexTex", hexTex);
                _glassWardDiscMat.SetColor("_Color", new Color(0.42f, 1.32f, 1.24f, 1f));
                _glassWardDiscMat.SetColor("_ImpactColor", new Color(1.50f, 2.45f, 2.20f, 1f));
                _glassWardDiscMat.SetColor("_DistressColor", new Color(2.40f, 0.85f, 0.45f, 1f));
                _glassWardDiscMat.SetFloat("_FresnelPower", 1.85f);
                _glassWardDiscMat.SetFloat("_HexTiling", 3.6f);
                _glassWardDiscMat.SetFloat("_ProceduralHexStrength", 0.62f);
                _glassWardDiscMat.SetFloat("_Alpha", 0.80f);
                _glassWardDiscMat.SetFloat("_IntersectionWidth", 0.35f);
                _glassWardDiscMat.SetFloat("_IntersectionIntensity", 0.85f);
                _glassWardDiscMat.SetFloat("_ImpactPointsInLocalSpace", 1f);
                return _glassWardDiscMat;
            }

            var urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            _glassWardDiscMat = new Material(urpUnlit) { name = "VM_GlassWard_UrpUnlit" };
            _glassWardDiscMat.SetColor("_BaseColor", new Color(0.55f, 0.96f, 0.92f, 0.46f));
            if (hexTex != null && _glassWardDiscMat.HasProperty("_BaseMap"))
                _glassWardDiscMat.SetTexture("_BaseMap", hexTex);
            ConfigureUrpTransparent(_glassWardDiscMat);
            return _glassWardDiscMat;
        }

        private static Material GetGlassWardRimMaterial()
        {
            if (_glassWardRimMat != null) return _glassWardRimMat;
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            _glassWardRimMat = new Material(urpLit) { name = "VM_GlassWard_Rim" };
            var rimTint = new Color(0.68f, 0.98f, 0.94f, 0.72f);
            if (_glassWardRimMat.HasProperty("_BaseColor")) _glassWardRimMat.SetColor("_BaseColor", rimTint);
            if (_glassWardRimMat.HasProperty("_Smoothness")) _glassWardRimMat.SetFloat("_Smoothness", 0.92f);
            if (_glassWardRimMat.HasProperty("_Metallic")) _glassWardRimMat.SetFloat("_Metallic", 0.25f);
            if (_glassWardRimMat.HasProperty("_EmissionColor"))
            {
                _glassWardRimMat.EnableKeyword("_EMISSION");
                _glassWardRimMat.SetColor("_EmissionColor", new Color(0.35f, 1.15f, 1.05f));
                _glassWardRimMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            ConfigureUrpTransparent(_glassWardRimMat);
            return _glassWardRimMat;
        }

        /// <summary>Cria o broquel hexagonal translucido (sem colisor bloqueante; mitigacao logica permanece em AncestralTreeFight).</summary>
        internal static GameObject CreateTreeSoldierGlassWard(Transform parent, Vector3 localPos, float scale, string name = "EscudoDeVidro")
        {
            var ward = new GameObject(name);
            ward.transform.SetParent(parent, false);
            ward.transform.localPosition = localPos;
            ward.transform.localRotation = Quaternion.identity;
            ward.transform.localScale = Vector3.one * scale;

            var discMf = ward.AddComponent<MeshFilter>();
            discMf.sharedMesh = GetOrBuildGlassWardDiscMesh();
            var discMr = ward.AddComponent<MeshRenderer>();
            discMr.sharedMaterial = GetGlassWardDiscMaterial();
            discMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            discMr.receiveShadows = false;

            var rim = new GameObject("WardRim");
            rim.transform.SetParent(ward.transform, false);
            var rimMf = rim.AddComponent<MeshFilter>();
            rimMf.sharedMesh = GetOrBuildGlassWardRimMesh();
            var rimMr = rim.AddComponent<MeshRenderer>();
            rimMr.sharedMaterial = GetGlassWardRimMaterial();
            rimMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rimMr.receiveShadows = false;
            return ward;
        }

        /// <summary>Soldado com o modelo real (pes no chao em y=0, frente +Z). Escudeiro recebe o broquel hexagonal URP. null = sem modelo (placeholder).</summary>
        private GameObject CreateTreeSoldierModel(TreeSoldier s)
        {
            var spec = s.Archer ? VaelMoraBossModels.Mage : VaelMoraBossModels.Lancer;
            var holder = new GameObject((s.Archer ? "Soldado_Mago_" : "Soldado_Lanceiro_") + s.Id);
            holder.transform.SetParent(World.SurfaceRoot, false);
            var m = VaelMoraBossModel.Spawn(spec, holder.transform, Vector3.zero, Quaternion.identity, spec.DesignHeight * s.Scale);
            if (m == null) { Object.DestroyImmediate(holder); return null; }
            if (TreeRematch) m.SetTint(RematchTint, RematchEmission);
            m.Play("Spawn", 0f);
            if (s.Shielded)
                CreateTreeSoldierGlassWard(holder.transform, new Vector3(0f, 1.2f * s.Scale, 0.85f * s.Scale), s.Scale, "EscudoDeVidro");
            return holder;
        }

        /// <summary>Morto: toca Death e some 1,6 s depois. Vivo: Walk/Idle pelo deslocamento. Retorna se segue visivel.</summary>
        private bool TreeSoldierModelTick(TreeSoldier s, GameObject go, Vector3 feetPos, float dt)
        {
            var m = go.GetComponentInChildren<VaelMoraBossModel>(true);
            if (m == null) { go.SetActive(s.Alive); return s.Alive; }
            var ward = go.transform.Find("EscudoDeVidro");
            if (ward != null)
            {
                bool showWard = s.Alive && s.Shielded;
                if (ward.gameObject.activeSelf != showWard) ward.gameObject.SetActive(showWard);
            }
            if (!s.Alive)
            {
                if (!_soldierDeadT.TryGetValue(s.Id, out var t))
                {
                    t = 0f;
                    m.PlayDeath();
                    if (Application.isPlaying)
                    {
                        PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene)
                            .TriggerDeathFluidExplosionByArchetype(
                                feetPos, 2.0f * Mathf.Max(0.8f, s.Scale),
                                PlanetDiscover.Core.Combat.EnemyBloodArchetype.CrystalAndAlien,
                                isBoss: false, isElite: s.Shielded,
                                hitDirection: _hero != null ? (feetPos - _hero.position) : Vector3.forward,
                                groundYSampler: (pt, defY) => { float gy = ProbeGround(pt + Vector3.up * 2.5f, out bool hit); return hit ? gy : defY; });
                    }
                }
                t += dt; _soldierDeadT[s.Id] = t;
                go.SetActive(t < 1.6f);
                return false;
            }
            _soldierDeadT.Remove(s.Id);
            if (!go.activeSelf) { go.SetActive(true); m.Revive(); m.Play("Spawn", 0f); }
            float v = _soldierLast.TryGetValue(s.Id, out var last) && dt > 0f ? Vector3.Distance(Flat(last), Flat(feetPos)) / dt : 0f;
            _soldierLast[s.Id] = feetPos;
            if (v > 0.4f && m.Current == VaelMoraBossModels.Idle) m.Play("Walk", 0.2f);
            else if (v <= 0.4f && m.Current == "Walk") m.Play(VaelMoraBossModels.Idle, 0.25f);
            m.Rest = v > 0.4f ? "Walk" : VaelMoraBossModels.Idle;
            return true;
        }

        private void TreeSoldierModelEvent(TreeEvent e)
        {
            if (e.Kind != TreeEventKind.SoldierAttack) return;
            if (_treeSoldierGo.TryGetValue(e.Index, out var go) && go != null)
            { var m = go.GetComponentInChildren<VaelMoraBossModel>(true); if (m != null) m.PlaySkill("Attack"); }
        }

        /// <summary>Captura/testes no editor: avança clipes, corpo mole e o IK da serpente sem Update.</summary>
        public void DebugStepBossModels(float dt)
        {
            var t = TreeModel; if (t != null) t.DebugStep(dt);
            foreach (var go in _treeSoldierGo.Values) if (go != null && go.activeSelf) { var m = go.GetComponentInChildren<VaelMoraBossModel>(); if (m != null) m.DebugStep(dt); }
            DebugStepSerpentModel(dt); DebugStepGlobModel(dt);
        }
        partial void DebugStepSerpentModel(float dt);
        partial void DebugStepGlobModel(float dt);
    }
}
