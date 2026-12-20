using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Kritik bulmaca eşyaları (anahtarlar, şekil blokları vb.) için soft-lock koruması:
/// - Eşya sıvı/tehlike bölgesine düşerse, odanın tabanının altına kayarsa veya oyun alanından
///   çok uzağa fırlatılırsa kısa gecikmeyle güvenli başlangıç noktasına geri döner.
/// - Oyuncu elinde tutarken, dispenser içinde beklerken (kinematic) veya kilide/sokete
///   yerleştirildikten sonra asla müdahale etmez.
/// - Referans parent uzayını Awake'te önbelleğe aldığı için prefab sahnede nereye taşınırsa
///   taşınsın (ör. GameScene) ve XRI grab sırasında unparent etse bile doğru noktaya döner.
/// </summary>
[DisallowMultipleComponent]
public class PuzzleItemRespawnGuard : MonoBehaviour
{
    [Header("Güvenli Dönüş Konumu")]
    [Tooltip("Boş bırakılırsa Awake anındaki parent Transform referans uzayı olarak kullanılır.")]
    [SerializeField] private Transform referenceSpace;

    [Tooltip("Açıksa dönüş noktası olarak özel yerel konum kullanılır (ör. tavan dispenser'ından düşen blokların zemin noktası).")]
    [SerializeField] private bool useCustomLocalHome = false;
    [SerializeField] private Vector3 customLocalHomePosition = Vector3.zero;
    [SerializeField] private Vector3 customLocalHomeEuler = Vector3.zero;

    [Tooltip("Dönüşte yüzeyle çarpışmayı önlemek için ek dikey boşluk (metre).")]
    [SerializeField] private float respawnVerticalPadding = 0.03f;

    [Header("Sınır & Tehlike Kuralları")]
    [Tooltip("Eşya güvenli noktanın bu kadar altına düşerse (kuyu, boşluk, zemin altı) geri döner.")]
    [SerializeField] private float maxDropBelowHome = 2.0f;

    [Tooltip("Eşya güvenli noktadan yatay/toplam bu mesafeden fazla uzaklaşırsa geri döner (0 = kapalı).")]
    [SerializeField] private float maxDistanceFromHome = 14.0f;

    [Tooltip("Açıksa 'Floor' tag'li tehlike/sıvı yüzeyine (örn. Oda 2 PitLiquid) temas ettiğinde geri döner.")]
    [SerializeField] private bool respawnOnHazardTag = false;
    [SerializeField] private string hazardTag = "Floor";

    [Header("Gecikmeler")]
    [Tooltip("Tehlike/sıvı temasında bekleme süresi (saniye).")]
    [SerializeField] private float hazardRespawnDelay = 0.55f;

    [Tooltip("Sınır dışına çıkma veya uzağa fırlatma durumunda bekleme süresi (saniye).")]
    [SerializeField] private float outOfBoundsDelay = 1.25f;

    [Tooltip("Çok hızlı/derin düşüşlerde anında dönüş eşiği (güvenli noktanın kaç metre altı).")]
    [SerializeField] private float instantVoidDropDepth = 6.0f;

    [Header("İsteğe Bağlı Ses")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip respawnClip;

    private Rigidbody _rb;
    private XRGrabInteractable _grabInteractable;
    private Transform _cachedReferenceSpace;
    private Vector3 _homeLocalPosition;
    private Quaternion _homeLocalRotation;
    private Vector3 _homeWorldFallbackPosition;
    private Quaternion _homeWorldFallbackRotation;

    private Coroutine _pendingRespawn;
    private bool _permanentlyDisarmed;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _grabInteractable = GetComponent<XRGrabInteractable>();
        CaptureHomePose();
    }

    private void OnDisable()
    {
        CancelPendingRespawn();
    }

    /// <summary>
    /// Güvenli dönüş konumunu kod veya Editor üzerinden günceller.
    /// </summary>
    public void Configure(
        bool customLocalHome,
        Vector3 localHomePos,
        float dropBelowHome,
        float maxDistFromHome,
        bool enableHazardTag,
        string tagForHazard = "Floor",
        float hazardDelay = 0.55f,
        float boundsDelay = 1.25f)
    {
        useCustomLocalHome = customLocalHome;
        customLocalHomePosition = localHomePos;
        maxDropBelowHome = dropBelowHome;
        maxDistanceFromHome = maxDistFromHome;
        respawnOnHazardTag = enableHazardTag;
        hazardTag = tagForHazard;
        hazardRespawnDelay = hazardDelay;
        outOfBoundsDelay = boundsDelay;

        if (Application.isPlaying)
            CaptureHomePose();
    }

    /// <summary>
    /// Eşya bulmacada kullanılıp kilitlendiğinde korumayı kalıcı olarak kapatır.
    /// </summary>
    public void DisarmPermanently()
    {
        _permanentlyDisarmed = true;
        CancelPendingRespawn();
    }

    private void CaptureHomePose()
    {
        _cachedReferenceSpace = referenceSpace != null ? referenceSpace : transform.parent;

        if (useCustomLocalHome)
        {
            _homeLocalPosition = customLocalHomePosition;
            _homeLocalRotation = Quaternion.Euler(customLocalHomeEuler);
        }
        else if (_cachedReferenceSpace != null)
        {
            _homeLocalPosition = _cachedReferenceSpace.InverseTransformPoint(transform.position);
            _homeLocalRotation = Quaternion.Inverse(_cachedReferenceSpace.rotation) * transform.rotation;
        }
        else
        {
            _homeLocalPosition = transform.position;
            _homeLocalRotation = transform.rotation;
        }

        _homeWorldFallbackPosition = transform.position;
        _homeWorldFallbackRotation = transform.rotation;
    }

