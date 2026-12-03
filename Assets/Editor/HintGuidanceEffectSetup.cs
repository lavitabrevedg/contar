using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HintGuidanceEffectSetup
{
    private const string InGameScenePath = "Assets/Scenes/InGameScene.unity";
    private const string EffectFolderPath = "Assets/Art/Effects/Hint/Generated";
    private const string GlowTexturePath = EffectFolderPath + "/HintGlowMote.png";
    private const string PathTexturePath = EffectFolderPath + "/HintPathLight.png";
    private const string SourceMaterialPath = "Assets/Art/Effects/Hint/Circles_Additive.mat";
    private const string PathMaterialPath = EffectFolderPath + "/HintPathLight_Additive.mat";
    private const string RoutePrefabPath = EffectFolderPath + "/HintRouteGuidanceLight.prefab";

    [MenuItem("Tools/Contar/Apply Hint Guidance Effects")]
    public static void ApplyAll()
    {
        ConfigureTexture(GlowTexturePath);
        ConfigureTexture(PathTexturePath);

        Sprite glowSprite = LoadRequiredAsset<Sprite>(GlowTexturePath);
        Texture2D pathTexture = LoadRequiredAsset<Texture2D>(PathTexturePath);
        Material sourceMaterial = LoadRequiredAsset<Material>(SourceMaterialPath);
        Material pathMaterial = CreateOrUpdateMaterial(
            sourceMaterial,
            pathTexture,
            PathMaterialPath,
            "HintPathLight_Additive");

        GameObject routePrefab = CreateRouteEffectPrefab(pathMaterial);
        ConfigureScene(glowSprite, routePrefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[HintGuidanceEffectSetup] UI guidance sprite and route particle prefab are configured.");
    }

    private static void ConfigureTexture(string texturePath)
    {
        AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter textureImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        if (textureImporter == null)
            throw new InvalidOperationException($"Texture importer is missing: {texturePath}");

        textureImporter.textureType = TextureImporterType.Sprite;
        textureImporter.spriteImportMode = SpriteImportMode.Single;
        textureImporter.alphaIsTransparency = true;
        textureImporter.mipmapEnabled = false;
        textureImporter.wrapMode = TextureWrapMode.Clamp;
        textureImporter.filterMode = FilterMode.Bilinear;
        textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
        textureImporter.maxTextureSize = 256;
        textureImporter.SaveAndReimport();
    }

    private static Material CreateOrUpdateMaterial(
        Material sourceMaterial,
        Texture2D texture,
        string materialPath,
        string materialName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(sourceMaterial);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        else
        {
            EditorUtility.CopySerialized(sourceMaterial, material);
        }

        material.name = materialName;
        material.mainTexture = texture;
        if (material.HasProperty("_MainTex"))
            material.SetTexture("_MainTex", texture);

        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject CreateRouteEffectPrefab(Material material)
    {
        GameObject effectObject = new GameObject("HintRouteGuidanceLight");
        try
        {
            ParticleSystem particleSystem = effectObject.AddComponent<ParticleSystem>();
            ConfigureRouteParticleSystem(particleSystem, material);
            AddArrowArtwork(effectObject);
            return PrefabUtility.SaveAsPrefabAsset(effectObject, RoutePrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(effectObject);
        }
    }

    internal static void AddArrowArtwork(GameObject marker)
    {
        SpriteRenderer front = AddChevron(marker, "HintChevron", "HintArrowMint");
        SpriteRenderer rear = AddChevron(marker, "PushChevron", "HintArrowGold");
        rear.enabled = false;
        SerializedObject motion = new SerializedObject(marker.AddComponent<HintArrowMotion>());
        motion.FindProperty("front").objectReferenceValue = front;
        motion.FindProperty("rear").objectReferenceValue = rear;
        motion.ApplyModifiedPropertiesWithoutUndo();
    }

    private static SpriteRenderer AddChevron(GameObject marker, string childName, string spriteName)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(marker.transform, false);
        SpriteRenderer renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = LoadRequiredAsset<Sprite>($"{EffectFolderPath}/{spriteName}.png");
        return renderer;
    }

    private static void ConfigureRouteParticleSystem(ParticleSystem particleSystem, Material material)
    {
        ParticleSystem.MainModule main = particleSystem.main;
        main.duration = 1.4f;
        main.loop = true;
        main.prewarm = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.15f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.58f, 0.72f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.8f, 0.22f, 0.8f),
            new Color(1f, 0.98f, 0.72f, 1f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 4;

        ParticleSystem.EmissionModule emission = particleSystem.emission;
        emission.enabled = true;
        emission.rateOverTime = 0.7f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

        ParticleSystem.ShapeModule shape = particleSystem.shape;
        shape.enabled = false;

        ParticleSystem.VelocityOverLifetimeModule velocity = particleSystem.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = CreateGuidanceGradient(0.82f);

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(
            1f,
            new AnimationCurve(
                new Keyframe(0f, 0.72f),
                new Keyframe(0.32f, 1f),
                new Keyframe(1f, 0.82f)));

        ConfigureRenderer(particleSystem, material, ParticleSystemRenderSpace.Local);
    }

    private static ParticleSystem.MinMaxGradient CreateGuidanceGradient(float peakAlpha)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.76f, 0.18f), 0f),
                new GradientColorKey(new Color(1f, 0.98f, 0.74f), 0.45f),
                new GradientColorKey(new Color(1f, 0.72f, 0.12f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(peakAlpha, 0.22f),
                new GradientAlphaKey(peakAlpha * 0.8f, 0.7f),
                new GradientAlphaKey(0f, 1f)
            });
        return new ParticleSystem.MinMaxGradient(gradient);
    }

    private static void ConfigureRenderer(
        ParticleSystem particleSystem,
        Material material,
        ParticleSystemRenderSpace alignment)
    {
        ParticleSystemRenderer particleRenderer = particleSystem.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.alignment = alignment;
        particleRenderer.material = material;
        particleRenderer.sortMode = ParticleSystemSortMode.Distance;
        particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;
    }

    private static void ConfigureScene(Sprite glowSprite, GameObject routePrefab)
    {
        Scene inGameScene = EditorSceneManager.OpenScene(InGameScenePath, OpenSceneMode.Single);
        if (!inGameScene.IsValid())
            throw new InvalidOperationException($"Failed to open {InGameScenePath}.");

        GameUIView gameUIView = UnityEngine.Object.FindFirstObjectByType<GameUIView>(FindObjectsInactive.Include);
        MapGenerator mapGenerator = UnityEngine.Object.FindFirstObjectByType<MapGenerator>(FindObjectsInactive.Include);
        if (gameUIView == null || mapGenerator == null)
            throw new InvalidOperationException("Hint guidance scene references are missing.");

        SerializedObject serializedView = new SerializedObject(gameUIView);
        HintButtonParticleEffect buttonEffect = GetRequiredReference<HintButtonParticleEffect>(
            serializedView,
            "hintButtonParticleEffect");
        SerializedObject serializedButtonEffect = new SerializedObject(buttonEffect);
        serializedButtonEffect.FindProperty("particleSprite").objectReferenceValue = glowSprite;
        serializedButtonEffect.FindProperty("effectPadding").floatValue = 180f;
        serializedButtonEffect.FindProperty("cycleDuration").floatValue = 1.35f;
        serializedButtonEffect.FindProperty("baseRadius").floatValue = 62f;
        serializedButtonEffect.FindProperty("riseDistance").floatValue = 42f;
        serializedButtonEffect.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject serializedMapGenerator = new SerializedObject(mapGenerator);
        serializedMapGenerator.FindProperty("hintEffectPrefab").objectReferenceValue = routePrefab;
        serializedMapGenerator.FindProperty("hintEffectScale").floatValue = 1f;
        serializedMapGenerator.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(buttonEffect);
        EditorUtility.SetDirty(mapGenerator);
        EditorSceneManager.MarkSceneDirty(inGameScene);
        EditorSceneManager.SaveScene(inGameScene);
    }

    private static T GetRequiredReference<T>(SerializedObject serializedObject, string propertyName)
        where T : UnityEngine.Object
    {
        SerializedProperty serializedProperty = serializedObject.FindProperty(propertyName);
        if (serializedProperty == null)
            throw new InvalidOperationException($"Serialized property is missing: {propertyName}");

        T referencedObject = serializedProperty.objectReferenceValue as T;
        if (referencedObject == null)
            throw new InvalidOperationException($"Serialized reference is missing: {propertyName}");

        return referencedObject;
    }

    private static T LoadRequiredAsset<T>(string assetPath)
        where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (asset == null)
            throw new InvalidOperationException($"Required asset is missing: {assetPath}");

        return asset;
    }
}
