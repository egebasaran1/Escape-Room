using System.Collections;
using UnityEngine;

/// <summary>
/// Cloth fiziği olmadan (0 FPS maliyetiyle) top fileden geçtiğinde
/// fileye kısa ve yumuşak bir esneme/sallanma animasyonu uygular.
/// </summary>
public class NetSwishAnimation : MonoBehaviour
{
    [SerializeField] private float duration = 0.55f;
    [SerializeField] private float stretchAmount = 0.14f;
    [SerializeField] private float wobbleAngle = 7.0f;
    [SerializeField] private float frequency = 24.0f;

    private Vector3 _baseScale;
    private Quaternion _baseRotation;
    private Coroutine _animCoroutine;

    private void Awake()
    {
        _baseScale = transform.localScale;
        _baseRotation = transform.localRotation;
    }

    public void PlaySwish()
    {
        if (_animCoroutine != null)
            StopCoroutine(_animCoroutine);

        _animCoroutine = StartCoroutine(SwishRoutine());
    }

    private IEnumerator SwishRoutine()
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float decay = Mathf.Exp(-elapsed * 5.5f);
            float wave = Mathf.Sin(elapsed * frequency) * decay;
            float swell = Mathf.Sin(elapsed * frequency * 0.5f) * decay;

            // Top geçerken hafifçe genişleyip uzar, sonra yerine oturur.
            transform.localScale = new Vector3(
                _baseScale.x * (1f + swell * stretchAmount),
                _baseScale.y * (1f + Mathf.Abs(swell) * stretchAmount * 0.8f),
                _baseScale.z * (1f + swell * stretchAmount)
            );

            transform.localRotation = _baseRotation * Quaternion.Euler(wave * wobbleAngle, 0f, -wave * wobbleAngle * 0.7f);
            yield return null;
        }

        transform.localScale = _baseScale;
        transform.localRotation = _baseRotation;
        _animCoroutine = null;
    }
}
