using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace QuestSealDojo
{
    public sealed class FirelightCloister : MonoBehaviour
    {
        const string ResourcesPath="Firelight/";
        public MeshCollider Floor {get;private set;}
        static readonly string[] textures={"Limestone","Grain","Patina","Hide","FarCourt"};
        static readonly Material[] finishes=new Material[textures.Length];
        static readonly int interior=Shader.PropertyToID("_DojoInterior");
        static Material Finish(int kind)
        {
            if(finishes[kind])return finishes[kind];
            var mat=new Material(Resources.Load<Shader>(ResourcesPath+(kind==4?"Courtyard":"FirelightSurface"))){hideFlags=HideFlags.DontSave};
            mat.mainTexture=Resources.Load<Texture2D>(ResourcesPath+textures[kind]);
            if(kind!=4)
            {
                mat.SetFloat("_Finish",kind);
                if(kind==0)
                {
                    mat.SetTexture("_Gas",Resources.Load<Texture2D>(ResourcesPath+"GasFilaments"));
                    var noise=Resources.Load<Texture2D>(ResourcesPath+"FlameNoise");
                    if(noise)mat.SetTexture("_NoiseTex",noise);
                    var flip=Resources.Load<Texture2D>(ResourcesPath+"WandFireFlipbook");
                    if(flip)mat.SetTexture("_FireFlip",flip);
                }
                mat.SetTexture("_Relief",Resources.Load<Texture2D>(ResourcesPath+"LimestoneRelief"));
            }
            return finishes[kind]=mat;
        }
        static GameObject Piece(Transform parent,string name,int kind)
        {
            var o=new GameObject(name);o.transform.SetParent(parent,false);
            o.AddComponent<MeshFilter>().sharedMesh=Resources.Load<Mesh>(ResourcesPath+name);
            var r=o.AddComponent<MeshRenderer>();r.sharedMaterial=Finish(kind);
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            if(kind==3)r.localBounds=new Bounds(Vector3.zero,Vector3.one*2.4f);
            return o;
        }
        public static Transform MakeWand(Transform parent)
        {
            var root=new GameObject("Walnut and brass wand").transform;root.SetParent(parent,false);
            Piece(root,"WalnutShaft",1);Piece(root,"BrassFerrule",2);Piece(root,"Glove",3).transform.localRotation=Quaternion.Euler(0,0,266);
            return root;
        }
        public static FirelightCloister Create()
        {
            var node=new GameObject("Firelight practice cloister");node.transform.position=new Vector3(0,120,0);
            var room=node.AddComponent<FirelightCloister>();
            Piece(node.transform,"CloisterMasonry",0);Piece(node.transform,"CourtyardBeyond",4);
            var votivePrefab=Resources.Load<GameObject>("SpellMatter/VotiveStand");
            var votiveMaterial=new Material(Resources.Load<Shader>("SpellMatter/Votive")){hideFlags=HideFlags.DontSave};
            foreach(var place in new[]{new Vector3(-.81f,1.350f,.50f),new Vector3(.50f,1.350f,1.08f)})
            {
                var candles=Object.Instantiate(votivePrefab,node.transform);
                candles.transform.localPosition=place;
                candles.transform.localScale=Vector3.one*.46f;
                foreach(var r in candles.GetComponentsInChildren<MeshRenderer>())r.sharedMaterial=votiveMaterial;
            }
            room.votiveMaterial=votiveMaterial;
            var floor=new GameObject("Walkable cloister pavement");
            floor.transform.SetParent(node.transform,false);floor.layer=SealEffects.FieldLayer;
            var m=new Mesh{name="Walkable courtyard",hideFlags=HideFlags.DontSave};
            m.vertices=new[]{new Vector3(-4.25f,0,-3.48f),new Vector3(-4.25f,0,8.1f),new Vector3(4.25f,0,8.1f),new Vector3(4.25f,0,-3.48f)};
            m.triangles=new[]{0,1,2,0,2,3};m.RecalculateNormals();m.RecalculateBounds();
            room.Floor=floor.AddComponent<MeshCollider>();room.Floor.sharedMesh=m;
            void Obstacle(Vector3 position,Vector3 size,float angle=0)
            {
                var b=new GameObject("Cloister stonework");b.transform.SetParent(node.transform,false);
                b.transform.localPosition=position;b.transform.localRotation=Quaternion.Euler(0,angle,0);
                b.layer=GestureTravel.ObstacleLayer;b.AddComponent<BoxCollider>().size=size;
            }
            Obstacle(new Vector3(0,.67f,.69f),new Vector3(5.90f,1.344f,.95f),11.46f);
            foreach(float x in new[]{-.77f,.90f})
                Obstacle(new Vector3(x,2.25f,.91f-x*.203f),new Vector3(.40f,2.18f,.43f));
            foreach(float z in new[]{5.9f,9.1f})foreach(float x in new[]{-5.5f,-2.25f,1.0f,4.25f})
                Obstacle(new Vector3(x,1.16f,z),new Vector3(.41f,2.32f,.41f));
            return room;
        }
        public void SetOccupied(bool occupied)
        {
            gameObject.SetActive(occupied);
            Shader.SetGlobalFloat(interior,occupied?1:0);
        }
        void OnEnable(){Shader.SetGlobalFloat(interior,1);}
        void OnDisable(){Shader.SetGlobalFloat(interior,0);}
        Material votiveMaterial;
        void OnDestroy(){if(votiveMaterial)SpellForms.DestroyObject(votiveMaterial);if(Floor && Floor.sharedMesh)SpellForms.DestroyObject(Floor.sharedMesh);}
    }
}
