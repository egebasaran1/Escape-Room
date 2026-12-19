using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Lobi başlangıç menüsünü (Oyuna Başla, Nasıl Oynanır, Ayarlar, Çıkış),
/// canlı TR/EN dil değişimini, gerçek zamanlı VR konfor/ses ayarlarını ve sahne geçişini yönetir.
/// </summary>
public class VRMainMenuController : MonoBehaviour
{
    [Header("Sahne Ayarları")]
    [Tooltip("Oyuna Başla'ya basınca açılacak ana oyun sahnesinin adı.")]
    [SerializeField] private string gameSceneName = "GameScene";
    [SerializeField] private float fadeDuration = 1.1f;

    [Header("Menü Panelleri")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject howToPlayPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Canlı Görsel Efekt")]
    [SerializeField] private Graphic recDotGraphic;

    [Header("Ana Panel Metinleri (TR/EN)")]
    [SerializeField] private TMP_Text badgeText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private TMP_Text startBtnText;
    [SerializeField] private TMP_Text howToBtnText;
    [SerializeField] private TMP_Text settingsBtnText;
    [SerializeField] private TMP_Text quitBtnText;

    [Header("Nasıl Oynanır Metinleri (TR/EN)")]
    [SerializeField] private TMP_Text howToTitleText;
    [SerializeField] private TMP_Text howToBodyText;
    [SerializeField] private TMP_Text howToBackBtnText;

    [Header("Ayarlar Paneli Referansları (TR/EN)")]
    [SerializeField] private TMP_Text settingsTitleText;
    [SerializeField] private TMP_Text langLabelText;
    [SerializeField] private TMP_Text langValueText;
    [SerializeField] private TMP_Text volumeLabelText;
    [SerializeField] private TMP_Text volumeValueText;
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text turnLabelText;
    [SerializeField] private TMP_Text turnValueText;
    [SerializeField] private TMP_Text settingsBackBtnText;

    [Header("Opsiyonel Bağlantılar")]
    [SerializeField] private VRScreenFader screenFader;

    public static float GameStartTime { get; private set; } = -1f;

    private bool _isStarting;
    private bool _updatingSlider;

    private void OnEnable()
    {
        VRGameSettings.OnSettingsChanged += RefreshUI;
    }

    private void OnDisable()
    {
        VRGameSettings.OnSettingsChanged -= RefreshUI;
    }

    private void Start()
    {
        VRGameSettings.ApplyAllToActiveScene();
        ShowMainPanel();
        RefreshUI();
    }

    private void Update()
    {
        // Klinik gözlem REC noktasını hafifçe yakıp söndür
        if (recDotGraphic != null)
        {
            Color c = recDotGraphic.color;
            c.a = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f));
            recDotGraphic.color = c;
        }
    }

    // --- ANA MENÜ BUTONLARI ---

    public void OnStartGameClicked()
    {
        if (_isStarting)
            return;

        _isStarting = true;
        GameStartTime = Time.realtimeSinceStartup;

        if (mainPanel != null) mainPanel.SetActive(false);
        if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        if (screenFader == null)
            screenFader = FindFirstObjectByType<VRScreenFader>();

        if (screenFader != null)
            screenFader.FadeAndLoadScene(gameSceneName, fadeDuration);
        else
            SceneManager.LoadScene(gameSceneName);
    }

    public void OnHowToPlayClicked()
    {
        SetActivePanel(howToPlayPanel);
    }

    public void OnSettingsClicked()
    {
        SetActivePanel(settingsPanel);
        RefreshUI();
    }

    public void OnBackClicked()
    {
        ShowMainPanel();
    }

    public void OnQuitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // --- AYARLAR BUTONLARI & SLIDER ---

    public void OnToggleLanguageClicked()
    {
        VRGameSettings.Language = VRGameSettings.IsEnglish
            ? VRGameSettings.AppLanguage.Turkish
            : VRGameSettings.AppLanguage.English;
    }

    public void OnVolumeSliderChanged(float value)
    {
        if (_updatingSlider)
            return;

        VRGameSettings.MasterVolume = value;
    }

    public void OnVolumeDecreaseClicked()
    {
        int pct = Mathf.RoundToInt(VRGameSettings.MasterVolume * 100f);
        VRGameSettings.MasterVolume = Mathf.Clamp(pct - 1, 0, 100) / 100f;
    }

    public void OnVolumeIncreaseClicked()
    {
        int pct = Mathf.RoundToInt(VRGameSettings.MasterVolume * 100f);
        VRGameSettings.MasterVolume = Mathf.Clamp(pct + 1, 0, 100) / 100f;
    }

    public void OnToggleTurnModeClicked()
    {
        VRGameSettings.SmoothTurnEnabled = !VRGameSettings.SmoothTurnEnabled;
    }

    // --- YARDIMCI METODLAR ---

    private void ShowMainPanel()
    {
        SetActivePanel(mainPanel);
    }

    private void SetActivePanel(GameObject target)
    {
        if (mainPanel != null) mainPanel.SetActive(mainPanel == target);
        if (howToPlayPanel != null) howToPlayPanel.SetActive(howToPlayPanel == target);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == target);
    }

    public void RefreshUI()
    {
        bool en = VRGameSettings.IsEnglish;

        // Ana Panel
        if (badgeText != null)
            badgeText.text = string.Empty;
        if (titleText != null)
            titleText.text = "ESCAPE ROOM";
        if (subtitleText != null)
            subtitleText.text = en
                ? "Solve the puzzles in each locked chamber and escape the facility."
                : "Kilitli odalardaki bulmacaları çöz ve tesisten kaç.";
        if (startBtnText != null) startBtnText.text = en ? "START GAME" : "OYUNA BAŞLA";
        if (howToBtnText != null) howToBtnText.text = en ? "HOW TO PLAY" : "NASIL OYNANIR";
        if (settingsBtnText != null) settingsBtnText.text = en ? "SETTINGS" : "AYARLAR";
        if (quitBtnText != null) quitBtnText.text = en ? "QUIT" : "ÇIKIŞ";

        // Nasıl Oynanır Paneli
        if (howToTitleText != null) howToTitleText.text = en ? "VR CONTROLS" : "VR KONTROLLERİ";
        if (howToBodyText != null)
        {
            howToBodyText.text = en
                ? "•  <b>Left Joystick:</b>  Walk around the room\n" +
                  "•  <b>Right Joystick:</b>  Turn your view\n" +
                  "•  <b>Grip (Side Button):</b>  Grab, hold & throw objects\n" +
                  "•  <b>Trigger:</b>  Click menus & interact with switches\n" +
                  "•  <b>Tip:</b>  Inspect locks, keys, and notes closely!"
                : "•  <b>Sol Joystick:</b>  Odada yürüme\n" +
                  "•  <b>Sağ Joystick:</b>  Etrafa dönme\n" +
                  "•  <b>Grip (Yan Tuş):</b>  Objeleri tutma ve fırlatma\n" +
                  "•  <b>Trigger (Tetik):</b>  Menü tıklama ve etkileşim\n" +
                  "•  <b>İpucu:</b>  Kilitleri, anahtarları ve notları dikkatle incele!";
        }
        if (howToBackBtnText != null) howToBackBtnText.text = en ? "BACK" : "GERİ DÖN";

        // Ayarlar Paneli
        if (settingsTitleText != null) settingsTitleText.text = en ? "SETTINGS" : "AYARLAR";
        if (langLabelText != null) langLabelText.text = en ? "Language" : "Dil";
        if (langValueText != null) langValueText.text = en ? "ENGLISH" : "TÜRKÇE";

        if (volumeLabelText != null) volumeLabelText.text = en ? "Master Volume" : "Genel Ses";
        float vol = VRGameSettings.MasterVolume;
        if (volumeValueText != null) volumeValueText.text = $"{Mathf.RoundToInt(vol * 100f)}%";
        if (volumeSlider != null)
        {
            _updatingSlider = true;
            volumeSlider.value = vol;
            _updatingSlider = false;
        }

        if (turnLabelText != null) turnLabelText.text = en ? "Turn Mode" : "Dönüş Modu";
        if (turnValueText != null)
        {
            bool smooth = VRGameSettings.SmoothTurnEnabled;
            turnValueText.text = en
                ? (smooth ? "SMOOTH" : "SNAP (45°)")
                : (smooth ? "YUMUŞAK" : "KADEMELİ (45°)");
        }

        if (settingsBackBtnText != null) settingsBackBtnText.text = en ? "BACK" : "GERİ DÖN";
    }
}
