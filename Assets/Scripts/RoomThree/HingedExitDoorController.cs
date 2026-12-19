using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// VR kulptan tutup açılan menteşeli çıkış kapısı kontrolcüsü:
/// - Kulp üzerindeki XRGrabInteractable (trackPosition/Rotation kapalı) tutulduğunda kulp aşağı iner
///   ve kapı elin hareketini menteşe ekseni (hingePivot) etrafında yumuşakça takip eder.
/// - İsteğe bağlı kilit (startLocked) desteği ile KeypadController.onPinCorrect -> UnlockDoor() bağlanabilir.
/// - Kilitliyken tutulduğunda kulp hafifçe sallanır (locked rattle) ama kapı açılmaz.
/// </summary>
public class HingedExitDoorController : MonoBehaviour
{
    [Header("Kapı & Kulp Referansları")]
    [SerializeField] private Transform hingePivot;
    [SerializeField] private XRGrabInteractable handleInteractable;
    [SerializeField] private Transform interiorHandlePivot;
    [SerializeField] private Transform exteriorHandlePivot;

    [Header("Açılma Ayarları")]
    [Tooltip("Açıksa kapı dışarı (+X) doğru açılır; kapalıysa oda içine (-X) doğru açılır.")]
    [SerializeField] private bool openOutward = true;
    [Range(30f, 130f)]
    [SerializeField] private float maxOpenAngle = 105f;
    [SerializeField] private float followSpeed = 14f;
    [SerializeField] private float latchSnapAngle = 2.5f;
    [Tooltip("El kulptan bu mesafeden fazla uzaklaşırsa tutuş otomatik bırakılır.")]
    [SerializeField] private float maxPullDistance = 0.75f;

    [Header("Kulp Animasyonu")]
    [SerializeField] private float handlePressAngle = 28f;
    [SerializeField] private float handleAnimSpeed = 16f;

    [Header("Kilit Ayarları (Keypad için)")]
    [Tooltip("Açıksa kapı kilitli başlar; KeypadController.onPinCorrect -> UnlockDoor() ile açılır.")]
    [SerializeField] private bool startLocked = false;
    [SerializeField] private float openEventThresholdAngle = 25f;

