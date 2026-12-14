using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Basketbol potası çemberinin içindeki Trigger alanına yerleştirilir.
/// Top yukarıdan aşağı doğru geçtiğinde skoru/oyun bitişini tetikler.
/// </summary>
public class HoopTrigger : MonoBehaviour
{
    [Header("Algılama Ayarları")]
    [SerializeField] private string basketballTag = "Basketball";
    [Tooltip("Topun sadece yukarıdan aşağı düşerken basket sayılması için açık bırakın.")]
    [SerializeField] private bool requireDownwardMotion = true;

    [Header("Başarı Olayları")]
    [Tooltip("İsteğe bağlı: Basket olunca aktif edilecek Tebrikler UI objesi.")]
    [SerializeField] private GameObject winScreenUI;
    [Tooltip("Basket olunca patlatılacak konfeti Particle System.")]
    [SerializeField] private ParticleSystem confettiEffect;
    [Tooltip("Top fileden geçince sallanma animasyonu oynatılacak file bileşeni.")]
    [SerializeField] private NetSwishAnimation netAnimation;
    [Tooltip("Top fileden geçerken çalınacak file (swish) sesi.")]
    [SerializeField] private AudioClip netSwishClip;
    [Tooltip("Basket sonrası çalınacak kutlama / başarı sesi.")]
    [SerializeField] private AudioClip celebrationClip;
    [SerializeField] private float celebrationDelay = 0.15f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private UnityEvent onScore;

    private bool _hasScored;
    private float _lastSwishTime = -10f;

    private void Awake()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(basketballTag))
            return;

        if (requireDownwardMotion && other.attachedRigidbody != null)
        {
            if (other.attachedRigidbody.linearVelocity.y >= 0f)
                return;
        }

        // File sesi ve hafif sallanma animasyonu her başarılı geçişte çalışsın.
        if (Time.time - _lastSwishTime >= 0.4f)
        {
            PlayClip(netSwishClip);
            if (netAnimation != null)
                netAnimation.PlaySwish();
            _lastSwishTime = Time.time;
        }

        // Kutlama, konfeti ve görev tamamlama UI'ı sadece ilk baskette tetiklensin.
        if (_hasScored)
            return;

        _hasScored = true;
        Debug.Log("BASKET! Tebrikler, Kaçışı Tamamladınız!");

        if (confettiEffect != null)
            confettiEffect.Play();

        if (celebrationClip != null)
            Invoke(nameof(PlayCelebration), celebrationDelay);

        if (winScreenUI != null)
            winScreenUI.SetActive(true);

        onScore?.Invoke();
    }

    private void PlayCelebration()
    {
        PlayClip(celebrationClip);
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

    /// <summary>
    /// Test sırasında veya oyunu yeniden başlatırken skoru sıfırlar.
    /// </summary>
    public void ResetScore()
    {
        _hasScored = false;
        if (winScreenUI != null)
            winScreenUI.SetActive(false);
    }
}
