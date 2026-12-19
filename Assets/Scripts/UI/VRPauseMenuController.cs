using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Bağımsız oyun içi VR Duraklatma (Pause) Menüsü.
/// - VR'da sol kumanda Menu tuşu, PC'de (Simulator) M veya Tab tuşu ile açılıp kapanır.
/// - Açıldığında oyuncunun baktığı yönde göz hizasında konumlanır (Time.timeScale bozulmaz, VR elleri donmaz).
/// - Ana Menüye Dön: onay penceresi gösterir, onaylanınca mevcut ilerlemeyi kaydedip MainMenu sahnesine döner.
/// - Yeniden Başlat: onay penceresi gösterir, onaylanınca kaydı silip oyunu en baştan başlatır.
/// - Sahnede EventSystem yoksa otomatik XRUIInputModule'lü EventSystem oluşturur.
/// </summary>
public class VRPauseMenuController : MonoBehaviour
{
    private enum ConfirmMode
    {
        None,
        Restart,
        MainMenu
    }

    [Header("Sahne & Konum Ayarları")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private float distanceInFront = 1.65f;
    [SerializeField] private float verticalOffset = -0.04f;
    [SerializeField] private float fadeDuration = 0.8f;

    [Header("Paneller")]
    [SerializeField] private GameObject canvasRoot;
    [SerializeField] private GameObject pauseMainPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject confirmPanel;

    [Header("Ana Pause Metinleri (TR/EN)")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text resumeBtnText;
    [SerializeField] private TMP_Text settingsBtnText;
    [SerializeField] private TMP_Text restartBtnText;
    [SerializeField] private TMP_Text mainMenuBtnText;

    [Header("Ayarlar Paneli (TR/EN)")]
    [SerializeField] private TMP_Text settingsTitleText;
    [SerializeField] private TMP_Text langLabelText;
    [SerializeField] private TMP_Text langValueText;
    [SerializeField] private TMP_Text volumeLabelText;
    [SerializeField] private TMP_Text volumeValueText;
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text turnLabelText;
    [SerializeField] private TMP_Text turnValueText;
    [SerializeField] private TMP_Text settingsBackBtnText;

    [Header("Onay Penceresi (TR/EN)")]
    [SerializeField] private TMP_Text confirmTitleText;
    [SerializeField] private TMP_Text confirmMessageText;
    [SerializeField] private TMP_Text confirmYesBtnText;
    [SerializeField] private TMP_Text confirmCancelBtnText;
    [SerializeField] private Image confirmYesBtnImage;
    [SerializeField] private Image confirmAccentBar;

    private static readonly Color RestartAccentColor = new Color(0.92f, 0.34f, 0.28f, 1f);
    private static readonly Color RestartBtnColor = new Color(0.60f, 0.16f, 0.16f, 0.96f);
    private static readonly Color SaveAccentColor = new Color(0.18f, 0.78f, 0.92f, 1f);
    private static readonly Color SaveBtnColor = new Color(0.08f, 0.44f, 0.56f, 0.96f);

    private bool _isOpen;
    private bool _isTransitioning;
    private bool _updatingSlider;
    private bool _prevVrMenuPressed;
    private ConfirmMode _confirmMode = ConfirmMode.None;
    private readonly List<UnityEngine.XR.InputDevice> _leftHandDevices = new List<UnityEngine.XR.InputDevice>();

    public bool IsOpen => _isOpen;

    private void Awake()
    {
        EnsureEventSystemExists();
        if (canvasRoot != null)
            canvasRoot.SetActive(false);
    }

    private void OnEnable()
    {
        VRGameSettings.OnSettingsChanged += RefreshUI;
    }

    private void OnDisable()
    {
        VRGameSettings.OnSettingsChanged -= RefreshUI;
        if (_isOpen)
            VRGameSaveManager.SetTimerPaused(false);
    }

    private void Start()
    {
        VRGameSettings.ApplyAllToActiveScene();
        RefreshUI();
    }

    private void Update()
    {
        if (_isTransitioning)
            return;

        if (WasTogglePressedThisFrame())
            ToggleMenu();

        if (_isOpen && pauseMainPanel != null && pauseMainPanel.activeSelf)
            UpdateTimerLabel();
    }

    // --- ANA PAUSE BUTONLARI ---

    public void ToggleMenu()
    {
        SetMenuOpen(!_isOpen);
    }

    public void OnResumeClicked()
    {
        SetMenuOpen(false);
    }

    public void OnSettingsClicked()
    {
        _confirmMode = ConfirmMode.None;
        ShowPanel(settingsPanel);
        RefreshUI();
    }

    public void OnSettingsBackClicked()
    {
        _confirmMode = ConfirmMode.None;
        ShowPanel(pauseMainPanel);
    }

    public void OnRestartClicked()
    {
        if (_isTransitioning)
            return;

        _confirmMode = ConfirmMode.Restart;
        ShowPanel(confirmPanel);
        RefreshConfirmUI();
    }

    public void OnMainMenuClicked()
    {
        if (_isTransitioning)
            return;

        _confirmMode = ConfirmMode.MainMenu;
        ShowPanel(confirmPanel);
        RefreshConfirmUI();
    }

    // --- ONAY PENCERESİ BUTONLARI ---

    public void OnConfirmYesClicked()
    {
        if (_isTransitioning)
            return;

        ConfirmMode action = _confirmMode;
        _confirmMode = ConfirmMode.None;
        _isTransitioning = true;
        SetMenuOpen(false);

        if (action == ConfirmMode.Restart)
        {
            VRGameSaveManager.StartNewGame();
            LoadSceneWithFade(SceneManager.GetActiveScene().name);
        }
        else if (action == ConfirmMode.MainMenu)
        {
            VRGameSaveManager.SaveCurrentGame();
            LoadSceneWithFade(mainMenuSceneName);
        }
        else
        {
            _isTransitioning = false;
        }
    }

    public void OnConfirmCancelClicked()
    {
        _confirmMode = ConfirmMode.None;
        ShowPanel(pauseMainPanel);
    }

    // --- AYARLAR BUTONLARI ---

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

    // --- AÇ / KAPAT & KONUMLANDIRMA ---

    public void SetMenuOpen(bool open)
    {
        _isOpen = open;
        VRGameSaveManager.SetTimerPaused(open);

        if (canvasRoot != null)
            canvasRoot.SetActive(open);

        if (open)
        {
            _confirmMode = ConfirmMode.None;
            PositionInFrontOfPlayer();
            ShowPanel(pauseMainPanel);
            RefreshUI();
            UpdateTimerLabel();
        }
    }

    private void ShowPanel(GameObject target)
    {
        if (pauseMainPanel != null) pauseMainPanel.SetActive(pauseMainPanel == target);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == target);
        if (confirmPanel != null) confirmPanel.SetActive(confirmPanel == target);
    }

    private void PositionInFrontOfPlayer()
    {
        Camera cam = Camera.main;
        if (cam == null || canvasRoot == null)
            return;

        Transform camTr = cam.transform;
        Vector3 flatForward = Vector3.ProjectOnPlane(camTr.forward, Vector3.up).normalized;
        if (flatForward.sqrMagnitude < 0.01f)
            flatForward = camTr.forward;

        canvasRoot.transform.position = camTr.position + flatForward * distanceInFront + Vector3.up * verticalOffset;
        canvasRoot.transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
    }

    private bool WasTogglePressedThisFrame()
    {
        // PC / XR Device Simulator kısayolu: M veya Tab
        if (Keyboard.current != null &&
            (Keyboard.current.mKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame))
        {
            return true;
        }

        // VR sol kumanda Menu tuşu (rising edge)
        bool vrMenuDown = false;
        _leftHandDevices.Clear();
        InputDevices.GetDevicesAtXRNode(XRNode.LeftHand, _leftHandDevices);
        for (int i = 0; i < _leftHandDevices.Count; i++)
        {
            if (_leftHandDevices[i].TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out bool pressed) && pressed)
            {
                vrMenuDown = true;
                break;
            }
        }

        bool justPressed = vrMenuDown && !_prevVrMenuPressed;
        _prevVrMenuPressed = vrMenuDown;
        return justPressed;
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

    private void UpdateTimerLabel()
    {
        if (timerText == null)
            return;

        float elapsed = VRGameSaveManager.CurrentElapsedSeconds;
        int mins = Mathf.FloorToInt(elapsed / 60f);
        int secs = Mathf.FloorToInt(elapsed % 60f);
        timerText.text = VRGameSettings.IsEnglish
            ? $"ELAPSED TIME  {mins:00}:{secs:00}"
            : $"GEÇEN SÜRE  {mins:00}:{secs:00}";
    }

    private void RefreshConfirmUI()
    {
        bool en = VRGameSettings.IsEnglish;

        if (_confirmMode == ConfirmMode.Restart)
        {
            if (confirmTitleText != null)
                confirmTitleText.text = en ? "RESTART GAME" : "YENİDEN BAŞLAT";
            if (confirmMessageText != null)
                confirmMessageText.text = en
                    ? "Your current progress will be lost and the game will restart from the beginning.\n\nAre you sure?"
                    : "Mevcut ilerlemeniz kaybolacak ve oyun en baştan başlayacak.\n\nEmin misiniz?";
            if (confirmYesBtnText != null)
                confirmYesBtnText.text = en ? "YES, RESTART" : "EVET, BAŞTAN BAŞLA";
            if (confirmYesBtnImage != null)
                confirmYesBtnImage.color = RestartBtnColor;
            if (confirmAccentBar != null)
                confirmAccentBar.color = RestartAccentColor;
        }
        else if (_confirmMode == ConfirmMode.MainMenu)
        {
            if (confirmTitleText != null)
                confirmTitleText.text = en ? "RETURN TO MAIN MENU" : "ANA MENÜYE DÖN";
            if (confirmMessageText != null)
                confirmMessageText.text = en
                    ? "Your current progress will be saved automatically before returning to the main menu.\n\nAre you sure?"
                    : "Mevcut ilerlemeniz otomatik olarak kaydedilecek ve ana menüye dönülecek.\n\nEmin misiniz?";
            if (confirmYesBtnText != null)
                confirmYesBtnText.text = en ? "SAVE & EXIT" : "KAYDET VE DÖN";
            if (confirmYesBtnImage != null)
                confirmYesBtnImage.color = SaveBtnColor;
            if (confirmAccentBar != null)
                confirmAccentBar.color = SaveAccentColor;
        }

        if (confirmCancelBtnText != null)
            confirmCancelBtnText.text = en ? "CANCEL" : "İPTAL";
    }

    public void RefreshUI()
    {
        bool en = VRGameSettings.IsEnglish;

        if (titleText != null) titleText.text = en ? "PAUSED" : "DURAKLATILDI";
        if (resumeBtnText != null) resumeBtnText.text = en ? "RESUME" : "DEVAM ET";
        if (settingsBtnText != null) settingsBtnText.text = en ? "SETTINGS" : "AYARLAR";
        if (restartBtnText != null) restartBtnText.text = en ? "RESTART" : "YENİDEN BAŞLAT";
        if (mainMenuBtnText != null) mainMenuBtnText.text = en ? "MAIN MENU" : "ANA MENÜ";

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

        if (_confirmMode != ConfirmMode.None)
            RefreshConfirmUI();

        UpdateTimerLabel();
    }
}
