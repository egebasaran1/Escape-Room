using UnityEngine;

/// <summary>
/// Basketbol topu bir yüzeye çarptığında çarpma hızına göre
/// gerçekçi ses şiddeti ve hafif ton farkıyla sekme sesi çalar.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class BasketballSound : MonoBehaviour
{
    [SerializeField] private AudioClip bounceClip;
    [SerializeField] private float minImpactSpeed = 0.8f;
    [SerializeField] private float maxImpactSpeed = 7.0f;
    [SerializeField] private float cooldown = 0.08f;

    private AudioSource _audioSource;
    private float _lastPlayTime;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1.0f; // 3D VR sesi
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (bounceClip == null || Time.time - _lastPlayTime < cooldown)
            return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < minImpactSpeed)
            return;

        float volume = Mathf.Clamp01(Mathf.InverseLerp(minImpactSpeed, maxImpactSpeed, impactSpeed));
        volume = Mathf.Lerp(0.25f, 1.0f, volume);

        _audioSource.pitch = Random.Range(0.93f, 1.07f);
        _audioSource.PlayOneShot(bounceClip, volume);
        _lastPlayTime = Time.time;
    }
}
