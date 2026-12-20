using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Final çıkış koridorundaki yarı saydam World Space VR Oyun Sonu (Zafer) Menüsü.
/// - Oyuncu koridora girdiğinde süreyi otomatik dondurur, kesin tamamlama süresini gösterir ve eski kaydı temizler.
/// - Canlı TR/EN dil desteği sunar (VRGameSettings ile senkronize).
/// - Tekrar Oyna, Ana Menü ve Çıkış butonlarını ekran kararma (fade) efektiyle yönetir.
/// </summary>
public class VRWinScreenController : MonoBehaviour
{
    [Header("Sahne Ayarları")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private float fadeDuration = 1.0f;

    [Header("Otomatik Tamamlama Algılama")]
    [Tooltip("Oyuncu bu mesafenin içine girdiğinde (koridora adım attığında) oyun tamamlanmış sayılır ve süre sabitlenir.")]
    [SerializeField] private float completionDetectDistance = 7.5f;

    [Header("UI Metinleri (TR/EN)")]
    [SerializeField] private TMP_Text badgeText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private TMP_Text elapsedTimeText;
    [SerializeField] private TMP_Text playAgainBtnText;
    [SerializeField] private TMP_Text mainMenuBtnText;
    [SerializeField] private TMP_Text quitBtnText;

    private bool _hasCompleted;
    private bool _isTransitioning;
    private float _finalElapsedSeconds;

    private void Awake()
    {
        EnsureEventSystemExists();
    }

    private void OnEnable()
    {
        VRGameSettings.OnSettingsChanged += RefreshUI;
        RefreshUI();
    }

    private void OnDisable()
    {
        VRGameSettings.OnSettingsChanged -= RefreshUI;
    }

    private void Update()
    {
        if (_hasCompleted)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        // Oyuncu panelin ön tarafında ve koridor mesafesi içindeyse kaçışı tamamla
        Vector3 toPlayer = cam.transform.position - transform.position;
        float dist = toPlayer.magnitude;
        float frontDot = Vector3.Dot(-transform.forward, toPlayer.normalized);

        if (dist <= completionDetectDistance && frontDot > 0.15f)
        {
            MarkEscapeCompleted();
        }
    }

    /// <summary>
    /// Kaçış tamamlandığında süreyi sabitler ve mevcut oyun kaydını temizler.
    /// </summary>
    public void MarkEscapeCompleted()
    {
        if (_hasCompleted)
            return;

        _hasCompleted = true;
        _finalElapsedSeconds = VRGameSaveManager.CurrentElapsedSeconds;
        VRGameSaveManager.SetTimerPaused(true);
        VRGameSaveManager.ClearSave();
        RefreshUI();
        Debug.Log($"[VRWinScreenController] Kaçış tamamlandı! Süre: {_finalElapsedSeconds:F1}s");
    }

    public void ShowWinScreen()
    {
        gameObject.SetActive(true);
        MarkEscapeCompleted();
    }

    public void OnPlayAgainClicked()
    {
        if (_isTransitioning)
            return;

        _isTransitioning = true;
        VRGameSaveManager.StartNewGame();
        LoadSceneWithFade(SceneManager.GetActiveScene().name);
    }

    public void OnMainMenuClicked()
    {
        if (_isTransitioning)
            return;

        _isTransitioning = true;
        VRGameSaveManager.ClearSave();
        VRGameSaveManager.SetTimerPaused(false);
        LoadSceneWithFade(mainMenuSceneName);
    }

    public void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void RefreshUI()
    {
        bool en = VRGameSettings.IsEnglish;

        if (badgeText != null)
            badgeText.text = en ? "ESCAPE COMPLETE" : "KAÇIŞ TAMAMLANDI";

        if (titleText != null)
            titleText.text = en ? "CONGRATULATIONS!" : "TEBRİKLER!";

        if (subtitleText != null)
            subtitleText.text = en
                ? "You have successfully escaped the facility."
                : "Tesisten başarıyla kaçtınız.";

        float shownTime = _hasCompleted ? _finalElapsedSeconds : VRGameSaveManager.CurrentElapsedSeconds;
        int minutes = Mathf.FloorToInt(shownTime / 60f);
        int seconds = Mathf.FloorToInt(shownTime % 60f);

        if (elapsedTimeText != null)
        {
            elapsedTimeText.text = en
                ? $"COMPLETION TIME  •  {minutes:00}:{seconds:00}"
                : $"TAMAMLAMA SÜRESİ  •  {minutes:00}:{seconds:00}";
        }

        if (playAgainBtnText != null)
            playAgainBtnText.text = en ? "PLAY AGAIN" : "TEKRAR OYNA";

        if (mainMenuBtnText != null)
            mainMenuBtnText.text = en ? "MAIN MENU" : "ANA MENÜ";

        if (quitBtnText != null)
            quitBtnText.text = en ? "QUIT" : "ÇIKIŞ";
    }

    private void LoadSceneWithFade(string sceneName)
    {
        VRScreenFader fader = FindFirstObjectByType<VRScreenFader>();
        if (fader == null)
        {
            GameObject faderGo = new GameObject("VR_ScreenFader_Auto");
            fader = faderGo.AddComponent<VRScreenFader>();
        }
        fader.FadeAndLoadScene(sceneName, fadeDuration);
    }

    private void EnsureEventSystemExists()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
            return;

        GameObject esGo = new GameObject("EventSystem_AutoXR");
        esGo.AddComponent<EventSystem>();
        esGo.AddComponent<XRUIInputModule>();
    }
}
