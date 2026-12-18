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
    [SerializeField] private float throwSpeed = 3.2f;
    [SerializeField] private float upwardBoost = 4.2f;
    [SerializeField] private float backspinSpeed = 6.0f;

    private Rigidbody _rb;
    private XRGrabInteractable _grab;
    private BasketballAimAssist _aimAssist;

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
        return dir.normalized * throwSpeed + Vector3.up * upwardBoost;
    }

    private IEnumerator ThrowNextFixedUpdate()
    {
        Camera cam = Camera.main;
        Vector3 right = cam != null ? cam.transform.right : transform.right;
        Vector3 throwVelocity = GetPredictedThrowVelocity();

        // Önce elden bırak; XRGrabInteractable kendi detach hızını (0) uyguladıktan sonra
        // bir sonraki fizik adımında gerçek fırlatma hızını uygula.
        _grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_grab);

        yield return new WaitForFixedUpdate();

        _rb.linearVelocity = throwVelocity;
        _rb.angularVelocity = -right.normalized * backspinSpeed;

        if (_aimAssist != null && _aimAssist.enabled)
            _aimAssist.ApplyAssistToCurrentVelocity();
    }
}
