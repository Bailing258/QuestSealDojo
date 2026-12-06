using UnityEngine;

namespace QuestSealDojo
{
    internal static class FieldTrace
    {
        const int Capacity=4;
        static readonly Vector4[] positions=new Vector4[Capacity],normals=new Vector4[Capacity];
        static int cursor,count;
        static Texture2D atlas,relicAtlas,tidalAtlas;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){cursor=count=0;Shader.SetGlobalInt("_FieldTraceCount",0);}
        internal static void Record(int kind,Vector3 where,Vector3 normal)
        {
            if(!atlas)atlas=Resources.Load<Texture2D>("FieldMagic/PressureMarks");
            if(kind>=13 && !tidalAtlas){tidalAtlas=Resources.Load<Texture2D>("TidalMagic/Tidemarks");Shader.SetGlobalTexture("_TidalMarks",tidalAtlas);}
            if(kind>=7 && kind<=12 && !relicAtlas){relicAtlas=Resources.Load<Texture2D>("RelicMagic/Impressions");Shader.SetGlobalTexture("_RelicMarks",relicAtlas);}
            positions[cursor]=new Vector4(where.x,where.y,where.z,kind);
            normals[cursor]=new Vector4(normal.x,normal.y,normal.z,Time.time);
            cursor=(cursor+1)%Capacity;count=Mathf.Min(count+1,Capacity);
            Shader.SetGlobalVectorArray("_FieldPositions",positions);Shader.SetGlobalVectorArray("_FieldNormals",normals);
            Shader.SetGlobalTexture("_FieldMarkMap",atlas);Shader.SetGlobalInt("_FieldTraceCount",count);
        }
    }
}

