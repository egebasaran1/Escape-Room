using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Puzzle çözüldüğünde kapıyı yumuşak şekilde yukarı (veya belirlenen yöne) kaydırarak açar.
/// Puzzle script'inden OpenDoor() metodu doğrudan veya UnityEvent üzerinden çağrılabilir.
/// </summary>
public class SlidingDoorController : MonoBehaviour
{
    [Header("Hareket Ayarları")]
    [Tooltip("Kapının kapalı konumuna göre ne kadar kayacağı (yerel eksende). Varsayılan: 3 metre yukarı.")]
    [SerializeField] private Vector3 openOffset = new Vector3(0f, 3f, 0f);

    [Tooltip("Kapının tamamen açılma süresi (saniye).")]
    [SerializeField] private float openDuration = 1.5f;

    [Header("Kapı Açılınca Aktif Olacak Bileşenler (Opsiyonel)")]
    [Tooltip("Örn: Kapı açılınca aktif olmasını istediğin karşı taraftaki Teleportation Area bileşenini buraya sürükleyebilirsin.")]
    [SerializeField] private Behaviour[] enableWhenOpened;

    [Tooltip("Açıksa, yukarıdaki bileşenler oyun başında otomatik devre dışı bırakılır.")]
    [SerializeField] private bool disableUntilOpened = true;

    [Header("Ses (Opsiyonel)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openClip;
    [Tooltip("Boş bırakılırsa kapanırken openClip çalar.")]
    [SerializeField] private AudioClip closeClip;

    [Header("Optimizasyon (Opsiyonel)")]
    [Tooltip("Kapı kapalıyken karşı odayı gizleyen OcclusionPortal (kapı açılmaya başlarken otomatik açılır).")]
    [SerializeField] private OcclusionPortal occlusionPortal;

    [Header("Olaylar")]
    public UnityEvent onOpenStarted;
    public UnityEvent onOpenCompleted;

    private Vector3 _closedLocalPosition;
    private Coroutine _moveRoutine;
    private bool _isOpen;

    public bool IsOpen => _isOpen;

    private void Awake()
    {
        _closedLocalPosition = transform.localPosition;

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.35f;
            audioSource.minDistance = 12f;
            audioSource.maxDistance = 40f;
        }

        if (disableUntilOpened)
            SetLinkedComponentsEnabled(false);

        if (occlusionPortal != null)
            occlusionPortal.open = false;
    }

    /// <summary>
    /// Puzzle çözüldüğünde çağrılacak ana metot.
    /// </summary>
    [ContextMenu("Test: Kapıyı Aç")]
    public void OpenDoor()
    {
        if (_isOpen)
            return;

        _isOpen = true;
        if (occlusionPortal != null)
            occlusionPortal.open = true;

        PlaySound(openClip);
        onOpenStarted?.Invoke();

        StartMove(_closedLocalPosition + openOffset, enableAfterMove: true);
    }

    /// <summary>
    /// Kapıyı tekrar kapalı konuma indirir.
    /// </summary>
    [ContextMenu("Test: Kapıyı Kapat")]
    public void CloseDoor()
    {
        if (!_isOpen)
            return;

        _isOpen = false;
        PlaySound(closeClip != null ? closeClip : openClip);

        if (disableUntilOpened)
            SetLinkedComponentsEnabled(false);

        StartMove(_closedLocalPosition, enableAfterMove: false);
    }

    /// <summary>
    /// Kapıyı animasyonsuz olarak anında kapalı konuma indirir ve OcclusionPortal'ı kapatır.
    /// </summary>
    [ContextMenu("Test: Kapıyı Anında Kapat")]
    public void CloseDoorImmediate()
    {
        if (!_isOpen)
            return;

        _isOpen = false;

        if (_moveRoutine != null)
        {
            StopCoroutine(_moveRoutine);
            _moveRoutine = null;
        }

        transform.localPosition = _closedLocalPosition;

        if (disableUntilOpened)
            SetLinkedComponentsEnabled(false);

        if (occlusionPortal != null)
            occlusionPortal.open = false;

        PlaySound(closeClip != null ? closeClip : openClip);
    }

    public void ToggleDoor()
    {
        if (_isOpen)
            CloseDoor();
        else
            OpenDoor();
    }

    private void StartMove(Vector3 targetLocalPosition, bool enableAfterMove)
    {
        if (_moveRoutine != null)
            StopCoroutine(_moveRoutine);

        _moveRoutine = StartCoroutine(MoveRoutine(targetLocalPosition, enableAfterMove));
    }

    private IEnumerator MoveRoutine(Vector3 targetLocalPosition, bool enableAfterMove)
    {
        Vector3 startPos = transform.localPosition;

        if (openDuration <= 0f)
        {
            transform.localPosition = targetLocalPosition;
        }
        else
        {
            float elapsed = 0f;
            while (elapsed < openDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / openDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                transform.localPosition = Vector3.Lerp(startPos, targetLocalPosition, smoothT);
                yield return null;
            }

            transform.localPosition = targetLocalPosition;
        }

        _moveRoutine = null;

        if (enableAfterMove)
        {
            SetLinkedComponentsEnabled(true);
            onOpenCompleted?.Invoke();
        }
        else if (occlusionPortal != null)
        {
            occlusionPortal.open = false;
        }
    }

    private void SetLinkedComponentsEnabled(bool state)
    {
        if (enableWhenOpened == null)
            return;

        foreach (Behaviour component in enableWhenOpened)
        {
            if (component != null)
                component.enabled = state;
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null)
            return;

        if (audioSource != null)
            audioSource.PlayOneShot(clip);
        else
            AudioSource.PlayClipAtPoint(clip, transform.position);
    }
}
