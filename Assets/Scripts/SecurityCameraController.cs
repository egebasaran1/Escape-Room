using UnityEngine;

/// <summary>
/// Duvara monte edilen modern CCTV güvenlik kamerasını yönetir.
/// Play Mode'da yumuşak şekilde sağa-sola tarama yapar (veya istenirse oyuncuyu takip eder)
/// ve kayıt LED'ini düzenli aralıkla yanıp söndürür.
/// </summary>
public class SecurityCameraController : MonoBehaviour
{
    [Header("Hareket Modu")]
    [Tooltip("Açıksa kamera sağa-sola yumuşak tarama yapar.")]
    [SerializeField] private bool enableSweep = true;

    [Tooltip("Açıksa tarama yerine oyuncunun kamerasını (Main Camera) yavaşça takip eder.")]
    [SerializeField] private bool trackPlayer = false;

    [Tooltip("Sağa-sola maksimum tarama açısı (derece).")]
    [Range(0f, 60f)]
    [SerializeField] private float sweepAngle = 28f;

    [Tooltip("Tarama hızı.")]
    [Range(0.1f, 3f)]
    [SerializeField] private float sweepSpeed = 0.55f;

    [Tooltip("Oyuncu takibi dönüş yumuşaklığı.")]
    [SerializeField] private float trackSmoothSpeed = 2.5f;

    [Header("Kayıt LED'i")]
    [SerializeField] private bool blinkRecLed = true;
    [SerializeField] private float blinkInterval = 0.8f;

    [Header("Referanslar")]
    [SerializeField] private Transform cameraHeadPivot;
    [SerializeField] private Renderer recLedRenderer;

    private Quaternion _initialHeadLocalRotation;
    private float _blinkTimer;
    private bool _ledOn = true;

    private void Awake()
    {
        if (cameraHeadPivot != null)
            _initialHeadLocalRotation = cameraHeadPivot.localRotation;
    }

    private void Update()
    {
        UpdateHeadMotion();
        UpdateRecLed();
    }

    private void UpdateHeadMotion()
    {
        if (cameraHeadPivot == null)
            return;

        if (trackPlayer && Camera.main != null)
        {
            Vector3 dirWorld = Camera.main.transform.position - cameraHeadPivot.position;
            if (dirWorld.sqrMagnitude > 0.01f && cameraHeadPivot.parent != null)
            {
                Vector3 dirLocal = cameraHeadPivot.parent.InverseTransformDirection(dirWorld);
                Quaternion targetRot = Quaternion.LookRotation(dirLocal, Vector3.up);
                Vector3 euler = targetRot.eulerAngles;
                euler.x = NormalizeAngle(euler.x);
                euler.y = NormalizeAngle(euler.y);
                euler.x = Mathf.Clamp(euler.x, -10f, 55f);
                euler.y = Mathf.Clamp(euler.y, -60f, 60f);
                Quaternion clampedTarget = Quaternion.Euler(euler.x, euler.y, 0f);
                cameraHeadPivot.localRotation = Quaternion.Slerp(
                    cameraHeadPivot.localRotation, clampedTarget, Time.deltaTime * trackSmoothSpeed);
            }
            return;
        }

        if (enableSweep)
        {
            float yaw = Mathf.Sin(Time.time * sweepSpeed) * sweepAngle;
            cameraHeadPivot.localRotation = _initialHeadLocalRotation * Quaternion.Euler(0f, yaw, 0f);
        }
    }

    private void UpdateRecLed()
    {
        if (!blinkRecLed || recLedRenderer == null)
            return;

        _blinkTimer += Time.deltaTime;
        if (_blinkTimer >= blinkInterval)
        {
            _blinkTimer = 0f;
            _ledOn = !_ledOn;
            recLedRenderer.enabled = _ledOn;
        }
    }

    private static float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }
}
