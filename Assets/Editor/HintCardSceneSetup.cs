using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class HintCardSceneSetup
{
    private const string Background = "Assets/Art/UI/InGame/HintCard.png";
    private const string ScenePath = "Assets/Scenes/InGameScene.unity";

    [MenuItem("Tools/Contar/Apply Hint Card")]
    public static void Apply()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.isLoaded;
        if (opened)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        if (scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Save InGameScene and leave Play Mode first.");

        try
        {
            AssetDatabase.ImportAsset(Background);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(Background);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();

            GameUIView view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GameUIView>(true)).Single();
            SerializedObject fields = new SerializedObject(view);
            Transform dialog = ((GameObject)fields.FindProperty("hintDialog").objectReferenceValue).transform;
            Transform panel = dialog.Find("HintDialogPanel");
            ConfigureImage(panel, Background);
            Place(panel, 0, 0, 810, 540);
            TMP_Text title = panel.Find("HintDialogTitle").GetComponent<TMP_Text>();
            Place(title.transform, 0, 66, 690, 80);
            title.fontSize = 58;
            title.text = "Route hint";
            title.GetComponent<LocalizeStringEvent>().StringReference.SetReference("UI", "Hint.Title");

            Image star = Child<Image>(panel, "PlayerStar");
            star.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/Player.png").OfType<Sprite>().First();
            star.preserveAspect = true;
            star.raycastTarget = false;
            Place(star.transform, 0, 153, 110, 110);

            TextMeshProUGUI body = Label(panel, "HintDescription", title, 34);
            Place(body.transform, 0, -25, 702, 104);
            body.text = "Watch an ad to preview the route,\nthen follow one step at a time.";
            fields.FindProperty("hintBodyLocalizer").objectReferenceValue = Localize(body, "Hint.Offer");

            Transform confirm = panel.Find("WatchAdButton");
            Transform cancel = panel.Find("CancelButton");
            ConfigureImage(confirm, "Assets/Art/UI/Common/yellowButton.png");
            ConfigureImage(cancel, "Assets/Art/UI/Common/purpleButton.png");
            Place(confirm, -160, -151, 300, 106);
            Place(cancel, 160, -151, 280, 106);
            Transform icon = confirm.Find("AdMobSprite");
            Place(icon, -94, 0, 62, 58);
            icon.GetComponent<Image>().preserveAspect = true;
            fields.FindProperty("hintAdIcon").objectReferenceValue = icon.gameObject;
            TMP_Text confirmText = confirm.Find("WatchAdButtonText").GetComponent<TMP_Text>();
            Place(confirmText.transform, 23, 0, 196, 85);
            fields.FindProperty("hintConfirmLocalizer").objectReferenceValue = Localize(confirmText, "button.WatchAd");
            fields.ApplyModifiedPropertiesWithoutUndo();

            Transform hud = ((Button)fields.FindProperty("hintButton").objectReferenceValue).transform.parent;
            Transform canvas = hud.GetComponentInParent<Canvas>().transform;
            Transform previousCaption = hud.Find("HintGuideCaption");
            if (previousCaption != null && hud != canvas)
                previousCaption.SetParent(canvas, false);
            TextMeshProUGUI caption = Label(canvas, "HintGuideCaption", title, 35);
            Place(caption.transform, 0, 146, 870, 116);
            caption.rectTransform.anchorMin = caption.rectTransform.anchorMax = new Vector2(0.5f, 0);
            caption.text = "";
            HintGuideCaption guidance = caption.GetComponent<HintGuideCaption>();
            if (guidance == null)
                guidance = caption.gameObject.AddComponent<HintGuideCaption>();
            MapGenerator map = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MapGenerator>(true)).Single();
            SerializedObject captionFields = new SerializedObject(guidance);
            captionFields.FindProperty("map").objectReferenceValue = map;
            captionFields.ApplyModifiedPropertiesWithoutUndo();
            SerializedObject mapFields = new SerializedObject(map);
            mapFields.FindProperty("hintStepInterval").floatValue = 0.45f;
            mapFields.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Hint card scene save failed.");
            Debug.Log("[HintCardSceneSetup] Saved card, button artwork, localized labels and route caption.");
        }
        finally
        {
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void ConfigureImage(Transform target, string path)
    {
        Image image = target.GetComponent<Image>();
        image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (image.sprite == null)
            throw new InvalidOperationException(path);
        image.color = Color.white;
        image.type = Image.Type.Simple;
    }

    private static T Child<T>(Transform parent, string name) where T : Component
    {
        Transform existing = parent.Find(name);
        if (existing != null)
            return existing.GetComponent<T>();
        GameObject child = new GameObject(name, typeof(RectTransform), typeof(T));
        child.layer = parent.gameObject.layer;
        child.transform.SetParent(parent, false);
        return child.GetComponent<T>();
    }

    private static TextMeshProUGUI Label(Transform parent, string name, TMP_Text source, float size)
    {
        TextMeshProUGUI label = Child<TextMeshProUGUI>(parent, name);
        label.font = source.font;
        label.fontSharedMaterial = source.fontSharedMaterial;
        label.fontSize = size;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    private static LocalizeStringEvent Localize(TMP_Text label, string key)
    {
        LocalizeStringEvent binding = label.GetComponent<LocalizeStringEvent>();
        if (binding == null)
        {
            binding = label.gameObject.AddComponent<LocalizeStringEvent>();
            UnityEventTools.AddPersistentListener<string>(binding.OnUpdateString, label.SetText);
        }
        binding.StringReference.SetReference("UI", key);
        return binding;
    }

    private static void Place(Transform target, float x, float y, float width, float height)
    {
        RectTransform rect = (RectTransform)target;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}

