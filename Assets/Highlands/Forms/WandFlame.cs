using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    internal sealed class WandFlame
    {
        static Mesh volumetricMesh;
        static Material material;
        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        static readonly int DriftId = Shader.PropertyToID("_Drift");
        internal readonly MeshRenderer Renderer;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly bool flight;
        Vector3 prevTip;
        Vector3 smoothVel;
        bool hasPrevTip;

        public WandFlame(Transform parent, bool flight)
        {
            this.flight = flight;
            var node = new GameObject("Combustion at the nib");
            node.transform.SetParent(parent, false);
            if (!volumetricMesh) volumetricMesh = BuildVolumetricFlameMesh();
            if (!material)
            {
                material = new Material(Resources.Load<Shader>("Firelight/WandFlame")) { hideFlags = HideFlags.DontSave };
                material.SetTexture("_NoiseTex", Resources.Load<Texture2D>("Firelight/FlameNoise"));
                var gas = Resources.Load<Texture2D>("Firelight/GasFilaments");
                if (gas) material.mainTexture = gas;
            }
            node.AddComponent<MeshFilter>().sharedMesh = volumetricMesh;
            Renderer = node.AddComponent<MeshRenderer>();
            Renderer.sharedMaterial = material;
            Renderer.shadowCastingMode = ShadowCastingMode.Off;
            Renderer.receiveShadows = false;
            Renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        public void Sample(float time, float amount)
        {
            Renderer.enabled = amount > .008f;
            if (!Renderer.enabled)
            {
                hasPrevTip = false;
                return;
            }

            Vector3 tip = Renderer.transform.position;
            if (hasPrevTip)
            {
                Vector3 delta = tip - prevTip;
                // Clamp sudden teleport/frame jumps while keeping real hand sway inertia.
                if (delta.sqrMagnitude < 0.25f)
                    smoothVel = Vector3.Lerp(smoothVel, delta * 24f, 0.28f);
                else
                    smoothVel = Vector3.zero;
            }
            else
            {
                smoothVel = Vector3.zero;
                hasPrevTip = true;
            }
            prevTip = tip;

            float scale = flight ? 0.145f : 1.0f;
            block.SetVector(PulseId, new Vector4(time, Mathf.Clamp01(amount), scale, flight ? 1f : 0f));
            block.SetVector(DriftId, new Vector4(smoothVel.x, smoothVel.y, smoothVel.z, 0f));
            Renderer.SetPropertyBlock(block);
        }

        static Mesh BuildVolumetricFlameMesh()
        {
            var verts = new List<Vector3>(2048);
            var uvs = new List<Vector2>(2048);
            var extras = new List<Vector4>(2048); // x: partId, y: layer/seed, z: localU/angle, w: localV/aux
            var tris = new List<int>(6144);

            // Part 0: 3D Volumetric Blue-Violet Pilot Nozzle Cone (16 radial x 12 axial)
            {
                const int segs = 16, rings = 12;
                int start = verts.Count;
                for (int r = 0; r <= rings; r++)
                {
                    float v = r / (float)rings;
                    for (int s = 0; s <= segs; s++)
                    {
                        float u = s / (float)segs;
                        verts.Add(new Vector3(u, v, 0f));
                        uvs.Add(new Vector2(u, v));
                        extras.Add(new Vector4(0f, 0f, u * Mathf.PI * 2f, v));
                    }
                }
                for (int r = 0; r < rings; r++)
                    for (int s = 0; s < segs; s++)
                    {
                        int i0 = start + r * (segs + 1) + s;
                        int i1 = i0 + 1;
                        int i2 = i0 + segs + 1;
                        int i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
            }

            // Part 1: Three volumetric curved flame ribbons (hero veil, hot inner core, outer wispy curl)
            {
                const int rows = 44, cols = 10;
                for (int layer = 0; layer < 3; layer++)
                {
                    int start = verts.Count;
                    for (int y = 0; y <= rows; y++)
                    {
                        float v = y / (float)rows;
                        for (int x = 0; x <= cols; x++)
                        {
                            float u = x / (float)cols;
                            verts.Add(new Vector3(u, v, layer));
                            uvs.Add(new Vector2(u, v));
                            extras.Add(new Vector4(1f, layer, u - 0.5f, v));
                        }
                    }
                    for (int y = 0; y < rows; y++)
                        for (int x = 0; x < cols; x++)
                        {
                            int i0 = start + y * (cols + 1) + x;
                            int i1 = i0 + 1;
                            int i2 = i0 + cols + 1;
                            int i3 = i2 + 1;
                            tris.Add(i0); tris.Add(i2); tris.Add(i1);
                            tris.Add(i1); tris.Add(i2); tris.Add(i3);
                        }
                }
            }

            // Part 2: Rising Translucent Smoke Plume above the flame crest (22 rows x 8 cols)
            {
                const int rows = 22, cols = 8;
                int start = verts.Count;
                for (int y = 0; y <= rows; y++)
                {
                    float v = y / (float)rows;
                    for (int x = 0; x <= cols; x++)
                    {
                        float u = x / (float)cols;
                        verts.Add(new Vector3(u, v, 0f));
                        uvs.Add(new Vector2(u, v));
                        extras.Add(new Vector4(2f, 0f, u - 0.5f, v));
                    }
                }
                for (int y = 0; y < rows; y++)
                    for (int x = 0; x < cols; x++)
                    {
                        int i0 = start + y * (cols + 1) + x;
                        int i1 = i0 + 1;
                        int i2 = i0 + cols + 1;
                        int i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
            }

            // Part 3: Soft Volumetric Air-Glow Halos (0 = warm amber body halo, 1 = blue-violet nozzle glow)
            {
                for (int h = 0; h < 2; h++)
                {
                    int start = verts.Count;
                    Vector2[] corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
                    for (int c = 0; c < 4; c++)
                    {
                        verts.Add(new Vector3(corners[c].x, corners[c].y, h));
                        uvs.Add(corners[c] * 0.5f + Vector2.one * 0.5f);
                        extras.Add(new Vector4(3f, h, corners[c].x, corners[c].y));
                    }
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                    tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
                }
            }

            // Part 4: 32 Live Drifting Micro-Embers / Sparks
            {
                const int emberCount = 32;
                Vector2[] corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
                for (int e = 0; e < emberCount; e++)
                {
                    int start = verts.Count;
                    float seed = Mathf.Repeat(0.137f + e * 0.61803398875f, 1f);
                    for (int c = 0; c < 4; c++)
                    {
                        verts.Add(new Vector3(corners[c].x, corners[c].y, e));
                        uvs.Add(corners[c] * 0.5f + Vector2.one * 0.5f);
                        extras.Add(new Vector4(4f, seed, corners[c].x, corners[c].y));
                    }
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                    tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
                }
            }

            var mesh = new Mesh { name = "Volumetric living wand flame", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, extras);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 18f);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
