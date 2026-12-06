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
            if (!volumetricMesh) volumetricMesh = BuildFluidFlameMesh();
            if (!material)
            {
                material = new Material(Resources.Load<Shader>("Firelight/WandFlame")) { hideFlags = HideFlags.DontSave };
                var flip = Resources.Load<Texture2D>("Firelight/WandFireFlipbook");
                if (flip) material.mainTexture = flip;
                var flow = Resources.Load<Texture2D>("Firelight/WandFireFlow");
                if (flow) material.SetTexture("_FlowTex", flow);
                var noise = Resources.Load<Texture2D>("Firelight/FlameNoise");
                if (noise) material.SetTexture("_NoiseTex", noise);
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
                if (delta.sqrMagnitude < 0.25f)
                    smoothVel = Vector3.Lerp(smoothVel, delta * 24f, 0.25f);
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

        static Mesh BuildFluidFlameMesh()
        {
            var verts = new List<Vector3>(1536);
            var uvs = new List<Vector2>(1536);
            var extras = new List<Vector4>(1536); // x: partId, y: layer/seed, z: localX/angle, w: localY/v
            var tris = new List<int>(4096);

            // Part 0: Whisper-thin 3D Volumetric Blue-Violet Pilot Nozzle Cone (14 x 10)
            {
                const int segs = 14, rings = 10;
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
                        tris.Add(i0); tris.Add(i0 + segs + 1); tris.Add(i0 + 1);
                        tris.Add(i0 + 1); tris.Add(i0 + segs + 1); tris.Add(i0 + segs + 2);
                    }
            }

            // Part 1: Two Curved 3D Navier-Stokes Optical-Flow Fluid Sheets (20 x 20 subdivided for smooth 3D wrap & inertia!)
            {
                const int rows = 20, cols = 20;
                for (int layer = 0; layer < 2; layer++)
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
                            extras.Add(new Vector4(1f, layer, u, v));
                        }
                    }
                    for (int y = 0; y < rows; y++)
                        for (int x = 0; x < cols; x++)
                        {
                            int i0 = start + y * (cols + 1) + x;
                            tris.Add(i0); tris.Add(i0 + cols + 1); tris.Add(i0 + 1);
                            tris.Add(i0 + 1); tris.Add(i0 + cols + 1); tris.Add(i0 + cols + 2);
                        }
                }
            }

            // Part 2: Subtle Optical Air-Glow Halo (0 = warm amber atmospheric glow, 1 = whisper-blue nib glow)
            {
                Vector2[] corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
                for (int h = 0; h < 2; h++)
                {
                    int start = verts.Count;
                    for (int c = 0; c < 4; c++)
                    {
                        verts.Add(new Vector3(corners[c].x, corners[c].y, h));
                        uvs.Add(corners[c] * 0.5f + Vector2.one * 0.5f);
                        extras.Add(new Vector4(2f, h, corners[c].x, corners[c].y));
                    }
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                    tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
                }
            }

            // Part 3: 28 Crisp Pinpoint Micro-Embers Drifting Upward
            {
                const int emberCount = 28;
                Vector2[] corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
                for (int e = 0; e < emberCount; e++)
                {
                    int start = verts.Count;
                    float seed = Mathf.Repeat(0.173f + e * 0.61803398875f, 1f);
                    for (int c = 0; c < 4; c++)
                    {
                        verts.Add(new Vector3(corners[c].x, corners[c].y, e));
                        uvs.Add(corners[c] * 0.5f + Vector2.one * 0.5f);
                        extras.Add(new Vector4(3f, seed, corners[c].x, corners[c].y));
                    }
                    tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                    tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
                }
            }

            var mesh = new Mesh { name = "Navier-Stokes optical-flow wand flame", hideFlags = HideFlags.DontSave };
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
