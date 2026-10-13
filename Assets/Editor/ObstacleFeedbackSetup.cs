using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ObstacleFeedbackSetup
{
    private const string AudioPath = "Assets/Resources/Sounds/SFX_ObstacleBreak.wav";
    private const string ObstaclePrefabPath = "Assets/PreFab/Obstacle.prefab";
    private const string InGameScenePath = "Assets/Scenes/InGameScene.unity";
    private const string AndroidPlatformName = "Android";

    [MenuItem("Tools/Contar/Apply Obstacle Feedback Setup")]
    public static void Apply()
    {
        AssetDatabase.ImportAsset(AudioPath, ImportAssetOptions.ForceSynchronousImport);
        ConfigureAudioImporter();
        ConfigureObstaclePrefab();
        ConfigureInGameAudioReference();
        AssetDatabase.SaveAssets();
        Debug.Log("[ObstacleFeedbackSetup] Obstacle prefab and break SFX are configured.");
    }

    public static void Validate()
    {
        AudioClip obstacleBreakClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath);
        AudioImporter audioImporter = AssetImporter.GetAtPath(AudioPath) as AudioImporter;
        if (obstacleBreakClip == null || audioImporter == null)
            throw new InvalidOperationException("Obstacle break SFX is missing.");

        AudioImporterSampleSettings defaultSettings = audioImporter.defaultSampleSettings;
        AudioImporterSampleSettings androidSettings = audioImporter.GetOverrideSampleSettings(AndroidPlatformName);
        if (!audioImporter.forceToMono
            || defaultSettings.loadType != AudioClipLoadType.DecompressOnLoad
            || !defaultSettings.preloadAudioData
            || androidSettings.loadType != AudioClipLoadType.DecompressOnLoad
            || androidSettings.sampleRateSetting != AudioSampleRateSetting.OverrideSampleRate
            || androidSettings.sampleRateOverride != 22050
            || androidSettings.compressionFormat != AudioCompressionFormat.Vorbis
            || !Mathf.Approximately(androidSettings.quality, 0.7f)
            || !androidSettings.preloadAudioData)
        {
            throw new InvalidOperationException("Obstacle break SFX import settings are invalid.");
        }

        GameObject obstaclePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ObstaclePrefabPath);
        if (obstaclePrefab == null || obstaclePrefab.GetComponent<NumberObstacleFeedback>() == null)
            throw new InvalidOperationException("NumberObstacleFeedback is missing from the obstacle prefab.");

        ValidateInGameAudioReference(obstacleBreakClip);
    }

    private static void ConfigureAudioImporter()
    {
        AudioImporter audioImporter = AssetImporter.GetAtPath(AudioPath) as AudioImporter;
        if (audioImporter == null)
            throw new InvalidOperationException($"Missing audio importer: {AudioPath}");

        AudioImporterSampleSettings defaultSettings = audioImporter.defaultSampleSettings;
        defaultSettings.loadType = AudioClipLoadType.DecompressOnLoad;
        defaultSettings.preloadAudioData = true;
        audioImporter.defaultSampleSettings = defaultSettings;
        audioImporter.forceToMono = true;
        audioImporter.loadInBackground = false;

        AudioImporterSampleSettings androidSettings = defaultSettings;
        androidSettings.loadType = AudioClipLoadType.DecompressOnLoad;
        androidSettings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
        androidSettings.sampleRateOverride = 22050;
        androidSettings.compressionFormat = AudioCompressionFormat.Vorbis;
        androidSettings.quality = 0.7f;
        androidSettings.preloadAudioData = true;
        if (!audioImporter.SetOverrideSampleSettings(AndroidPlatformName, androidSettings))
            throw new InvalidOperationException("Could not apply Android obstacle break SFX settings.");

        audioImporter.SaveAndReimport();
    }

    private static void ConfigureObstaclePrefab()
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ObstaclePrefabPath);
        try
        {
            if (prefabRoot.GetComponent<NumberObstacleFeedback>() == null)
                prefabRoot.AddComponent<NumberObstacleFeedback>();

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, ObstaclePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void ConfigureInGameAudioReference()
    {
        Scene inGameScene = EditorSceneManager.OpenScene(InGameScenePath, OpenSceneMode.Single);
        if (!inGameScene.IsValid())
            throw new InvalidOperationException($"Could not open {InGameScenePath}.");

        AudioService audioService = UnityEngine.Object.FindFirstObjectByType<AudioService>(FindObjectsInactive.Include);
        AudioClip obstacleBreakClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath);
        if (audioService == null || obstacleBreakClip == null)
            throw new InvalidOperationException("InGame AudioService or obstacle break SFX is missing.");

        SerializedObject serializedAudioService = new SerializedObject(audioService);
        SerializedProperty obstacleBreakClipProperty = serializedAudioService.FindProperty("obstacleBreakClip");
        if (obstacleBreakClipProperty == null)
            throw new InvalidOperationException("AudioService obstacleBreakClip property is missing.");

        obstacleBreakClipProperty.objectReferenceValue = obstacleBreakClip;
        serializedAudioService.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(audioService);
        EditorSceneManager.MarkSceneDirty(inGameScene);
        EditorSceneManager.SaveScene(inGameScene);
    }

    private static void ValidateInGameAudioReference(AudioClip expectedClip)
    {
        Scene inGameScene = SceneManager.GetSceneByPath(InGameScenePath);
        bool openedForValidation = !inGameScene.IsValid() || !inGameScene.isLoaded;
        if (openedForValidation)
            inGameScene = EditorSceneManager.OpenScene(InGameScenePath, OpenSceneMode.Additive);

        try
        {
            AudioService audioService = null;
            GameObject[] rootObjects = inGameScene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < rootObjects.Length && audioService == null; rootIndex++)
                audioService = rootObjects[rootIndex].GetComponentInChildren<AudioService>(true);

            if (audioService == null)
                throw new InvalidOperationException("AudioService is missing from InGameScene.");

            SerializedObject serializedAudioService = new SerializedObject(audioService);
            SerializedProperty obstacleBreakClipProperty = serializedAudioService.FindProperty("obstacleBreakClip");
            if (obstacleBreakClipProperty == null
                || obstacleBreakClipProperty.objectReferenceValue != expectedClip)
            {
                throw new InvalidOperationException("InGame AudioService obstacle break SFX reference is invalid.");
            }
        }
        finally
        {
            if (openedForValidation && inGameScene.IsValid())
                EditorSceneManager.CloseScene(inGameScene, true);
        }
    }
}
