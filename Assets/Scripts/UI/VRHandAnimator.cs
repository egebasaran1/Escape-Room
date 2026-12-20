using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// XR Hands (LeftHand.fbx / RightHand.fbx) kemik hiyerarşisini gerçek VR kumanda
/// Grip ve Trigger girdilerine göre yumuşakça canlandırır (hem VR gözlük hem PC Simulator uyumlu).
/// Parmak bükülme eksenlerini başlangıçta kemik yönlerinden matematiksel olarak hesaplar;
/// hiçbir parmak ters veya yana bükülmez.
/// </summary>
public class VRHandAnimator : MonoBehaviour
{
    [Header("El & Girdi Referansları")]
    [SerializeField] private bool isLeftHand = true;
    [SerializeField] private InputActionReference gripAction;
    [SerializeField] private InputActionReference triggerAction;

    [Header("Animasyon Yumuşaklığı")]
    [SerializeField] private float smoothSpeed = 16f;

    private struct JointData
    {
        public Transform Bone;
        public Quaternion RestLocalRot;
        public Vector3 LocalCurlAxis;
        public float IdleAngle;
        public float MaxAngle;
    }

    private readonly List<JointData> _indexJoints = new List<JointData>();
    private readonly List<JointData> _gripJoints = new List<JointData>();
    private readonly List<JointData> _thumbJoints = new List<JointData>();

    private float _currentGrip;
    private float _currentTrigger;
    private bool _calibrated;

    private void Awake()
    {
        CalibrateJoints();
    }

    private void OnEnable()
    {
        if (gripAction != null && gripAction.action != null)
            gripAction.action.Enable();
        if (triggerAction != null && triggerAction.action != null)
            triggerAction.action.Enable();
    }

    private void LateUpdate()
    {
        if (!_calibrated)
            return;

        float targetGrip = ReadAxis(gripAction);
        float targetTrigger = ReadAxis(triggerAction);

        float t = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
        _currentGrip = Mathf.Lerp(_currentGrip, targetGrip, t);
        _currentTrigger = Mathf.Lerp(_currentTrigger, targetTrigger, t);

        // Grip: tüm parmakları (işaret dahil) doğal kavrama / yumruk haline büker
        ApplyCurl(_gripJoints, _currentGrip);

        // İşaret parmağı: hem Grip ile eşya tutarken hem Trigger ile menü/tetik çekerken kapanır
        float indexCurl = Mathf.Max(_currentTrigger, _currentGrip);
        ApplyCurl(_indexJoints, indexCurl);

        // Başparmak: Grip veya Trigger ile avuç içine doğru doğal kavrama yapar
        float thumbCurl = Mathf.Clamp01(Mathf.Max(_currentGrip * 0.90f, _currentTrigger * 0.50f));
        ApplyCurl(_thumbJoints, thumbCurl);
    }

    private float ReadAxis(InputActionReference actionRef)
    {
        if (actionRef == null || actionRef.action == null)
            return 0f;

        if (actionRef.action.activeControl == null)
            return 0f;

        try
        {
            return Mathf.Clamp01(actionRef.action.ReadValue<float>());
        }
        catch
        {
            return actionRef.action.IsPressed() ? 1f : 0f;
        }
    }

    private void ApplyCurl(List<JointData> joints, float amount)
    {
        for (int i = 0; i < joints.Count; i++)
        {
            JointData j = joints[i];
            if (j.Bone == null) continue;
            float angle = Mathf.Lerp(j.IdleAngle, j.MaxAngle, amount);
            j.Bone.localRotation = j.RestLocalRot * Quaternion.AngleAxis(angle, j.LocalCurlAxis);
        }
    }

