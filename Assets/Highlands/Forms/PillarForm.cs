using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    /// <summary>柱形飞行前兆：高速旋转的聚能光球，落地后触发四层体积元素漩涡柱。</summary>
    internal sealed class PrecursorForm : MonoBehaviour
    {
        Transform target;
        float age;

        public static void SpawnFlight(Transform projectile, SpellMix mix, SealEffects fx)
        {
            var go = new GameObject("Pillar Precursor");
            go.transform.SetPositionAndRotation(projectile.position, projectile.rotation);
            var pf = go.AddComponent<PrecursorForm>();
            pf.target = projectile;
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.transform.SetParent(go.transform, false);
            orb.transform.localScale = Vector3.one * 0.24f;
            SpellForms.DestroyObject(orb.GetComponent<Collider>());
            var mr = orb.GetComponent<MeshRenderer>();
            mr.sharedMaterial = SpellForms.Material(fx);
            var pb = new MaterialPropertyBlock();
            SpellForms.Paint(pb, mix, 0.95f);
            pb.SetFloat("_Style", 2f);
            mr.SetPropertyBlock(pb);
            SpellForms.SetupRenderer(mr);
            SpellForms.Register(go);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (target) transform.position = target.position;
            else SpellForms.Despawn(this);
            if (age > 2.0f) SpellForms.Despawn(this);
        }

        void OnDestroy() { SpellForms.Unregister(gameObject); }
    }

    /// <summary>
    /// 四层体积元素漩涡柱（水柱/沙暴/火柱）：
    ///   1. 高细分外层双曲螺旋流体漏斗（40x36 网格 + 体积流动泡沫/菲涅尔着色）
    ///   2. 反向旋转内层炽热能量核心束
    ///   3. 三道倾斜扩散法阵/浪花冲击光环
    ///   4. 48 枚环绕上升的水珠/星火粒子群 + 动态点光源
    /// </summary>
    internal sealed class PillarForm : MonoBehaviour
    {
        static readonly int StyleId = Shader.PropertyToID("_Style");
        static Mesh cachedOuterFunnel, cachedInnerCore, cachedRing, cachedDrop;

        SpellMix mix;
        SealEffects fx;
        bool showcase;
        float age, life, scale;

        Transform outerT, innerT;
        readonly List<Transform> ringNodes = new List<Transform>(4);
        readonly List<Transform> dropNodes = new List<Transform>(48);
        readonly List<MeshRenderer> vortexRenderers = new List<MeshRenderer>(4);
        readonly List<MeshRenderer> ringRenderers = new List<MeshRenderer>(56);
        MaterialPropertyBlock outerPaint, corePaint, ringPaint;
        Light glowLight;

        static Mesh BuildFunnelMesh(int rings, int sides, float rBottom, float rMid, float rTop, float height, float twistRad, float fluteAmp, int flutes)
        {
            var verts = new Vector3[(rings + 1) * (sides + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new List<int>(rings * sides * 6);

            for (int i = 0; i <= rings; i++)
            {
                float v = i / (float)rings;
                float y = v * height;
                // Graceful hourglass-to-geyser flare curve
                float rBase = Mathf.Lerp(rBottom, rMid, Mathf.SmoothStep(0f, 0.45f, v));
                rBase = Mathf.Lerp(rBase, rTop, Mathf.Pow(v, 1.85f));
                float swirlX = Mathf.Sin(v * 5.2f) * 0.10f * v;
                float swirlZ = Mathf.Cos(v * 4.6f) * 0.10f * v;

                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides;
                    float ang = u * Mathf.PI * 2f + v * twistRad;
                    float flute = 1f + fluteAmp * Mathf.Sin(flutes * ang - v * 9f) * Mathf.Sin(v * Mathf.PI);
                    float r = rBase * flute;
                    int idx = i * (sides + 1) + s;
                    Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    verts[idx] = new Vector3(swirlX, y, swirlZ) + radial * r;
                    norms[idx] = (radial + Vector3.up * 0.15f).normalized;
                    uvs[idx] = new Vector2(u, v);
                    cols[idx] = Color.white;
                }
            }
            for (int i = 0; i < rings; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = i * (sides + 1) + s;
                    int b = a + 1;
                    int c = a + sides + 1;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
            var m = new Mesh { name = "VortexFunnel", hideFlags = HideFlags.DontSave };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh BuildRingMesh(int segs, float rIn, float rOut)
        {
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new List<int>(segs * 6);
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                int idx = i * 2;
                verts[idx]     = new Vector3(cx * rIn, 0f, cz * rIn);
                verts[idx + 1] = new Vector3(cx * rOut, 0.04f, cz * rOut);
                norms[idx] = norms[idx + 1] = Vector3.up;
                uvs[idx] = new Vector2(u, 0f);
                uvs[idx + 1] = new Vector2(u, 1f);
                cols[idx] = cols[idx + 1] = Color.white;
                if (i < segs)
                {
                    tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                    tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
                }
            }
            var m = new Mesh { name = "ArcaneRing", hideFlags = HideFlags.DontSave };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetColors(cols);
            m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        static Mesh GetDropMesh()
        {
            if (cachedDrop) return cachedDrop;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cachedDrop = tmp.GetComponent<MeshFilter>().sharedMesh;
            SpellForms.DestroyObject(tmp);
            return cachedDrop;
        }

        void Setup(SpellMix newMix, SealEffects effects, Material material, bool still)
        {
            mix = newMix;
            fx = effects;
            showcase = still;
            scale = 0.88f + 0.16f * Mathf.Clamp(mix.power, 1, 3);
            life = 1.75f;

            if (!cachedOuterFunnel) cachedOuterFunnel = BuildFunnelMesh(36, 36, 0.56f, 0.42f, 1.15f, 3.65f, 3.8f, 0.14f, 5);
            if (!cachedInnerCore)   cachedInnerCore   = BuildFunnelMesh(28, 24, 0.22f, 0.18f, 0.46f, 3.45f, -5.2f, 0.08f, 3);
            if (!cachedRing)        cachedRing        = CompositeSpellVfx.DiscMesh();

            outerPaint = new MaterialPropertyBlock();
            corePaint  = new MaterialPropertyBlock();
            ringPaint  = new MaterialPropertyBlock();

            // 1. Outer Swirling Hydro/Elemental Funnel
            var outerGo = new GameObject("Vortex Outer Funnel");
            outerT = outerGo.transform;
            outerT.SetParent(transform, false);
            outerT.localScale = Vector3.one * scale;
            outerGo.AddComponent<MeshFilter>().sharedMesh = cachedOuterFunnel;
            var or = outerGo.AddComponent<MeshRenderer>();
            or.sharedMaterial = material;
            SpellForms.SetupRenderer(or);
            vortexRenderers.Add(or);

            // 2. Inner High-Velocity Luminous Core Spiral
            var innerGo = new GameObject("Vortex Inner Core");
            innerT = innerGo.transform;
            innerT.SetParent(transform, false);
            innerT.localScale = Vector3.one * scale;
            innerGo.AddComponent<MeshFilter>().sharedMesh = cachedInnerCore;
            var ir = innerGo.AddComponent<MeshRenderer>();
            ir.sharedMaterial = material;
            SpellForms.SetupRenderer(ir);
            vortexRenderers.Add(ir);

            // 3. Three Rising Tilted Arcane Shockwave & Splash Rings
            float[] rHeights = { 0.06f, 0.78f, 1.75f, 2.65f };
            float[] rScales  = { 1.12f, 0.72f, 0.86f, 1.08f };
            for (int i = 0; i < rHeights.Length; i++)
            {
                var rGo = new GameObject("VortexRing_" + i);
                rGo.transform.SetParent(transform, false);
                rGo.transform.localPosition = Vector3.up * (rHeights[i] * scale);
                rGo.transform.localRotation = Quaternion.Euler(i == 0 ? 0f : (i % 2 == 0 ? 11f : -12f), i * 54f, i == 0 ? 0f : 8f);
                rGo.transform.localScale = Vector3.one * (rScales[i] * scale);
                rGo.AddComponent<MeshFilter>().sharedMesh = cachedRing;
                var rr = rGo.AddComponent<MeshRenderer>();
                rr.sharedMaterial = material;
                SpellForms.SetupRenderer(rr);
                ringNodes.Add(rGo.transform);
                ringRenderers.Add(rr);
            }

            // 4. 32 Soft Glowing Star-Bokeh Water Droplets / Arcane Sparks orbiting the column!
            var dropMesh = CompositeSpellVfx.DiscMesh();
            for (int i = 0; i < 32; i++)
            {
                float f = i / 31f;
                var dGo = new GameObject("VortexDrop_" + i);
                dGo.transform.SetParent(transform, false);
                float ang = f * 24f + (i % 3) * 2.1f;
                float h = (0.20f + f * 3.35f) * scale;
                float rad = Mathf.Lerp(0.68f, 1.38f, Mathf.Pow(f, 1.15f)) * scale + ((i * 19) % 7) * 0.04f;
                dGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
                dGo.transform.localRotation = Quaternion.Euler(90f, ang * Mathf.Rad2Deg, 0f);
                float s = Mathf.Lerp(0.14f, 0.06f, f) * (0.75f + ((i * 29) % 10) * 0.06f);
                dGo.transform.localScale = Vector3.one * s;
                dGo.AddComponent<MeshFilter>().sharedMesh = dropMesh;
                var dr = dGo.AddComponent<MeshRenderer>();
                dr.sharedMaterial = material;
                SpellForms.SetupRenderer(dr);
                dropNodes.Add(dGo.transform);
                ringRenderers.Add(dr);
            }

            // 5. Dynamic Glow Light illuminating the desert sand beneath the pillar
            var lGo = new GameObject("Pillar Glow Light");
            lGo.transform.SetParent(transform, false);
            lGo.transform.localPosition = Vector3.up * (1.2f * scale);
            glowLight = lGo.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = Color.Lerp(SpellForms.TintOf(mix), Color.white, 0.25f);
            glowLight.intensity = 4.5f * scale;
            glowLight.range = 9.0f;
            glowLight.shadows = LightShadows.None;

            ApplyPaint(1f);
            SpellForms.Register(gameObject);
        }

        void ApplyPaint(float alpha)
        {
            SpellForms.Paint(outerPaint, mix, alpha * 0.74f);
            outerPaint.SetFloat(StyleId, 1f);
            if (vortexRenderers.Count > 0 && vortexRenderers[0]) vortexRenderers[0].SetPropertyBlock(outerPaint);

            SpellForms.Paint(corePaint, mix, alpha * 0.68f);
            corePaint.SetFloat(StyleId, 1f);
            corePaint.SetColor("_Hot", Color.Lerp(SpellForms.TintOf(mix), Color.white, 0.65f) * 1.35f);
            if (vortexRenderers.Count > 1 && vortexRenderers[1]) vortexRenderers[1].SetPropertyBlock(corePaint);

            SpellForms.Paint(ringPaint, mix, alpha * 0.92f);
            ringPaint.SetFloat(StyleId, 2f);
            var sparkPaint = new MaterialPropertyBlock();
            SpellForms.Paint(sparkPaint, mix, alpha * 0.90f);
            sparkPaint.SetFloat(StyleId, 6f);
            for (int i = 0; i < ringRenderers.Count; i++)
                if (ringRenderers[i]) ringRenderers[i].SetPropertyBlock(i < ringNodes.Count ? ringPaint : sparkPaint);

            if (glowLight) glowLight.intensity = 4.5f * scale * alpha;
        }

        void Update()
        {
            if (showcase) return;
            float dt = Time.deltaTime;
            age += dt;
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.24f));
            float fade = 1f - Mathf.SmoothStep(life * 0.65f, life, age);

            if (outerT)
            {
                outerT.localRotation = Quaternion.Euler(0f, age * 210f, 0f);
                outerT.localScale = new Vector3(scale, scale * rise, scale);
            }
            if (innerT)
            {
                innerT.localRotation = Quaternion.Euler(0f, -age * 340f, 0f);
                innerT.localScale = new Vector3(scale, scale * rise, scale);
            }
            for (int i = 0; i < ringNodes.Count; i++)
                ringNodes[i].Rotate(0f, (i % 2 == 0 ? 150f : -190f) * dt, 0f, Space.Self);

            for (int i = 0; i < dropNodes.Count; i++)
            {
                float f = (i / (float)Mathf.Max(1, dropNodes.Count - 1) + age * 0.65f) % 1f;
                float ang = f * 26f + age * 4.5f + (i % 3) * 2.1f;
                float h = (0.15f + f * 3.45f) * scale * rise;
                float rad = Mathf.Lerp(0.65f, 1.38f, Mathf.Pow(f, 1.2f)) * scale;
                dropNodes[i].localPosition = new Vector3(Mathf.Cos(ang) * rad, h, Mathf.Sin(ang) * rad);
            }

            ApplyPaint(fade);
            if (age >= life) SpellForms.Despawn(this);
        }

        void OnDestroy() { SpellForms.Unregister(gameObject); }

        public static void SpawnImpact(Vector3 point, Vector3 direction, SpellMix mix, SealEffects fx)
        {
            var go = new GameObject("Arcane Vortex Pillar");
            go.transform.position = point;
            var pf = go.AddComponent<PillarForm>();
            pf.Setup(mix, fx, SpellForms.Material(fx), false);
        }

        public static void SpawnShowcase(Transform host, SpellMix mix, SealEffects fx, float age)
        {
            var go = new GameObject("Arcane Vortex Pillar Showcase") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(host, false);
            var pf = go.AddComponent<PillarForm>();
            pf.Setup(mix, fx, SpellForms.Material(fx), true);
        }
    }
}
