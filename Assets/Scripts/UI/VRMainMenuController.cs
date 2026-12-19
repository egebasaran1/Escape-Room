using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Lobi başlangıç menüsünü (Oyuna Başla, Nasıl Oynanır, Çıkış) ve sahne geçişini yönetir.
/// Ayrıca bitiş ekranında gösterilecek oyun süresini başlatır.
/// </summary>
public class VRMainMenuController : MonoBehaviour
{
    [Header("Sahne Ayarları")]
    [Tooltip("Oyuna Başla'ya basınca açılacak ana oyun sahnesinin adı.")]
    [SerializeField] private string gameSceneName = "EscapeRoom_MainScene";
    [SerializeField] private float fadeDuration = 1.1f;

    [Header("Menü Panelleri")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject howToPlayPanel;

    [Header("Opsiyonel Bağlantılar")]
    [SerializeField] private VRScreenFader screenFader;

    /// <summary>
    /// Oyun başladığındaki zaman damgası (Bitiş ekranında toplam süreyi hesaplamak için).
    /// </summary>
    public static float GameStartTime { get; private set; } = -1f;

    private bool _isStarting;

    private void Start()
    {
        ShowMainPanel();
    }

    public void OnStartGameClicked()
    {
        if (_isStarting)
            return;

        _isStarting = true;
        GameStartTime = Time.realtimeSinceStartup;

        if (mainPanel != null)
            mainPanel.SetActive(false);
        if (howToPlayPanel != null)
            howToPlayPanel.SetActive(false);

        if (screenFader == null)
            screenFader = FindFirstObjectByType<VRScreenFader>();

        if (screenFader != null)
        {
            screenFader.FadeAndLoadScene(gameSceneName, fadeDuration);
        }
        else
        {
            SceneManager.LoadScene(gameSceneName);
        }
    }

    public void OnHowToPlayClicked()
    {
        if (mainPanel != null)
            mainPanel.SetActive(false);
        if (howToPlayPanel != null)
            howToPlayPanel.SetActive(true);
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

    private void ShowMainPanel()
    {
        if (mainPanel != null)
            mainPanel.SetActive(true);
        if (howToPlayPanel != null)
            howToPlayPanel.SetActive(false);
    }
}
