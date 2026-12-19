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
        if (!_isOpening || _progress >= 1f)
            return;

        float step = openDuration > 0.05f ? Time.deltaTime / openDuration : 1f;
        _progress = Mathf.Min(1f, _progress + step);

        // Yumuşak hızlan-yavaşla (smoothstep)
        float t = _progress * _progress * (3f - 2f * _progress);

        // Unity .obj import'unda X ekseni aynalandığı için kanatlar dışa doğru (+X / -X) kayar.
        if (leftLeaf != null)
            leftLeaf.localPosition = _leftClosedLocalPos + Vector3.right * (slideDistance * t);

        if (rightLeaf != null)
            rightLeaf.localPosition = _rightClosedLocalPos + Vector3.left * (slideDistance * t);
    }

    /// <summary>
    /// 3. basket atıldığında Room2BasketChallenge tarafından çağrılır.
    /// </summary>
    public void OpenDoor()
    {
        if (_isOpening)
            return;

        _isOpening = true;
        if (occlusionPortal != null)
            occlusionPortal.open = true;

        SetStatusLed(true);

        if (openClip != null && _audioSource != null)
        {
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
