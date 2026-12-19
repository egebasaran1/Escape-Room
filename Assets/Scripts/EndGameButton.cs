using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Oyun sonu odasındaki 3D VR/PC butonlarını (Tekrar Oyna / Çıkış) yönetir.
/// Hem elle dokunarak (Poke) hem de ışın/grip/trigger ile (Near-Far) basılabilir.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
[RequireComponent(typeof(XRPokeFilter))]
public class EndGameButton : MonoBehaviour
{
    public enum ButtonAction
    {
        Restart,
        Exit
    }

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Buton Aksiyonu")]
    [SerializeField] private ButtonAction action = ButtonAction.Restart;
    [Tooltip("Basma animasyonunun görünmesi için aksiyon öncesi kısa gecikme (saniye).")]
    [SerializeField] private float actionDelay = 0.22f;

    [Header("Görsel & Geri Bildirim")]
    [Tooltip("Basıldığında içeri çökecek görsel obje (boşsa kendi Transform'u kullanılır).")]
    [SerializeField] private Transform pressVisual;
    [SerializeField] private Renderer faceRenderer;
    [SerializeField] private Vector3 pressLocalOffset = new Vector3(0f, 0f, 0.018f);
    [SerializeField] private Color idleEmission = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private Color hoverEmission = new Color(1.05f, 1.05f, 1.05f, 1f);
    [SerializeField] private Color pressedEmission = new Color(1.45f, 1.45f, 1.45f, 1f);

    [Header("Ses (Opsiyonel)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickClip;

    private XRSimpleInteractable _interactable;
    private XRPokeFilter _pokeFilter;
    private MaterialPropertyBlock _mpb;
    private Vector3 _initialVisualLocalPos;
    private bool _triggered;

    private void Awake()
    {
        _interactable = GetComponent<XRSimpleInteractable>();
        _pokeFilter = GetComponent<XRPokeFilter>();
        _mpb = new MaterialPropertyBlock();

        if (pressVisual == null)
            pressVisual = transform;

        _initialVisualLocalPos = pressVisual.localPosition;

        if (faceRenderer == null)
            faceRenderer = GetComponentInChildren<Renderer>();

        if (_pokeFilter != null)
        {
            if (_pokeFilter.pokeInteractable == null)
                _pokeFilter.pokeInteractable = _interactable;
            if (_pokeFilter.pokeCollider == null)
                _pokeFilter.pokeCollider = GetComponent<Collider>();
        }

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        ApplyEmission(idleEmission);
    }

    private void OnEnable()
    {
        if (_interactable == null)
            return;

        _interactable.hoverEntered.AddListener(OnHoverEntered);
        _interactable.hoverExited.AddListener(OnHoverExited);
        _interactable.selectEntered.AddListener(OnPressed);
        _interactable.activated.AddListener(OnActivated);
    }

    private void OnDisable()
    {
        if (_interactable == null)
            return;

        _interactable.hoverEntered.RemoveListener(OnHoverEntered);
        _interactable.hoverExited.RemoveListener(OnHoverExited);
        _interactable.selectEntered.RemoveListener(OnPressed);
        _interactable.activated.RemoveListener(OnActivated);
    }

    private void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (!_triggered)
            ApplyEmission(hoverEmission);
    }

    private void OnHoverExited(HoverExitEventArgs args)
    {
        if (!_triggered)
            ApplyEmission(idleEmission);
    }

    private void OnPressed(SelectEnterEventArgs args)
    {
        TriggerAction();
    }

    private void OnActivated(ActivateEventArgs args)
    {
        TriggerAction();
    }

    [ContextMenu("Test: Butona Bas")]
    public void TriggerAction()
    {
        if (_triggered)
            return;

        _triggered = true;
        StartCoroutine(ExecuteActionRoutine());
    }

    private IEnumerator ExecuteActionRoutine()
    {
        ApplyEmission(pressedEmission);

        if (pressVisual != null && pressVisual != transform)
            pressVisual.localPosition = _initialVisualLocalPos + pressLocalOffset;

        if (clickClip != null)
        {
            if (audioSource != null)
                audioSource.PlayOneShot(clickClip);
            else
                AudioSource.PlayClipAtPoint(clickClip, transform.position);
        }

        if (actionDelay > 0f)
            yield return new WaitForSecondsRealtime(actionDelay);

        Time.timeScale = 1f;

        if (action == ButtonAction.Restart)
        {
            Debug.Log("[EndGameButton] Oyun yeniden başlatılıyor...");
            Scene activeScene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(activeScene.buildIndex);
        }
        else
        {
            Debug.Log("[EndGameButton] Oyundan çıkılıyor...");
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }

    private void ApplyEmission(Color emission)
    {
        if (faceRenderer == null)
            return;

        faceRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor(EmissionColorId, emission);
        faceRenderer.SetPropertyBlock(_mpb);
    }
}
