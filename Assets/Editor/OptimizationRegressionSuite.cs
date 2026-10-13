using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

public static class OptimizationRegressionSuite
{
    private const int ValidationIterationCount = 3;

    public static void RunAllFromCommandLine()
    {
        try
        {
            for (int iterationIndex = 0; iterationIndex < ValidationIterationCount; iterationIndex++)
            {
                Debug.Log($"[OptimizationRegressionSuite] Pass {iterationIndex + 1}/{ValidationIterationCount} started.");
                ProgressFeatureSmokeTest.Run();
                TutorialUIValidation.ValidateAll();
                UiVisualQualityValidation.ValidateAll();
                ObstacleFeedbackSetup.Validate();
                AssetCleanupTool.ValidateCurrentState();
                ValidateOptimizedAssetSettings();
                Debug.Log($"[OptimizationRegressionSuite] Pass {iterationIndex + 1}/{ValidationIterationCount} passed.");
            }

            Debug.Log("[OptimizationRegressionSuite] All regression passes completed.");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void ValidateOptimizedAssetSettings()
    {
        ValidateStreamingMusic("Assets/Audio/BGM/Deep_In_Space.wav");
        ValidateStreamingMusic("Assets/Audio/BGM/RedsenGameMusic_Afternoon_Cute_Casual_Loopable.wav");
        ValidateAndroidUiTexture("Assets/Art/UI/InGame/SwipeGestureHand.png", 1024);
        ValidateAndroidUiTexture("Assets/Art/UI/InGame/ResultPanel.png", 2048);
        ValidateAppIcon("Assets/Art/AppIcon/BackGroundIcon.png");
        ValidateAppIcon("Assets/Art/AppIcon/ForeGroundIcon.png");
        ValidateAppIcon("Assets/Art/AppIcon/ContarIcon 1.png");
        ValidateAddressablesPlayerBuild();

        if (File.Exists(Path.GetFullPath("Assets/Art/UI/InGame/SettingPanel 1.png")))
            throw new InvalidOperationException("Unused duplicate SettingPanel 1.png still exists.");
    }

    private static void ValidateStreamingMusic(string assetPath)
    {
        AudioImporter audioImporter = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (audioImporter == null)
            throw new InvalidOperationException($"Missing BGM importer: {assetPath}");

        AudioImporterSampleSettings sampleSettings = audioImporter.defaultSampleSettings;
        if (sampleSettings.loadType != AudioClipLoadType.Streaming
            || sampleSettings.compressionFormat != AudioCompressionFormat.Vorbis
            || !Mathf.Approximately(sampleSettings.quality, 0.8f)
            || sampleSettings.preloadAudioData)
        {
            throw new InvalidOperationException($"BGM optimization settings are invalid: {assetPath}");
        }
    }

    private static void ValidateAndroidUiTexture(string assetPath, int maximumTextureSize)
    {
        TextureImporter textureImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (textureImporter == null)
            throw new InvalidOperationException($"Missing UI texture importer: {assetPath}");

        TextureImporterPlatformSettings platformSettings = textureImporter.GetPlatformTextureSettings("Android");
        if (!platformSettings.overridden
            || platformSettings.maxTextureSize != maximumTextureSize
            || platformSettings.format != TextureImporterFormat.ASTC_4x4)
        {
            throw new InvalidOperationException($"Android UI texture settings are invalid: {assetPath}");
        }
    }

    private static void ValidateAppIcon(string assetPath)
    {
        TextureImporter textureImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (textureImporter == null)
            throw new InvalidOperationException($"Missing app icon importer: {assetPath}");

        TextureImporterPlatformSettings platformSettings = textureImporter.GetPlatformTextureSettings("Android");
        if (!platformSettings.overridden || platformSettings.textureCompression != TextureImporterCompression.Uncompressed)
            throw new InvalidOperationException($"Android app icon must remain uncompressed: {assetPath}");
    }

    private static void ValidateAddressablesPlayerBuild()
    {
        AddressableAssetSettings addressableSettings = AddressableAssetSettingsDefaultObject.Settings;
        if (addressableSettings == null
            || addressableSettings.BuildAddressablesWithPlayerBuild
            != AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer)
        {
            throw new InvalidOperationException("Addressables must be rebuilt with every player build.");
        }

        string localBuildPath = addressableSettings.profileSettings.GetValueByName(
            addressableSettings.activeProfileId,
            AddressableAssetSettings.kLocalBuildPath);
        if (string.IsNullOrEmpty(localBuildPath) || !localBuildPath.Contains("[BuildTarget]"))
            throw new InvalidOperationException("Addressables Local.BuildPath must include [BuildTarget].");
    }
}
