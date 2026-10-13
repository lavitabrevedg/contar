using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using UnityEngine.UI;

public static class UiVisualQualityValidation
{
    private const string AndroidPlatformName = "Android";
    private const string InGameScenePath = "Assets/Scenes/InGameScene.unity";
    private const string LobbyScenePath = "Assets/Scenes/LobbyScene.unity";
    private const string SettingsPrefabPath = "Assets/PreFab/SettingsPanel.prefab";
    private const string BackgroundPath = "Assets/Art/Background/GameBackGround.png";
    private const string CurrentStageImagePath = "Assets/Art/UI/Lobby/Standalone/CurrStageImage.png";
    private const string ResultButtonPath = "Assets/Art/UI/InGame/ResultButtonBackground.png";
    private const string StageSelectPanelPath = "Assets/Art/UI/Lobby/StageSelectPanelBackground.png";
    private const string YellowButtonPath = "Assets/Art/UI/Common/yellowButton.png";
    private const string PurpleButtonPath = "Assets/Art/UI/Common/purpleButton.png";
    private const string BlueButtonPath = "Assets/Art/UI/Lobby/blueButton.png";
    private const string GreenButtonPath = "Assets/Art/UI/Lobby/greenButton.png";
    private const string PinkButtonPath = "Assets/Art/UI/Lobby/pinkButton.png";

    private static readonly string[] UiAtlasPaths =
    {
        "Assets/Art/Atlases/CommonUIAtlas.spriteatlas",
        "Assets/Art/Atlases/InGameUIAtlas.spriteatlas",
        "Assets/Art/Atlases/LobbyUIAtlas.spriteatlas"
    };

    private static readonly string[] SimpleSpritePaths =
    {
        StageSelectPanelPath,
        ResultButtonPath,
        YellowButtonPath,
        PurpleButtonPath,
        BlueButtonPath,
        GreenButtonPath,
        PinkButtonPath
    };

    public static void ValidateAll()
    {
        ValidateAndroidTexture(BackgroundPath);
        ValidateAndroidTexture(CurrentStageImagePath);

        for (int atlasIndex = 0; atlasIndex < UiAtlasPaths.Length; atlasIndex++)
            ValidateUiAtlas(UiAtlasPaths[atlasIndex]);

        ValidateAtlasSourceTextures(AssetCleanupCatalog.CommonUiSpritePaths);
        ValidateAtlasSourceTextures(AssetCleanupCatalog.LobbyUiSpritePaths);
        ValidateAtlasSourceTextures(AssetCleanupCatalog.InGameUiSpritePaths);

        for (int spriteIndex = 0; spriteIndex < SimpleSpritePaths.Length; spriteIndex++)
            ValidateSpriteBorder(SimpleSpritePaths[spriteIndex], Vector4.zero);

        ValidateSceneImages(InGameScenePath, new[] { ResultButtonPath }, Image.Type.Simple);
        ValidateSceneImages(
            LobbyScenePath,
            new[]
            {
                StageSelectPanelPath,
                YellowButtonPath,
                PurpleButtonPath,
                BlueButtonPath,
                GreenButtonPath,
                PinkButtonPath
            },
            Image.Type.Simple);
        ValidateSettingsPrefab();
        Debug.Log("[UiVisualQualityValidation] Background, atlas sources, button, and panel settings are valid.");
    }

    private static void ValidateAndroidTexture(string assetPath)
    {
        TextureImporter textureImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (textureImporter == null)
            throw new InvalidOperationException($"Missing texture importer: {assetPath}");

        TextureImporterPlatformSettings platformSettings =
            textureImporter.GetPlatformTextureSettings(AndroidPlatformName);
        if (!platformSettings.overridden
            || platformSettings.maxTextureSize != 2048
            || platformSettings.format != TextureImporterFormat.ASTC_4x4
            || platformSettings.compressionQuality != 100
            || textureImporter.mipmapEnabled)
        {
            throw new InvalidOperationException($"Android visual-quality settings are invalid: {assetPath}");
        }
    }

    private static void ValidateUiAtlas(string atlasPath)
    {
        SpriteAtlas spriteAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
        if (spriteAtlas == null)
            throw new InvalidOperationException($"Missing UI atlas: {atlasPath}");

        SpriteAtlasPackingSettings packingSettings = spriteAtlas.GetPackingSettings();
        SpriteAtlasTextureSettings textureSettings = spriteAtlas.GetTextureSettings();
        TextureImporterPlatformSettings platformSettings = spriteAtlas.GetPlatformSettings(AndroidPlatformName);
        if (packingSettings.padding != 8
            || !packingSettings.enableAlphaDilation
            || textureSettings.generateMipMaps
            || !platformSettings.overridden
            || platformSettings.maxTextureSize != 2048
            || platformSettings.format != TextureImporterFormat.ASTC_4x4
            || platformSettings.compressionQuality != 100)
        {
            throw new InvalidOperationException($"UI atlas visual-quality settings are invalid: {atlasPath}");
        }
    }

