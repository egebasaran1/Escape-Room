using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Basketbol topu elde tutulurken gideceği parabolik yörüngeyi LineRenderer ile önizler.
/// Top bırakıldığında çizgiyi otomatik gizler.
/// </summary>
[RequireComponent(typeof(LineRenderer), typeof(XRGrabInteractable))]
public class ThrowTrajectoryPreview : MonoBehaviour
{
    [Header("Önizleme Ayarları")]
    [SerializeField] private int maxPoints = 30;
    [SerializeField] private float timeStep = 0.05f;
    [SerializeField] private LayerMask collisionMask = ~0;

    private LineRenderer _line;
    private XRGrabInteractable _grab;
    private Rigidbody _rb;
    private SimulatorThrowHelper _simHelper;

    private void Awake()
    {
        _line = GetComponent<LineRenderer>();
        _grab = GetComponent<XRGrabInteractable>();
        _rb = GetComponent<Rigidbody>();
        _simHelper = GetComponent<SimulatorThrowHelper>();

        _line.useWorldSpace = true;
        _line.enabled = false;
    }

    private void LateUpdate()
    {
        bool isHeld = _grab.isSelected || PCTestController.HeldObject == gameObject;
        if (!isHeld)
        {
            if (_line.enabled)
                _line.enabled = false;
            return;
        }

        Vector3 v0 = GetInitialVelocity();
        if (v0.sqrMagnitude < 0.01f)
        {
            _line.enabled = false;
            return;
        }

        _line.enabled = true;
        DrawTrajectory(transform.position, v0);
    }

    private Vector3 GetInitialVelocity()
    {
        if (_simHelper != null && _simHelper.enabled)
            return _simHelper.GetPredictedThrowVelocity();

        return _rb != null ? _rb.linearVelocity * _grab.throwVelocityScale : Vector3.zero;
    }

    private void DrawTrajectory(Vector3 startPos, Vector3 initialVelocity)
    {
        _line.positionCount = maxPoints;
        Vector3 prevPos = startPos;
        _line.SetPosition(0, prevPos);

        for (int i = 1; i < maxPoints; i++)
        {
            float t = i * timeStep;
            Vector3 nextPos = startPos + initialVelocity * t + 0.5f * Physics.gravity * (t * t);

            Vector3 segment = nextPos - prevPos;
            float dist = segment.magnitude;
            if (i > 2 && dist > 0.001f && Physics.Raycast(prevPos, segment.normalized, out RaycastHit hit, dist, collisionMask, QueryTriggerInteraction.Ignore))
            {
                // Topun kendi collider'ını ve oyuncunun CharacterController'ını yok say.
                if (hit.collider.gameObject != gameObject && !(hit.collider is CharacterController))
                {
                    _line.SetPosition(i, hit.point);
                    _line.positionCount = i + 1;
                    return;
                }
            }

            _line.SetPosition(i, nextPos);
            prevPos = nextPos;
        }
    }
}
