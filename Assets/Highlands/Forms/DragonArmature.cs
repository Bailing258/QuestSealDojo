using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace QuestSealDojo
{
    internal sealed class DragonArmature
    {
        sealed class Clip
        {
            internal float duration;
            internal Quaternion[,] rotations;
            internal Quaternion At(int bone,float seconds,bool loop)
            {
                float t = loop ? Mathf.Repeat(seconds,duration) : Mathf.Clamp(seconds,0,duration);
                int last = rotations.GetLength(0)-1;
                float f = t/duration*last;
                int a = Mathf.Min(Mathf.FloorToInt(f),last-1);
                return Quaternion.SlerpUnclamped(rotations[a,bone],rotations[a+1,bone],f-a);
            }
        }
        struct Emitter
        {
            internal Vector3 rest;
            internal float attachment;
            internal BoneWeight weight;
        }

        static string[] names;
        static int[] parents;
        static Vector3[] bind;
        static Matrix4x4[] inverseBind;
        static Emitter[] emitters;
        static Clip[] clips;
        static int skull;
        readonly Transform[] bones;
        readonly Matrix4x4[] globals, skin;

        static Vector3 ReadVector(BinaryReader rd)=>new Vector3(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle());
        static string ReadName(BinaryReader rd)=>System.Text.Encoding.UTF8.GetString(rd.ReadBytes(rd.ReadByte()));
        static BoneWeight Weights(byte a,byte b,byte c,byte d,BinaryReader rd)
        {
            float x=rd.ReadUInt16(),y=rd.ReadUInt16(),z=rd.ReadUInt16(),w=rd.ReadUInt16();
            float k=1f/(x+y+z+w);
            return new BoneWeight{boneIndex0=a,boneIndex1=b,boneIndex2=c,boneIndex3=d,weight0=x*k,weight1=y*k,weight2=z*k,weight3=w*k};
        }

        internal static void BindMesh(Mesh mesh,Vector3[] vertices)
        {
            var data=Resources.Load<TextAsset>("Shenlong/MotionRig");
            using(var rd=new BinaryReader(new MemoryStream(data.bytes,false)))
            {
                if(rd.ReadUInt32()!=0x31415244 || rd.ReadInt32()!=vertices.Length) throw new InvalidDataException("Dragon skin does not match body");
                int count=rd.ReadUInt16(),takes=rd.ReadUInt16();
                names=new string[count];parents=new int[count];bind=new Vector3[count];inverseBind=new Matrix4x4[count];
                for(int i=0;i<count;i++){
                    names[i]=ReadName(rd);parents[i]=rd.ReadInt16();bind[i]=ReadVector(rd);
                    inverseBind[i]=Matrix4x4.Translate(-bind[i]);
                }
                skull=Array.IndexOf(names,"Skull");
                byte[] ids=rd.ReadBytes(vertices.Length*4);
                var weights=new BoneWeight[vertices.Length];
                for(int i=0;i<weights.Length;i++){int j=i*4;weights[i]=Weights(ids[j],ids[j+1],ids[j+2],ids[j+3],rd);}
                var rest=new List<Vector4>(vertices.Length);
                foreach(var v in vertices)rest.Add(new Vector4(rd.ReadSingle(),v.x,v.y,v.z));
                var jointIds=new List<Vector4>(weights.Length);
                var influence=new List<Vector4>(weights.Length);
                foreach(var w in weights){
                    jointIds.Add(new Vector4(w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3));
                    influence.Add(new Vector4(w.weight0,w.weight1,w.weight2,w.weight3));
                }
                mesh.SetUVs(1,rest);mesh.SetUVs(2,jointIds);mesh.SetUVs(3,influence);
                emitters=new Emitter[28];
                for(int i=0;i<emitters.Length;i++){
                    emitters[i].rest=ReadVector(rd);emitters[i].attachment=rd.ReadSingle();
                    emitters[i].weight=Weights(rd.ReadByte(),rd.ReadByte(),rd.ReadByte(),rd.ReadByte(),rd);
                }
                clips=new Clip[takes];
                for(int i=0;i<takes;i++){
                    ReadName(rd);var clip=new Clip{duration=rd.ReadSingle()};
                    int frames=rd.ReadUInt16();clip.rotations=new Quaternion[frames,count];
                    for(int f=0;f<frames;f++)for(int j=0;j<count;j++){
                        const float k=1f/32767;
                        clip.rotations[f,j]=new Quaternion(rd.ReadInt16()*k,rd.ReadInt16()*k,rd.ReadInt16()*k,rd.ReadInt16()*k).normalized;
                    }
                    clips[i]=clip;
                }
                if(rd.BaseStream.Position!=rd.BaseStream.Length)throw new InvalidDataException("Unexpected dragon rig payload");
            }
            Resources.UnloadAsset(data);
        }

        internal DragonArmature(Transform root)
        {
            bones=new Transform[names.Length];globals=new Matrix4x4[names.Length];skin=new Matrix4x4[names.Length];
            for(int i=0;i<bones.Length;i++){
                var bone=new GameObject(names[i]).transform;
                int parent=parents[i];bone.SetParent(parent<0?root:bones[parent],false);
                bone.localPosition=parent<0?bind[i]:bind[i]-bind[parent];
                bones[i]=bone;
            }
        }
        internal Matrix4x4[] SkinMatrices=>skin;
        internal void Pose(bool held,float t,float remaining)
        {
            float launch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.33f,.57f,t));
            float strike=held?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.85f,1.65f,remaining));
            float strikeClock=Mathf.Clamp((2.85f-remaining)/(DragonCastPath.Speed*1.13f),0,.80f);
            for(int i=0;i<bones.Length;i++){
                Quaternion rotation;
                if(held)rotation=clips[0].At(i,t,true);
                else{
                    rotation=clips[2].At(i,t-.31f,true);
                    if(launch<1)rotation=Quaternion.Slerp(clips[1].At(i,t,false),rotation,launch);
                    if(strike>0)rotation=Quaternion.Slerp(rotation,clips[3].At(i,strikeClock,false),strike);
                }
                bones[i].localRotation=rotation;
                var local=Matrix4x4.TRS(bones[i].localPosition,rotation,Vector3.one);
                globals[i]=parents[i]<0?local:globals[parents[i]]*local;
                skin[i]=globals[i]*inverseBind[i];
            }
        }
        internal Vector3 Snout=>skin[skull].MultiplyPoint3x4(ShenlongForm.Mouth);
        internal Vector3 Crest(int i,out float attachment)
        {
            var e=emitters[i];var w=e.weight;attachment=e.attachment;
            return skin[w.boneIndex0].MultiplyPoint3x4(e.rest)*w.weight0
                +skin[w.boneIndex1].MultiplyPoint3x4(e.rest)*w.weight1
                +skin[w.boneIndex2].MultiplyPoint3x4(e.rest)*w.weight2
                +skin[w.boneIndex3].MultiplyPoint3x4(e.rest)*w.weight3;
        }
    }
}
