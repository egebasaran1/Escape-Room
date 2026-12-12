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
    [SerializeField] private float throwSpeed = 5.0f;
    [SerializeField] private float upwardBoost = 2.5f;
    [SerializeField] private float backspinSpeed = 6.0f;

    private Rigidbody _rb;
    private XRGrabInteractable _grab;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _grab = GetComponent<XRGrabInteractable>();
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.fKey.wasPressedThisFrame)
            return;

        if (!_grab.isSelected || _grab.interactionManager == null)
            return;

        StartCoroutine(ThrowNextFixedUpdate());
    }

    private IEnumerator ThrowNextFixedUpdate()
    {
        Camera cam = Camera.main;
        Vector3 dir = cam != null ? cam.transform.forward : transform.forward;
        Vector3 right = cam != null ? cam.transform.right : transform.right;

        // Önce elden bırak; XRGrabInteractable kendi detach hızını (0) uyguladıktan sonra
        // bir sonraki fizik adımında gerçek fırlatma hızını uygula.
        _grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_grab);

        yield return new WaitForFixedUpdate();

        _rb.linearVelocity = dir.normalized * throwSpeed + Vector3.up * upwardBoost;
        _rb.angularVelocity = -right.normalized * backspinSpeed;
    }
}
