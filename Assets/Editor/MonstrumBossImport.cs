using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuestSealDojo;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

public static class MonstrumBossImport
{
    const string Root = "Assets/Coop/GiantHunt/Resources/GiantHunt/";
    static string folder;
    static readonly Dictionary<Material,Material> materials = new Dictionary<Material,Material>();

    public static void Import()
    {
        var bundle = AssetBundle.LoadFromFile(Environment.GetEnvironmentVariable("GIANT_BUNDLE"));
        if (!bundle) throw new Exception("Could not load Monstrum bundle");
        try { Build(bundle, true); Build(bundle, false); AssetDatabase.SaveAssets(); }
        finally { bundle.Unload(true); }
    }

    static void Build(AssetBundle bundle, bool snake)
    {
        string key = snake ? "Asmodeus" : "Svalt";
        folder = Root + key + "/";
        Directory.CreateDirectory(folder); AssetDatabase.Refresh();
        materials.Clear();
        var path = bundle.GetAllAssetNames().Single(n => n.EndsWith("/boss" + key.ToLowerInvariant() + "_tw.prefab"));
        var src = bundle.LoadAsset<GameObject>(path).GetComponentInChildren<Animator>(true);
        var poses = src.runtimeAnimatorController.animationClips.GroupBy(c => c.name).ToDictionary(g=>g.Key,g=>g.First());
        var root = new GameObject(src.name);
        try
        {
            var nodes = new Dictionary<Transform,Transform>{{src.transform,root.transform}};
            foreach (var t in src.GetComponentsInChildren<Transform>(true))
            {
                if (t==src.transform) continue;
                var child = new GameObject(t.name).transform;
                child.SetParent(nodes[t.parent],false);
                child.SetLocalPositionAndRotation(t.localPosition,t.localRotation);
                child.localScale=t.localScale; child.gameObject.SetActive(t.gameObject.activeSelf); nodes[t]=child;
            }
            foreach (var r in src.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.sharedMesh || !r.enabled) continue;
                var model=nodes[r.transform].gameObject.AddComponent<SkinnedMeshRenderer>();
                model.sharedMesh=SaveCopy(r.sharedMesh,r.sharedMesh.name+".asset");
                model.bones=r.bones.Select(b=>b && nodes.TryGetValue(b,out var n)?n:null).ToArray();
                model.rootBone=r.rootBone && nodes.ContainsKey(r.rootBone)?nodes[r.rootBone]:null;
                model.localBounds=r.localBounds; model.updateWhenOffscreen=true;
                model.sharedMaterials=r.sharedMaterials.Select(MaterialFor).ToArray();
            }
            var anim=root.AddComponent<Animator>();
            if(src.avatar) anim.avatar=SaveCopy(src.avatar,"Rig.asset");
            anim.applyRootMotion=false; anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var def=ScriptableObject.CreateInstance<GiantBossDefinition>();
            def.serpent=snake; def.title=snake?"阿斯莫德 · 巨蝰":"斯瓦尔特 · 林地巨兽";
            def.idle=BakeClip(poses[snake?"Idle":"_Idledown1_Anim"],"Idle",anim);
            def.approach=BakeClip(poses[snake?"Crawl":"_Running_Anim - Modified - Modified"],"Approach",anim);
            def.strike=BakeClip(poses[snake?"Bite":"_Attack1_Anim"],"Strike",anim);
            def.heavy=BakeClip(poses[snake?"JumpBite":"_Attack4_Anim"],"Heavy",anim);
            def.hurt=BakeClip(poses[snake?"GetHitFront":"_Gethitback_Anim"],"Hurt",anim);
            var ragPath=bundle.GetAllAssetNames().FirstOrDefault(n=>n.EndsWith("/tmmonsteritemboss"+key.ToLowerInvariant()+"ragdoll_tw.prefab"));
            if(ragPath!=null){
                var rag=bundle.LoadAsset<GameObject>(ragPath).GetComponentInChildren<Animator>(true);
                var death=rag && rag.runtimeAnimatorController?rag.runtimeAnimatorController.animationClips.FirstOrDefault(c=>c.name.IndexOf("death",StringComparison.OrdinalIgnoreCase)>=0):null;
                if(death)def.death=BakeClip(death,"Death",anim,true);
            }
            var graph=PlayableGraph.Create();var output=AnimationPlayableOutput.Create(graph,"Pose",anim);
            var clip=AnimationClipPlayable.Create(graph,def.idle);output.SetSourcePlayable(clip);graph.Play();graph.Evaluate(.1f);
            var bounds=new Bounds(); bool first=true;
            foreach(var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                for(var a=r.transform;a!=null && a!=root.transform;a=a.parent)a.gameObject.SetActive(true);
                var mesh=r.sharedMesh;var verts=mesh.vertices;var weights=mesh.boneWeights;var binds=mesh.bindposes;var bones=r.bones;
                var mats=Enumerable.Range(0,binds.Length).Select(i=>bones[i].localToWorldMatrix*binds[i]).ToArray();
                for(int i=0;i<verts.Length;i++){
                    var w=weights[i];var v=verts[i];
                    var pt=mats[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0+mats[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1+
                        mats[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2+mats[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
                    if(first){bounds=new Bounds(pt,Vector3.zero);first=false;}else bounds.Encapsulate(pt);
                }
            }
            graph.Destroy();
            if(first || bounds.size.y<.01f)throw new Exception("Invalid original model "+key+" bounds="+bounds.ToString("F6")+" first="+first);
            def.scale=(snake?14f:8.5f)/(snake?Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z):bounds.size.y);
            def.groundOffset=-bounds.min.y*def.scale;def.height=bounds.size.y*def.scale;
            def.radius=snake?2.1f:1.65f;def.attackReach=snake?6.3f:5.4f;def.speed=snake?3.25f:3.85f;
            def.model=PrefabUtility.SaveAsPrefabAsset(root,folder+"Model.prefab");
            AssetDatabase.CreateAsset(def,Root+key+".asset");EditorUtility.SetDirty(def);
            Debug.Log("GIANT IMPORT "+key+" bounds="+bounds+" scale="+def.scale+" height="+def.height+" clips="+string.Join(",",poses.Keys));
        }
        finally { Object.DestroyImmediate(root); }
    }

    static T SaveCopy<T>(T original,string file) where T:Object
    {
        var copy=Object.Instantiate(original);copy.name=original.name;copy.hideFlags=HideFlags.None;
        AssetDatabase.CreateAsset(copy,folder+file);return copy;
    }

    static AnimationClip BakeClip(AnimationClip source,string label,Animator anim,bool optional=false)
    {
        var skeleton=anim.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r=>r.bones)
            .Where(t=>t!=null).SelectMany(t=>t.GetComponentsInParent<Transform>(true)).Where(t=>t!=anim.transform).Distinct().ToArray();
        var initial=skeleton.Select(t=>(t.localPosition,t.localRotation,t.localScale)).ToArray();
        var graph=PlayableGraph.Create("Sample source motions");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var playable=AnimationClipPlayable.Create(graph,source);
        AnimationPlayableOutput.Create(graph,"source",anim).SetSourcePlayable(playable);graph.Play();
        int steps=Math.Max(3,Mathf.CeilToInt(source.length*24f)+1);
        var samples=new float[skeleton.Length,10,steps];
        for(int j=0;j<steps;j++){
            float time=source.length*j/(steps-1f);playable.SetTime(time);graph.Evaluate(0);
            for(int i=0;i<skeleton.Length;i++){
                var t=skeleton[i];var pos=t.localPosition;var rot=t.localRotation;var s=t.localScale;
                if(j>0 && Quaternion.Dot(rot,new Quaternion(samples[i,3,j-1],samples[i,4,j-1],samples[i,5,j-1],samples[i,6,j-1]))<0)
                    rot=new Quaternion(-rot.x,-rot.y,-rot.z,-rot.w);
                for(int k=0;k<3;k++){samples[i,k,j]=pos[k];samples[i,k+7,j]=s[k];}
                for(int k=0;k<4;k++)samples[i,k+3,j]=rot[k];
            }
        }
        graph.Destroy();
        var clip=new AnimationClip{name=source.name,frameRate=24f};
        var bindings=new List<EditorCurveBinding>();var curves=new List<AnimationCurve>();int animated=0;
        string[] props={"localPosition.x","localPosition.y","localPosition.z","localRotation.x","localRotation.y","localRotation.z","localRotation.w","localScale.x","localScale.y","localScale.z"};
        for(int i=0;i<skeleton.Length;i++){
            var t=skeleton[i];var bind=initial[i];t.SetLocalPositionAndRotation(bind.localPosition,bind.localRotation);t.localScale=bind.localScale;
            string path=AnimationUtility.CalculateTransformPath(t,anim.transform);
            for(int k=0;k<10;k++){
                float v=samples[i,k,0];bool varied=false;
                for(int j=1;j<steps;j++)if(Mathf.Abs(samples[i,k,j]-v)>.00001f){varied=true;break;}
                if(varied)animated++;
                var keys=new Keyframe[varied?steps:2];
                for(int j=0;j<keys.Length;j++){
                    int index=varied?j:j*(steps-1);
                    keys[j]=new Keyframe(source.length*index/(steps-1f),samples[i,k,index]);
                }
                bindings.Add(EditorCurveBinding.FloatCurve(path,typeof(Transform),props[k]));curves.Add(new AnimationCurve(keys));
            }
        }
        Debug.Log("GIANT CURVES "+label+" active="+animated+" length="+source.length);
        if(animated==0){if(optional)return null;throw new Exception("No original skeletal movement for "+source.name);}
        AnimationUtility.SetEditorCurves(clip,bindings.ToArray(),curves.ToArray());clip.EnsureQuaternionContinuity();
        AssetDatabase.CreateAsset(clip,folder+label+".anim");return clip;
    }

    static Material MaterialFor(Material src)
    {
        if(materials.TryGetValue(src,out var seen))return seen;
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=src.name};
        var map=src.name.Contains("Viper")?new[]{"ViperTexture1","T_GiantViper_Normal","ViperEmissive"}
            :src.name.Contains("hair")?new[]{"T_Hair_Vendigo_Alpha","T_Hiar_vendigo_Normal",""}
            :src.name.Contains("Lava")?new[]{"T_Lava73 666_basecolor","T_Lava76 666_normal","T_Lava74 666_emissive"}
            :new[]{"T_vendigotexturing_Vendigo_BaseMap","T_vendigotexturing_Vendigo_Normal","BossSvalt_TW_Vendigo_Emission"};
        Texture2D Tex(string n)=>AssetDatabase.LoadAssetAtPath<Texture2D>(folder+n+".png");
        if(!Tex(map[0]))throw new Exception("Missing original diffuse texture "+map[0]);
        mat.SetTexture("_BaseMap",Tex(map[0]));mat.SetFloat("_Smoothness",.28f);
        string norm=folder+map[1]+".png";
        if(AssetImporter.GetAtPath(norm) is TextureImporter importer && importer.textureType!=TextureImporterType.NormalMap){
            importer.textureType=TextureImporterType.NormalMap;importer.SaveAndReimport();
        }
        mat.SetTexture("_BumpMap",Tex(map[1]));mat.EnableKeyword("_NORMALMAP");
        if(map[2]!=""){mat.SetTexture("_EmissionMap",Tex(map[2]));mat.SetColor("_EmissionColor",Color.white*.42f);mat.EnableKeyword("_EMISSION");}
        if(src.name.Contains("hair")){mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.46f);mat.EnableKeyword("_ALPHATEST_ON");mat.SetFloat("_Cull",0);mat.renderQueue=2450;}
        AssetDatabase.CreateAsset(mat,folder+src.name+".mat");materials[src]=mat;return mat;
    }
}