    private static void ValidateAtlasSourceTextures(string[] spritePaths)
    {
        for (int pathIndex = 0; pathIndex < spritePaths.Length; pathIndex++)
        {
            TextureImporter textureImporter = AssetImporter.GetAtPath(spritePaths[pathIndex]) as TextureImporter;
            TextureImporterPlatformSettings androidSettings = textureImporter == null
                ? new TextureImporterPlatformSettings()
                : textureImporter.GetPlatformTextureSettings(AndroidPlatformName);
            if (textureImporter == null
                || textureImporter.textureCompression != TextureImporterCompression.Uncompressed
                || textureImporter.crunchedCompression
                || textureImporter.mipmapEnabled
                || !androidSettings.overridden
                || androidSettings.maxTextureSize != 2048
                || androidSettings.format != TextureImporterFormat.RGBA32
                || androidSettings.textureCompression != TextureImporterCompression.Uncompressed
                || androidSettings.crunchedCompression)
            {
                throw new InvalidOperationException(
                    $"UI atlas source must remain uncompressed without mipmaps: {spritePaths[pathIndex]}");
            }
        }
    }

    private static void ValidateSpriteBorder(string spritePath, Vector4 expectedBorder)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null)
            throw new InvalidOperationException($"Missing UI sprite: {spritePath}");

        Vector4 border = sprite.border;
        if (border != expectedBorder)
            throw new InvalidOperationException($"Unexpected sprite border: {spritePath}");
    }

    private static void ValidateSceneImages(
        string scenePath,
        string[] expectedSpritePaths,
        Image.Type expectedType)
    {
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool openedForValidation = !scene.IsValid() || !scene.isLoaded;
        if (openedForValidation)
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

        try
        {
            HashSet<string> foundSpritePaths = new HashSet<string>();
            GameObject[] rootObjects = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < rootObjects.Length; rootIndex++)
            {
                Image[] images = rootObjects[rootIndex].GetComponentsInChildren<Image>(true);
                ValidateImages(images, expectedSpritePaths, foundSpritePaths, scenePath, expectedType);
            }

            for (int pathIndex = 0; pathIndex < expectedSpritePaths.Length; pathIndex++)
            {
                if (!foundSpritePaths.Contains(expectedSpritePaths[pathIndex]))
                    throw new InvalidOperationException($"Expected sliced Image is missing from {scenePath}: {expectedSpritePaths[pathIndex]}");
            }
        }
        finally
        {
            if (openedForValidation && scene.IsValid())
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void ValidateSettingsPrefab()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(SettingsPrefabPath);
        try
        {
            HashSet<string> foundSpritePaths = new HashSet<string>();
            string[] expectedSpritePaths = { YellowButtonPath, PurpleButtonPath };
            Image[] images = prefabRoot.GetComponentsInChildren<Image>(true);
            ValidateImages(
                images,
                expectedSpritePaths,
                foundSpritePaths,
                SettingsPrefabPath,
                Image.Type.Simple);

            for (int pathIndex = 0; pathIndex < expectedSpritePaths.Length; pathIndex++)
            {
                if (!foundSpritePaths.Contains(expectedSpritePaths[pathIndex]))
                    throw new InvalidOperationException(
                        $"Expected sliced Image is missing from {SettingsPrefabPath}: {expectedSpritePaths[pathIndex]}");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void ValidateImages(
        Image[] images,
        string[] expectedSpritePaths,
        HashSet<string> foundSpritePaths,
        string ownerPath,
        Image.Type expectedType)
    {
        for (int imageIndex = 0; imageIndex < images.Length; imageIndex++)
        {
            Image image = images[imageIndex];
            if (image.sprite == null)
                continue;

            string spritePath = AssetDatabase.GetAssetPath(image.sprite);
            if (!Contains(expectedSpritePaths, spritePath))
                continue;

            foundSpritePaths.Add(spritePath);
            if (image.type != expectedType)
                throw new InvalidOperationException(
                    $"Unexpected Image type in {ownerPath}/{image.name}: {image.type}");
        }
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
