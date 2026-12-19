using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// VR gözlüğü olmadan XR Device Simulator ile test ederken
/// top eldeyken tek tuşla (F) kameranın baktığı yöne fırlatma testi yapar.
/// Gerçek VR gözlüğünde normal XRGrabInteractable fırlatmasını etkilemez.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
public class SimulatorThrowHelper : MonoBehaviour
{
    [SerializeField] private float throwSpeed = 5.5f;
    [SerializeField] private float upwardBoost = 5.2f;
    [SerializeField] private float backspinSpeed = 6.0f;
    [Tooltip("Açıkken F ile fırlatma, potaya doğru bakıldığında mevcut pota mesafesine (1., 2. ve 3. aşama) göre otomatik hızlanır.")]
    [SerializeField] private bool autoScaleToHoop = true;
    [SerializeField] private float hoopAimMaxAngle = 45f;
    [Tooltip("ScoreTrigger merkezinden gerçek çember düzlemine dikey ofset (metre).")]
    [SerializeField] private float rimHeightOffset = 0.30f;

    private Rigidbody _rb;
    private XRGrabInteractable _grab;
    private BasketballAimAssist _aimAssist;
    private Transform _hoopTarget;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _grab = GetComponent<XRGrabInteractable>();
        _aimAssist = GetComponent<BasketballAimAssist>();
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.fKey.wasPressedThisFrame)
            return;

        if (!_grab.isSelected || _grab.interactionManager == null)
            return;

        StartCoroutine(ThrowNextFixedUpdate());
    }

    /// <summary>
    /// F tuşuna basıldığında uygulanacak fırlatma hız vektörünü döndürür.
    /// </summary>
    public Vector3 GetPredictedThrowVelocity()
    {
        Camera cam = Camera.main;
        Vector3 dir = cam != null ? cam.transform.forward : transform.forward;

        if (autoScaleToHoop)
        {
            if (_hoopTarget == null)
            {
                HoopTrigger trigger = FindFirstObjectByType<HoopTrigger>();
                if (trigger != null)
                    _hoopTarget = trigger.transform;
            }

            if (_hoopTarget != null)
            {
                Vector3 startPos = transform.position;
                Vector3 targetPos = _hoopTarget.position + Vector3.up * rimHeightOffset;
                Vector3 toHoopFlat = targetPos - startPos;
                toHoopFlat.y = 0f;

                Vector3 camFlat = dir;
                camFlat.y = 0f;

                if (toHoopFlat.sqrMagnitude > 0.25f && camFlat.sqrMagnitude > 0.01f)
                {
                    float angle = Vector3.Angle(camFlat.normalized, toHoopFlat.normalized);
                    if (angle <= hoopAimMaxAngle)
                    {
                        float horizontalDist = toHoopFlat.magnitude;
                        float g = Mathf.Abs(Physics.gravity.y);
                        if (g < 0.01f) g = 9.81f;

                        // Tavanın altında kalarak (max +2.02m) en dik iniş açılı parabolik atış
                        float minPeakY = Mathf.Max(startPos.y, targetPos.y) + 0.50f;
                        float maxPeakY = Mathf.Max(minPeakY, targetPos.y + 2.02f);
                        float peakY = Mathf.Clamp(targetPos.y + 0.90f + horizontalDist * 0.17f, minPeakY, maxPeakY);

                        float tUp = Mathf.Sqrt(2f * (peakY - startPos.y) / g);
                        float tDown = Mathf.Sqrt(2f * (peakY - targetPos.y) / g);
                        float flightTime = Mathf.Max(0.25f, tUp + tDown);

                        // PhysX semi-implicit Euler adım kaybı telafisi (+0.5 * g * fixedDeltaTime)
                        float eulerCompY = 0.5f * g * Time.fixedDeltaTime;

                        Vector3 horizDir = toHoopFlat.normalized;
                        float horizSpeed = horizontalDist / flightTime;
                        float vy = Mathf.Sqrt(2f * g * (peakY - startPos.y)) + eulerCompY;
                        return horizDir * horizSpeed + Vector3.up * vy;
                    }
                }
            }
        }

        return dir.normalized * throwSpeed + Vector3.up * upwardBoost;
    }

    private IEnumerator ThrowNextFixedUpdate()
    {
        // Önce elden bırak; XRGrabInteractable kendi detach hızını (0) uyguladıktan sonra
        // bir sonraki fizik adımında tam serbest konumdan hesaplayıp gerçek fırlatma hızını uygula.
        _grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_grab);

        yield return new WaitForFixedUpdate();

        Camera cam = Camera.main;
        Vector3 right = cam != null ? cam.transform.right : transform.right;
        Vector3 throwVelocity = GetPredictedThrowVelocity();

        _rb.linearVelocity = throwVelocity;
        _rb.angularVelocity = -right.normalized * backspinSpeed;

        if (_aimAssist != null && _aimAssist.enabled)
            _aimAssist.ApplyAssistToCurrentVelocity();
    }
}
