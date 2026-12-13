using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// VR gözlüğü olmadan PC'de normal FPS oyunu gibi (WASD yürüme, fare ile bakma,
/// E/Sol Tık ile topu alma, F ile şut atma) gerçekçi test yapmayı sağlar.
/// Gerçek VR gözlüğünde test edileceği zaman bu bileşeni kapatmak yeterlidir.
/// </summary>
[DisallowMultipleComponent]
public class PCTestController : MonoBehaviour
{
    public static GameObject HeldObject { get; private set; }

    [Header("Hareket ve Bakış")]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float mouseSensitivity = 0.15f;
    [SerializeField] private float grabRange = 4.0f;

    private Camera _cam;
    private Behaviour _poseDriver;
    private float _pitch;

    private Rigidbody _heldRb;
    private Collider _heldCol;
    private SimulatorThrowHelper _heldThrowHelper;

    private void Awake()
    {
        _cam = GetComponentInChildren<Camera>();

        if (_cam != null)
        {
            foreach (Behaviour b in _cam.GetComponents<Behaviour>())
            {
                if (b.GetType().Name == "TrackedPoseDriver")
                {
                    _poseDriver = b;
                    break;
                }
            }
        }
    }

    private void OnEnable()
    {
        if (_poseDriver != null)
            _poseDriver.enabled = false;
    }

    private void OnDisable()
    {
        DropHeld(false);

        if (_poseDriver != null)
            _poseDriver.enabled = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        if (Keyboard.current == null || Mouse.current == null)
            return;

        bool justLocked = HandleCursorLock();
        HandleLook();
        HandleMove();
        UpdateHeldPosition();

        if (!justLocked)
            HandleGrabAndThrow();
    }

    private bool HandleCursorLock()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return false;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return true;
        }

        return false;
    }

    private void HandleLook()
    {
        if (_cam == null)
            return;

        bool canLook = Cursor.lockState == CursorLockMode.Locked || Mouse.current.rightButton.isPressed;
        if (!canLook)
            return;

        Vector2 delta = Mouse.current.delta.ReadValue() * mouseSensitivity;
        transform.Rotate(Vector3.up, delta.x);

        _pitch = Mathf.Clamp(_pitch - delta.y, -80f, 80f);
        _cam.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }

    private void HandleMove()
    {
        Vector2 input = Vector2.zero;
        if (Keyboard.current.wKey.isPressed) input.y += 1f;
        if (Keyboard.current.sKey.isPressed) input.y -= 1f;
        if (Keyboard.current.dKey.isPressed) input.x += 1f;
        if (Keyboard.current.aKey.isPressed) input.x -= 1f;

        Vector3 forward = _cam != null ? _cam.transform.forward : transform.forward;
        Vector3 right = _cam != null ? _cam.transform.right : transform.right;
        forward.y = 0f;
        right.y = 0f;

        Vector3 move = (forward.normalized * input.y + right.normalized * input.x).normalized * moveSpeed;
        transform.position += move * Time.deltaTime;
    }

    private void UpdateHeldPosition()
    {
        if (HeldObject == null || _cam == null)
            return;

        Vector3 holdPos = _cam.transform.position
            + _cam.transform.forward * 0.65f
            + _cam.transform.right * 0.25f
            - _cam.transform.up * 0.15f;

        HeldObject.transform.position = holdPos;
    }

    private void HandleGrabAndThrow()
    {
        if (_cam == null)
            return;

        // Top elimizdeyken F ile fırlat.
        if (HeldObject != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            DropHeld(true);
            return;
        }

        bool grabPressed = Keyboard.current.eKey.wasPressedThisFrame ||
            (Cursor.lockState == CursorLockMode.Locked && Mouse.current.leftButton.wasPressedThisFrame);

        if (!grabPressed)
            return;

        if (HeldObject != null)
        {
            DropHeld(false);
            return;
        }

        // Baktığımız yönde veya yakındaki ilk XRGrabInteractable objeyi al.
        XRGrabInteractable targetGrab = null;
        if (Physics.SphereCast(_cam.transform.position, 0.35f, _cam.transform.forward, out RaycastHit hit, grabRange, ~0, QueryTriggerInteraction.Ignore))
        {
            targetGrab = hit.collider.GetComponentInParent<XRGrabInteractable>();
        }

        if (targetGrab == null)
        {
            Collider[] nearby = Physics.OverlapSphere(transform.position + Vector3.up, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider col in nearby)
            {
                targetGrab = col.GetComponentInParent<XRGrabInteractable>();
                if (targetGrab != null)
                    break;
            }
        }

        if (targetGrab != null)
        {
            PickUp(targetGrab.gameObject);
        }
    }

    private void PickUp(GameObject obj)
    {
        HeldObject = obj;
        _heldRb = obj.GetComponent<Rigidbody>();
        _heldCol = obj.GetComponent<Collider>();
        _heldThrowHelper = obj.GetComponent<SimulatorThrowHelper>();

        if (_heldRb != null)
        {
            _heldRb.linearVelocity = Vector3.zero;
            _heldRb.angularVelocity = Vector3.zero;
            _heldRb.isKinematic = true;
        }

        if (_heldCol != null)
            _heldCol.enabled = false;
    }

    private void DropHeld(bool throwForward)
    {
        if (HeldObject == null)
            return;

        if (_heldCol != null)
            _heldCol.enabled = true;

        if (_heldRb != null)
        {
            _heldRb.isKinematic = false;

            if (throwForward)
            {
                Vector3 velocity = _heldThrowHelper != null
                    ? _heldThrowHelper.GetPredictedThrowVelocity()
                    : (_cam.transform.forward * 3.2f + Vector3.up * 4.2f);

                _heldRb.linearVelocity = velocity;
                _heldRb.angularVelocity = -_cam.transform.right * 6.0f;
            }
        }

        HeldObject = null;
        _heldRb = null;
        _heldCol = null;
        _heldThrowHelper = null;
    }
}
