using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Kaçış tamamlandığında açılan World Space VR Zafer Ekranı.
/// "Tebrikler, Kaçışı Tamamladınız!", toplam süre, "Tekrar Oyna" ve "Ana Menü" butonlarını yönetir.
/// </summary>
public class VRWinScreenController : MonoBehaviour
{
    [Header("Sahne Ayarları")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private float fadeDuration = 1.0f;

    [Header("UI Metinleri")]
    [SerializeField] private TMP_Text elapsedTimeText;

    [Header("Oyuncu Önüne Konumlandırma")]
    [Tooltip("Açıldığında oyuncunun VR kamerasının önünde belirsin mi?")]
    [SerializeField] private bool placeInFrontOfPlayerOnShow = true;
    [SerializeField] private float distanceInFront = 2.0f;
    [SerializeField] private float verticalOffset = -0.05f;

    private void OnEnable()
    {
        UpdateElapsedTime();

        if (placeInFrontOfPlayerOnShow && Camera.main != null)
        {
            Transform cam = Camera.main.transform;
            Vector3 flatForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.01f)
                flatForward = cam.forward;

            transform.position = cam.position + flatForward * distanceInFront + Vector3.up * verticalOffset;
            transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
        }
    }

    /// <summary>
    /// Herhangi bir tetikleyiciden (kapı, pota, final alanı) çağrılabilir.
    /// </summary>
    public void ShowWinScreen()
    {
        gameObject.SetActive(true);
    }

    public void OnPlayAgainClicked()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        LoadSceneWithFade(activeScene);
    }

    public void OnMainMenuClicked()
    {
        LoadSceneWithFade(mainMenuSceneName);
    }

    private void LoadSceneWithFade(string sceneName)
    {
        VRScreenFader fader = FindFirstObjectByType<VRScreenFader>();
        if (fader != null)
            fader.FadeAndLoadScene(sceneName, fadeDuration);
        else
            SceneManager.LoadScene(sceneName);
    }

    private void UpdateElapsedTime()
    {
        if (elapsedTimeText == null)
            return;

        float elapsed = VRMainMenuController.GameStartTime >= 0f
            ? Time.realtimeSinceStartup - VRMainMenuController.GameStartTime
            : Time.timeSinceLevelLoad;

        int minutes = Mathf.FloorToInt(elapsed / 60f);
        int seconds = Mathf.FloorToInt(elapsed % 60f);
        elapsedTimeText.text = $"Tamamlama Süresi: {minutes:00}:{seconds:00}";
    }
}
