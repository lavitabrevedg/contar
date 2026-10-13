using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

public class LocalizedUIFontService : MonoBehaviour
{
    private const string KoreanLocaleCode = "ko";

    private static LocalizedUIFontService instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateService()
    {
        if (instance != null)
            return;

        GameObject serviceObject = new GameObject("LocalizedUIFontService");
        instance = serviceObject.AddComponent<LocalizedUIFontService>();
        DontDestroyOnLoad(serviceObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
    }

    private void Start()
    {
        StartCoroutine(ApplyFontsAfterTextUpdate());
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public static void ApplyTo(TMP_Text text)
    {
        if (instance != null)
            instance.ApplyFont(text);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
    {
        StartCoroutine(ApplyFontsAfterTextUpdate());
    }

    private void OnSelectedLocaleChanged(Locale selectedLocale)
    {
        StartCoroutine(ApplyFontsAfterTextUpdate());
    }

    private IEnumerator ApplyFontsAfterTextUpdate()
    {
        yield return null;
        yield return null;
        ApplyFonts();
    }

    private void ApplyFonts()
    {
        TextMeshProUGUI[] textComponents = FindObjectsByType<TextMeshProUGUI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int textIndex = 0; textIndex < textComponents.Length; textIndex++)
            ApplyFont(textComponents[textIndex]);
    }

    private void ApplyFont(TMP_Text text)
    {
        TMP_FontAsset selectedFont = IsKoreanLocaleSelected()
            ? GetKoreanFont()
            : TMP_Settings.defaultFontAsset;

        if (text == null || selectedFont == null)
            return;

        text.font = selectedFont;
        text.fontSharedMaterial = selectedFont.material;
    }

    private static TMP_FontAsset GetKoreanFont()
    {
        TMP_FontAsset englishFont = TMP_Settings.defaultFontAsset;
        if (englishFont == null || englishFont.fallbackFontAssetTable.Count == 0)
            return null;

        return englishFont.fallbackFontAssetTable[0];
    }

    private static bool IsKoreanLocaleSelected()
    {
        Locale selectedLocale = LocalizationSettings.SelectedLocale;
        return selectedLocale != null && selectedLocale.Identifier.Code == KoreanLocaleCode;
    }
}
