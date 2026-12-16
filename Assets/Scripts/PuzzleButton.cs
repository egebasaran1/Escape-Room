using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Tek bir puzzle butonunu yönetir.
/// Hem elle dokunarak (Poke) hem de ışın/grip ile (Near-Far) basılabilir.
/// Basıldığında unpressed -> pressed görseline geçer ve ButtonPuzzleManager'a haber verir.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
[RequireComponent(typeof(XRPokeFilter))]
public class PuzzleButton : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    [Header("Buton Kimliği")]
    [Tooltip("ButtonPuzzleManager'daki şifre sırasında kullanılacak benzersiz numara (örn: 0, 1, 2, 3).")]
    [SerializeField] private int buttonId;

    [Header("Görsel Modeller")]
    [Tooltip("Butonun basılmamış hali (unpressedButton).")]
    [SerializeField] private GameObject unpressedVisual;

    [Tooltip("Butonun basılı hali (pressedButton).")]
    [SerializeField] private GameObject pressedVisual;

    [Header("Renk Değişimi")]
    [Tooltip("Yeşil/kırmızı olacak parçalar (örn: sadece üstteki küreler). Boş bırakırsan butonun tüm görselleri renk değiştirir.")]
    [SerializeField] private Renderer[] colorRenderers;

    [Header("Ses (Opsiyonel)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip pressClip;

    public event Action<PuzzleButton> Pressed;

    public int ButtonId => buttonId;
    public bool IsPressed => _isPressed;
    public bool IsLocked => _isLocked;

    private XRSimpleInteractable _interactable;
    private XRPokeFilter _pokeFilter;
    private Renderer[] _targetRenderers;
    private MaterialPropertyBlock _propertyBlock;
    private bool _isPressed;
    private bool _isLocked;

    private void Reset()
    {
        SetupPokeFilterDefaults();
    }

    private void Awake()
    {
        _interactable = GetComponent<XRSimpleInteractable>();
        _pokeFilter = GetComponent<XRPokeFilter>();
        _propertyBlock = new MaterialPropertyBlock();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.5f;
            audioSource.minDistance = 6f;
            audioSource.maxDistance = 25f;
        }

        EnsurePokeFilterReferences();
        CacheRenderers();
        SetPressedState(false);
    }

    private void OnEnable()
    {
        if (_interactable != null)
            _interactable.selectEntered.AddListener(OnSelectEntered);
    }

    private void OnDisable()
    {
        if (_interactable != null)
            _interactable.selectEntered.RemoveListener(OnSelectEntered);
    }

    private void SetupPokeFilterDefaults()
    {
        var interactable = GetComponent<XRSimpleInteractable>();
        var pokeFilter = GetComponent<XRPokeFilter>();
        if (pokeFilter == null)
            return;

        if (pokeFilter.pokeInteractable == null)
            pokeFilter.pokeInteractable = interactable;

        if (pokeFilter.pokeCollider == null)
            pokeFilter.pokeCollider = GetComponent<Collider>();

        if (pokeFilter.pokeConfiguration?.Value != null)
            pokeFilter.pokeConfiguration.Value.pokeDirection = PokeAxis.NegativeY;
    }

    private void EnsurePokeFilterReferences()
    {
        if (_pokeFilter == null)
            return;

        if (_pokeFilter.pokeInteractable == null)
            _pokeFilter.pokeInteractable = _interactable;

        if (_pokeFilter.pokeCollider == null)
            _pokeFilter.pokeCollider = GetComponent<Collider>();
    }

    private void CacheRenderers()
    {
        if (colorRenderers != null && colorRenderers.Length > 0)
        {
            _targetRenderers = colorRenderers;
            return;
        }

        var found = new List<Renderer>();
        if (unpressedVisual != null)
            found.AddRange(unpressedVisual.GetComponentsInChildren<Renderer>(true));
        if (pressedVisual != null)
            found.AddRange(pressedVisual.GetComponentsInChildren<Renderer>(true));

        if (found.Count == 0)
            found.AddRange(GetComponentsInChildren<Renderer>(true));

        _targetRenderers = found.ToArray();
    }

    private void OnSelectEntered(SelectEnterEventArgs args)
    {
        Press();
    }

    /// <summary>
    /// Butona basma işlemini tetikler (VR etkileşimi veya test için).
    /// </summary>
    [ContextMenu("Test: Butona Bas")]
    public void Press()
    {
        if (_isLocked || _isPressed)
            return;

        SetPressedState(true);
        PlayPressSound();
        Pressed?.Invoke(this);
    }

    public void SetPressedState(bool pressed)
    {
        _isPressed = pressed;

        if (unpressedVisual != null)
            unpressedVisual.SetActive(!pressed);

        if (pressedVisual != null)
            pressedVisual.SetActive(pressed);
    }

    public void SetLocked(bool locked, bool disableInteractable = false)
    {
        _isLocked = locked;

        if (_interactable != null)
            _interactable.enabled = !(locked && disableInteractable);
    }

    public void SetOverrideColor(Color color)
    {
        if (_targetRenderers == null)
            return;

        foreach (Renderer rend in _targetRenderers)
        {
            if (rend == null)
                continue;

            rend.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetColor(ColorId, color);
            rend.SetPropertyBlock(_propertyBlock);
        }
    }

    public void ResetOriginalColor()
    {
        if (_targetRenderers == null)
            return;

        foreach (Renderer rend in _targetRenderers)
        {
            if (rend == null)
                continue;

            rend.SetPropertyBlock(null);
        }
    }

    private void PlayPressSound()
    {
        if (pressClip == null)
            return;

        if (audioSource != null)
            audioSource.PlayOneShot(pressClip);
        else
            AudioSource.PlayClipAtPoint(pressClip, transform.position);
    }
}
