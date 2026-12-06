using System.IO;
using UnityEngine;

namespace QuestSealDojo
{
    internal static class LiquidPlayback
    {
        static Mesh[] frames, splashFrames, wallFrames;
        internal static Mesh Wall(float seconds)
        {
            if(wallFrames==null)wallFrames=Load("WallLiquid");
            return wallFrames[Mathf.Min(wallFrames.Length-1,Mathf.FloorToInt(Mathf.Max(0,seconds)*48))];
        }
        internal static Mesh Frame(float seconds)
        {
            if(frames==null)frames=Load("LiquidFrames");
            float phase=(1-Mathf.Cos(seconds*1.62f))*.5f;
            return frames[Mathf.RoundToInt(phase*(frames.Length-1))];
        }
        internal static Mesh Impact(float progress)
        {
            if(splashFrames==null)splashFrames=Load("WaterImpact");
            return splashFrames[Mathf.RoundToInt(Mathf.Clamp01(progress)*(splashFrames.Length-1))];
        }
        static Mesh[] Load(string resource)
        {
            var data=Resources.Load<TextAsset>("SpellMatter/"+resource);
            Mesh[] loaded;
            using(var reader=new BinaryReader(new MemoryStream(data.bytes,false)))
            {
                loaded=new Mesh[reader.ReadInt32()];
                for(int j=0;j<loaded.Length;j++)
                {
                    int vertexCount=reader.ReadInt32(), indexCount=reader.ReadInt32();
                    Vector3[] vertices=new Vector3[vertexCount];
                    for(int i=0;i<vertices.Length;i++)
                        vertices[i]=new Vector3(reader.ReadInt16(),reader.ReadInt16(),reader.ReadInt16())/30000f;
                    var indices=new int[indexCount];
                    for(int i=0;i<indices.Length;i++)indices[i]=reader.ReadUInt16();
                    var m=new Mesh{name="Solved liquid "+j,hideFlags=HideFlags.DontSave};
                    m.vertices=vertices;m.triangles=indices;m.RecalculateNormals();m.RecalculateBounds();
                    m.UploadMeshData(true);loaded[j]=m;
                }
            }
            Resources.UnloadAsset(data);return loaded;
        }
    }
}

