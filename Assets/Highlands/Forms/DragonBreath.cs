using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    internal static class DragonBreath
    {
        static Mesh cards;
        static Material material;

        internal static Material Material
        {
            get
            {
                if (material) return material;
                material = new Material(Resources.Load<Shader>("Shenlong/Breath"))
                {
                    hideFlags = HideFlags.DontSave,
                    mainTexture = Resources.Load<Texture2D>("Shenlong/BreathElements")
                };
                material.SetTexture("_SoftAsh",Resources.Load<Texture2D>("Shenlong/KenneySmoke"));
                return material;
            }
        }

        // Smoke is submitted first, then the luminous layers that show through it.
        internal static Mesh Cards
        {
            get
            {
                if (cards) return cards;
                var vertices = new List<Vector3>();
                var corners = new List<Vector2>();
                var seeds = new List<Vector4>();
                var indices = new List<int>();
                var quad = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
                int[] counts = { 12, 9, 10, 12, 32 };
                for (int group = 0; group < counts.Length; group++)
                {
                    for (int j = 0; j < counts[group]; j++)
                    {
                        int first = vertices.Count;
                        int n = first / 4 + 1;
                        var seed = new Vector4(group, (j + .5f) / counts[group],
                            Mathf.Repeat(n * .75487767f, 1), Mathf.Repeat(n * .56984029f, 1));
                        foreach (var uv in quad)
                        {
                            vertices.Add(Vector3.zero);
                            corners.Add(uv);
                            seeds.Add(seed);
                        }
                        indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
                        indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
                    }
                }
                cards = new Mesh { name = "Dragon breath elements", hideFlags = HideFlags.DontSave };
                cards.SetVertices(vertices);
                cards.SetUVs(0, corners);
                cards.SetUVs(1, seeds);
                cards.SetTriangles(indices, 0);
                cards.bounds = new Bounds(Vector3.zero, Vector3.one * 8);
                cards.UploadMeshData(true);
                return cards;
            }
        }
    }
}