    [Header("Sesler (Opsiyonel)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip unlockClip;
    [SerializeField] private AudioClip lockedClip;
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip closeLatchClip;

    [Header("Optimizasyon (Opsiyonel)")]
    [Tooltip("Kapı kapalıyken karşı odayı gizleyen OcclusionPortal (kapı aralanır aralanmaz açılır).")]
    [SerializeField] private OcclusionPortal occlusionPortal;

    [Header("Olaylar")]
    public UnityEvent onDoorUnlocked;
    public UnityEvent onDoorOpened;
    public UnityEvent onLockedAttempt;

    private bool _isLocked;
    private bool _hasFiredOpenEvent;
    private bool _wasClosed = true;
    private float _currentDoorAngle;
    private float _currentHandleAngle;
    private float _grabAngleOffset;

    private Quaternion _closedHingeLocalRot;
    private Vector3 _closedDoorForwardWorld;
    private IXRSelectInteractor _activeInteractor;
    private Coroutine _rattleRoutine;

    public bool IsLocked => _isLocked;
    public float CurrentOpenAngle => Mathf.Abs(_currentDoorAngle);

    private void Awake()
    {
        if (hingePivot == null)
            hingePivot = transform;

        _closedHingeLocalRot = hingePivot.localRotation;
        // Kapı yaprağı kapalıyken menteşeden -Z (local back) yönünde uzanır
        _closedDoorForwardWorld = hingePivot.TransformDirection(Vector3.back);
        _closedDoorForwardWorld.y = 0f;
        if (_closedDoorForwardWorld.sqrMagnitude > 0.0001f)
            _closedDoorForwardWorld.Normalize();

        _isLocked = startLocked;

        if (handleInteractable != null)
        {
            // XRI kulp objesini kapıdan koparıp sürüklemesin; sadece tutma/bırakma bilgisini alalım
            handleInteractable.trackPosition = false;
            handleInteractable.trackRotation = false;
            handleInteractable.throwOnDetach = false;
        }

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (occlusionPortal == null)
            occlusionPortal = GetComponentInChildren<OcclusionPortal>(true);

        UpdateOcclusionPortal();
    }

    private void OnEnable()
    {
        if (handleInteractable != null)
        {
            handleInteractable.selectEntered.AddListener(OnHandleGrabbed);
            handleInteractable.selectExited.AddListener(OnHandleReleased);
        }
    }

    private void OnDisable()
    {
        if (handleInteractable != null)
        {
            handleInteractable.selectEntered.RemoveListener(OnHandleGrabbed);
            handleInteractable.selectExited.RemoveListener(OnHandleReleased);
        }
        _activeInteractor = null;
    }

    private void Update()
    {
        float targetHandleAngle = 0f;

        if (_activeInteractor != null && handleInteractable != null && handleInteractable.isSelected)
        {
            if (!_isLocked)
            {
                targetHandleAngle = handlePressAngle;
                UpdateGrabbedDoorAngle();
            }
        }
        else if (Mathf.Abs(_currentDoorAngle) > 0.01f && Mathf.Abs(_currentDoorAngle) <= latchSnapAngle)
        {
            // Kapalı konuma çok yakınsa yumuşakça mandallanıp kapansın
            _currentDoorAngle = Mathf.MoveTowards(_currentDoorAngle, 0f, 35f * Time.deltaTime);
            ApplyDoorRotation();
            if (!_wasClosed && Mathf.Abs(_currentDoorAngle) < 0.05f)
            {
                _wasClosed = true;
                PlayClip(closeLatchClip);
            }
        }

        if (_rattleRoutine == null)
        {
            _currentHandleAngle = Mathf.Lerp(_currentHandleAngle, targetHandleAngle, 1f - Mathf.Exp(-handleAnimSpeed * Time.deltaTime));
            ApplyHandleRotation(_currentHandleAngle);
        }
    }

    private void OnHandleGrabbed(SelectEnterEventArgs args)
    {
        _activeInteractor = args.interactorObject;

        if (_isLocked)
        {
            PlayClip(lockedClip);
            onLockedAttempt?.Invoke();

            if (_rattleRoutine != null)
                StopCoroutine(_rattleRoutine);
            _rattleRoutine = StartCoroutine(LockedRattleCoroutine());

            // Kilitliyken el yapışık kalmasın
            if (handleInteractable != null && handleInteractable.interactionManager != null)
                handleInteractable.interactionManager.CancelInteractableSelection((IXRSelectInteractable)handleInteractable);

            _activeInteractor = null;
            return;
        }

        Vector3 handPos = GetInteractorPosition(_activeInteractor);
        float handAngle = ComputeHandAngleFromHinge(handPos);
        _grabAngleOffset = _currentDoorAngle - handAngle;
    }

    private void OnHandleReleased(SelectExitEventArgs args)
    {
        if (_activeInteractor == args.interactorObject)
            _activeInteractor = null;
    }

    private void UpdateGrabbedDoorAngle()
    {
        Vector3 handPos = GetInteractorPosition(_activeInteractor);

        // El kulptan fazla uzaklaşırsa otomatik bırak
        Vector3 handlePos = handleInteractable.transform.position;
        if (Vector3.Distance(handPos, handlePos) > maxPullDistance)
        {
            if (handleInteractable.interactionManager != null)
                handleInteractable.interactionManager.CancelInteractableSelection((IXRSelectInteractable)handleInteractable);
            _activeInteractor = null;
            return;
        }

        float rawTarget = ComputeHandAngleFromHinge(handPos) + _grabAngleOffset;
        float clampedTarget = ClampDoorAngle(rawTarget);

        _currentDoorAngle = Mathf.Lerp(_currentDoorAngle, clampedTarget, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
        ApplyDoorRotation();

        float absAngle = Mathf.Abs(_currentDoorAngle);
        if (_wasClosed && absAngle > 6f)
        {
            _wasClosed = false;
            PlayClip(openClip);
        }

        if (!_hasFiredOpenEvent && absAngle >= openEventThresholdAngle)
        {
            _hasFiredOpenEvent = true;
            onDoorOpened?.Invoke();
        }
    }

    private float ComputeHandAngleFromHinge(Vector3 worldPos)
    {
        Vector3 toHand = worldPos - hingePivot.position;
        toHand.y = 0f;
        if (toHand.sqrMagnitude < 0.0004f)
            return _currentDoorAngle;

        return Vector3.SignedAngle(_closedDoorForwardWorld, toHand.normalized, Vector3.up);
    }

    private float ClampDoorAngle(float angle)
    {
        return openOutward
            ? Mathf.Clamp(angle, -maxOpenAngle, 0f)
            : Mathf.Clamp(angle, 0f, maxOpenAngle);
    }

    private Vector3 GetInteractorPosition(IXRSelectInteractor interactor)
    {
        Transform attach = interactor.GetAttachTransform(handleInteractable);
        return attach != null ? attach.position : interactor.transform.position;
    }

    private void ApplyDoorRotation()
    {
        if (hingePivot != null)
            hingePivot.localRotation = _closedHingeLocalRot * Quaternion.Euler(0f, _currentDoorAngle, 0f);

        UpdateOcclusionPortal();
    }

    private void UpdateOcclusionPortal()
    {
        if (occlusionPortal == null)
            return;

        bool shouldBeOpen = Mathf.Abs(_currentDoorAngle) > 0.5f;
        if (occlusionPortal.open != shouldBeOpen)
            occlusionPortal.open = shouldBeOpen;
    }

    private void ApplyHandleRotation(float angleDeg)
    {
        Quaternion rot = Quaternion.Euler(angleDeg, 0f, 0f);
        if (interiorHandlePivot != null)
            interiorHandlePivot.localRotation = rot;
        if (exteriorHandlePivot != null)
            exteriorHandlePivot.localRotation = rot;
    }

    private IEnumerator LockedRattleCoroutine()
    {
        float[] steps = { 10f, -2f, 12f, 0f };
        foreach (float target in steps)
        {
            float start = _currentHandleAngle;
            float elapsed = 0f;
            const float dur = 0.06f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                _currentHandleAngle = Mathf.Lerp(start, target, elapsed / dur);
                ApplyHandleRotation(_currentHandleAngle);
                yield return null;
            }
        }
        _currentHandleAngle = 0f;
        ApplyHandleRotation(0f);
        _rattleRoutine = null;
    }

    /// <summary>
    /// KeypadController.onPinCorrect olayına doğrudan bağlanabilir.
    /// </summary>
    [ContextMenu("Test: Kilidi Aç")]
    public void UnlockDoor()
    {
        if (!_isLocked)
            return;

        _isLocked = false;
        PlayClip(unlockClip);
        onDoorUnlocked?.Invoke();
        Debug.Log("[HingedExitDoorController] Çıkış kapısının kilidi açıldı — kulptan tutup açılabilir!");
    }

    [ContextMenu("Test: Kilitle")]
    public void LockDoor()
    {
        _isLocked = true;
    }

    [ContextMenu("Test: Kapıyı Aç (90°)")]
    public void OpenDoorForTest()
    {
        _isLocked = false;
        _currentDoorAngle = openOutward ? -Mathf.Min(90f, maxOpenAngle) : Mathf.Min(90f, maxOpenAngle);
        _wasClosed = false;
        ApplyDoorRotation();
    }

    [ContextMenu("Test: Kapıyı Kapat")]
    public void CloseDoorForTest()
    {
        _currentDoorAngle = 0f;
        _wasClosed = true;
        ApplyDoorRotation();
    }

    private void PlayClip(AudioClip clip)
    {
        if (clip == null)
            return;

        if (audioSource != null)
            audioSource.PlayOneShot(clip);
        else
            AudioSource.PlayClipAtPoint(clip, transform.position);
    }
}
