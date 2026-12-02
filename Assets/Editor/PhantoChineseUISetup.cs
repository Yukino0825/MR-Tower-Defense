// Copy this file into Assets/Editor in Unity-Phanto, then use
// Tools > Phanto > Localization > Build and assign Traditional Chinese font.
using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class PhantoChineseUISetup
{
    private const string SourceFontPath = "Assets/Phanto/UI/Fonts/NotoSansCJKtc-Regular.otf";
    private const string FontAssetPath = "Assets/Phanto/UI/Fonts/NotoSansTC Dynamic SDF.asset";
    private static readonly string[] PrefabPaths =
    {
        "Assets/Phanto/Lobby/Prefabs/LobbyGUI.prefab",
        "Assets/Phanto/Tutorial/Prefabs/GUITutorialHand.prefab",
        "Assets/Phanto/Gameplay/Prefabs/GUI.prefab",
        "Assets/Phanto/Gameplay/Prefabs/NGUI.prefab",
        "Assets/Phanto/Gameplay/Prefabs/GUIStatisticsHand.prefab",
    };

    private static readonly string[] ScenePaths =
    {
        "Assets/Phanto/Scenes/Features/UserInBounds.unity",
        "Assets/Phanto/Scenes/Features/DepthOcclusion.unity",
        "Assets/Phanto/Scenes/Features/HapticsDemo.unity",
    };

    [MenuItem("Tools/Phanto/Localization/Build and assign Traditional Chinese font")]
    public static void BuildAndAssign()
    {
        var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
        if (sourceFont == null)
        {
            EditorUtility.DisplayDialog("Phanto Chinese UI", $"Font not found:\n{SourceFontPath}\n\nCopy the Noto Sans TC font into this path, then run again.", "OK");
            return;
        }

        var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (fontAsset == null)
        {
            fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, true);
            fontAsset.name = "NotoSansTC Dynamic SDF";
            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            foreach (var atlas in fontAsset.atlasTextures)
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
        }

        fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
        foreach (var prefabPath in PrefabPaths)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                    text.font = fontAsset;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

foreach (var scenePath in ScenePaths)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                    text.font = fontAsset;
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Phanto Chinese UI", "Traditional Chinese TMP font was generated and assigned to the UI assets.", "OK");
    }
}
