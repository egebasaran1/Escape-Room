using UnityEngine;

/// <summary>
/// Gözlem camının arkasındaki laboratuvar doktorlarına hafif nefes alma hareketi
/// ve oyuncunun VR kamerasını kafa ile yumuşakça takip etme davranışı ekler.
/// </summary>
public class LabObserverBehavior : MonoBehaviour
{
    [Header("Takip Ayarları")]
    [Tooltip("Dönecek kafa Transform'u (Lab_Doctor_Head). Boşsa otomatik bulunur.")]
    [SerializeField] private Transform headTransform;
    [SerializeField] private float headTurnSpeed = 3.0f;
    [SerializeField] private float maxYawAngle = 55f;
    [SerializeField] private float maxPitchAngle = 22f;

    [Header("Doğal Bekleme (Nefes) Hareketi")]
    [SerializeField] private float breathSpeed = 1.4f;
    [SerializeField] private float breathAmount = 0.008f;
    [Tooltip("Doktorların senkronize değil doğal hareket etmesi için rastgele başlangıç fazı.")]
    [SerializeField] private float phaseOffset = 0f;

    private Transform _targetCamera;
    private Vector3 _initialLocalPos;
    private Quaternion _initialHeadLocalRot;

    private void Start()
    {
        _initialLocalPos = transform.localPosition;

        if (headTransform == null)
        {
            Transform found = transform.Find("Lab_Doctor_Head");
            if (found != null)
                headTransform = found;
        }

        if (headTransform != null)
            _initialHeadLocalRot = headTransform.localRotation;

        if (Mathf.Approximately(phaseOffset, 0f))
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        // Hafif nefes alma / gövde salınımı
        float breath = Mathf.Sin(Time.time * breathSpeed + phaseOffset) * breathAmount;
        transform.localPosition = _initialLocalPos + Vector3.up * breath;

        if (headTransform == null)
            return;

        if (_targetCamera == null && Camera.main != null)
            _targetCamera = Camera.main.transform;

        if (_targetCamera == null)
            return;

        Vector3 toTarget = _targetCamera.position - headTransform.position;
        if (toTarget.sqrMagnitude < 0.01f)
            return;

        // Hedef yönü doktor gövdesinin yerel eksenine çevirip doğal boyun açılarıyla sınırla
        Vector3 localDir = transform.InverseTransformDirection(toTarget.normalized);
        float yaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
        float horizontalDist = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
        float pitch = -Mathf.Atan2(localDir.y, horizontalDist) * Mathf.Rad2Deg;

        yaw = Mathf.Clamp(yaw, -maxYawAngle, maxYawAngle);
        pitch = Mathf.Clamp(pitch, -maxPitchAngle, maxPitchAngle);

        Quaternion targetLocalRot = _initialHeadLocalRot * Quaternion.Euler(pitch, yaw, 0f);
        headTransform.localRotation = Quaternion.Slerp(
            headTransform.localRotation,
            targetLocalRot,
            Time.deltaTime * headTurnSpeed
        );
    }
}