    private void CalibrateJoints()
    {
        _indexJoints.Clear();
        _gripJoints.Clear();
        _thumbJoints.Clear();

        string p = isLeftHand ? "L_" : "R_";

        Transform indexProx = FindBone(p + "IndexProximal");
        Transform middleProx = FindBone(p + "MiddleProximal");
        Transform middleTip = FindBone(p + "MiddleTip");
        Transform littleProx = FindBone(p + "LittleProximal");
        Transform palm = FindBone(p + "Palm");

        if (indexProx == null || middleProx == null || middleTip == null || littleProx == null)
        {
            Debug.LogWarning($"[VRHandAnimator] '{name}' altında XR Hands kemikleri bulunamadı.");
            return;
        }

        // Parmakların ileri yönü ve avuç içi yönünü (palmDown) dünya uzayında kemiklerden hesapla
        Vector3 fingerFwd = (middleTip.position - middleProx.position).normalized;
        Vector3 across = (littleProx.position - indexProx.position).normalized;

        // Unity sol-el koordinat sisteminde:
        // Sol el (avuç aşağı, parmaklar +Z): across = serçe - işaret = -X -> Cross(+Z, -X) = -Y (avuç içine!)
        // Sağ el (avuç aşağı, parmaklar +Z): across = serçe - işaret = +X -> -Cross(+Z, +X) = -Y (avuç içine!)
        Vector3 palmInward = Vector3.Cross(fingerFwd, across).normalized;
        if (!isLeftHand)
            palmInward = -palmInward;

        // İşaret parmağı
        AddFingerChain(_indexJoints, p + "Index", palmInward,
            idleProx: 12f, maxProx: 72f,
            idleInt:  16f, maxInt:  82f,
            idleDist: 10f, maxDist: 56f);

        // Orta, Yüzük ve Serçe parmaklar (Grip)
        AddFingerChain(_gripJoints, p + "Middle", palmInward,
            idleProx: 16f, maxProx: 78f,
            idleInt:  20f, maxInt:  86f,
            idleDist: 12f, maxDist: 60f);

        AddFingerChain(_gripJoints, p + "Ring", palmInward,
            idleProx: 20f, maxProx: 80f,
            idleInt:  22f, maxInt:  88f,
            idleDist: 14f, maxDist: 62f);

        AddFingerChain(_gripJoints, p + "Little", palmInward,
            idleProx: 24f, maxProx: 82f,
            idleInt:  24f, maxInt:  88f,
            idleDist: 16f, maxDist: 64f);

        // Başparmak: avuç merkezine doğru kıvrılır
        Transform thumbProx = FindBone(p + "ThumbProximal");
        Transform thumbDist = FindBone(p + "ThumbDistal");
        Transform thumbTip = FindBone(p + "ThumbTip");

        Vector3 thumbTargetDir = palm != null && thumbProx != null
            ? ((palm.position - thumbProx.position).normalized + palmInward * 0.65f).normalized
            : palmInward;

        AddSingleJoint(_thumbJoints, thumbProx, thumbDist, thumbTargetDir, idleAngle: 8f, maxAngle: 40f);
        AddSingleJoint(_thumbJoints, thumbDist, thumbTip, thumbTargetDir, idleAngle: 10f, maxAngle: 48f);

        _calibrated = true;

        // İlk karede rahat doğal pozla başla
        ApplyCurl(_gripJoints, 0f);
        ApplyCurl(_indexJoints, 0f);
        ApplyCurl(_thumbJoints, 0f);
    }

    private void AddFingerChain(List<JointData> list, string prefix, Vector3 curlTargetDir,
        float idleProx, float maxProx, float idleInt, float maxInt, float idleDist, float maxDist)
    {
        Transform prox = FindBone(prefix + "Proximal");
        Transform inter = FindBone(prefix + "Intermediate");
        Transform dist = FindBone(prefix + "Distal");
        Transform tip = FindBone(prefix + "Tip");

        AddSingleJoint(list, prox, inter, curlTargetDir, idleProx, maxProx);
        AddSingleJoint(list, inter, dist, curlTargetDir, idleInt, maxInt);
        AddSingleJoint(list, dist, tip, curlTargetDir, idleDist, maxDist);
    }

    private void AddSingleJoint(List<JointData> list, Transform bone, Transform child, Vector3 curlTargetDir,
        float idleAngle, float maxAngle)
    {
        if (bone == null || child == null)
            return;

        Vector3 boneDir = (child.position - bone.position).normalized;
        Vector3 worldAxis = Vector3.Cross(boneDir, curlTargetDir);
        if (worldAxis.sqrMagnitude < 0.0001f)
            return;

        Vector3 localAxis = bone.InverseTransformDirection(worldAxis.normalized).normalized;
        list.Add(new JointData
        {
            Bone = bone,
            RestLocalRot = bone.localRotation,
            LocalCurlAxis = localAxis,
            IdleAngle = idleAngle,
            MaxAngle = maxAngle
        });
    }

    private Transform FindBone(string boneName)
    {
        return FindRecursive(transform, boneName);
    }

    private static Transform FindRecursive(Transform parent, string targetName)
    {
        if (parent.name == targetName)
            return parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform found = FindRecursive(parent.GetChild(i), targetName);
            if (found != null)
                return found;
        }
        return null;
    }
}
