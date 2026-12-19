using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// VR lazeri butonun üzerine geldiğinde hafif büyüme, parlama ve sesli geri bildirim verir.
/// </summary>
public class VRButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private float hoverScale = 1.05f;
    [SerializeField] private float scaleSpeed = 12f;
    [SerializeField] private AudioClip hoverClip;
    [SerializeField] private AudioClip clickClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.65f;

    private Vector3 _baseScale;
    private Vector3 _targetScale;
    private AudioSource _audioSource;

    private void Awake()
    {
        _baseScale = transform.localScale;
        _targetScale = _baseScale;

        _audioSource = GetComponentInParent<AudioSource>();
        if (_audioSource == null && (hoverClip != null || clickClip != null))
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0.5f;
        }
    }

    private void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Time.unscaledDeltaTime * scaleSpeed);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _targetScale = _baseScale * hoverScale;
        if (hoverClip != null && _audioSource != null)
            _audioSource.PlayOneShot(hoverClip, volume * 0.6f);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _targetScale = _baseScale;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (clickClip != null && _audioSource != null)
            _audioSource.PlayOneShot(clickClip, volume);
    }
}
