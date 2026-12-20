using UnityEngine;

/// <summary>
/// Çift kanatlı modern otomatik sürgülü çıkış kapısı.
/// OpenDoor() çağrıldığında sol ve sağ kanatlar yumuşakça iki yana açılır,
/// üstteki durum LED'i kırmızıdan yeşile döner ve kapı açılma sesi çalar.
/// </summary>
public class SlidingExitDoor : MonoBehaviour
{
    [Header("Kapı Parçaları")]
    [SerializeField] private Transform leftLeaf;
    [SerializeField] private Transform rightLeaf;
    [Tooltip("SlidingDoor_Frame içindeki MeshRenderer (üstteki durum LED'i için).")]
    [SerializeField] private Renderer frameRenderer;
    [Tooltip("SlidingDoor_Frame içindeki Door_StatusLED submesh index'i (varsayılan: 2).")]
    [SerializeField] private int statusLedMaterialIndex = 2;

    [Header("Açılma Ayarları")]
    [Tooltip("Her bir kanadın yana kayma mesafesi (metre).")]
    [SerializeField] private float slideDistance = 1.12f;
    [SerializeField] private float openDuration = 1.6f;

    [Header("Arkamızdan Otomatik Kapanma")]
    [Tooltip("Açıkken oyuncu kapıdan çıkış koridoruna geçtiğinde kapı arkadan otomatik kapanır ve kilitlenir.")]
    [SerializeField] private bool autoCloseBehindPlayer = true;
    [Tooltip("Kapının kapanması için oyuncunun kapı düzleminden ileri (+forward) geçmesi gereken mesafe (metre).")]
    [SerializeField] private float passThroughForwardDistance = 1.35f;
    [SerializeField] private float maxLateralOffset = 2.4f;
    [SerializeField] private float closeDuration = 1.1f;

    [Header("Durum LED Renkleri")]
    [SerializeField] private Color lockedColor = new Color(0.90f, 0.12f, 0.12f);
    [SerializeField] private Color unlockedColor = new Color(0.12f, 0.95f, 0.30f);

    [Header("Ses (İsteğe Bağlı)")]
    [SerializeField] private AudioClip openClip;
    [SerializeField, Range(0f, 1f)] private float openVolume = 0.85f;

    [Header("Optimizasyon (İsteğe Bağlı)")]
    [Tooltip("Kapı kapalıyken oyun sonu odasını gizleyen OcclusionPortal (kapı açılmaya başlarken otomatik açılır).")]
    [SerializeField] private OcclusionPortal occlusionPortal;

    private Vector3 _leftClosedLocalPos;
    private Vector3 _rightClosedLocalPos;
    private bool _isOpening;
    private bool _isClosing;
    private bool _hasClosedBehindPlayer;
    private float _progress;
    private AudioSource _audioSource;

    private void Awake()
    {
        if (leftLeaf != null)
            _leftClosedLocalPos = leftLeaf.localPosition;

        if (rightLeaf != null)
            _rightClosedLocalPos = rightLeaf.localPosition;

        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null && openClip != null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 1f;
        }

        if (occlusionPortal == null)
            occlusionPortal = GetComponentInChildren<OcclusionPortal>(true);

        if (occlusionPortal != null)
            occlusionPortal.open = false;
    }

    private void Start()
    {
        SetStatusLed(false);
    }

    private void Update()
    {
        if (_isClosing)
        {
            if (_progress > 0f)
            {
                float step = closeDuration > 0.05f ? Time.deltaTime / closeDuration : 1f;
                _progress = Mathf.Max(0f, _progress - step);
                ApplyLeafPositions(_progress);
            }
            return;
        }

        if (!_isOpening)
            return;

        if (_progress < 1f)
        {
            float step = openDuration > 0.05f ? Time.deltaTime / openDuration : 1f;
            _progress = Mathf.Min(1f, _progress + step);
            ApplyLeafPositions(_progress);
        }

        if (autoCloseBehindPlayer && !_hasClosedBehindPlayer && _progress >= 0.95f)
        {
            if (HasPlayerPassedThrough())
                CloseAndLockDoor();
        }
    }

    private void ApplyLeafPositions(float normalizedProgress)
    {
        // Yumuşak hızlan-yavaşla (smoothstep)
        float t = normalizedProgress * normalizedProgress * (3f - 2f * normalizedProgress);

        // Unity .obj import'unda X ekseni aynalandığı için kanatlar dışa doğru (+X / -X) kayar.
        if (leftLeaf != null)
            leftLeaf.localPosition = _leftClosedLocalPos + Vector3.right * (slideDistance * t);

        if (rightLeaf != null)
            rightLeaf.localPosition = _rightClosedLocalPos + Vector3.left * (slideDistance * t);
    }

    private bool HasPlayerPassedThrough()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return false;

        Vector3 toPlayer = cam.transform.position - transform.position;
        float forwardDist = Vector3.Dot(toPlayer, transform.forward);
        float lateralDist = Mathf.Abs(Vector3.Dot(toPlayer, transform.right));
        float verticalDist = toPlayer.y;

        return forwardDist >= passThroughForwardDistance
            && lateralDist <= maxLateralOffset
            && verticalDist >= -0.5f
            && verticalDist <= 3.5f;
    }

    /// <summary>
    /// 3. basket atıldığında Room2BasketChallenge tarafından çağrılır.
    /// </summary>
    public void OpenDoor()
    {
        if (_isOpening || _hasClosedBehindPlayer)
            return;

        _isOpening = true;
        _isClosing = false;
        if (occlusionPortal != null)
            occlusionPortal.open = true;

        SetStatusLed(true);

        if (openClip != null && _audioSource != null)
        {
            _audioSource.pitch = 1f;
            _audioSource.PlayOneShot(openClip, openVolume);
        }
    }

    /// <summary>
    /// Oyuncu final koridoruna geçtikten sonra kapıyı arkadan kapatıp kilitler.
    /// </summary>
    public void CloseAndLockDoor()
    {
        if (_hasClosedBehindPlayer)
            return;

        _hasClosedBehindPlayer = true;
        _isOpening = false;
        _isClosing = true;
        SetStatusLed(false);

        if (openClip != null && _audioSource != null)
        {
            _audioSource.pitch = 0.85f;
            _audioSource.PlayOneShot(openClip, openVolume);
        }
    }

    private void SetStatusLed(bool unlocked)
    {
        if (frameRenderer == null)
            return;

        if (statusLedMaterialIndex < 0 || statusLedMaterialIndex >= frameRenderer.sharedMaterials.Length)
            return;

        Color c = unlocked ? unlockedColor : lockedColor;
        MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        frameRenderer.GetPropertyBlock(mpb, statusLedMaterialIndex);
        mpb.SetColor("_BaseColor", c);
        mpb.SetColor("_EmissionColor", c * (unlocked ? 2.4f : 1.0f));
        frameRenderer.SetPropertyBlock(mpb, statusLedMaterialIndex);
    }
}
