using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    /// <summary>
    /// 网格拼装器：使用纯托管列表拼装一次性雕塑网格（龙头、环、碎片）。
    /// 每个部件独立累积法线，平面部件自然得到硬边，放样部件得到平滑法线。
    /// 顶点颜色 rgb = 明暗（乘以材质 Tint），a = 溶解；uv0.x = 炽热程度（0..1，着色器在 Tint 与 Hot 间插值）。
    /// </summary>
    internal sealed class FormForge
    {
        readonly List<Vector3> verts = new List<Vector3>(2048);
        readonly List<Vector3> norms = new List<Vector3>(2048);
        readonly List<Color> colors = new List<Color>(2048);
        readonly List<Vector2> uvs = new List<Vector2>(2048);
        readonly List<int> tris = new List<int>(4096);
        int partVerts, partTris;

        void BeginPart() { partVerts = verts.Count; partTris = tris.Count; }

        int Add(Vector3 p, Color c, float heat)
        {
            verts.Add(p); norms.Add(Vector3.zero); colors.Add(c); uvs.Add(new Vector2(heat, 0f));
            return verts.Count - 1;
        }

        void Tri(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }

        void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>按部件计算法线：面法线累加后归一化，部件之间互不影响。</summary>
        void EndPart()
        {
            for (int i = partVerts; i < verts.Count; i++) norms[i] = Vector3.zero;
            for (int i = partTris; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                Vector3 fn = Vector3.Cross(b - a, c - a);
                norms[tris[i]] += fn; norms[tris[i + 1]] += fn; norms[tris[i + 2]] += fn;
            }
            for (int i = partVerts; i < verts.Count; i++)
            {
                Vector3 nn = norms[i];
                norms[i] = nn.sqrMagnitude > 1e-14f ? nn.normalized : Vector3.up;
            }
        }

        /// <summary>单个平面四边形（硬边）。</summary>
        public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color shade, float heat)
        {
            BeginPart();
            int i0 = Add(a, shade, heat), i1 = Add(b, shade, heat), i2 = Add(c, shade, heat), i3 = Add(d, shade, heat);
            Quad(i0, i1, i2, i3);
            EndPart();
        }

        /// <summary>单个三角形（硬边），用于鳍片、棘刺与尾翼。</summary>
        public void FlatTri(Vector3 a, Vector3 b, Vector3 c, Color shade, float heat)
        {
            BeginPart();
            int i0 = Add(a, shade, heat), i1 = Add(b, shade, heat), i2 = Add(c, shade, heat);
            Tri(i0, i1, i2);
            EndPart();
        }

        /// <summary>轴对齐盒子（可旋转），六个面各自硬边。</summary>
        public void Box(Vector3 center, Vector3 half, Quaternion rot, Color shade, float heat)
        {
            Vector3 x = rot * new Vector3(half.x, 0f, 0f);
            Vector3 y = rot * new Vector3(0f, half.y, 0f);
            Vector3 z = rot * new Vector3(0f, 0f, half.z);
            Vector3 c000 = center - x - y - z, c100 = center + x - y - z;
            Vector3 c010 = center - x + y - z, c110 = center + x + y - z;
            Vector3 c001 = center - x - y + z, c101 = center + x - y + z;
            Vector3 c011 = center - x + y + z, c111 = center + x + y + z;
            FlatQuad(c001, c101, c111, c011, shade, heat);                 // +Z
            FlatQuad(c000, c010, c110, c100, shade * 0.74f, heat);         // -Z
            FlatQuad(c101, c100, c110, c111, shade * 0.88f, heat);         // +X
            FlatQuad(c000, c001, c011, c010, shade * 0.82f, heat);         // -X
            FlatQuad(c010, c011, c111, c110, shade, heat);                 // +Y
            FlatQuad(c000, c100, c101, c001, shade * 0.66f, heat);         // -Y
        }

        /// <summary>沿路径的椭圆截面放样管（用于头骨、吻、颈、角、身体等）。</summary>
        public void Tube(Vector3[] path, float[] radii, Color head, Color tail, float heat,
            int sides = 8, bool capEnd = true, float flatten = 1f, float banding = 0f)
        {
            if (path == null || radii == null || path.Length < 2 || path.Length != radii.Length) return;
            int n = path.Length, cols = sides + 1;
            BeginPart();
            Vector3 side = Vector3.right;
            for (int i = 0; i < n; i++)
            {
                Vector3 tangent = i == 0 ? path[1] - path[0]
                    : i == n - 1 ? path[n - 1] - path[n - 2]
                    : path[i + 1] - path[i - 1];
                tangent = tangent.sqrMagnitude > 1e-12f ? tangent.normalized : Vector3.forward;
                side = Vector3.ProjectOnPlane(side, tangent);
                if (side.sqrMagnitude < 1e-6f)
                {
                    Vector3 axis = Mathf.Abs(tangent.y) > 0.93f ? Vector3.right : Vector3.up;
                    side = Vector3.Cross(axis, tangent);
                }
                side.Normalize();
                Vector3 up = Vector3.Cross(tangent, side).normalized;
                float f = n > 1 ? (float)i / (n - 1) : 0f;
                Color shade = Color.Lerp(head, tail, f);
                if (banding > 0f)                                  // 模拟鳞片分节的明暗节奏
                {
                    float band = 1f - banding + banding * Mathf.Abs(Mathf.Cos(i * 1.57f));
                    shade *= band;
                }
                for (int s = 0; s <= sides; s++)
                {
                    float a = Mathf.PI * 2f * s / sides;
                    Vector3 radial = side * Mathf.Cos(a) + up * (Mathf.Sin(a) * flatten);
                    float lit = 0.70f + 0.30f * (0.5f + 0.5f * Mathf.Sin(a));   // 上表面更亮
                    Add(path[i] + radial * radii[i], shade * lit, heat);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < sides; s++)
                    Quad(i * cols + s, i * cols + s + 1, (i + 1) * cols + s + 1, (i + 1) * cols + s);
            if (capEnd)
            {
                int center = Add(path[n - 1], tail, heat);
                int last = (n - 1) * cols;
                for (int s = 0; s < sides; s++) Tri(last + s, last + s + 1, center);
            }
            EndPart();
        }

        /// <summary>锥体（牙齿、角尖、棘刺）。</summary>
        public void Cone(Vector3 baseCenter, Vector3 tip, float radius, Color shade, float heat, int sides = 6)
        {
            Vector3 axis = tip - baseCenter;
            if (axis.sqrMagnitude < 1e-10f) return;
            Vector3 dir = axis.normalized;
            Vector3 refAxis = Mathf.Abs(dir.y) > 0.93f ? Vector3.right : Vector3.up;
            Vector3 side = Vector3.Cross(refAxis, dir).normalized;
            Vector3 up = Vector3.Cross(dir, side).normalized;
            BeginPart();
            int tipIndex = Add(tip, shade, heat);
            var ring = new int[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = Mathf.PI * 2f * s / sides;
                ring[s] = Add(baseCenter + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius, shade * 0.80f, heat);
            }
            for (int s = 0; s < sides; s++) Tri(tipIndex, ring[s], ring[(s + 1) % sides]);
            int center = Add(baseCenter, shade * 0.70f, heat);
            for (int s = 0; s < sides; s++) Tri(center, ring[s], ring[(s + 1) % sides]);
            EndPart();
        }

        /// <summary>低面数球（眼球、鼻翼）。</summary>
        public void Sphere(Vector3 center, float radius, Color shade, float heat, int lon = 10, int lat = 6)
        {
            BeginPart();
            int baseIndex = verts.Count;
            for (int i = 0; i <= lat; i++)
            {
                float phi = Mathf.PI * i / lat;
                float y = Mathf.Cos(phi), r = Mathf.Sin(phi);
                for (int j = 0; j <= lon; j++)
                {
                    float theta = Mathf.PI * 2f * j / lon;
                    Vector3 p = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                    Add(center + p * radius, shade, heat);
                }
            }
            int cols = lon + 1;
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                    Quad(baseIndex + i * cols + j, baseIndex + i * cols + j + 1,
                         baseIndex + (i + 1) * cols + j + 1, baseIndex + (i + 1) * cols + j);
            EndPart();
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// 共享缓存几何：龙头雕塑与飞行前兆碎片。整个进程只构建一次，所有形态复用，不产生资源泄漏。
    /// </summary>
    internal static class FormLib
    {
        static Mesh head, shard;

        /// <summary>雕刻感龙头（本地 +Z 朝前，原点在颅骨中部）。</summary>
        public static Mesh Head
        {
            get { if (!head) head = BuildHead(); return head; }
        }

        /// <summary>飞行中的小碎片（三轴尖刺 + 环），最廉价的前兆体。</summary>
        public static Mesh Shard
        {
            get { if (!shard) shard = BuildShard(); return shard; }
        }

        static Color Bone => new Color(0.95f, 0.965f, 1f, 1f);

        static Mesh BuildHead()
        {
            var f = new FormForge();
            Color bone = Bone, dark = new Color(0.46f, 0.50f, 0.62f, 1f), hot = new Color(1.25f, 1.15f, 1.05f, 1f);

            // 颈 → 颅骨 → 吻部：一根主放样，形成读图最关键的侧影
            f.Tube(
                new[]
                {
                    new Vector3(0f, 0.005f, -0.34f), new Vector3(0f, 0.020f, -0.20f),
                    new Vector3(0f, 0.036f, -0.05f), new Vector3(0f, 0.048f, 0.10f),
                    new Vector3(0f, 0.046f, 0.24f), new Vector3(0f, 0.030f, 0.38f),
                    new Vector3(0f, 0.010f, 0.50f), new Vector3(0f, 0.000f, 0.58f)
                },
                new[] { 0.082f, 0.112f, 0.136f, 0.146f, 0.126f, 0.102f, 0.078f, 0.048f },
                bone, dark, 0.14f, 10, true, 1.10f, 0.16f);

            // 张开的上下颚（下颌前垂，形成可见的啮合与口腔）
            f.Tube(
                new[]
                {
                    new Vector3(0f, -0.100f, 0.035f), new Vector3(0f, -0.146f, 0.220f),
                    new Vector3(0f, -0.192f, 0.350f), new Vector3(0f, -0.186f, 0.465f),
                    new Vector3(0f, -0.152f, 0.560f)
                },
                new[] { 0.074f, 0.080f, 0.068f, 0.048f, 0.026f },
                bone * 0.9f, dark * 0.9f, 0.30f, 8, true, 0.92f);

            // 口腔内的高温薄片：让嘴部在静帧里也能一眼读出“张口”
            f.FlatQuad(
                new Vector3(-0.052f, -0.088f, 0.500f), new Vector3(0.052f, -0.088f, 0.500f),
                new Vector3(0.058f, -0.128f, 0.150f), new Vector3(-0.058f, -0.128f, 0.150f),
                hot, 1f);

            // 眉脊楔块
            f.Box(new Vector3(0.072f, 0.086f, 0.235f), new Vector3(0.030f, 0.024f, 0.082f), Quaternion.Euler(0f, 0f, -14f), bone * 0.95f, 0.22f);
            f.Box(new Vector3(-0.072f, 0.086f, 0.235f), new Vector3(0.030f, 0.024f, 0.082f), Quaternion.Euler(0f, 0f, 14f), bone * 0.95f, 0.22f);

            // 眼球 + 高光点（炽热顶点色）
            f.Sphere(new Vector3(0.108f, 0.052f, 0.300f), 0.040f, new Color(1.05f, 1.0f, 0.96f, 1f), 0.85f, 10, 6);
            f.Sphere(new Vector3(-0.108f, 0.052f, 0.300f), 0.040f, new Color(1.05f, 1.0f, 0.96f, 1f), 0.85f, 10, 6);
            f.Sphere(new Vector3(0.118f, 0.062f, 0.322f), 0.016f, new Color(1.6f, 1.55f, 1.4f, 1f), 1f, 8, 5);
            f.Sphere(new Vector3(-0.118f, 0.062f, 0.322f), 0.016f, new Color(1.6f, 1.55f, 1.4f, 1f), 1f, 8, 5);

            // 后掠主角（两条长而卷的角，标志性轮廓）
            for (int s = -1; s <= 1; s += 2)
            {
                f.Tube(
                    new[]
                    {
                        new Vector3(s * 0.078f, 0.118f, 0.020f), new Vector3(s * 0.104f, 0.186f, -0.060f),
                        new Vector3(s * 0.138f, 0.216f, -0.170f), new Vector3(s * 0.166f, 0.198f, -0.290f),
                        new Vector3(s * 0.182f, 0.160f, -0.400f)
                    },
                    new[] { 0.042f, 0.036f, 0.026f, 0.015f, 0.004f },
                    bone, dark, 0.34f, 8, true, 1f);

                // 颊刺
                f.Cone(new Vector3(s * 0.104f, 0.004f, 0.140f), new Vector3(s * 0.200f, -0.020f, 0.010f), 0.024f, bone * 0.9f, 0.2f, 6);
                f.Cone(new Vector3(s * 0.108f, -0.038f, 0.205f), new Vector3(s * 0.196f, -0.086f, 0.098f), 0.020f, bone * 0.85f, 0.2f, 6);

                // 耳鳍 / 鬃带（两片薄而飘的三角形，静帧中也能看出“风感”）
                f.FlatTri(new Vector3(s * 0.098f, 0.098f, -0.020f), new Vector3(s * 0.212f, 0.196f, -0.212f),
                          new Vector3(s * 0.128f, 0.040f, -0.150f), bone * 0.82f, 0.10f);
                f.FlatTri(new Vector3(s * 0.086f, 0.040f, -0.060f), new Vector3(s * 0.196f, 0.096f, -0.268f),
                          new Vector3(s * 0.090f, -0.040f, -0.190f), bone * 0.78f, 0.08f);

                // 上颚与下颚牙齿
                for (int t = 0; t < 3; t++)
                {
                    float z = 0.330f + t * 0.080f;
                    float x = s * (0.066f - t * 0.008f);
                    f.Cone(new Vector3(x, -0.052f + t * 0.010f, z), new Vector3(x, -0.104f + t * 0.016f, z + 0.006f),
                           0.011f, hot, 0.55f, 5);
                }
                for (int t = 0; t < 2; t++)
                {
                    float z = 0.320f + t * 0.100f;
                    float x = s * (0.056f - t * 0.006f);
                    f.Cone(new Vector3(x, -0.126f, z), new Vector3(x, -0.082f, z + 0.004f), 0.010f, hot, 0.55f, 5);
                }

                // 鼻孔
                f.Sphere(new Vector3(s * 0.026f, 0.006f, 0.552f), 0.015f, dark * 0.6f, 0.05f, 8, 5);
            }

            // 头背冠棘（三枚逐渐增高，强化轮廓节奏）
            for (int i = 0; i < 4; i++)
            {
                float z = 0.120f - i * 0.098f;
                float h = 0.050f + i * 0.020f;
                f.FlatTri(new Vector3(-0.014f, 0.150f, z + 0.026f), new Vector3(0.014f, 0.150f, z + 0.026f),
                          new Vector3(0f, 0.150f + h, z - 0.050f), bone, 0.40f);
                f.FlatTri(new Vector3(0.014f, 0.150f, z + 0.026f), new Vector3(-0.014f, 0.150f, z + 0.026f),
                          new Vector3(0f, 0.150f + h, z - 0.050f), bone, 0.40f);
            }

            return f.Build("Form dragon head");
        }

        static Mesh BuildShard()
        {
            var f = new FormForge();
            Color shade = new Color(1f, 1f, 1f, 1f);
            const float len = 0.42f, wide = 0.075f;
            for (int axis = 0; axis < 3; axis++)
            {
                Quaternion rot = axis == 0 ? Quaternion.identity
                    : axis == 1 ? Quaternion.Euler(0f, 0f, 90f)
                    : Quaternion.Euler(90f, 0f, 0f);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 tip = rot * new Vector3(0f, len * sign, 0f);
                    Vector3 a = rot * new Vector3(-wide, 0.10f * sign, 0f);
                    Vector3 b = rot * new Vector3(wide, 0.10f * sign, 0f);
                    f.FlatTri(tip, a, b, shade, 0.55f);
                    f.FlatTri(b, a, tip, shade * 0.8f, 0.55f);
                }
            }
            f.Sphere(Vector3.zero, 0.085f, shade * 1.2f, 1f, 8, 4);
            return f.Build("Form shard");
        }
    }
}
