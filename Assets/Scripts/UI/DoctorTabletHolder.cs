using UnityEngine;

/// <summary>
/// Ayaktaki doktorun elindeki tableti/telefonu tam başparmak ile işaret parmağı arasına oturtur.
/// - Cihaz oyun boyunca görünür kalır ve Inspector'daki Scale değerine dokunulmaz.
/// - Sağ ve sol elin başparmak (Thumb2) ve işaret parmağı (Index1/Index2) eklemlerinin
///   tam ortasına yerleşir, ekran (+Z) doktorun yüzüne bakar.
/// </summary>
public class DoctorTabletHolder : MonoBehaviour
{
    [Header("Cihaz Referansı")]
    [SerializeField] private Transform tabletTransform;

    [Header("İnce Hizalama (Cihazın Yerel Ekseninde)")]
    [Tooltip("X: sağ/sol, Y: parmak uçlarına doğru (+)/bileğe doğru (-), Z: yukarı/yüze doğru (+)/aşağı (-).")]
    [SerializeField] private Vector3 tabletOffset = new Vector3(0f, 0.016f, 0.018f);
    [Tooltip("Ekran eğimini ince ayarlamak için (derece). Pozitif değer üst kenarı doktora yaklaştırır.")]
    [SerializeField] private float pitchAdjustDeg = -8f;

    private Transform _head;
    private Transform _leftHand, _leftThumb, _leftIndex, _leftIndex2;
    private Transform _rightHand, _rightThumb, _rightIndex, _rightIndex2;
    private bool _initialized;

    private void Start()
    {
        _head = FindBone("mixamorig:Head", "Head");

        _leftHand = FindBone("mixamorig:LeftHand", "LeftHand");
        _leftThumb = FindBone("mixamorig:LeftHandThumb2", "LeftHandThumb2");
        _leftIndex = FindBone("mixamorig:LeftHandIndex1", "LeftHandIndex1");
        _leftIndex2 = FindBone("mixamorig:LeftHandIndex2", "LeftHandIndex2");

        _rightHand = FindBone("mixamorig:RightHand", "RightHand");
        _rightThumb = FindBone("mixamorig:RightHandThumb2", "RightHandThumb2");
        _rightIndex = FindBone("mixamorig:RightHandIndex1", "RightHandIndex1");
        _rightIndex2 = FindBone("mixamorig:RightHandIndex2", "RightHandIndex2");

        if (tabletTransform == null)
            tabletTransform = transform.Find("Doctor_LabTablet");

        if (tabletTransform != null)
            tabletTransform.gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        if (tabletTransform == null || _leftHand == null || _rightHand == null)
            return;

        if (!tabletTransform.gameObject.activeSelf)
            tabletTransform.gameObject.SetActive(true);

        // Tam başparmak ile işaret parmağı arasındaki kavrama noktası!
        Vector3 leftPinch = ComputeThumbIndexMid(_leftHand, _leftThumb, _leftIndex, _leftIndex2);
        Vector3 rightPinch = ComputeThumbIndexMid(_rightHand, _rightThumb, _rightIndex, _rightIndex2);

        Vector3 center = (leftPinch + rightPinch) * 0.5f;
        Vector3 wristMid = (_leftHand.position + _rightHand.position) * 0.5f;

        Vector3 handRight = (rightPinch - leftPinch);
        handRight = handRight.sqrMagnitude > 0.0001f ? handRight.normalized : transform.right;

        // Bilekten başparmak-işaret parmağı arasına uzanan gerçek tutuş düzlemi (+Y)
        Vector3 alongHands = (center - wristMid);
        alongHands = alongHands.sqrMagnitude > 0.0001f ? alongHands.normalized : transform.forward;

        Vector3 padUp = Vector3.ProjectOnPlane(alongHands, handRight).normalized;
        if (padUp.sqrMagnitude < 0.001f)
            padUp = Vector3.up;

        // Ekran (+Z) mutlaka doktorun yüzüne baksın
        Vector3 screenNormal = Vector3.Cross(handRight, padUp).normalized;
        Vector3 headPos = _head != null ? _head.position : (transform.position + Vector3.up * 1.65f);
        if (Vector3.Dot(screenNormal, (headPos - center).normalized) < 0f)
            screenNormal = -screenNormal;

        // Ortogonal eksenleri kesinleştir
        padUp = Vector3.Cross(screenNormal, handRight).normalized;
        if (Vector3.Dot(padUp, alongHands) < 0f)
            padUp = -padUp;

        Quaternion targetRot = Quaternion.LookRotation(screenNormal, padUp) * Quaternion.Euler(pitchAdjustDeg, 0f, 0f);
        Vector3 targetPos = center + targetRot * tabletOffset;

        if (!_initialized)
        {
            tabletTransform.SetPositionAndRotation(targetPos, targetRot);
            _initialized = true;
        }
        else
        {
            float smooth = Mathf.Clamp01(Time.deltaTime * 28f);
            tabletTransform.position = Vector3.Lerp(tabletTransform.position, targetPos, smooth);
            tabletTransform.rotation = Quaternion.Slerp(tabletTransform.rotation, targetRot, smooth);
        }
    }

    private static Vector3 ComputeThumbIndexMid(Transform wrist, Transform thumb, Transform index1, Transform index2)
    {
        Vector3 idxPos = index2 != null ? Vector3.Lerp(index1.position, index2.position, 0.45f)
                       : (index1 != null ? index1.position : wrist.position);

        if (thumb != null && index1 != null)
            return Vector3.Lerp(idxPos, thumb.position, 0.45f);

        if (thumb != null)
            return thumb.position;

        return idxPos;
    }

    private Transform FindBone(string exactMixamo, string fallbackName)
    {
        Transform t = FindRecursive(transform, exactMixamo);
        return t != null ? t : FindRecursive(transform, fallbackName);
    }

    private static Transform FindRecursive(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name)
                return child;
            Transform nested = FindRecursive(child, name);
            if (nested != null)
                return nested;
        }
        return null;
    }
}