    private void Update()
    {
        if (_permanentlyDisarmed)
            return;

        // Kilitli dolaba takılan anahtar veya sokete kilitlenen blok gibi kalıcı olarak devre dışı kalan objeleri koruma dışı bırak.
        if (_rb == null || (_grabInteractable != null && !_grabInteractable.enabled))
        {
            // CabinetLockController anahtarın XRGrabInteractable ve Rigidbody'sini siler;
            // ShapeBlock sokete kilitlenince XRGrabInteractable'ı kapatır.
            DisarmPermanently();
            return;
        }

        // Dispenser'da bekleyen (kinematic) veya oyuncu elinde tutulan objelere dokunma.
        if (_rb.isKinematic || IsHeld())
        {
            CancelPendingRespawn();
            return;
        }

        Vector3 homeWorld = GetSafeHomeWorldPosition();
        float dropDepth = homeWorld.y - transform.position.y;

        // Çok derin düşüşlerde (boşluk/zemin altı) anında geri al
        if (dropDepth >= instantVoidDropDepth)
        {
            RespawnNow();
            return;
        }

        bool tooLow = maxDropBelowHome > 0f && dropDepth >= maxDropBelowHome;
        bool tooFar = maxDistanceFromHome > 0f &&
                      Vector3.Distance(transform.position, homeWorld) >= maxDistanceFromHome;

        if (tooLow || tooFar)
        {
            float delay = tooLow ? Mathf.Min(outOfBoundsDelay, 0.45f) : outOfBoundsDelay;
            ScheduleRespawn(delay);
        }
        else
        {
            CancelPendingRespawn();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!CanTriggerHazardRespawn(other != null ? other.gameObject : null))
            return;

        // Sıvıya düşüşlerde yumuşak yavaşlama hissi
        if (_rb != null && !_rb.isKinematic)
        {
            _rb.linearVelocity *= 0.25f;
            _rb.angularVelocity *= 0.25f;
        }

        ScheduleRespawn(hazardRespawnDelay);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!CanTriggerHazardRespawn(collision != null ? collision.gameObject : null))
            return;

        ScheduleRespawn(hazardRespawnDelay);
    }

    private bool CanTriggerHazardRespawn(GameObject otherGo)
    {
        if (_permanentlyDisarmed || !respawnOnHazardTag || otherGo == null || string.IsNullOrEmpty(hazardTag))
            return false;

        if (_rb == null || _rb.isKinematic || IsHeld())
            return false;

        return otherGo.CompareTag(hazardTag);
    }

    private void ScheduleRespawn(float delay)
    {
        if (_pendingRespawn != null)
            return;

        _pendingRespawn = StartCoroutine(RespawnAfterDelayRoutine(delay));
    }

    private void CancelPendingRespawn()
    {
        if (_pendingRespawn != null)
        {
            StopCoroutine(_pendingRespawn);
            _pendingRespawn = null;
        }
    }

    private IEnumerator RespawnAfterDelayRoutine(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        _pendingRespawn = null;

        if (!_permanentlyDisarmed && _rb != null && !_rb.isKinematic && !IsHeld())
        {
            RespawnNow();
        }
    }

    public Vector3 GetSafeHomeWorldPosition()
    {
        if (_cachedReferenceSpace != null)
            return _cachedReferenceSpace.TransformPoint(_homeLocalPosition);

        return useCustomLocalHome ? _homeLocalPosition : _homeWorldFallbackPosition;
    }

    public Quaternion GetSafeHomeWorldRotation()
    {
        if (_cachedReferenceSpace != null)
            return _cachedReferenceSpace.rotation * _homeLocalRotation;

        return useCustomLocalHome ? _homeLocalRotation : _homeWorldFallbackRotation;
    }

    /// <summary>
    /// Eşyayı güvenli başlangıç konumuna hızını sıfırlayarak ışınlar.
    /// </summary>
    public void RespawnNow()
    {
        CancelPendingRespawn();

        if (_permanentlyDisarmed)
            return;

        if (_grabInteractable != null && _grabInteractable.isSelected && _grabInteractable.interactionManager != null)
        {
            _grabInteractable.interactionManager.CancelInteractableSelection(
                (IXRSelectInteractable)_grabInteractable);
        }

        Vector3 targetPos = GetSafeHomeWorldPosition() + Vector3.up * respawnVerticalPadding;
        Quaternion targetRot = GetSafeHomeWorldRotation();

        if (_rb != null)
        {
            if (!_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            _rb.position = targetPos;
            _rb.rotation = targetRot;
            _rb.WakeUp();
        }

        transform.SetPositionAndRotation(targetPos, targetRot);

        if (audioSource != null && respawnClip != null)
            audioSource.PlayOneShot(respawnClip);

        Debug.Log($"[PuzzleItemRespawnGuard] '{name}' güvenli konuma geri döndürüldü -> {targetPos}");
    }

    private bool IsHeld()
    {
        return (_grabInteractable != null && _grabInteractable.isSelected)
            || PCTestController.HeldObject == gameObject;
    }
}
