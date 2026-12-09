using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch-only verification. Does not alter scenes, prefabs, UI, or game configuration.
public static class TvExport
{
    public static void Build()
    {
        string output = Environment.GetEnvironmentVariable("POLYRACE_EXPORT_PATH");
        if (string.IsNullOrEmpty(output))
            throw new InvalidOperationException("POLYRACE_EXPORT_PATH is required");
        Debug.Log("[TV_EXPORT] editor=" + Application.unityVersion + " output=" + output);
        if (Application.unityVersion != "2019.4.41f2")
            throw new InvalidOperationException("Expected Unity 2019.4.41f2");
        var settings = new SerializedObject(Resources.FindObjectsOfTypeAll<PlayerSettings>().First());
        bool newInput = settings.FindProperty("enableNativePlatformBackendsForNewInputSystem").boolValue;
        bool disableOldInput = settings.FindProperty("disableOldInputManagerSupport").boolValue;
        Debug.Log("[TV_EXPORT] newInput=" + newInput + " disableOldInput=" + disableOldInput);
        if (!newInput || !disableOldInput)
            throw new InvalidOperationException("Expected the original Input System-only handling");

        foreach (string guid in AssetDatabase.FindAssets("t:Model"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.StartsWith("Assets/")) continue;
            var objects = AssetDatabase.LoadAllAssetsAtPath(path);
            int meshes = objects.OfType<Mesh>().Count();
            Debug.Log("[TV_EXPORT] model=" + path + " meshes=" + meshes);
            if (meshes == 0) throw new InvalidOperationException("Model has no meshes: " + path);
        }

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length != 1 || scenes[0] != "Assets/Scenes/Main_Scene.unity")
            throw new InvalidOperationException("Unexpected build scenes: " + string.Join(",", scenes));
        var scene = EditorSceneManager.OpenScene(scenes[0], OpenSceneMode.Single);
        int missing = scene.GetRootGameObjects().Sum(MissingScripts);
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            int count = MissingScripts(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            if (count > 0) Debug.LogError("[TV_EXPORT] missing scripts=" + count + " prefab=" + path);
            missing += count;
        }
        Debug.Log("[TV_EXPORT] scene/prefab missingScripts=" + missing);
        if (missing != 0) throw new InvalidOperationException("Missing scene/prefab scripts");

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel19;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel30;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
        AssetDatabase.SaveAssets();
        Debug.Log("[TV_EXPORT] Android API19 ARMv7 IL2CPP; build started");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = scenes, target = BuildTarget.Android,
            locationPathName = output, options = BuildOptions.None
        });
        Debug.Log("[TV_EXPORT] result=" + report.summary.result + " errors=" + report.summary.totalErrors
            + " warnings=" + report.summary.totalWarnings + " size=" + report.summary.totalSize);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(output), "build-result.txt"),
            "editor=" + Application.unityVersion + "\nresult=" + report.summary.result
            + "\nerrors=" + report.summary.totalErrors + "\nwarnings=" + report.summary.totalWarnings + "\n");
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("TV Android export failed: " + report.summary.result);
    }

    private static int MissingScripts(GameObject root)
    {
        return root.GetComponentsInChildren<Transform>(true)
            .Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
    }
}
