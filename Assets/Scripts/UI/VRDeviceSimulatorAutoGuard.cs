using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

/// <summary>
/// Gerçek bir VR gözlüğü (Meta Quest 2 / HTC VIVE / OpenXR) bağlıyken
/// XR Device Simulator'ın gerçek XRHMD cihazını InputSystem'den silmesini engeller
/// ve simülatörü kapalı tutar. PC'de gözlüksüz test edilirken ise pasif bırakılmış
/// XR Device Simulator objesini otomatik olarak açar.
/// </summary>
public class VRDeviceSimulatorAutoGuard : MonoBehaviour
{
    private static VRDeviceSimulatorAutoGuard s_Instance;
    private static readonly List<XRDisplaySubsystem> s_DisplaySubsystems = new List<XRDisplaySubsystem>();
    private static readonly List<UnityEngine.InputSystem.InputDevice> s_RemovedRealHmds = new List<UnityEngine.InputSystem.InputDevice>();
    private static bool s_HookedDeviceEvents;

    private Coroutine _recheckCoroutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeBeforeSceneLoad()
    {
        if (!s_HookedDeviceEvents)
        {
            InputSystem.onDeviceChange += OnInputDeviceChanged;
            s_HookedDeviceEvents = true;
        }

        if (s_Instance != null)
            return;

        GameObject go = new GameObject("VRDeviceSimulatorAutoGuard");
        DontDestroyOnLoad(go);
        s_Instance = go.AddComponent<VRDeviceSimulatorAutoGuard>();
    }

    private static void OnInputDeviceChanged(UnityEngine.InputSystem.InputDevice device, InputDeviceChange change)
    {
        if (change != InputDeviceChange.Removed || device == null)
            return;

        if (device is XRHMD && !(device is XRSimulatedHMD))
        {
            if (!s_RemovedRealHmds.Contains(device))
                s_RemovedRealHmds.Add(device);
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EvaluateSimulatorState(allowEnableForPc: false);

        if (_recheckCoroutine != null)
            StopCoroutine(_recheckCoroutine);
        _recheckCoroutine = StartCoroutine(DelayedEvaluate());
    }

    private IEnumerator DelayedEvaluate()
    {
        // OpenXR alt sisteminin açılışını bekle; gerçek başlık yoksa PC simülatörünü etkinleştir.
        yield return new WaitForSecondsRealtime(0.20f);
        EvaluateSimulatorState(allowEnableForPc: true);

        yield return new WaitForSecondsRealtime(0.40f);
        EvaluateSimulatorState(allowEnableForPc: false);
    }

    private static void EvaluateSimulatorState(bool allowEnableForPc)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        bool isRealVr = true;
#else
        bool isRealVr = IsRealVRHeadsetActive();
#endif

        XRDeviceSimulator[] sims = FindObjectsByType<XRDeviceSimulator>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        if (isRealVr)
        {
            for (int i = 0; i < sims.Length; i++)
            {
                if (sims[i] != null && sims[i].gameObject.activeSelf)
                {
                    sims[i].gameObject.SetActive(false);
                    Debug.Log($"[VRDeviceSimulatorAutoGuard] Gerçek VR başlığı algılandı ({XRSettings.loadedDeviceName}); XR Device Simulator kapatıldı.");
                }
            }

            RestoreRemovedRealHmds();
            return;
        }

        if (!allowEnableForPc)
            return;

        // Gerçek VR başlığı bağlı değil -> PC klavye/fare testi için pasif simülatörü otomatik aç.
        for (int i = 0; i < sims.Length; i++)
        {
            if (sims[i] != null && !sims[i].gameObject.activeSelf)
            {
                sims[i].gameObject.SetActive(true);
                Debug.Log("[VRDeviceSimulatorAutoGuard] Gerçek VR başlığı algılanmadı; PC testi için XR Device Simulator etkinleştirildi.");
            }
        }
    }

    private static void RestoreRemovedRealHmds()
    {
        for (int i = s_RemovedRealHmds.Count - 1; i >= 0; i--)
        {
            UnityEngine.InputSystem.InputDevice dev = s_RemovedRealHmds[i];
            if (dev == null)
            {
                s_RemovedRealHmds.RemoveAt(i);
                continue;
            }

            if (!dev.added)
            {
                InputSystem.AddDevice(dev);
                Debug.Log($"[VRDeviceSimulatorAutoGuard] Silinen gerçek XRHMD cihazı geri yüklendi: {dev.displayName}");
            }

            s_RemovedRealHmds.RemoveAt(i);
        }

        // Ayrıca disconnectedDevices listesinde kalmış gerçek bir XRHMD varsa geri ekle.
        foreach (UnityEngine.InputSystem.InputDevice dev in InputSystem.disconnectedDevices)
        {
            if (dev is XRHMD && !(dev is XRSimulatedHMD) && !dev.added)
            {
                InputSystem.AddDevice(dev);
                Debug.Log($"[VRDeviceSimulatorAutoGuard] Bağlantısı kesilmiş gerçek XRHMD cihazı geri yüklendi: {dev.displayName}");
            }
        }
    }

    private static bool IsRealVRHeadsetActive()
    {
        if (XRSettings.isDeviceActive)
        {
            string deviceName = XRSettings.loadedDeviceName;
            if (!string.IsNullOrEmpty(deviceName) &&
                deviceName.IndexOf("Mock", StringComparison.OrdinalIgnoreCase) < 0)
            {
                s_DisplaySubsystems.Clear();
                SubsystemManager.GetSubsystems(s_DisplaySubsystems);
                for (int i = 0; i < s_DisplaySubsystems.Count; i++)
                {
                    if (s_DisplaySubsystems[i] != null && s_DisplaySubsystems[i].running)
                        return true;
                }
            }
        }

        // OpenXR input cihazı zaten kayıtlıysa bunu da gerçek başlık olarak kabul et.
        foreach (UnityEngine.InputSystem.InputDevice dev in InputSystem.devices)
        {
            if (dev is XRHMD && !(dev is XRSimulatedHMD))
                return true;
        }

        return false;
    }
}
