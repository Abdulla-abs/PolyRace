using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;
using System.Xml;
using TSW.Loca;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class PolyRaceLocalization
{
    [MenuItem("Tools/PolyRace/Validate Chinese Localization")]
    public static void Validate()
    {
        DirtyLoca.Load("LanguageDef");
        Require(DirtyLoca.CurrentLanguageCode == "zh-CN", "Default language must be Chinese");
        Require(DirtyLoca.GetTextValue("MainMenu") == "主菜单", "Chinese initial text");
        var chinese = ReadLanguage("zh-CN");
        var english = ReadLanguage("en");
        Require(chinese.Count == english.Count, "Language key counts");
        foreach (var pair in english)
        {
            Require(chinese.ContainsKey(pair.Key), "Missing Chinese key: " + pair.Key);
            Require(!string.IsNullOrEmpty(chinese[pair.Key]), "Empty Chinese key: " + pair.Key);
            Require(Placeholders(pair.Value) == Placeholders(chinese[pair.Key]), "Format placeholders: " + pair.Key);
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] {"Assets/Resources/Prefabs"}))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (var loc in root.GetComponentsInChildren<LocalizedText>(true))
                Require(chinese.ContainsKey(loc.localizedKey), "Missing prefab key: " + path + "/" + loc.localizedKey);
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, "Missing script: " + path);
        }
        DirtyLoca.UseLanguage("en");
        Require(DirtyLoca.GetTextValue("MainMenu") == "Main menu", "English switching");
        DirtyLoca.UseLanguage("zh-CN");
        Require(DirtyLoca.GetTextValue("MainMenu") == "主菜单", "Chinese switching");
        Require(DirtyLoca.GetValueOrDefault("UnknownOptionalKey", "original") == "original", "Optional lookup");
        var chars = new string(string.Concat(chinese.Values).Where(c => c > 127 && !char.IsWhiteSpace(c)).Distinct().ToArray());
        foreach (string name in new[] {"NotoSansCJKsc-Regular", "Xolonium-Regular", "Arial"})
        {
            var font = Resources.Load<Font>("Fonts/" + name);
            Require(font != null, "Font import: " + name);
            font.RequestCharactersInTexture(chars, 28, FontStyle.Normal);
            var missing = new List<char>();
            foreach (char c in chars)
            {
                CharacterInfo info;
                if (!font.GetCharacterInfo(c, out info, 28, FontStyle.Normal)) missing.Add(c);
            }
            Debug.Log("[LOCALIZATION] font=" + name + " checked=" + chars.Length + " missing=" + new string(missing.ToArray()));
            Require(missing.Count == 0, "Missing Chinese glyphs in " + name);
        }
        Debug.Log("[LOCALIZATION] PASS keys=" + chinese.Count + " default=" + DirtyLoca.CurrentLanguageCode);

    }

    public static void Preview()
    {
        Validate();
        string output = Environment.GetEnvironmentVariable("POLYRACE_PREVIEW_PATH");
        Require(!string.IsNullOrEmpty(output), "POLYRACE_PREVIEW_PATH is required");
        Directory.CreateDirectory(output);
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        var cameraObject = new GameObject("PreviewCamera", typeof(Camera));
        var camera = cameraObject.GetComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -1000);
        camera.orthographic = true;
        camera.orthographicSize = 540;
        camera.farClipPlane = 2000;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
        var target = new RenderTexture(1920, 1080, 24);
        camera.targetTexture = target;
        var canvasObject = new GameObject("PreviewCanvas", typeof(RectTransform), typeof(Canvas));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvasObject.GetComponent<RectTransform>().sizeDelta = new Vector2(1920, 1080);
        foreach (string name in new[] {"Intro", "MainMenu", "AudioVideoLocalization", "LevelSelection", "About"})
        {
            var prefab = Resources.Load<GameObject>("Prefabs/UI/" + name + "_UIElement");
            var instance = UnityEngine.Object.Instantiate(prefab, canvas.transform, false);
            instance.SetActive(true);
            foreach (Transform child in instance.transform)
                if (child.GetComponent<Game.UI.UIElement>() == null) child.gameObject.SetActive(true);
            foreach (var group in instance.GetComponentsInChildren<CanvasGroup>(true)) group.alpha = 1;
            foreach (var loc in instance.GetComponentsInChildren<LocalizedText>(true))
                loc.GetComponent<Text>().text = DirtyLoca.GetTextValue(loc.localizedKey);
            // Dynamic settings values are normally assigned by MainOptions at runtime.
            foreach (var options in instance.GetComponentsInChildren<Game.UI.MainOptions>(true))
            {
                var fields = new SerializedObject(options);
                foreach (string field in new[] {"_qualityValueText", "_fullscreenValueText"})
                {
                    var property = fields.FindProperty(field);
                    if (property != null && property.objectReferenceValue != null)
                        ((Text)property.objectReferenceValue).text = DirtyLoca.GetTextValue(field == "_qualityValueText" ? "Quality2" : "Yes");
                }
            }
            foreach (var selection in instance.GetComponentsInChildren<Game.UI.LevelSelection>(true))
            {
                var field = new SerializedObject(selection).FindProperty("_seedFormatHelpText");
                if (field != null && field.objectReferenceValue != null)
                    ((Text)field.objectReferenceValue).text = DirtyLoca.GetTextValue("SeedFormatHelp");
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(output, name + ".png"), texture.EncodeToPNG());
            Debug.Log("[LOCALIZATION] preview=" + name);
            UnityEngine.Object.DestroyImmediate(texture);
            UnityEngine.Object.DestroyImmediate(instance);
        }
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(canvasObject);
        UnityEngine.Object.DestroyImmediate(cameraObject);
    }

    private static string Placeholders(string value)
    {
        return string.Join(",", Regex.Matches(value, @"\{[0-9]+(?:[^}]*)?\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v).ToArray());
    }

    private static Dictionary<string,string> ReadLanguage(string code)
    {
        var doc = new XmlDocument();
        doc.LoadXml(Resources.Load<TextAsset>("LanguageData/Language." + code).text);
        var result = new Dictionary<string,string>();
        foreach (XmlElement data in doc.SelectNodes("/root/data")) result.Add(data.GetAttribute("name"), data["value"].InnerText);
        return result;
    }
    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException("[LOCALIZATION] " + reason);
    }
}
