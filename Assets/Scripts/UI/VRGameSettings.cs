using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

/// <summary>
/// Kalıcı VR oyun ayarlarını (Dil TR/EN, Genel Ses, Dönüş Modu Snap/Smooth)
/// PlayerPrefs üzerinden saklar ve her sahne yüklendiğinde XR Origin'e otomatik uygular.
/// </summary>
public static class VRGameSettings
{
    public enum AppLanguage
    {
        Turkish = 0,
        English = 1
    }

    private const string KeyLang = "VR_Escape_Language";
    private const string KeyVolume = "VR_Escape_Volume";
    private const string KeySmoothTurn = "VR_Escape_SmoothTurn";

    public static event Action OnSettingsChanged;

    public static AppLanguage Language
    {
        get => (AppLanguage)PlayerPrefs.GetInt(KeyLang, 0);
        set
        {
            PlayerPrefs.SetInt(KeyLang, (int)value);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }
    }

    public static bool IsEnglish => Language == AppLanguage.English;

    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(KeyVolume, 0.85f);
        set
        {
            float clamped = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(KeyVolume, clamped);
            PlayerPrefs.Save();
            ApplyAudio();
            OnSettingsChanged?.Invoke();
        }
    }

    public static bool SmoothTurnEnabled
    {
        get => PlayerPrefs.GetInt(KeySmoothTurn, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(KeySmoothTurn, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyXRComfortToActiveScene();
            OnSettingsChanged?.Invoke();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitOnStartup()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ApplyAllToActiveScene();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyAllToActiveScene();
    }

    public static void ApplyAllToActiveScene()
    {
        ApplyAudio();
        ApplyXRComfortToActiveScene();
    }

    private static void ApplyAudio()
    {
        AudioListener.volume = MasterVolume;
    }

    private static void ApplyXRComfortToActiveScene()
    {
        bool smoothTurn = SmoothTurnEnabled;
        ControllerInputActionManager[] managers = UnityEngine.Object.FindObjectsByType<ControllerInputActionManager>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (ControllerInputActionManager mgr in managers)
        {
            if (mgr != null)
                mgr.smoothTurnEnabled = smoothTurn;
        }
    }
}
