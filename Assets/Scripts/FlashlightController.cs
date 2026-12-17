using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// VR el feneri kontrolcüsü:
/// - Elde tutulurken VR Trigger (XR Device Simulator'da Sol Tık) veya F tuşu ile açılıp kapatılır.
/// - Ana SpotLight (gölgeli odak ışığı), geniş çevresel Spill SpotLight, LED mercek parlaması,
///   hacimsel ışık hüzmesi, yan kauçuk tuş basma animasyonu ve tıklama sesini senkron yönetir.
/// </summary>
public class FlashlightController : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Başlangıç Durumu")]
    [SerializeField] private bool startOn = true;

    [Header("Işık & Görsel Referanslar")]
    [SerializeField] private Light mainSpotLight;
    [SerializeField] private Light spillSpotLight;
    [SerializeField] private Renderer ledEmitterRenderer;
    [SerializeField] private Renderer beamConeRenderer;
    [SerializeField] private Transform sideSwitchTransform;

    [Header("LED Parlama Ayarları")]
    [SerializeField] private Color ledOnColor = new Color(0.95f, 0.98f, 1.0f, 1f);
    [SerializeField] private float ledEmissionIntensity = 5.0f;
    [SerializeField] private Color ledOffColor = new Color(0.32f, 0.30f, 0.20f, 1f);

    [Header("VR & Klavye Kontrolü")]
    [SerializeField] private XRGrabInteractable grabInteractable;
    [Tooltip("XR Device Simulator testinde fener eldeyken F tuşuyla da açıp kapatmaya izin verir.")]
    [SerializeField] private bool allowKeyboardFToggleWhenHeld = true;

    [Header("Ses")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickClip;

    private bool _isOn;
    private float _lastToggleTime = -1f;
    private Vector3 _switchRestLocalPos;
    private bool _hasSwitchRestPos;
    private MaterialPropertyBlock _ledPropBlock;
    private Coroutine _switchAnimCoroutine;

    public bool IsOn => _isOn;

    private void Awake()
    {
        if (grabInteractable == null)
            grabInteractable = GetComponent<XRGrabInteractable>();

        if (sideSwitchTransform != null)
        {
            _switchRestLocalPos = sideSwitchTransform.localPosition;
            _hasSwitchRestPos = true;
        }

        ApplyState(startOn, playSound: false, animateSwitch: false);
    }

    private void OnEnable()
    {
        if (grabInteractable != null)
            grabInteractable.activated.AddListener(OnActivated);
    }

    private void OnDisable()
    {
        if (grabInteractable != null)
            grabInteractable.activated.RemoveListener(OnActivated);
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            ApplyState(startOn, playSound: false, animateSwitch: false);
        }
    }

    private void Update()
    {
        if (!allowKeyboardFToggleWhenHeld || Keyboard.current == null)
            return;

        bool isHeld = (grabInteractable != null && grabInteractable.isSelected)
            || PCTestController.HeldObject == gameObject;

        if (isHeld && Keyboard.current.fKey.wasPressedThisFrame)
        {
            Toggle();
        }
    }

    private void OnActivated(ActivateEventArgs args)
    {
        Toggle();
    }

    [ContextMenu("Toggle Flashlight")]
    public void Toggle()
    {
        if (Application.isPlaying && Time.unscaledTime - _lastToggleTime < 0.12f)
            return;

        _lastToggleTime = Time.unscaledTime;
        ApplyState(!_isOn, playSound: Application.isPlaying, animateSwitch: Application.isPlaying);
    }

    public void SetOn(bool on)
    {
        if (_isOn == on)
            return;

        ApplyState(on, playSound: Application.isPlaying, animateSwitch: Application.isPlaying);
    }

    private void ApplyState(bool on, bool playSound, bool animateSwitch)
    {
        _isOn = on;

        if (mainSpotLight != null)
            mainSpotLight.enabled = on;

        if (spillSpotLight != null)
            spillSpotLight.enabled = on;

        if (beamConeRenderer != null)
            beamConeRenderer.enabled = on;

        if (ledEmitterRenderer != null)
        {
            if (_ledPropBlock == null)
                _ledPropBlock = new MaterialPropertyBlock();

            ledEmitterRenderer.GetPropertyBlock(_ledPropBlock);
            _ledPropBlock.SetColor(BaseColorId, on ? ledOnColor : ledOffColor);
            _ledPropBlock.SetColor(ColorId, on ? ledOnColor : ledOffColor);
            _ledPropBlock.SetColor(EmissionColorId, on ? ledOnColor * ledEmissionIntensity : Color.black);
            ledEmitterRenderer.SetPropertyBlock(_ledPropBlock);
        }

        if (playSound && audioSource != null && clickClip != null)
            audioSource.PlayOneShot(clickClip);

        if (animateSwitch && sideSwitchTransform != null && _hasSwitchRestPos)
        {
            if (_switchAnimCoroutine != null)
                StopCoroutine(_switchAnimCoroutine);
            _switchAnimCoroutine = StartCoroutine(AnimateSwitchPress());
        }
    }

    private IEnumerator AnimateSwitchPress()
    {
        Vector3 pressedPos = _switchRestLocalPos + new Vector3(0f, -0.0018f, 0f);
        float halfDur = 0.045f;

        float t = 0f;
        while (t < halfDur)
        {
            t += Time.deltaTime;
            sideSwitchTransform.localPosition = Vector3.Lerp(_switchRestLocalPos, pressedPos, t / halfDur);
            yield return null;
        }

        t = 0f;
        while (t < halfDur)
        {
            t += Time.deltaTime;
            sideSwitchTransform.localPosition = Vector3.Lerp(pressedPos, _switchRestLocalPos, t / halfDur);
            yield return null;
        }

        sideSwitchTransform.localPosition = _switchRestLocalPos;
        _switchAnimCoroutine = null;
    }
}
