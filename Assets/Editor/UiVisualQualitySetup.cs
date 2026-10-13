using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class UiVisualQualitySetup
{
    private const string AndroidPlatformName = "Android";
    private const string InGameScenePath = "Assets/Scenes/InGameScene.unity";
    private const string LobbyScenePath = "Assets/Scenes/LobbyScene.unity";
    private const string SettingsPrefabPath = "Assets/PreFab/SettingsPanel.prefab";
    private const string StageSelectPanelPath = "Assets/Art/UI/Lobby/StageSelectPanelBackground.png";
    private const string ResultPanelBackgroundPath = "Assets/Art/UI/InGame/ResultPanelBackground.png";

    private static readonly string[] SimpleSpritePaths =
    {
        StageSelectPanelPath,
        "Assets/Art/UI/Common/yellowButton.png",
        "Assets/Art/UI/Common/purpleButton.png",
        "Assets/Art/UI/Lobby/blueButton.png",
        "Assets/Art/UI/Lobby/greenButton.png",
        "Assets/Art/UI/Lobby/pinkButton.png",
        "Assets/Art/UI/InGame/ResultButtonBackground.png"
    };

    [MenuItem("Tools/Contar/Apply Refined UI Visual Quality")]
    public static void Apply()
    {
        ConfigureAtlasSourceTextures(AssetCleanupCatalog.CommonUiSpritePaths);
        ConfigureAtlasSourceTextures(AssetCleanupCatalog.LobbyUiSpritePaths);
        ConfigureAtlasSourceTextures(AssetCleanupCatalog.InGameUiSpritePaths);

        for (int pathIndex = 0; pathIndex < SimpleSpritePaths.Length; pathIndex++)
            ConfigureSpriteBorder(SimpleSpritePaths[pathIndex], Vector4.zero);

        ConfigureSpriteBorder(ResultPanelBackgroundPath, Vector4.zero);

        ConfigureScene(InGameScenePath);
        ConfigureScene(LobbyScenePath);
        ConfigureSettingsPrefab();
        AssetDatabase.SaveAssets();
        Debug.Log("[UiVisualQualitySetup] Refined button, panel, and atlas-source settings are applied.");
    }

    private static void ConfigureAtlasSourceTextures(string[] spritePaths)
    {
        for (int pathIndex = 0; pathIndex < spritePaths.Length; pathIndex++)
        {
            TextureImporter textureImporter = AssetImporter.GetAtPath(spritePaths[pathIndex]) as TextureImporter;
            if (textureImporter == null)
                throw new InvalidOperationException($"Missing UI texture importer: {spritePaths[pathIndex]}");

            bool changed = textureImporter.textureCompression != TextureImporterCompression.Uncompressed
                || textureImporter.crunchedCompression
                || textureImporter.mipmapEnabled;
            textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
            textureImporter.crunchedCompression = false;
            textureImporter.mipmapEnabled = false;

            TextureImporterPlatformSettings androidSettings =
                textureImporter.GetPlatformTextureSettings(AndroidPlatformName);
            if (!androidSettings.overridden
                || androidSettings.maxTextureSize != 2048
                || androidSettings.format != TextureImporterFormat.RGBA32
                || androidSettings.textureCompression != TextureImporterCompression.Uncompressed
                || androidSettings.crunchedCompression)
            {
                changed = true;
            }

            androidSettings.overridden = true;
            androidSettings.maxTextureSize = 2048;
            androidSettings.format = TextureImporterFormat.RGBA32;
            androidSettings.textureCompression = TextureImporterCompression.Uncompressed;
            androidSettings.crunchedCompression = false;
            textureImporter.SetPlatformTextureSettings(androidSettings);
            if (changed)
                textureImporter.SaveAndReimport();
        }
    }

    private static void ConfigureSpriteBorder(string spritePath, Vector4 border)
    {
        TextureImporter textureImporter = AssetImporter.GetAtPath(spritePath) as TextureImporter;
        if (textureImporter == null)
            throw new InvalidOperationException($"Missing sprite importer: {spritePath}");

        if (textureImporter.spriteBorder == border)
            return;

        textureImporter.spriteBorder = border;
        textureImporter.SaveAndReimport();
    }

    private static void ConfigureScene(string scenePath)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        bool changed = false;
        GameObject[] rootObjects = scene.GetRootGameObjects();
        for (int rootIndex = 0; rootIndex < rootObjects.Length; rootIndex++)
        {
            Image[] images = rootObjects[rootIndex].GetComponentsInChildren<Image>(true);
            if (ConfigureImages(images))
                changed = true;
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static void ConfigureSettingsPrefab()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(SettingsPrefabPath);
        try
        {
            Image[] images = prefabRoot.GetComponentsInChildren<Image>(true);
            if (ConfigureImages(images))
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, SettingsPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static bool ConfigureImages(Image[] images)
    {
        bool changed = false;
        for (int imageIndex = 0; imageIndex < images.Length; imageIndex++)
        {
            Image image = images[imageIndex];
            if (image.sprite == null)
                continue;

            string spritePath = AssetDatabase.GetAssetPath(image.sprite);
            Image.Type expectedType;
            if (Contains(SimpleSpritePaths, spritePath))
                expectedType = Image.Type.Simple;
            else
                continue;

            if (image.type == expectedType)
                continue;

            image.type = expectedType;
            EditorUtility.SetDirty(image);
            changed = true;
        }

        return changed;
    }

    private static bool Contains(string[] paths, string candidatePath)
    {
        for (int pathIndex = 0; pathIndex < paths.Length; pathIndex++)
        {
            if (paths[pathIndex] == candidatePath)
                return true;
        }

        return false;
    }
}
