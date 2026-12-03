using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    /// <summary>
    /// 高精程序化 3D 法术雕塑工坊：
    /// 在 15 套 Blender 雕塑 FBX 英雄网格之外，再独立铸造 28 套完全不同的 3D 几何雕塑原型（共 48 套独立 3D 几何轮廓！）：
    /// 含鸟居门、五重宝塔、金字塔、齿轮钟轮、梅尔卡巴星、三叶纽结、双螺旋柱、海啸浪墙、分形雷树、六角雪花、樱花华盖、
    /// 三叉戟、泰坦战锤、双镰、圣轮飞刃、星界王座、星象罗盘、棱镜阵、翠竹枪林、深海触须、鹿角冠、苍狼巨颌、孔雀翎扇、
    /// 千灯阵、戴森星核、漩涡星系、哥特圣殿拱环与深渊巨锚，全部按需构建并常驻缓存，零 APK 体积膨胀！
    /// </summary>
    public static class SpellSculptureForge
    {
        static readonly Dictionary<int, Mesh> cache = new Dictionary<int, Mesh>(32);

        sealed class Builder
        {
            readonly List<Vector3> verts = new List<Vector3>(1024);
            readonly List<Vector3> norms = new List<Vector3>(1024);
            readonly List<Vector2> uvs = new List<Vector2>(1024);
            readonly List<int> tris = new List<int>(2048);

            public void AddBox(Vector3 center, Vector3 size, Quaternion rot)
            {
                Vector3 h = size * 0.5f;
                Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.up, Vector3.down, Vector3.right, Vector3.left };
                Vector3[] ups  = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };
                for (int f = 0; f < 6; f++)
                {
                    Vector3 n = dirs[f];
                    Vector3 u = ups[f];
                    Vector3 r = Vector3.Cross(u, n);
                    int b = verts.Count;
                    Vector3[] pts = { -r - u, r - u, r + u, -r + u };
                    Vector2[] tcs = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                    Vector3 wn = rot * n;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 lp = Vector3.Scale(n + pts[k], h);
                        verts.Add(center + rot * lp);
                        norms.Add(wn);
                        uvs.Add(tcs[k]);
                    }
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                    tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
                }
            }

            public void AddFrustum(Vector3 p0, Vector3 p1, float r0, float r1, int sides = 8)
            {
                Vector3 axis = p1 - p0;
                float len = axis.magnitude;
                if (len < 0.001f) return;
                Vector3 up = axis / len;
                Vector3 right = Vector3.Cross(up, Mathf.Abs(up.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 fwd = Vector3.Cross(right, up).normalized;
                int baseIdx = verts.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float u = i / (float)sides;
                    float a = u * Mathf.PI * 2f;
                    Vector3 radial = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                    verts.Add(p0 + radial * r0); norms.Add(radial); uvs.Add(new Vector2(u, 0f));
                    verts.Add(p1 + radial * r1); norms.Add(radial); uvs.Add(new Vector2(u, 1f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int i0 = baseIdx + i * 2;
                    tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
                    tris.Add(i0 + 2); tris.Add(i0 + 1); tris.Add(i0 + 3);
                }
                // Cap bottom & top if radius > 0.005
                if (r0 > 0.005f) AddCap(p0, -up, right, fwd, r0, sides, true);
                if (r1 > 0.005f) AddCap(p1, up, right, fwd, r1, sides, false);
            }

            void AddCap(Vector3 c, Vector3 n, Vector3 right, Vector3 fwd, float r, int sides, bool flip)
            {
                int ci = verts.Count;
                verts.Add(c); norms.Add(n); uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= sides; i++)
                {
                    float a = (i / (float)sides) * Mathf.PI * 2f;
                    Vector3 rad = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                    verts.Add(c + rad * r); norms.Add(n); uvs.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a)));
                }
                for (int i = 0; i < sides; i++)
                {
                    if (flip) { tris.Add(ci); tris.Add(ci + 1 + i); tris.Add(ci + 2 + i); }
                    else      { tris.Add(ci); tris.Add(ci + 2 + i); tris.Add(ci + 1 + i); }
                }
            }

            public void AddTorus(Vector3 center, Quaternion rot, float majorR, float minorR, int majSegs = 20, int minSegs = 8)
            {
                int b = verts.Count;
                for (int i = 0; i <= majSegs; i++)
                {
                    float u = i / (float)majSegs;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 cdir = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                    Vector3 cpos = cdir * majorR;
                    for (int j = 0; j <= minSegs; j++)
                    {
                        float v = j / (float)minSegs;
                        float phi = v * Mathf.PI * 2f;
                        Vector3 n = cdir * Mathf.Cos(phi) + Vector3.up * Mathf.Sin(phi);
                        verts.Add(center + rot * (cpos + n * minorR));
                        norms.Add(rot * n);
                        uvs.Add(new Vector2(u, v));
                    }
                }
                int stride = minSegs + 1;
                for (int i = 0; i < majSegs; i++)
                    for (int j = 0; j < minSegs; j++)
                    {
                        int i0 = b + i * stride + j;
                        int i1 = i0 + stride;
                        tris.Add(i0); tris.Add(i1); tris.Add(i0 + 1);
                        tris.Add(i0 + 1); tris.Add(i1); tris.Add(i1 + 1);
                    }
            }

            public void AddTube(Vector3[] path, float rStart, float rEnd, int sides = 7, bool closed = false)
            {
                if (path == null || path.Length < 2) return;
                int n = path.Length;
                int b = verts.Count;
                for (int i = 0; i < n; i++)
                {
                    float v = i / (float)(n - 1);
                    Vector3 fwd = (i == 0 ? path[1] - path[0] : (i == n - 1 ? path[n - 1] - path[n - 2] : path[i + 1] - path[i - 1])).normalized;
                    if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.up;
                    Vector3 right = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                    Vector3 up = Vector3.Cross(right, fwd).normalized;
                    float rad = Mathf.Lerp(rStart, rEnd, v);
                    for (int s = 0; s <= sides; s++)
                    {
                        float u = s / (float)sides;
                        float a = u * Mathf.PI * 2f;
                        Vector3 radDir = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                        verts.Add(path[i] + radDir * rad);
                        norms.Add(radDir);
                        uvs.Add(new Vector2(u, v));
                    }
                }
                int stride = sides + 1;
                for (int i = 0; i < n - 1; i++)
                    for (int s = 0; s < sides; s++)
                    {
                        int i0 = b + i * stride + s;
                        int i1 = i0 + stride;
                        tris.Add(i0); tris.Add(i1); tris.Add(i0 + 1);
                        tris.Add(i0 + 1); tris.Add(i1); tris.Add(i1 + 1);
                    }
            }

            public void AddDiamond(Vector3 c, float rx, float ry, float rz, Quaternion rot)
            {
                Vector3 top = c + rot * new Vector3(0, ry, 0);
                Vector3 bot = c + rot * new Vector3(0, -ry, 0);
                AddFrustum(c, top, rx, 0.002f, 4);
                AddFrustum(bot, c, 0.002f, rx, 4);
            }

            public Mesh Build(string name)
            {
                var cols = new Color[verts.Count];
                for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
                var m = new Mesh { name = name };
                if (verts.Count > 60000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetUVs(0, uvs);
                m.colors = cols;
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        public static Mesh GetSculpture(int formId)
        {
            if (cache.TryGetValue(formId, out var existing) && existing) return existing;
            var b = new Builder();
            switch (formId)
            {
                case 20: // ToriiGate 鸟居结界门
                    b.AddFrustum(new Vector3(-0.78f, 0, 0), new Vector3(-0.72f, 1.95f, 0), 0.11f, 0.085f, 10);
                    b.AddFrustum(new Vector3( 0.78f, 0, 0), new Vector3( 0.72f, 1.95f, 0), 0.11f, 0.085f, 10);
                    b.AddBox(new Vector3(0, 1.56f, 0), new Vector3(2.05f, 0.11f, 0.13f), Quaternion.identity);
                    b.AddBox(new Vector3(0, 1.96f, 0), new Vector3(2.38f, 0.14f, 0.19f), Quaternion.identity);
                    b.AddBox(new Vector3(-1.22f, 2.04f, 0), new Vector3(0.32f, 0.10f, 0.18f), Quaternion.Euler(0, 0, -24));
                    b.AddBox(new Vector3( 1.22f, 2.04f, 0), new Vector3(0.32f, 0.10f, 0.18f), Quaternion.Euler(0, 0,  24));
                    b.AddBox(new Vector3(0, 1.76f, 0), new Vector3(0.18f, 0.34f, 0.14f), Quaternion.identity);
                    b.AddTorus(new Vector3(0, 1.02f, 0), Quaternion.Euler(90, 0, 0), 0.52f, 0.03f, 20, 6);
                    break;
                case 21: // PagodaSpire 五重宝塔
                    for (int t = 0; t < 5; t++)
                    {
                        float y = t * 0.42f;
                        float w = 0.88f - t * 0.13f;
                        b.AddBox(new Vector3(0, y + 0.16f, 0), new Vector3(w, 0.28f, w), Quaternion.identity);
                        b.AddFrustum(new Vector3(0, y + 0.28f, 0), new Vector3(0, y + 0.42f, 0), w * 0.88f, w * 0.48f, 4);
                    }
                    b.AddFrustum(new Vector3(0, 2.05f, 0), new Vector3(0, 2.68f, 0), 0.06f, 0.005f, 6);
                    break;
                case 22: // EgyptianPyramid 浮空金字塔
                    b.AddFrustum(new Vector3(0, 0.12f, 0), new Vector3(0, 1.48f, 0), 1.05f, 0.24f, 4);
                    b.AddFrustum(new Vector3(0, 1.68f, 0), new Vector3(0, 2.18f, 0), 0.26f, 0.004f, 4);
                    b.AddTorus(new Vector3(0, 1.58f, 0), Quaternion.identity, 0.68f, 0.035f, 20, 6);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                        b.AddFrustum(new Vector3(Mathf.Cos(a)*1.08f, 0, Mathf.Sin(a)*1.08f), new Vector3(Mathf.Cos(a)*1.08f, 0.92f, Mathf.Sin(a)*1.08f), 0.09f, 0.02f, 4);
                    }
                    break;
                case 23: // ClockworkGear 巴洛克齿轮钟轮
                    b.AddTorus(new Vector3(0, 1.25f, 0), Quaternion.Euler(90, 0, 0), 0.86f, 0.085f, 24, 8);
                    b.AddTorus(new Vector3(0, 1.25f, 0), Quaternion.Euler(90, 0, 0), 0.42f, 0.055f, 18, 6);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30f;
                        float rad = a * Mathf.Deg2Rad;
                        b.AddBox(new Vector3(Mathf.Cos(rad)*0.98f, 1.25f + Mathf.Sin(rad)*0.98f, 0), new Vector3(0.18f, 0.11f, 0.11f), Quaternion.Euler(0, 0, a));
                        if (i % 2 == 0)
                            b.AddFrustum(new Vector3(0, 1.25f, 0), new Vector3(Mathf.Cos(rad)*0.86f, 1.25f + Mathf.Sin(rad)*0.86f, 0), 0.045f, 0.045f, 6);
                    }
                    b.AddFrustum(new Vector3(0, 1.25f, 0.08f), new Vector3(0.55f, 1.72f, 0.08f), 0.04f, 0.005f, 4);
                    b.AddFrustum(new Vector3(0, 1.25f, 0.08f), new Vector3(-0.35f, 1.52f, 0.08f), 0.05f, 0.005f, 4);
                    break;
                case 24: // MerkabaStar 梅尔卡巴星八面体
                    b.AddFrustum(new Vector3(0, 0.55f, 0), new Vector3(0, 2.05f, 0), 0.88f, 0.004f, 3);
                    b.AddFrustum(new Vector3(0, 1.75f, 0), new Vector3(0, 0.25f, 0), 0.88f, 0.004f, 3);
                    b.AddTorus(new Vector3(0, 1.15f, 0), Quaternion.Euler(35, 0, 25), 0.96f, 0.032f, 22, 6);
                    b.AddTorus(new Vector3(0, 1.15f, 0), Quaternion.Euler(-35, 60, -25), 0.96f, 0.032f, 22, 6);
                    break;
                case 25: // TorusKnotPortal 三叶纽结星门
                    {
                        var pts = new Vector3[49];
                        for (int i = 0; i <= 48; i++)
                        {
                            float t = (i / 48f) * Mathf.PI * 2f;
                            float r = 0.62f + 0.28f * Mathf.Cos(3f * t);
                            pts[i] = new Vector3(r * Mathf.Cos(2f * t), 1.22f + r * Mathf.Sin(2f * t), 0.34f * Mathf.Sin(3f * t));
                        }
                        b.AddTube(pts, 0.075f, 0.075f, 8, true);
                        b.AddTorus(new Vector3(0, 1.22f, 0), Quaternion.Euler(90, 0, 0), 0.98f, 0.028f, 24, 6);
                    }
                    break;
                case 26: // DoubleHelixDNA 双螺旋生命星柱
                    {
                        var pA = new Vector3[28]; var pB = new Vector3[28];
                        for (int i = 0; i < 28; i++)
                        {
                            float t = i / 27f;
                            float a = t * Mathf.PI * 4f;
                            pA[i] = new Vector3(Mathf.Cos(a) * 0.56f, 0.1f + t * 2.3f, Mathf.Sin(a) * 0.56f);
                            pB[i] = new Vector3(-Mathf.Cos(a) * 0.56f, 0.1f + t * 2.3f, -Mathf.Sin(a) * 0.56f);
                            if (i % 3 == 0) b.AddFrustum(pA[i], pB[i], 0.028f, 0.028f, 6);
                        }
                        b.AddTube(pA, 0.068f, 0.045f, 7);
                        b.AddTube(pB, 0.068f, 0.045f, 7);
                    }
                    break;
                case 27: // TsunamiCrest 怒涛海啸巨浪墙
                    for (int s = 0; s < 7; s++)
                    {
                        float x = (s - 3f) * 0.32f;
                        var pts = new Vector3[14];
                        for (int k = 0; k < 14; k++)
                        {
                            float t = k / 13f;
                            float ang = t * 2.45f;
                            float y = Mathf.Sin(ang * 0.72f) * 1.85f + 0.1f;
                            float z = -0.8f + Mathf.Cos(ang) * 0.92f + t * 0.85f;
                            pts[k] = new Vector3(x, y, z);
                        }
                        b.AddTube(pts, 0.16f, 0.035f, 6);
                    }
                    break;
                case 28: // LightningTree 分形雷电巨树
                    {
                        Vector3[] trunk = { new Vector3(0,0,0), new Vector3(0.14f,0.55f,-0.08f), new Vector3(-0.12f,1.15f,0.10f), new Vector3(0.08f,1.72f,-0.06f), new Vector3(0,2.35f,0) };
                        b.AddTube(trunk, 0.10f, 0.025f, 5);
                        for (int br = 0; br < 6; br++)
                        {
                            float a = br * 60f * Mathf.Deg2Rad;
                            Vector3 root = trunk[1 + (br % 3)];
                            Vector3 mid = root + new Vector3(Mathf.Cos(a)*0.48f, 0.38f, Mathf.Sin(a)*0.48f);
                            Vector3 tip = mid + new Vector3(Mathf.Cos(a+0.35f)*0.55f, 0.42f, Mathf.Sin(a+0.35f)*0.55f);
                            b.AddTube(new[] { root, mid, tip }, 0.055f, 0.008f, 5);
                        }
                    }
                    break;
                case 29: // SnowflakeFractal 六角霜雪晶花
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                        Vector3 c = new Vector3(0, 1.25f, 0);
                        b.AddFrustum(c, c + dir * 1.15f, 0.055f, 0.012f, 6);
                        foreach (float frac in new[] { 0.48f, 0.76f })
                        {
                            Vector3 p = c + dir * (1.15f * frac);
                            for (int sgn = -1; sgn <= 1; sgn += 2)
                            {
                                float sa = a + sgn * 55f * Mathf.Deg2Rad;
                                b.AddFrustum(p, p + new Vector3(Mathf.Cos(sa), Mathf.Sin(sa), 0) * (0.42f * (1.2f - frac)), 0.036f, 0.008f, 4);
                            }
                        }
                    }
                    break;
                case 30: // SakuraCanopy 樱吹雪华盖
                    b.AddFrustum(new Vector3(0, 0, 0), new Vector3(0, 1.55f, 0), 0.12f, 0.05f, 8);
                    for (int layer = 0; layer < 2; layer++)
                    {
                        int petals = layer == 0 ? 5 : 10;
                        float r = layer == 0 ? 0.55f : 0.98f;
                        float y = layer == 0 ? 1.85f : 1.52f;
                        for (int i = 0; i < petals; i++)
                        {
                            float a = i * (360f / petals) + layer * 18f;
                            float rad = a * Mathf.Deg2Rad;
                            b.AddBox(new Vector3(Mathf.Cos(rad)*r, y, Mathf.Sin(rad)*r), new Vector3(0.46f, 0.06f, 0.28f), Quaternion.Euler(18f, -a, 0));
                        }
                    }
                    break;
                case 31: // TridentArray 海神三叉戟阵
                    for (int k = -1; k <= 1; k++)
                    {
                        float x = k * 0.55f;
                        float h = k == 0 ? 2.45f : 1.95f;
                        b.AddFrustum(new Vector3(x, 0, 0), new Vector3(x, h * 0.72f, 0), 0.045f, 0.038f, 8);
                        b.AddFrustum(new Vector3(x, h * 0.70f, 0), new Vector3(x, h, 0), 0.08f, 0.005f, 4);
                        for (int sgn = -1; sgn <= 1; sgn += 2)
                        {
                            b.AddFrustum(new Vector3(x, h * 0.65f, 0), new Vector3(x + sgn * 0.22f, h * 0.76f, 0), 0.035f, 0.030f, 6);
                            b.AddFrustum(new Vector3(x + sgn * 0.22f, h * 0.76f, 0), new Vector3(x + sgn * 0.24f, h * 0.95f, 0), 0.055f, 0.005f, 4);
                        }
                    }
                    break;
                case 32: // WarhammerSlam 泰坦雷锤
                    b.AddFrustum(new Vector3(0, 0.1f, 0), new Vector3(0, 2.05f, 0), 0.065f, 0.055f, 8);
                    b.AddBox(new Vector3(0, 1.65f, 0), new Vector3(1.18f, 0.56f, 0.54f), Quaternion.identity);
                    b.AddFrustum(new Vector3(-0.59f, 1.65f, 0), new Vector3(-0.84f, 1.65f, 0), 0.34f, 0.24f, 8);
                    b.AddFrustum(new Vector3( 0.59f, 1.65f, 0), new Vector3( 0.84f, 1.65f, 0), 0.34f, 0.24f, 8);
                    b.AddTorus(new Vector3(0, 0.35f, 0), Quaternion.identity, 0.92f, 0.04f, 20, 6);
                    break;
                case 33: // ScytheCross 冥界双镰十字
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        b.AddFrustum(new Vector3(-sgn*0.55f, 0.1f, 0), new Vector3(sgn*0.55f, 2.05f, 0), 0.05f, 0.045f, 8);
                        var blade = new Vector3[9];
                        for (int k = 0; k < 9; k++)
                        {
                            float t = k / 8f;
                            blade[k] = new Vector3(sgn * (0.55f - t * 1.15f), 2.05f + Mathf.Sin(t * Mathf.PI) * 0.28f - t * 0.35f, 0);
                        }
                        b.AddTube(blade, 0.09f, 0.01f, 4);
                    }
                    break;
                case 34: // ChakramHalo 圣轮飞刃环
                    b.AddTorus(new Vector3(0, 1.25f, 0), Quaternion.Euler(90, 0, 0), 0.82f, 0.065f, 24, 8);
                    b.AddTorus(new Vector3(0, 1.25f, 0), Quaternion.Euler(90, 0, 0), 0.52f, 0.042f, 18, 6);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Vector3 p0 = new Vector3(Mathf.Cos(a)*0.82f, 1.25f + Mathf.Sin(a)*0.82f, 0);
                        Vector3 p1 = new Vector3(Mathf.Cos(a+0.28f)*1.32f, 1.25f + Mathf.Sin(a+0.28f)*1.32f, 0);
                        b.AddFrustum(p0, p1, 0.11f, 0.008f, 4);
                    }
                    break;
                case 35: // FloatingThrone 星界帝王座
                    b.AddBox(new Vector3(0, 0.65f, 0), new Vector3(0.95f, 0.16f, 0.78f), Quaternion.identity);
                    b.AddBox(new Vector3(0, 1.48f, -0.34f), new Vector3(0.92f, 1.55f, 0.14f), Quaternion.identity);
                    b.AddFrustum(new Vector3(0, 2.25f, -0.34f), new Vector3(0, 2.75f, -0.34f), 0.28f, 0.01f, 4);
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        b.AddBox(new Vector3(sgn*0.52f, 0.92f, 0.05f), new Vector3(0.14f, 0.45f, 0.72f), Quaternion.identity);
                        b.AddFrustum(new Vector3(sgn*0.88f, 0.55f, -0.15f), new Vector3(sgn*0.88f, 2.15f, -0.15f), 0.06f, 0.01f, 4);
                    }
                    break;
                case 36: // CompassRose 八方星象罗盘
                    b.AddTorus(new Vector3(0, 1.22f, 0), Quaternion.Euler(90, 0, 0), 0.88f, 0.045f, 24, 6);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        float len = (i % 2 == 0) ? 1.28f : 0.85f;
                        b.AddFrustum(new Vector3(0, 1.22f, 0), new Vector3(Mathf.Cos(a)*len, 1.22f + Mathf.Sin(a)*len, 0), 0.12f, 0.006f, 4);
                    }
                    break;
                case 37: // PrismMirrorArray 八面棱镜折射阵
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Vector3 p = new Vector3(Mathf.Cos(a)*0.95f, 1.15f + (i%2)*0.32f, Mathf.Sin(a)*0.95f);
                        b.AddBox(p, new Vector3(0.38f, 0.72f, 0.05f), Quaternion.Euler(14f, -i*45f + 90f, 0));
                    }
                    b.AddDiamond(new Vector3(0, 1.25f, 0), 0.34f, 0.58f, 0.34f, Quaternion.identity);
                    break;
                case 38: // BambooSpearForest 翠竹枪林
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30f * Mathf.Deg2Rad;
                        float r = (i % 2 == 0) ? 0.42f : 0.88f;
                        float h = 1.45f + (i % 4) * 0.34f;
                        Vector3 p0 = new Vector3(Mathf.Cos(a)*r, 0, Mathf.Sin(a)*r);
                        Vector3 p1 = p0 + new Vector3(Mathf.Cos(a)*0.18f, h, Mathf.Sin(a)*0.18f);
                        b.AddFrustum(p0, p1, 0.065f, 0.008f, 6);
                    }
                    break;
                case 39: // KrakenTentacles 深海巨妖触须环
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        var pts = new Vector3[12];
                        for (int k = 0; k < 12; k++)
                        {
                            float t = k / 11f;
                            float r = 0.75f + Mathf.Sin(t * Mathf.PI * 1.4f) * 0.42f;
                            float twist = a + t * 0.65f;
                            pts[k] = new Vector3(Mathf.Cos(twist)*r, t * 2.15f, Mathf.Sin(twist)*r);
                        }
                        b.AddTube(pts, 0.14f, 0.015f, 6);
                    }
                    break;
                case 40: // AntlerCrown 森灵鹿角神冠
                    b.AddTorus(new Vector3(0, 0.85f, 0), Quaternion.identity, 0.58f, 0.055f, 20, 6);
                    b.AddDiamond(new Vector3(0, 1.32f, 0), 0.22f, 0.44f, 0.22f, Quaternion.identity);
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        var main = new[] { new Vector3(sgn*0.42f, 0.88f, 0), new Vector3(sgn*0.85f, 1.38f, 0.08f), new Vector3(sgn*1.12f, 2.02f, -0.06f), new Vector3(sgn*0.92f, 2.45f, 0.05f) };
                        b.AddTube(main, 0.075f, 0.014f, 6);
                        b.AddFrustum(main[1], main[1] + new Vector3(sgn*0.12f, 0.52f, 0.18f), 0.045f, 0.008f, 5);
                        b.AddFrustum(main[2], main[2] + new Vector3(-sgn*0.18f, 0.45f, 0.15f), 0.038f, 0.008f, 5);
                    }
                    break;
                case 41: // WolfFangJaws 苍狼噬咬巨颌
                    for (int jaw = -1; jaw <= 1; jaw += 2)
                    {
                        float yBase = jaw > 0 ? 1.85f : 0.55f;
                        for (int t = 0; t < 7; t++)
                        {
                            float a = Mathf.Lerp(-1.1f, 1.1f, t / 6f);
                            Vector3 p0 = new Vector3(Mathf.Sin(a)*0.82f, yBase, Mathf.Cos(a)*0.72f);
                            float flen = (t == 1 || t == 5) ? 0.58f : 0.34f;
                            b.AddFrustum(p0, p0 + new Vector3(0, -jaw * flen, 0), 0.085f, 0.006f, 5);
                        }
                    }
                    break;
                case 42: // PeacockFan 孔雀圣翎华扇
                    for (int i = 0; i < 13; i++)
                    {
                        float f = (i - 6f) / 6f;
                        float ang = f * 78f * Mathf.Deg2Rad;
                        float len = 1.65f + (1f - Mathf.Abs(f)) * 0.55f;
                        Vector3 tip = new Vector3(Mathf.Sin(ang)*len, 0.45f + Mathf.Cos(ang)*len, 0);
                        b.AddFrustum(new Vector3(0, 0.45f, 0), tip, 0.025f, 0.015f, 5);
                        b.AddDiamond(tip, 0.13f, 0.18f, 0.05f, Quaternion.Euler(0, 0, -f * 78f));
                    }
                    break;
                case 43: // LanternSanctuary 千灯祈愿阵
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        float y = 0.85f + (i % 3) * 0.45f;
                        Vector3 p = new Vector3(Mathf.Cos(a)*0.92f, y, Mathf.Sin(a)*0.92f);
                        b.AddFrustum(p - Vector3.up*0.22f, p + Vector3.up*0.22f, 0.14f, 0.14f, 6);
                        b.AddFrustum(p + Vector3.up*0.22f, p + Vector3.up*0.36f, 0.18f, 0.02f, 6);
                    }
                    b.AddFrustum(new Vector3(0, 1.85f, 0), new Vector3(0, 2.38f, 0), 0.72f, 0.04f, 8);
                    break;
                case 44: // DysonSphere 戴森星核球
                    b.AddDiamond(new Vector3(0, 1.28f, 0), 0.44f, 0.44f, 0.44f, Quaternion.identity);
                    b.AddTorus(new Vector3(0, 1.28f, 0), Quaternion.Euler(22, 0, 15), 0.82f, 0.07f, 22, 6);
                    b.AddTorus(new Vector3(0, 1.28f, 0), Quaternion.Euler(-48, 55, 10), 0.96f, 0.06f, 22, 6);
                    b.AddTorus(new Vector3(0, 1.28f, 0), Quaternion.Euler(78, -30, 42), 1.08f, 0.05f, 22, 6);
                    break;
                case 45: // GalaxySpiral 漩涡星系悬臂
                    b.AddDiamond(new Vector3(0, 1.15f, 0), 0.34f, 0.24f, 0.34f, Quaternion.identity);
                    for (int arm = 0; arm < 4; arm++)
                    {
                        float baseA = arm * Mathf.PI * 0.5f;
                        var pts = new Vector3[16];
                        for (int k = 0; k < 16; k++)
                        {
                            float t = k / 15f;
                            float a = baseA + t * 2.8f;
                            float r = 0.22f + t * 1.15f;
                            pts[k] = new Vector3(Mathf.Cos(a)*r, 1.15f + Mathf.Sin(t*Mathf.PI)*0.22f, Mathf.Sin(a)*r);
                        }
                        b.AddTube(pts, 0.11f, 0.015f, 5);
                    }
                    break;
                case 46: // CathedralArchRing 哥特圣殿拱环
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        float a2 = (i + 1) * 60f * Mathf.Deg2Rad;
                        Vector3 p1 = new Vector3(Mathf.Cos(a)*0.96f, 0, Mathf.Sin(a)*0.96f);
                        Vector3 p2 = new Vector3(Mathf.Cos(a2)*0.96f, 0, Mathf.Sin(a2)*0.96f);
                        b.AddFrustum(p1, p1 + Vector3.up * 1.85f, 0.09f, 0.07f, 6);
                        b.AddFrustum(p1 + Vector3.up * 1.85f, p1 + Vector3.up * 2.35f, 0.11f, 0.008f, 4);
                        Vector3 apex = (p1 + p2) * 0.5f + Vector3.up * 2.15f;
                        b.AddFrustum(p1 + Vector3.up * 1.55f, apex, 0.05f, 0.04f, 5);
                        b.AddFrustum(p2 + Vector3.up * 1.55f, apex, 0.05f, 0.04f, 5);
                    }
                    break;
                default: // 47: AnchorChainDrop 深渊巨锚锁链
                    b.AddFrustum(new Vector3(0, 0.25f, 0), new Vector3(0, 2.25f, 0), 0.09f, 0.07f, 8);
                    b.AddBox(new Vector3(0, 1.85f, 0), new Vector3(0.95f, 0.12f, 0.12f), Quaternion.identity);
                    b.AddTorus(new Vector3(0, 2.35f, 0), Quaternion.Euler(90, 0, 0), 0.18f, 0.045f, 14, 6);
                    var flukes = new Vector3[11];
                    for (int k = 0; k < 11; k++)
                    {
                        float t = (k / 10f) * 2f - 1f; // -1..1
                        flukes[k] = new Vector3(t * 0.92f, 0.25f + t * t * 0.72f, 0);
                    }
                    b.AddTube(flukes, 0.08f, 0.08f, 6);
                    for (int c = 0; c < 4; c++)
                        b.AddTorus(new Vector3(0, 0.75f + c * 0.36f, 0), Quaternion.Euler(18, c * 40, 0), 0.55f, 0.032f, 16, 6);
                    break;
            }

            var mesh = b.Build("Sculpture_" + formId);
            cache[formId] = mesh;
            return mesh;
        }
    }
}
