using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    internal static class ShenlongForm
    {
        static Mesh mesh;
        static Material material;
        internal static Vector3 Mouth { get; private set; }
        internal static Material Skin
        {
            get
            {
                if(material)return material;
                material=new Material(Resources.Load<Shader>("Shenlong/Scales")){hideFlags=HideFlags.DontSave};
                material.SetTexture("_CinderMap",Resources.Load<Texture2D>("Shenlong/CinderScales"));
                material.SetTexture("_BaseMap",Resources.Load<Texture2D>("Shenlong/ScalesAlbedo"));
                material.SetTexture("_MetalRough",Resources.Load<Texture2D>("Shenlong/MetalRough"));
                material.SetTexture("_Relief",Resources.Load<Texture2D>("Shenlong/ScaleRelief"));
                material.SetTexture("_Courtyard",Resources.Load<Texture2D>("SpellMatter/CourtyardRadiance"));
                return material;
            }
        }
        internal static Mesh Body
        {
            get
            {
                if(mesh)return mesh;
                var asset=Resources.Load<TextAsset>("Shenlong/Body");
                using(var rd=new BinaryReader(new MemoryStream(asset.bytes,false))){
                    if(rd.ReadUInt32()!=0x36314c53)throw new InvalidDataException("Shenlong mesh format");
                    int count=rd.ReadInt32(),indices=rd.ReadInt32();float scale=rd.ReadSingle();
                    Mouth=new Vector3(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
                    var vertices=new Vector3[count];var normals=new Vector3[count];var uv=new Vector2[count];var faces=new int[indices];
                    for(int i=0;i<count;i++)vertices[i]=new Vector3(rd.ReadInt16(),rd.ReadInt16(),rd.ReadInt16())*scale;
                    for(int i=0;i<count;i++)normals[i]=new Vector3(rd.ReadSByte(),rd.ReadSByte(),rd.ReadSByte())/127f;
                    for(int i=0;i<count;i++)uv[i]=new Vector2(rd.ReadUInt16(),rd.ReadUInt16())/65535f;
                    for(int i=0;i<indices;i++)faces[i]=rd.ReadInt32();
                    mesh=new Mesh{name="Tripo fire dragon",hideFlags=HideFlags.DontSave,indexFormat=count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                    mesh.vertices=vertices;mesh.normals=normals;mesh.uv=uv;mesh.triangles=faces;
                    mesh.RecalculateTangents();DragonArmature.BindMesh(mesh,vertices);mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(new Vector3(.26f,.35f,.65f));mesh.bounds=bounds;mesh.UploadMeshData(true);
                }
                Resources.UnloadAsset(asset);return mesh;
            }
        }
    }
}
