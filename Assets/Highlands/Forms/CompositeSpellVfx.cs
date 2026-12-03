using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    /// <summary>
    /// 20 形态反同质化高精雕塑法术引擎：
    /// 融合 15 套 Blender 雕塑 FBX 英雄网格 + 8 种空间阵型（独尊/双子/三芒/四象/五芒/六环/八荒/螺旋升阶）
    /// + 8 种法阵拓扑结构 + 16 种元素专属粒子物理（火烬上升、冰晶飘落、雷弧跳闪、风瓣旋舞、土岩飞溅、黑洞内吸），
    /// 让数千乃至 245,760+ 种组合在轮廓、构图、粒子与运动学上均各具辨识度！
    /// </summary>
    public sealed class CompositeSpellVfx : MonoBehaviour
    {
        static Mesh cachedDragon, cachedSword, cachedWings, cachedHourglass, cachedOrrery, cachedCrystalSpire, cachedLotus;
        static Mesh cachedHalberd, cachedThunderCrown, cachedGate, cachedChainCage, cachedPhoenix, cachedBell, cachedComet, cachedRibbon;
        static Mesh cachedVortex, cachedQuad, cachedBlade, cachedDome, cachedOrb;
        static Material sharedParticleMat;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int Tint2Id = Shader.PropertyToID("_Tint2");
        static readonly int HotId = Shader.PropertyToID("_Hot");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int StyleId = Shader.PropertyToID("_Style");
        static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");

        struct AnimPart
        {
            public Transform tr;
            public MeshRenderer mr;
            public MaterialPropertyBlock mpb;
            public Vector3 basePos,baseScale;
            public Quaternion baseRotation;
            public Vector3 spinAxis;
            public float spinSpeed;
            public float orbitRadius;
            public float orbitPhase;
            public float orbitSpeed;
            public float fallSpeed;
            public float pulseAmp;
            public float alphaScale;
            public float arrival;
        }

        readonly List<AnimPart> parts = new List<AnimPart>(48);
        SpellVfxSpec spec;
        SpellSignature signature;
        bool showcase;
        float arrival,layerOpacity=1f;
        float age, life;
        Light glowLight;
        float baseLightIntensity;
        Transform followTarget;
        bool spawnedSecondary, flying;

        static Mesh LoadFbxMesh(string resourcePath, ref Mesh slot)
        {
            if (slot) return slot;
            var go = Resources.Load<GameObject>(resourcePath);
            if (go)
            {
                var mf = go.GetComponentInChildren<MeshFilter>();
                if (mf && mf.sharedMesh) return slot = mf.sharedMesh;
            }
            return slot = OrbMesh();
        }

        public static Mesh DragonMesh() => LoadFbxMesh("ArcaneDragonMesh", ref cachedDragon);
        public static Mesh SwordMesh() => LoadFbxMesh("VfxMeshes/Vfx_SwordArray", ref cachedSword);
        public static Mesh WingsMesh() => LoadFbxMesh("VfxMeshes/Vfx_SeraphWings", ref cachedWings);
        public static Mesh HourglassMesh() => LoadFbxMesh("VfxMeshes/Vfx_ChronoHourglass", ref cachedHourglass);
        public static Mesh OrreryMesh() => LoadFbxMesh("VfxMeshes/Vfx_CosmicOrrery", ref cachedOrrery);
        public static Mesh CrystalSpireMesh() => LoadFbxMesh("VfxMeshes/Vfx_CrystalSpire", ref cachedCrystalSpire);
        public static Mesh LotusMesh() => LoadFbxMesh("VfxMeshes/Vfx_SculptedLotus", ref cachedLotus);
        public static Mesh HalberdMesh() => LoadFbxMesh("VfxMeshes/Vfx_SkyHalberd", ref cachedHalberd);
        public static Mesh ThunderCrownMesh() => LoadFbxMesh("VfxMeshes/Vfx_ThunderCrown", ref cachedThunderCrown);
        public static Mesh DimensionalGateMesh() => LoadFbxMesh("VfxMeshes/Vfx_DimensionalGate", ref cachedGate);
        public static Mesh RunicChainCageMesh() => LoadFbxMesh("VfxMeshes/Vfx_RunicChainCage", ref cachedChainCage);
        public static Mesh PhoenixCrestMesh() => LoadFbxMesh("VfxMeshes/Vfx_PhoenixCrest", ref cachedPhoenix);
        public static Mesh SanctuaryBellMesh() => LoadFbxMesh("VfxMeshes/Vfx_SanctuaryBell", ref cachedBell);
        public static Mesh AstralCometMesh() => LoadFbxMesh("VfxMeshes/Vfx_AstralComet", ref cachedComet);
        public static Mesh VortexRibbonMesh() => LoadFbxMesh("VfxMeshes/Vfx_VortexRibbon", ref cachedRibbon);

        static Mesh OrbMesh()
        {
            if (cachedOrb) return cachedOrb;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cachedOrb = tmp.GetComponent<MeshFilter>().sharedMesh;
            SpellForms.DestroyObject(tmp);
            return cachedOrb;
        }

        public static Mesh DiscMesh()
        {
            if (cachedQuad) return cachedQuad;
            cachedQuad = new Mesh
            {
                name = "VfxMandalaQuad",
                vertices = new[] { new Vector3(-1.25f, 0, -1.25f), new Vector3(1.25f, 0, -1.25f), new Vector3(1.25f, 0, 1.25f), new Vector3(-1.25f, 0, 1.25f) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 0, 3, 2 }
            };
            cachedQuad.RecalculateBounds();
            return cachedQuad;
        }

        public static Mesh VortexMesh()
        {
            if (cachedVortex) return cachedVortex;
            const int segs = 32, rings = 18;
            var verts = new Vector3[(segs + 1) * (rings + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[segs * rings * 6];
            int vi = 0;
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float y = v * 2.95f;
                float rad = Mathf.Lerp(0.32f, 0.70f, Mathf.Pow(v, 0.85f)) + Mathf.Sin(v * Mathf.PI * 3f) * 0.05f;
                float twist = v * 3.0f;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f + twist;
                    float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                    verts[vi] = new Vector3(cx * rad, y, cz * rad);
                    norms[vi] = new Vector3(cx, 0.14f, cz).normalized;
                    uvs[vi] = new Vector2(u, v);
                    cols[vi] = Color.white;
                    vi++;
                }
            }
            int ti = 0;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * (segs + 1) + s, i1 = i0 + 1, i2 = i0 + segs + 1, i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            cachedVortex = new Mesh { name = "VfxVortexSilk" };
            cachedVortex.vertices = verts; cachedVortex.normals = norms; cachedVortex.uv = uvs; cachedVortex.colors = cols; cachedVortex.triangles = tris;
            cachedVortex.RecalculateBounds();
            return cachedVortex;
        }

        public static Mesh CrescentBladeMesh()
        {
            if (cachedBlade) return cachedBlade;
            const int segs = 36;
            var verts = new Vector3[(segs + 1) * 3];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[segs * 12];
            for (int s = 0; s <= segs; s++)
            {
                float u = s / (float)segs;
                float a = Mathf.Lerp(-1.25f, 1.25f, u);
                float taper = Mathf.Sin(u * Mathf.PI);
                float rIn = 1.03f - taper * .18f;
                float rMid = 1.035f + taper * .04f;
                float rOut = 1.04f + taper * .19f;
                float cx = Mathf.Sin(a), cz = Mathf.Cos(a);
                int idx = s * 3;
                verts[idx] = new Vector3(cx * rIn, 0f, cz * rIn);
                verts[idx + 1] = new Vector3(cx * rMid, 0.06f * taper, cz * rMid);
                verts[idx + 2] = new Vector3(cx * rOut, 0f, cz * rOut);
                norms[idx] = new Vector3(-cx, 0.5f, -cz).normalized;
                norms[idx + 1] = Vector3.up;
                norms[idx + 2] = new Vector3(cx, 0.5f, cz).normalized;
                uvs[idx] = new Vector2(u, 0f); uvs[idx + 1] = new Vector2(u, 0.55f); uvs[idx + 2] = new Vector2(u, 1f);
                cols[idx] = cols[idx + 1] = cols[idx + 2] = Color.white;
            }
            int ti = 0;
            for (int s = 0; s < segs; s++)
            {
                int i = s * 3, j = (s + 1) * 3;
                tris[ti++] = i; tris[ti++] = j; tris[ti++] = i + 1;
                tris[ti++] = i + 1; tris[ti++] = j; tris[ti++] = j + 1;
                tris[ti++] = i + 1; tris[ti++] = j + 1; tris[ti++] = i + 2;
                tris[ti++] = i + 2; tris[ti++] = j + 1; tris[ti++] = j + 2;
            }
            cachedBlade = new Mesh { name = "VfxCrescentBlade" };
            cachedBlade.vertices = verts; cachedBlade.normals = norms; cachedBlade.uv = uvs; cachedBlade.colors = cols; cachedBlade.triangles = tris;
            cachedBlade.RecalculateBounds();
            return cachedBlade;
        }

        public static Mesh HexDomeMesh()
        {
            if (cachedDome) return cachedDome;
            const int segs = 28, rings = 12;
            var verts = new Vector3[(segs + 1) * (rings + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[segs * rings * 6];
            int vi = 0;
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = v * Mathf.PI * 0.52f;
                float y = Mathf.Sin(phi), rad = Mathf.Cos(phi);
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float theta = u * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Cos(theta) * rad, y, Mathf.Sin(theta) * rad);
                    verts[vi] = n; norms[vi] = n.normalized; uvs[vi] = new Vector2(u, v); cols[vi] = Color.white; vi++;
                }
            }
            int ti = 0;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * (segs + 1) + s, i1 = i0 + 1, i2 = i0 + segs + 1, i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i2;
                    tris[ti++] = i1; tris[ti++] = i3; tris[ti++] = i2;
                }
            cachedDome = new Mesh { name = "VfxAstralDome" };
            cachedDome.vertices = verts; cachedDome.normals = norms; cachedDome.uv = uvs; cachedDome.colors = cols; cachedDome.triangles = tris;
            cachedDome.RecalculateBounds();
            return cachedDome;
        }

        static Mesh AccentMeshForElement(int element)
        {
            switch (element)
            {
                case 1: case 6: case 7: return CrystalSpireMesh();
                case 2: case 10: return VortexRibbonMesh();
                case 3: case 11: return CrescentBladeMesh();
                case 4: case 8: case 9: case 14: return PhoenixCrestMesh();
                case 12: return ThunderCrownMesh();
                case 13: return HourglassMesh();
                case 15: return LotusMesh();
                default: return SwordMesh();
            }
        }

        static float ShaderStyleForElement(int element)
        {
            switch (element)
            {
                case 4: case 8: case 9: case 14: return 0f; // Blazing plasma
                case 2: case 3: case 11: return 1f;         // Flowing silk wave
                case 12: case 13: return 3f;                // Electric/chrono blade sheen
                case 5: case 15: case 16: return 4f;        // Relativistic nebula
                default: return 5f;                         // Crystalline facet sheen
            }
        }

        void AddPart(string name, Mesh mesh, bool solid, float style, Color c1, Color c2, float alphaScale,
            Vector3 pos, Quaternion rot, Vector3 scale, Vector3 spinAxis, float spinSpeed,
            float orbitRadius = 0f, float orbitPhase = 0f, float orbitSpeed = 0f, float fallSpeed = 0f, float pulseAmp = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = solid ? SpellForms.DragonMaterial(null) : SpellForms.Material(null);
            SpellForms.SetupRenderer(mr);

            var mpb = new MaterialPropertyBlock();
            mpb.SetColor(TintId, c1);
            mpb.SetColor(Tint2Id, c2);
            mpb.SetColor(HotId, Color.Lerp(Color.Lerp(c1, c2, 0.5f), Color.white, 0.65f) * 1.32f);
            mpb.SetFloat(StyleId, style);
            mpb.SetFloat(FlowSpeedId, spec.flowSpeed);
            mpb.SetFloat(AlphaId, alphaScale);
            mr.SetPropertyBlock(mpb);

            parts.Add(new AnimPart
            {
                tr = go.transform, mr = mr, mpb = mpb, basePos = pos, baseScale = scale, baseRotation = rot,
                spinAxis = spinAxis, spinSpeed = spinSpeed,
                orbitRadius = orbitRadius, orbitPhase = orbitPhase, orbitSpeed = orbitSpeed,
                fallSpeed = fallSpeed, pulseAmp = pulseAmp, alphaScale = alphaScale*layerOpacity, arrival=arrival
            });
        }

        /// <summary>16 元素专属粒子物理系统（火烬升腾、冰晶降雪、雷霆爆闪、风瓣螺旋、土岩飞溅、黑洞内吸），彻底告别同质化小圆点！</summary>
        void SpawnElementalParticles(int element, Color c1, Color c2, float s)
        {
            var pgo = new GameObject("ElementalSignaturePS");
            pgo.transform.SetParent(transform, false);
            pgo.transform.localPosition = new Vector3(0f, 0.9f * s, 0f);
            var ps = pgo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = new ParticleSystem.MinMaxGradient(c1, Color.Lerp(c2, Color.white, 0.35f));
            main.maxParticles = 48;

            var em = ps.emission;
            em.rateOverTime = 24f;
            var sh = ps.shape;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;

            if (element == 4 || element == 8 || element == 9 || element == 14) // Fire / Lava / Meteor / Eclipse -> Updraft embers
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.0f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f * s, 0.16f * s);
                sh.shapeType = ParticleSystemShapeType.Cone; sh.radius = 0.65f * s; sh.angle = 22f;
                vel.y = 2.5f;
            }
            else if (element == 10 || element == 2) // Frost / Water -> Falling shimmer crystals / aqua spray
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f * s, 0.15f * s);
                sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1.1f * s;
                vel.y = -0.9f;
            }
            else if (element == 12) // Thunder -> Fast radial high-energy snaps
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 5.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f * s, 0.13f * s);
                sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.55f * s;
            }
            else if (element == 16 || element == 5) // Abyss / Star -> Inward collapsing gravitational motes!
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(-1.8f, -0.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f * s, 0.14f * s);
                sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1.35f * s; sh.radiusThickness = 0.25f;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);
            }
            else // Wind / Earth / Chrono / Mirage -> Orbital vortex petals & golden dust!
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f * s, 0.16f * s);
                sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.95f * s;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(3.5f);
                vel.y = 1.0f;
            }

            if (!sharedParticleMat)
            {
                var shdr = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                sharedParticleMat = new Material(shdr ? shdr : Shader.Find("Sprites/Default")) { name = "SpellSignatureParticleMat" };
                sharedParticleMat.SetFloat("_Surface", 1f);
                sharedParticleMat.SetFloat("_Blend", 2f);
                sharedParticleMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                sharedParticleMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                sharedParticleMat.SetInt("_ZWrite", 0);
                sharedParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                sharedParticleMat.EnableKeyword("_ALPHABLEND_ON");
                sharedParticleMat.renderQueue = 3000;
                var tex = Resources.Load<Texture2D>("SoftBokehSpark_256");
                if (tex) sharedParticleMat.SetTexture("_BaseMap", tex);
            }
            var pr = pgo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = sharedParticleMat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (showcase) ps.Simulate(0.65f, true, true);
        }

        /// <summary>8 种完全不同的法阵拓扑结构（非单一平铺圆环！），确保每个组合都有独特底座/背景几何框架。</summary>
        void BuildSealTopology(int topology, Color c1, Color c2, float s, Vector3 offset)
        {
            switch (topology % SpellVfxCatalog.SealTopologyCount)
            {
                case 0: // Classic Crisp 1024px Ground Mandala
                    AddPart("Topo_GroundMandala", DiscMesh(), false, 2f, c1, c2, 0.92f,
                        offset + new Vector3(0f, 0.05f, 0f), Quaternion.identity, Vector3.one * (1.18f * s), Vector3.up, 38f);
                    break;
                case 1: // Twin Counter-Tilted Gyroscope Rings
                    AddPart("Topo_GyroA", DiscMesh(), false, 2f, c1, c2, 0.85f,
                        offset + new Vector3(0f, 1.15f * s, 0f), Quaternion.Euler(34f, 0f, -22f), Vector3.one * (1.12f * s), Vector3.up, 68f);
                    AddPart("Topo_GyroB", DiscMesh(), false, 2f, c2, c1, 0.80f,
                        offset + new Vector3(0f, 1.15f * s, 0f), Quaternion.Euler(-34f, 45f, 22f), Vector3.one * (1.02f * s), Vector3.up, -82f);
                    break;
                case 2: // Vertical Dimensional Rift Backdrop
                    AddPart("Topo_VerticalRift", DiscMesh(), false, 2f, c1, c2, 0.94f,
                        offset + new Vector3(0f, 1.45f * s, -0.35f * s), Quaternion.Euler(90f, 0f, 0f), Vector3.one * (1.22f * s), Vector3.up, 42f);
                    AddPart("Topo_VerticalNebula", DiscMesh(), false, 4f, c2, c1, 0.72f,
                        offset + new Vector3(0f, 1.45f * s, -0.30f * s), Quaternion.Euler(90f, 0f, 0f), Vector3.one * (0.98f * s), Vector3.up, -74f);
                    break;
                case 3: // 3-Axis Orthogonal Astrolabe Cage
                    AddPart("Topo_AstroX", DiscMesh(), false, 2f, c1, c2, 0.82f, offset + new Vector3(0f, 1.25f * s, 0f), Quaternion.identity, Vector3.one * (1.15f * s), Vector3.up, 52f);
                    AddPart("Topo_AstroY", DiscMesh(), false, 2f, c2, c1, 0.76f, offset + new Vector3(0f, 1.25f * s, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one * (1.05f * s), Vector3.up, -60f);
                    AddPart("Topo_AstroZ", DiscMesh(), false, 2f, c1, c2, 0.72f, offset + new Vector3(0f, 1.25f * s, 0f), Quaternion.Euler(90f, 90f, 0f), Vector3.one * (0.96f * s), Vector3.up, 72f);
                    break;
                case 4: // Ascending Dual Silk Ribbon Helix
                    AddPart("Topo_SilkA", VortexRibbonMesh(), false, 1f, c1, c2, 0.84f, offset, Quaternion.identity, Vector3.one * (1.05f * s), Vector3.up, 135f);
                    AddPart("Topo_SilkB", VortexRibbonMesh(), false, 1f, c2, c1, 0.68f, offset, Quaternion.Euler(0, 60, 0), Vector3.one * (0.85f * s), Vector3.up, -110f);
                    break;
                case 5: // Six points around the seal, expressed in the casting element.
                    AddPart("Topo_HexBase", DiscMesh(), false, 2f, c2, c1, 0.86f, offset + new Vector3(0f, 0.05f, 0f), Quaternion.identity, Vector3.one * (1.28f * s), Vector3.up, -30f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        var position = offset + new Vector3(Mathf.Cos(a)*s,.06f*s,Mathf.Sin(a)*s);
                        if (spec.primaryElement==1 || spec.primaryElement==10)
                        {
                            AddPart("Topo_HexPillar_" + i, CrystalSpireMesh(), true, 0f, c1, Color.Lerp(c1,c2,.22f), .76f,
                                position, Quaternion.Euler(12f,-a*Mathf.Rad2Deg,0f),Vector3.one*(.17f*s),Vector3.up,0);
                        }
                        else
                        {
                            var glint = Color.Lerp(c1, Color.white, .35f);
                            AddPart("Topo_HexCurrent_" + i, CrescentBladeMesh(), false, 3f, c1, glint, .74f,
                                position,Quaternion.Euler(8f,90f-a*Mathf.Rad2Deg,0),new Vector3(.29f,.10f,.22f)*s,
                                Vector3.up,58f,.07f*s,a,1.6f);
                        }
                    }
                    break;
                case 6: // 4 Orbiting Celestial Moons + Equatorial Nebula
                    AddPart("Topo_Nebula", DiscMesh(), false, 4f, c1, c2, 0.82f, offset + new Vector3(0f, 1.1f * s, 0f), Quaternion.Euler(14f, 0f, -10f), Vector3.one * (1.26f * s), Vector3.up, 55f);
                    for (int i = 0; i < 4; i++)
                        AddPart("Topo_Moon_" + i, AstralCometMesh(), true, 0f, i % 2 == 0 ? c2 : c1, c1, 0.95f,
                            offset + new Vector3(0f, (0.95f + (i % 2) * 0.45f) * s, 0f), Quaternion.Euler(20f * i, i * 90f, 0f), Vector3.one * (0.22f * s),
                            Vector3.up, 160f, 1.08f * s, i * Mathf.PI * 0.5f, 2.2f);
                    break;
                case 7: // Jagged Lightning Crown Base + Cross-Slash Blades
                    AddPart("Topo_CrownBase", ThunderCrownMesh(), false, 3f, c2, c1, 0.78f, offset + new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.one * (0.95f * s), Vector3.up, 64f);
                    AddPart("Topo_SlashArc", CrescentBladeMesh(), false, 3f, c1, c2, 0.88f, offset + new Vector3(0f, 1.35f * s, 0f), Quaternion.Euler(24f, 0f, -20f), Vector3.one * (1.12f * s), Vector3.up, -210f);
                    break;
            }
        }

        /// <summary>8 种空间阵型修饰器：按 spec.formation 改变周边雕塑护卫的数量、对称度与轨道运动学，杜绝视觉雷同！</summary>
        void ApplyFormation(int formation, int secElement, Color c1, Color c2, float s, Vector3 offset)
        {
            Mesh accent = AccentMeshForElement(secElement);
            float style = ShaderStyleForElement(secElement);
            int formIdx = formation % SpellVfxCatalog.FormationCount;
            if (formIdx == 0) return; // Single Monument — pure hero silhouette

            int count = formIdx == 1 ? 2 : (formIdx == 2 ? 3 : (formIdx == 3 ? 4 : (formIdx == 4 ? 5 : (formIdx == 5 ? 6 : (formIdx == 6 ? 8 : 5)))));
            float radius = (formIdx >= 5 ? 1.15f : 0.92f) * s;
            float miniScale = (count <= 3 ? .17f : (count <= 5 ? .13f : .105f)) * s;

            for (int i = 0; i < count; i++)
            {
                float frac = i / (float)count;
                float ang = frac * Mathf.PI * 2f;
                float h = formIdx == 7
                    ? (0.45f + frac * 1.85f) * s // Ascending Helix Cascade!
                    : (formIdx == 1 ? 1.25f * s : (0.75f + (i % 2) * 0.55f) * s);
                float tilt = formIdx == 6 ? 52f : (formIdx == 4 ? 28f : 16f);
                Quaternion rot = Quaternion.Euler(tilt, -ang * Mathf.Rad2Deg + 90f, 0f);
                AddPart($"FormSatellite_{i}", accent, false, style, Color.Lerp(c1,c2,.28f), c1, .72f,
                    offset + new Vector3(Mathf.Cos(ang) * radius, h, Mathf.Sin(ang) * radius),
                    rot, Vector3.one * miniScale, Vector3.up, (i % 2 == 0 ? 115f : -115f),
                    radius * 0.25f, ang, formIdx == 7 ? 3.2f : 1.8f);
            }
        }

        void BuildForm(SpellFormKind formKind, Color c1, Color c2, float s, Vector3 offset, float elemStyle)
        {
            switch (formKind)
            {
                case SpellFormKind.Dragon:
                    AddPart("SculptedDragonCore", DragonMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 1.35f * s, 0f), Quaternion.Euler(6f, 45f, -5f), Vector3.one * (0.78f * s), Vector3.up, 22f);
                    AddPart("DragonAura", DragonMesh(), false, elemStyle, c2, c1, 0.34f, offset + new Vector3(0f, 1.35f * s, 0f), Quaternion.Euler(6f, 45f, -5f), Vector3.one * (0.84f * s), Vector3.up, 22f);
                    break;
                case SpellFormKind.Pillar:
                    AddPart("VortexCore", VortexMesh(), false, 1f, c1, c2, 0.92f, offset, Quaternion.identity, new Vector3(0.42f, 1.05f, 0.42f) * s, Vector3.up, 180f);
                    AddPart("VortexMid", VortexMesh(), false, elemStyle, c2, c1, 0.66f, offset, Quaternion.Euler(0, 45, 0), new Vector3(0.74f, 0.98f, 0.74f) * s, Vector3.up, -125f);
                    AddPart("VortexOuter", VortexMesh(), false, 1f, c1, c2, 0.44f, offset, Quaternion.Euler(0, 95, 0), new Vector3(1.06f, 0.92f, 1.06f) * s, Vector3.up, 80f);
                    break;
                case SpellFormKind.MeteorRain:
                    AddPart("SkyMandalaGate", DiscMesh(), false, 2f, c1, c2, 0.98f, offset + new Vector3(0f, 2.75f * s, 0f), Quaternion.Euler(14f, 0f, 0f), Vector3.one * (1.22f * s), Vector3.up, 44f);
                    for (int i = 0; i < 5; i++)
                    {
                        float ang = i * 1.2566f;
                        float rad = (i == 0 ? 0.05f : 0.48f) * s;
                        Vector3 mp = offset + new Vector3(Mathf.Cos(ang) * rad, (0.72f + i * 0.38f) * s, Mathf.Sin(ang) * rad);
                        AddPart("Meteor_" + i, i % 2 == 0 ? AstralCometMesh() : CrystalSpireMesh(), true, 0f, c1, c2, 1f,
                            mp, Quaternion.Euler(162f, ang * Mathf.Rad2Deg, 14f), Vector3.one * ((i == 0 ? 0.36f : 0.24f) * s), Vector3.up, 190f, 0, 0, 0, 1.7f);
                    }
                    break;
                case SpellFormKind.AegisDome:
                    AddPart("AstralDome", HexDomeMesh(), false, 5f, c1, c2, 0.64f, offset + new Vector3(0f, 0.05f, 0f), Quaternion.identity, Vector3.one * (1.14f * s), Vector3.up, 20f);
                    AddPart("AegisFront", DiscMesh(), false, 2f, c2, c1, 0.92f, offset + new Vector3(0f, 1.05f * s, 0.88f * s), Quaternion.Euler(90f, 0f, 0f), Vector3.one * (0.74f * s), Vector3.up, -55f);
                    break;
                case SpellFormKind.SwordArray:
                    for (int i = 0; i < 9; i++)
                    {
                        float f = (i - 4f) / 4f;
                        float ang = f * 68f;
                        Vector3 sp = offset + new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * 1.02f * s, 1.12f * s + Mathf.Cos(ang * Mathf.Deg2Rad) * 0.58f * s, (i % 2) * 0.14f * s);
                        Quaternion sr = Quaternion.Euler(12f, 0f, -ang * 0.65f);
                        AddPart("RunicSword_" + i, SwordMesh(), true, 0f, i % 2 == 0 ? c1 : c2, c2, 1f, sp, sr, Vector3.one * ((i == 4 ? 1.16f : 0.92f) * s), Vector3.up, 0f);
                    }
                    break;
                case SpellFormKind.Singularity:
                    AddPart("EventHorizon", OrbMesh(), true, 0f, new Color(0.02f, 0.015f, 0.05f), c2, 1f, offset + new Vector3(0f, 1.38f * s, 0f), Quaternion.identity, Vector3.one * (0.60f * s), Vector3.up, 40f, 0, 0, 0, 0, 0.08f);
                    AddPart("AccretionA", DiscMesh(), false, 4f, c1, c2, 0.98f, offset + new Vector3(0f, 1.38f * s, 0f), Quaternion.Euler(26f, 0f, -15f), Vector3.one * (1.36f * s), Vector3.up, 115f);
                    AddPart("AccretionB", DiscMesh(), false, 4f, c2, c1, 0.78f, offset + new Vector3(0f, 1.38f * s, 0f), Quaternion.Euler(-62f, 35f, 14f), Vector3.one * (0.96f * s), Vector3.up, -88f);
                    break;
                case SpellFormKind.SeraphWings:
                    AddPart("SeraphWingsCore", WingsMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.35f * s, 0f), Quaternion.identity, Vector3.one * (1.04f * s), Vector3.up, 0f);
                    AddPart("SeraphWingsGlow", WingsMesh(), false, elemStyle, c2, c1, 0.38f, offset + new Vector3(0f, 0.35f * s, 0f), Quaternion.identity, Vector3.one * (1.10f * s), Vector3.up, 0f);
                    break;
                case SpellFormKind.LotusBloom:
                    AddPart("SculptedLotusCore", LotusMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.06f, 0f), Quaternion.identity, Vector3.one * (1.06f * s), Vector3.up, 18f);
                    AddPart("SculptedLotusSheen", LotusMesh(), false, 5f, c2, c1, 0.56f, offset + new Vector3(0f, 0.08f, 0f), Quaternion.identity, Vector3.one * (1.13f * s), Vector3.up, 18f);
                    break;
                case SpellFormKind.ChronoHourglass:
                    AddPart("HourglassCore", HourglassMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 1.38f * s, 0f), Quaternion.Euler(10f, 0f, -8f), Vector3.one * (1.00f * s), Vector3.up, 28f);
                    AddPart("HourglassAura", HourglassMesh(), false, 5f, c2, c1, 0.42f, offset + new Vector3(0f, 1.38f * s, 0f), Quaternion.Euler(10f, 0f, -8f), Vector3.one * (1.06f * s), Vector3.up, 28f);
                    break;
                case SpellFormKind.CosmicOrrery:
                    AddPart("OrreryCore", OrreryMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 1.48f * s, 0f), Quaternion.Euler(18f, 20f, -12f), Vector3.one * (0.94f * s), Vector3.up, 34f);
                    AddPart("OrreryNebula", DiscMesh(), false, 4f, c2, c1, 0.76f, offset + new Vector3(0f, 1.48f * s, 0f), Quaternion.Euler(18f, 20f, -12f), Vector3.one * (1.28f * s), Vector3.up, -60f);
                    break;
                case SpellFormKind.CrystalEruption:
                    AddPart("CrystalCore", CrystalSpireMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.02f, 0f), Quaternion.identity, Vector3.one * (1.06f * s), Vector3.up, 0f);
                    AddPart("CrystalShell", CrystalSpireMesh(), false, 5f, c2, c1, 0.50f, offset + new Vector3(0f, 0.04f, 0f), Quaternion.identity, Vector3.one * (1.12f * s), Vector3.up, 0f);
                    break;
                case SpellFormKind.CrescentBlade:
                    Color cuttingEdge = Color.Lerp(c1, Color.white, .52f);
                    AddPart("BladeArcA", CrescentBladeMesh(), false, 3f, c1, cuttingEdge, .94f, offset + Vector3.up * (.9f * s), Quaternion.Euler(22f, -25f, 32f), Vector3.one * (.98f * s), Vector3.up, 220f);
                    AddPart("BladeArcB", CrescentBladeMesh(), false, 3f, cuttingEdge, Color.Lerp(c1,c2,.22f), .84f, offset + Vector3.up * (1.09f * s), Quaternion.Euler(-24f, 155f, -35f), Vector3.one * (.83f * s), Vector3.up, -260f);
                    break;
                // ==================== 8 套全新 Blender 雕塑原型 ====================
                case SpellFormKind.SkyHalberd:
                    for (int i = 0; i < 5; i++)
                    {
                        float f = (i - 2f) / 2f;
                        float ang = f * 42f;
                        Vector3 hp = offset + new Vector3(f * 0.78f * s, (0.35f + (1f - Mathf.Abs(f)) * 0.45f) * s, Mathf.Abs(f) * 0.25f * s);
                        AddPart("SkyHalberd_" + i, HalberdMesh(), true, 0f, i % 2 == 0 ? c1 : c2, c2, 1f, hp, Quaternion.Euler(14f, 0f, -ang * 0.55f), Vector3.one * ((i == 2 ? 1.15f : 0.88f) * s), Vector3.up, 0f);
                    }
                    break;
                case SpellFormKind.ThunderCrown:
                    AddPart("ThunderCrownCore", ThunderCrownMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.28f * s, 0f), Quaternion.identity, Vector3.one * (1.08f * s), Vector3.up, 55f);
                    AddPart("ThunderCrownArc", ThunderCrownMesh(), false, 3f, c2, c1, 0.62f, offset + new Vector3(0f, 0.35f * s, 0f), Quaternion.Euler(0, 22.5f, 0), Vector3.one * (1.18f * s), Vector3.up, -75f);
                    break;
                case SpellFormKind.DimensionalGate:
                    AddPart("GateArchCore", DimensionalGateMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.05f, 0f), Quaternion.identity, Vector3.one * (1.08f * s), Vector3.up, 0f);
                    AddPart("GateVortex", DiscMesh(), false, 4f, c2, c1, 0.94f, offset + new Vector3(0f, 1.18f * s, 0.04f), Quaternion.Euler(90f, 0f, 0f), Vector3.one * (0.78f * s), Vector3.up, 110f);
                    break;
                case SpellFormKind.RunicChainCage:
                    AddPart("ChainCageCore", RunicChainCageMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.05f, 0f), Quaternion.identity, Vector3.one * (1.06f * s), Vector3.up, 28f);
                    AddPart("ChainCageGlow", RunicChainCageMesh(), false, elemStyle, c2, c1, 0.52f, offset + new Vector3(0f, 0.06f, 0f), Quaternion.Euler(0, 30f, 0), Vector3.one * (1.12f * s), Vector3.up, -28f);
                    break;
                case SpellFormKind.PhoenixCrest:
                    AddPart("PhoenixCore", PhoenixCrestMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.45f * s, 0f), Quaternion.Euler(8f, 0f, 0f), Vector3.one * (1.12f * s), Vector3.up, 14f);
                    AddPart("PhoenixPlumeGlow", PhoenixCrestMesh(), false, 0f, c2, c1, 0.48f, offset + new Vector3(0f, 0.48f * s, 0f), Quaternion.Euler(8f, 0f, 0f), Vector3.one * (1.20f * s), Vector3.up, 14f);
                    break;
                case SpellFormKind.SanctuaryBell:
                    AddPart("BellCore", SanctuaryBellMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.55f * s, 0f), Quaternion.Euler(0f, 0f, 6f), Vector3.one * (1.04f * s), Vector3.up, 26f, 0, 0, 0, 0, 0.06f);
                    AddPart("BellWaveA", DiscMesh(), false, 2f, c2, c1, 0.88f, offset + new Vector3(0f, 0.65f * s, 0f), Quaternion.identity, Vector3.one * (1.25f * s), Vector3.up, -52f);
                    break;
                case SpellFormKind.AstralComet:
                    AddPart("CometCore", AstralCometMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 1.05f * s, 0f), Quaternion.Euler(22f, 35f, -15f), Vector3.one * (1.05f * s), Vector3.up, 85f);
                    AddPart("CometHalo", AstralCometMesh(), false, 4f, c2, c1, 0.46f, offset + new Vector3(0f, 1.05f * s, 0f), Quaternion.Euler(-18f, 120f, 12f), Vector3.one * (1.16f * s), Vector3.up, -65f);
                    break;
                case SpellFormKind.VortexRibbon:
                    AddPart("RibbonCoreA", VortexRibbonMesh(), true, 0f, c1, c2, 1f, offset + new Vector3(0f, 0.05f, 0f), Quaternion.identity, Vector3.one * (1.05f * s), Vector3.up, 140f);
                    AddPart("RibbonCoreB", VortexRibbonMesh(), false, 1f, c2, c1, 0.72f, offset + new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0, 60f, 0), Vector3.one * (1.18f * s), Vector3.up, -110f);
                    break;
                // ==================== 28 套独立程序化 3D 建筑/兵器/生物/星象雕塑（共 48 套独立轮廓！） ====================
                default:
                {
                    int fid = Mathf.Clamp((int)formKind, 20, SpellVfxCatalog.FormCount - 1);
                    Mesh forged = SpellSculptureForge.GetSculpture(fid);
                    bool spinZ = (fid == 23 || fid == 29 || fid == 34 || fid == 36); // ClockworkGear / Snowflake / Chakram / Compass spin face-on!
                    Vector3 axis = spinZ ? Vector3.forward : Vector3.up;
                    float spd = spinZ ? 46f : ((fid == 20 || fid == 35 || fid == 46) ? 14f : 34f);
                    AddPart("ForgedCore_" + fid, forged, true, 0f, c1, c2, 1f,
                        offset + new Vector3(0f, 0.06f * s, 0f), Quaternion.identity, Vector3.one * (0.98f * s), axis, spd);
                    AddPart("ForgedAura_" + fid, forged, false, elemStyle, c2, c1, 0.44f,
                        offset + new Vector3(0f, 0.08f * s, 0f), Quaternion.identity, Vector3.one * (1.06f * s), axis, spd);
                    break;
                }
            }
        }

        void Setup(SpellVfxSpec vfxSpec, bool isShowcase, Transform follow, float duration, bool bookPlayback=false, bool bookFlight=false)
        {
            spec = vfxSpec;
            showcase = isShowcase;
            followTarget = follow;
            flying = follow!=null || bookFlight;
            life = duration;
            if(SpellSignature.Supports(spec))
            {
                signature=new SpellSignature(transform,spec,flying);
                if(!bookPlayback)SpellForms.Register(gameObject);
                signature.Sample(isShowcase&&!bookPlayback?.36f:0,1);
                return;
            }

            Color c1 = SpellVfxCatalog.ElementColor(spec.primaryElement);
            Color c2 = SpellVfxCatalog.ElementColor(spec.secondaryElement);
            float s = Mathf.Clamp(spec.scale, 0.65f, 1.38f);
            float elemStyle = ShaderStyleForElement(spec.primaryElement);

            // 1. Primary Sculpted 3D Hero Form (20 distinct archetypes)
            arrival=flying ? 0 : .095f;
            BuildForm((SpellFormKind)Mathf.Clamp(spec.primaryForm, 0, SpellVfxCatalog.FormCount - 1), c1, c2, s, Vector3.zero, elemStyle);

            // 2. Distinct Seal Topology (8 architectural seal geometries — no repetitive flat disc!)
            arrival=0;layerOpacity=.55f;
            BuildSealTopology(spec.sealTopology, c1, c2, s, Vector3.zero);

            // 3. Spatial Formation Satellites (8 distinct symmetry layouts when full impact/showcase!)
            arrival=.18f;layerOpacity=.65f;
            if (!flying)
                ApplyFormation(spec.formation, spec.secondaryElement, c1, c2, s, Vector3.zero);

            // 4. 16-Element Distinct Particle Physics Signature!
            arrival=.22f;layerOpacity=.78f;
            if (!bookPlayback) SpawnElementalParticles(spec.primaryElement, c1, c2, s);

            // 5. Dual-Form Chain Layer
            if (spec.chainMod == (int)SpellChainMod.DoubleMandala)
            {
                AddPart("ChainUpperMandala", DiscMesh(), false, 2f, c2, c1, 0.80f,
                    new Vector3(0f, 0.34f * s, 0f), Quaternion.identity, Vector3.one * (1.36f * s), Vector3.up, -68f);
            }
            else if (!bookPlayback && spec.secondaryForm >= 0 && spec.secondaryForm != spec.primaryForm && showcase)
            {
                BuildForm((SpellFormKind)Mathf.Clamp(spec.secondaryForm, 0, SpellVfxCatalog.FormCount - 1), c2, c1, s * 0.70f, new Vector3(0f, 0.06f, 0f), ShaderStyleForElement(spec.secondaryElement));
            }

            if (bookPlayback) return;
            var lgo = new GameObject("SpellVfxLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(0f, 1.2f * s, 0f);
            glowLight = lgo.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = Color.Lerp(c1, c2, 0.4f);
            baseLightIntensity = 4.2f * s;
            glowLight.intensity = baseLightIntensity;
            glowLight.range = 8.5f * s;
            glowLight.shadows = LightShadows.None;

            SpellForms.Register(gameObject);
            if(!showcase)SampleParts(0,1);
        }

        void Update()
        {
            if (showcase) return;
            float dt = Time.deltaTime;
            age += dt;
            if(flying && !followTarget) { SpellForms.Despawn(this);return; }
            if (followTarget) { transform.position = followTarget.position; transform.rotation = followTarget.rotation; }
            float fade = 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(life*.68f,life,age));

            if (!spawnedSecondary && followTarget == null && spec.secondaryForm >= 0 && spec.secondaryForm != spec.primaryForm && age >= 0.22f)
            {
                spawnedSecondary = true;
                SpawnImpact(SecondarySpec(spec), transform.position, transform.forward);
            }

            SampleParts(age,fade);
            if (glowLight) glowLight.intensity = baseLightIntensity * fade;
            if (age >= life) SpellForms.Despawn(this);
        }

        public void SampleParts(float seconds,float fade)
        {
            if(signature!=null){signature.Sample(seconds,fade);return;}
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (!p.tr) continue;
                if (Mathf.Abs(p.spinSpeed) > 0.01f) p.tr.localRotation=p.baseRotation*Quaternion.AngleAxis(p.spinSpeed*seconds,p.spinAxis);
                if (p.orbitRadius > 0.001f)
                {
                    float a = p.orbitPhase + seconds * p.orbitSpeed;
                    p.tr.localPosition = p.basePos + new Vector3(Mathf.Cos(a) * p.orbitRadius, Mathf.Sin(a * 1.4f) * 0.14f, Mathf.Sin(a) * p.orbitRadius);
                }
                else if (p.fallSpeed > 0.001f)
                {
                    float y = Mathf.Repeat(p.basePos.y - seconds * p.fallSpeed, 2.75f);
                    p.tr.localPosition = new Vector3(p.basePos.x, y, p.basePos.z);
                }
                float reveal=Mathf.SmoothStep(0,1,(seconds-p.arrival)/(flying?.10f:.24f));
                p.tr.localScale=p.baseScale*((1+Mathf.Sin(seconds*12f)*p.pulseAmp)*Mathf.Lerp(.62f,1,reveal));
                if (p.mr && p.mpb != null)
                {
                    p.mr.enabled=reveal>.003f && fade>.002f;
                    p.mpb.SetFloat(AlphaId, p.alphaScale * fade*reveal);
                    p.mr.SetPropertyBlock(p.mpb);
                }
            }
        }

        internal static SpellVfxSpec SecondarySpec(SpellVfxSpec spec)
        {
            int primary = spec.primaryElement;
            spec.primaryElement = spec.secondaryElement;
            spec.secondaryElement = primary;
            spec.primaryForm = spec.secondaryForm;
            spec.secondaryForm = -1;
            spec.formation = (spec.formation + 3) % SpellVfxCatalog.FormationCount;
            spec.sealTopology = (spec.sealTopology + 2) % SpellVfxCatalog.SealTopologyCount;
            spec.scale *= .84f;
            return spec;
        }

        static SpellVfxSpec FlightSpec(SpellVfxSpec spec)
        {
            spec.scale *= .45f;
            spec.secondaryForm = -1;
            return spec;
        }

        internal static CompositeSpellVfx BookForm(Transform host,SpellVfxSpec spec,bool flight=false)
        {
            var go=new GameObject("Spell form");
            go.transform.SetParent(host,false);
            var vfx=go.AddComponent<CompositeSpellVfx>();
            vfx.Setup(flight?FlightSpec(spec):spec,true,null,1.85f,true,flight);
            if(flight)go.transform.localScale=Vector3.one*.39f;
            return vfx;
        }

        void OnDestroy() => SpellForms.Unregister(gameObject);

        public static CompositeSpellVfx SpawnFlight(SpellVfxSpec spec, Transform projectile)
        {
            var go = new GameObject("VFX Flight · " + spec.name);
            go.transform.SetPositionAndRotation(projectile.position, projectile.rotation);
            var vfx = go.AddComponent<CompositeSpellVfx>();
            vfx.Setup(FlightSpec(spec), false, projectile, 2.2f);
            go.transform.localScale=Vector3.one*.39f;
            return vfx;
        }

        public static CompositeSpellVfx SpawnImpact(SpellVfxSpec spec, Vector3 point, Vector3 forward)
        {
            var go = new GameObject("VFX Impact · " + spec.name);
            var dir = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(dir.normalized, Vector3.up));
            var vfx = go.AddComponent<CompositeSpellVfx>();
            vfx.Setup(spec, false, null, 1.85f);
            return vfx;
        }

        public static CompositeSpellVfx SpawnShowcase(Transform host, SpellVfxSpec spec)
        {
            var go = new GameObject("VFX Showcase · " + spec.name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(host, false);
            var vfx = go.AddComponent<CompositeSpellVfx>();
            vfx.Setup(spec, true, null, 99f);
            return vfx;
        }
    }
}
