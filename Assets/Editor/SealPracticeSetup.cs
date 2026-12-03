using System;
using System.Linq;
using QuestSealDojo;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SealPracticeSetup
{
    private const string Folder = "Assets/SealPractice/";
    private const string Demo = "Assets/Samples/Meta XR Interaction SDK/209.0.0/Example Scenes/PoseExamples.unity";
    private const string Practice = Folder + "SealPractice.unity";

    public static void PrepareAndBuild()
    {
        SealRuleChecks.Verify();
        var importer = AssetImporter.GetAtPath(Folder + "SealGuide.png") as TextureImporter;
        if (!importer) throw new BuildFailedException("Seal guide texture is missing.");
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Practice) && !AssetDatabase.CopyAsset(Demo, Practice))
            throw new BuildFailedException("Could not copy Meta pose training scene.");
        var scene = EditorSceneManager.OpenScene(Practice);
        var room = UnityEngine.Object.FindFirstObjectByType<SealPracticeRoom>();
        if (!room) room = new GameObject("Seal practice").AddComponent<SealPracticeRoom>();
        room.guide = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "SealGuide.png");
        string materialPath = Folder + "Ember.mat";
        room.fireMaterial = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!room.fireMaterial)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) throw new BuildFailedException("URP Unlit shader is missing.");
            var material = new Material(shader) { name = "Ember" };
            material.SetColor("_BaseColor", new Color(1f, 0.23f, 0.036f));
            AssetDatabase.CreateAsset(material, materialPath);
            room.fireMaterial = material;
        }
        EditorUtility.SetDirty(room);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new BuildFailedException("Could not save practice scene.");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Practice, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("SealPractice is the startup scene. Meta pose examples and six custom seals are present.");
        QuestApkBuild.Build();
    }
}
