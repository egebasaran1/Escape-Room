using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

/// <summary>
/// Gerçek bir VR gözlüğü (örn. HTC VIVE Focus Vision / OpenXR) bağlıyken
/// sahnelerdeki XR Device Simulator objesini otomatik olarak kapatır.
/// PC'de gözlüksüz test ederken simülatöre hiç dokunmaz.
/// </summary>
public class VRDeviceSimulatorAutoGuard : MonoBehaviour
{
    private static VRDeviceSimulatorAutoGuard s_Instance;
    private static readonly List<XRDisplaySubsystem> s_DisplaySubsystems = new List<XRDisplaySubsystem>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        if (s_Instance != null)
            return;

        GameObject go = new GameObject("VRDeviceSimulatorAutoGuard");
        DontDestroyOnLoad(go);
        s_Instance = go.AddComponent<VRDeviceSimulatorAutoGuard>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        EvaluateSimulatorState();
        StartCoroutine(DelayedRecheck());
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EvaluateSimulatorState();
        StartCoroutine(DelayedRecheck());
    }

    private IEnumerator DelayedRecheck()
    {
        // OpenXR alt sistemi sahne açılışından hemen sonra başlarsa ikinci kontrolle yakala.
        yield return new WaitForSecondsRealtime(0.25f);
        EvaluateSimulatorState();
    }

    private static void EvaluateSimulatorState()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        bool forceDisable = true;
#else
        bool forceDisable = false;
#endif
        if (!forceDisable && !IsRealVRHeadsetActive())
            return;

        XRDeviceSimulator[] sims = FindObjectsByType<XRDeviceSimulator>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < sims.Length; i++)
        {
            if (sims[i] != null && sims[i].gameObject.activeSelf)
            {
                sims[i].gameObject.SetActive(false);
                Debug.Log(forceDisable
                    ? "[VRDeviceSimulatorAutoGuard] Standalone Android VR build algılandı; XR Device Simulator otomatik kapatıldı."
                    : $"[VRDeviceSimulatorAutoGuard] Gerçek VR başlığı algılandı ({XRSettings.loadedDeviceName}); XR Device Simulator otomatik kapatıldı.");
            }
        }
    }

    private static bool IsRealVRHeadsetActive()
    {
        if (!XRSettings.isDeviceActive)
            return false;

        string deviceName = XRSettings.loadedDeviceName;
        if (string.IsNullOrEmpty(deviceName) ||
            deviceName.IndexOf("Mock", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        s_DisplaySubsystems.Clear();
        SubsystemManager.GetSubsystems(s_DisplaySubsystems);
        for (int i = 0; i < s_DisplaySubsystems.Count; i++)
        {
            if (s_DisplaySubsystems[i] != null && s_DisplaySubsystems[i].running)
                return true;
        }

        return false;
    }
}
