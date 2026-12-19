using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace RoomFive
{
    public class ZigzagPuzzleController : MonoBehaviour
    {
        [Serializable]
        public class CeilingDropStage
        {
            [Range(0f, 1f)] public float progressThreshold = 0.25f;
            public CeilingBlockDispenser targetDispenser;
            public bool triggered;
        }

        public static readonly Vector2[] DefaultWaypoints =
        {
            new Vector2( 1.90f, -0.28f), // START (World Z = 3.50)
            new Vector2( 1.42f,  0.32f), // Corner 1
            new Vector2( 0.95f, -0.32f), // Corner 2
            new Vector2( 0.47f,  0.34f), // Corner 3
            new Vector2( 0.00f, -0.30f), // Corner 4
            new Vector2(-0.48f,  0.32f), // Corner 5
            new Vector2(-0.96f, -0.34f), // Corner 6
            new Vector2(-1.44f,  0.30f), // Corner 7
            new Vector2(-1.90f, -0.22f), // END (World Z = 7.30)
        };

        [Header("Board & Rod References")]
        [SerializeField] private Transform boardTransform;
        [SerializeField] private Transform rodTransform;
        [SerializeField] private ZigzagRodInteractable rodInteractable;
        [SerializeField] private float rodLocalZ = 0.035f;
        [SerializeField] private float dragPlaneLocalZ = 0.14f;

        [Header("Channel Path (Board Local 2D)")]
        [SerializeField] private List<Vector2> waypoints = new List<Vector2>(DefaultWaypoints);

        [Header("Difficulty & Tracking")]
        [SerializeField] private float moveSpeed = 1.65f;
        [SerializeField] private float cornerSnapThreshold = 0.075f;
        [SerializeField] private float maxRayDeviation = 0.55f;
        [SerializeField] private bool resetOnDeviation = false;
        [SerializeField, Range(0.5f, 1f)] private float solveThreshold = 0.98f;
        [SerializeField] private float raySmoothing = 18f;
        [SerializeField] private float directHandFallbackDistance = 0.40f;

        [Header("Ceiling Drop Stages")]
        [SerializeField] private CeilingDropStage[] dropStages = new CeilingDropStage[0];

        [Header("Status LEDs & Colors")]
        [SerializeField] private Renderer[] statusLedRenderers = new Renderer[0];
        [SerializeField] private Renderer[] stageMilestoneRenderers = new Renderer[0];
        [SerializeField] private Color idleColor = new Color(0.95f, 0.22f, 0.18f, 1f);
        [SerializeField] private Color activeColor = new Color(0.18f, 0.72f, 0.98f, 1f);
        [SerializeField] private Color warningColor = new Color(1.00f, 0.55f, 0.08f, 1f);
        [SerializeField] private Color solvedColor = new Color(0.15f, 0.95f, 0.35f, 1f);
        [SerializeField] private float ledEmissionIntensity = 2.4f;

        [Header("Haptics")]
        [SerializeField, Range(0f, 1f)] private float cornerHapticAmplitude = 0.28f;
        [SerializeField] private float cornerHapticDuration = 0.05f;
        [SerializeField, Range(0f, 1f)] private float stageHapticAmplitude = 0.60f;
        [SerializeField] private float stageHapticDuration = 0.14f;
        [SerializeField, Range(0f, 1f)] private float deviationHapticAmplitude = 0.40f;
        [SerializeField] private float deviationHapticDuration = 0.08f;
        [SerializeField] private float deviationWarningCooldown = 0.30f;
        [SerializeField, Range(0f, 1f)] private float solveHapticAmplitude = 0.85f;
        [SerializeField] private float solveHapticDuration = 0.25f;

        [Header("Events")]
        [SerializeField] private UnityEvent onGrabbed;
        [SerializeField] private UnityEvent onDeviationWarning;
        [SerializeField] private UnityEvent onStageTriggered;
        [SerializeField] private UnityEvent onPuzzleSolved;

        private readonly List<float> _cumulativeLengths = new List<float>();
        private float _totalPathLength;
        private int _currentSegmentIndex;
        private float _segmentT;
        private bool _isSolved;
        private bool _isWarning;
        private float _lastWarningTime = -10f;
        private Vector2 _smoothedTarget2D;

        public float NormalizedProgress { get; private set; }
        public bool IsSolved => _isSolved;
        public IReadOnlyList<Vector2> Waypoints => waypoints;

        private void Awake()
        {
            if (boardTransform == null)
                boardTransform = transform;

            RebuildArcLengthTable();
        }

        private void Start()
        {
            _currentSegmentIndex = 0;
            _segmentT = 0f;
            NormalizedProgress = 0f;
            UpdateRodTransform();

            ApplyStatusColor(idleColor);
            for (int i = 0; i < stageMilestoneRenderers.Length; i++)
                LedVisualUtility.ApplyColor(stageMilestoneRenderers[i], idleColor, ledEmissionIntensity);
        }

        public void ConfigureReferences(
            Transform board,
            Transform rod,
            ZigzagRodInteractable interactable,
            List<Vector2> pathWaypoints,
            CeilingDropStage[] stages,
            Renderer[] boardStatusLeds,
            Renderer[] milestoneLeds)
        {
            boardTransform = board;
            rodTransform = rod;
            rodInteractable = interactable;
            waypoints = pathWaypoints != null ? new List<Vector2>(pathWaypoints) : new List<Vector2>(DefaultWaypoints);
            dropStages = stages ?? Array.Empty<CeilingDropStage>();
            statusLedRenderers = boardStatusLeds ?? Array.Empty<Renderer>();
            stageMilestoneRenderers = milestoneLeds ?? Array.Empty<Renderer>();
            RebuildArcLengthTable();
        }

        public void NotifyRodGrabbed(IXRSelectInteractor interactor)
        {
            if (_isSolved)
                return;

            _smoothedTarget2D = GetCurrentRodLocal2D();
            _isWarning = false;
            ApplyStatusColor(activeColor);
            onGrabbed?.Invoke();
        }

        public void NotifyRodReleased()
        {
            if (_isSolved)
                return;

            _isWarning = false;
            ApplyStatusColor(idleColor);
        }

        private void Update()
        {
            if (_isSolved || rodInteractable == null || !rodInteractable.isSelected)
                return;

            if (waypoints == null || waypoints.Count < 2 || boardTransform == null)
                return;

            if (!TryGetTargetLocal2D(out Vector2 rawLocal2D))
                return;

            float smoothFactor = raySmoothing > 0f ? 1f - Mathf.Exp(-raySmoothing * Time.deltaTime) : 1f;
            _smoothedTarget2D = Vector2.Lerp(_smoothedTarget2D, rawLocal2D, smoothFactor);

            StepAlongCurrentSegment(_smoothedTarget2D);
            UpdateRodTransform();
            UpdateProgressAndTriggers();
        }

        private bool TryGetTargetLocal2D(out Vector2 local2D)
        {
            local2D = Vector2.zero;
            if (!rodInteractable.TryGetInteractorRay(out Ray ray, out Vector3 fallbackHandWorldPos))
                return false;

            Vector3 planeOrigin = boardTransform.TransformPoint(new Vector3(0f, 0f, dragPlaneLocalZ));
            Vector3 planeNormal = boardTransform.forward;
            Plane dragPlane = new Plane(planeNormal, planeOrigin);

            Vector3 hitWorld;
            bool rayHit = dragPlane.Raycast(ray, out float enter) && enter > 0.01f && enter < 20f;
            if (rayHit)
            {
                hitWorld = ray.GetPoint(enter);
            }
            else if (rodTransform != null &&
                     (fallbackHandWorldPos - rodTransform.position).sqrMagnitude <= directHandFallbackDistance * directHandFallbackDistance)
            {
                hitWorld = dragPlane.ClosestPointOnPlane(fallbackHandWorldPos);
            }
            else
            {
                return false;
            }

            Vector3 localHit = boardTransform.InverseTransformPoint(hitWorld);
            local2D = new Vector2(localHit.x, localHit.y);
            return true;
        }

        private void StepAlongCurrentSegment(Vector2 targetLocal2D)
        {
            int maxSegIndex = waypoints.Count - 2;
            _currentSegmentIndex = Mathf.Clamp(_currentSegmentIndex, 0, maxSegIndex);

            Vector2 segStart = waypoints[_currentSegmentIndex];
            Vector2 segEnd = waypoints[_currentSegmentIndex + 1];
            Vector2 segVec = segEnd - segStart;
            float segLen = segVec.magnitude;
            if (segLen < 0.0001f)
                return;

            Vector2 segDir = segVec / segLen;
            float projectedDist = Mathf.Clamp(Vector2.Dot(targetLocal2D - segStart, segDir), 0f, segLen);
            Vector2 closestOnSeg = segStart + segDir * projectedDist;
            float deviation = Vector2.Distance(targetLocal2D, closestOnSeg);

            if (deviation > maxRayDeviation)
            {
                HandleDeviation();
                return;
            }

            if (_isWarning)
            {
                _isWarning = false;
                ApplyStatusColor(activeColor);
            }

            float currentDist = _segmentT * segLen;
            float maxStep = Mathf.Max(0.05f, moveSpeed) * Time.deltaTime;
            float newDist = Mathf.MoveTowards(currentDist, projectedDist, maxStep);
            _segmentT = Mathf.Clamp01(newDist / segLen);

            // Check forward corner transition
            if (segLen - newDist <= cornerSnapThreshold && _currentSegmentIndex < maxSegIndex)
            {
                Vector2 nextEnd = waypoints[_currentSegmentIndex + 2];
                Vector2 nextVec = nextEnd - segEnd;
                float nextLen = nextVec.magnitude;
                if (nextLen > 0.0001f)
                {
                    Vector2 nextDir = nextVec / nextLen;
                    float forwardPull = Vector2.Dot(targetLocal2D - segEnd, nextDir);
                    if (forwardPull > 0.02f)
                    {
                        _currentSegmentIndex++;
                        float carryDist = Mathf.Min(forwardPull, maxStep * 0.5f);
                        _segmentT = Mathf.Clamp01(carryDist / nextLen);
                        rodInteractable.SendHaptic(cornerHapticAmplitude, cornerHapticDuration);
                        return;
                    }
                }
            }

            // Check backward corner transition
            if (newDist <= cornerSnapThreshold && _currentSegmentIndex > 0)
            {
                Vector2 prevStart = waypoints[_currentSegmentIndex - 1];
                Vector2 prevVec = prevStart - segStart;
                float prevLen = prevVec.magnitude;
                if (prevLen > 0.0001f)
                {
                    Vector2 prevDir = prevVec / prevLen;
                    float backwardPull = Vector2.Dot(targetLocal2D - segStart, prevDir);
                    if (backwardPull > 0.02f)
                    {
                        _currentSegmentIndex--;
                        float carryDist = Mathf.Min(backwardPull, maxStep * 0.5f);
                        _segmentT = Mathf.Clamp01(1f - carryDist / prevLen);
                        rodInteractable.SendHaptic(cornerHapticAmplitude, cornerHapticDuration);
                    }
                }
            }
        }

        private void HandleDeviation()
        {
            if (!_isWarning)
            {
                _isWarning = true;
                ApplyStatusColor(warningColor);
            }

            if (Time.time - _lastWarningTime >= deviationWarningCooldown)
            {
                _lastWarningTime = Time.time;
                rodInteractable.SendHaptic(deviationHapticAmplitude, deviationHapticDuration);
                onDeviationWarning?.Invoke();
            }

            if (resetOnDeviation)
            {
                _currentSegmentIndex = 0;
                _segmentT = 0f;
                _smoothedTarget2D = waypoints[0];
            }
        }

        private void UpdateProgressAndTriggers()
        {
            if (_totalPathLength <= 0.0001f || _cumulativeLengths.Count <= _currentSegmentIndex + 1)
                return;

            float segStartLen = _cumulativeLengths[_currentSegmentIndex];
            float segLen = _cumulativeLengths[_currentSegmentIndex + 1] - segStartLen;
            float traveled = segStartLen + _segmentT * segLen;
            NormalizedProgress = Mathf.Clamp01(traveled / _totalPathLength);

            if (dropStages != null)
            {
                for (int i = 0; i < dropStages.Length; i++)
                {
                    CeilingDropStage stage = dropStages[i];
                    if (stage == null || stage.triggered)
                        continue;

                    if (NormalizedProgress >= stage.progressThreshold)
                    {
                        stage.triggered = true;
                        if (stage.targetDispenser != null)
                            stage.targetDispenser.OpenAndDrop();

                        if (i < stageMilestoneRenderers.Length)
                            LedVisualUtility.ApplyColor(stageMilestoneRenderers[i], solvedColor, ledEmissionIntensity);

                        rodInteractable.SendHaptic(stageHapticAmplitude, stageHapticDuration);
                        onStageTriggered?.Invoke();
                    }
                }
            }

            if (!_isSolved && NormalizedProgress >= solveThreshold)
            {
                CompletePuzzle();
            }
        }

        private void CompletePuzzle()
        {
            _isSolved = true;
            _isWarning = false;
            _currentSegmentIndex = Mathf.Max(0, waypoints.Count - 2);
            _segmentT = 1f;
            NormalizedProgress = 1f;
            UpdateRodTransform();

            ApplyStatusColor(solvedColor);
            for (int i = 0; i < stageMilestoneRenderers.Length; i++)
                LedVisualUtility.ApplyColor(stageMilestoneRenderers[i], solvedColor, ledEmissionIntensity);

            if (rodInteractable != null)
            {
                rodInteractable.SendHaptic(solveHapticAmplitude, solveHapticDuration);
                rodInteractable.SetLocked(true);
            }

            onPuzzleSolved?.Invoke();
        }

        private Vector2 GetCurrentRodLocal2D()
        {
            if (waypoints == null || waypoints.Count == 0)
                return Vector2.zero;
            if (waypoints.Count == 1)
                return waypoints[0];

            int idx = Mathf.Clamp(_currentSegmentIndex, 0, waypoints.Count - 2);
            return Vector2.Lerp(waypoints[idx], waypoints[idx + 1], _segmentT);
        }

        private void UpdateRodTransform()
        {
            if (rodTransform == null)
                return;

            Vector2 pos2D = GetCurrentRodLocal2D();
            rodTransform.localPosition = new Vector3(pos2D.x, pos2D.y, rodLocalZ);
        }

        private void ApplyStatusColor(Color color)
        {
            if (statusLedRenderers == null)
                return;

            for (int i = 0; i < statusLedRenderers.Length; i++)
                LedVisualUtility.ApplyColor(statusLedRenderers[i], color, ledEmissionIntensity);
        }

        private void RebuildArcLengthTable()
        {
            _cumulativeLengths.Clear();
            _totalPathLength = 0f;

            if (waypoints == null || waypoints.Count == 0)
                return;

            _cumulativeLengths.Add(0f);
            for (int i = 1; i < waypoints.Count; i++)
            {
                _totalPathLength += Vector2.Distance(waypoints[i - 1], waypoints[i]);
                _cumulativeLengths.Add(_totalPathLength);
            }
        }
    }
}
