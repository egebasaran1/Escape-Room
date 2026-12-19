using UnityEngine;

/// <summary>
/// Gözlem camının arkasındaki laboratuvar doktorunun kafasını (Mixamo mixamorig:Head veya özel kafa objesi)
/// yumuşakça VR oyuncusunun kamerasına çevirir.
/// LateUpdate kullandığı için Mixamo oturma/bekleme animasyonlarıyla sorunsuz birlikte çalışır.
/// </summary>
public class LabObserverBehavior : MonoBehaviour
{
    [Header("Kafa Takip Ayarları")]
    [Tooltip("Dönecek kafa kemiği (ör. mixamorig:Head). Boş bırakılırsa hiyerarşide otomatik bulunur.")]
    [SerializeField] private Transform headTransform;
    [SerializeField] private float headTurnSpeed = 4.0f;
    [SerializeField] private float maxYawAngle = 55f;
    [SerializeField] private float maxPitchAngle = 22f;
    [SerializeField, Range(0f, 1f)] private float lookWeight = 0.85f;

    [Header("Statik Modeller İçin Opsiyonel Nefes Hareketi")]
    [Tooltip("Mixamo animasyonlu karakterlerde kapalı (false) bırakın; animasyon kendi nefes alır.")]
    [SerializeField] private bool enableBreathingBob = false;
    [SerializeField] private float breathSpeed = 1.4f;
    [SerializeField] private float breathAmount = 0.008f;

    private Transform _targetCamera;
    private Vector3 _initialLocalPos;
    private float _phaseOffset;
    private float _currentYaw;
    private float _currentPitch;

    private void Start()
    {
        _initialLocalPos = transform.localPosition;
        _phaseOffset = Random.Range(0f, Mathf.PI * 2f);

        if (headTransform == null)
            headTransform = FindHeadBoneRecursive(transform);
    }

    private void LateUpdate()
    {
        if (enableBreathingBob)
        {
            float breath = Mathf.Sin(Time.time * breathSpeed + _phaseOffset) * breathAmount;
            transform.localPosition = _initialLocalPos + Vector3.up * breath;
        }

        if (headTransform == null || lookWeight <= 0.001f)
            return;

        if (_targetCamera == null && Camera.main != null)
            _targetCamera = Camera.main.transform;

        if (_targetCamera == null)
            return;

        Vector3 toTarget = _targetCamera.position - headTransform.position;
        if (toTarget.sqrMagnitude < 0.04f)
            return;

        // Hedef yönü doktor gövdesinin yerel koordinatlarına çevir
        Vector3 localDir = transform.InverseTransformDirection(toTarget.normalized);
        float targetYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
        float horizontalDist = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
        float targetPitch = -Mathf.Atan2(localDir.y, horizontalDist) * Mathf.Rad2Deg;

        targetYaw = Mathf.Clamp(targetYaw, -maxYawAngle, maxYawAngle) * lookWeight;
        targetPitch = Mathf.Clamp(targetPitch, -maxPitchAngle, maxPitchAngle) * lookWeight;

        float t = Mathf.Clamp01(Time.deltaTime * headTurnSpeed);
        _currentYaw = Mathf.Lerp(_currentYaw, targetYaw, t);
        _currentPitch = Mathf.Lerp(_currentPitch, targetPitch, t);

        // Karakterin kendi up ve right eksenleri etrafında döndürerek Mixamo kemik eksenlerinden bağımsız çalış
        Quaternion yawRot = Quaternion.AngleAxis(_currentYaw, transform.up);
        Quaternion pitchRot = Quaternion.AngleAxis(_currentPitch, transform.right);
        headTransform.rotation = yawRot * pitchRot * headTransform.rotation;
    }

    private static Transform FindHeadBoneRecursive(Transform parent)
    {
        foreach (Transform child in parent)
        {
            string n = child.name;
            if (n.Equals("mixamorig:Head") || n.Equals("Head") || n.Equals("Lab_Doctor_Head") || n.EndsWith(":Head"))
                return child;

            Transform nested = FindHeadBoneRecursive(child);
            if (nested != null)
                return nested;
        }
        return null;
    }
}
