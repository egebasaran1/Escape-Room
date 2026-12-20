using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace RoomFive
{
    public class CeilingBlockDispenser : MonoBehaviour
    {
        [Header("Dispenser References")]
        [SerializeField] private Transform hatchPivot;
        [SerializeField] private Collider hatchCollider;
        [SerializeField] private Renderer statusLedRenderer;
        [SerializeField] private ShapeBlock containedBlock;

        [Header("Hatch Motion")]
        [SerializeField] private float openAngle = 105f;
        [SerializeField] private float openDuration = 0.35f;
        [SerializeField] private Vector3 localOpenAxis = new Vector3(0f, 0f, -1f);

        [Header("Status LED")]
        [SerializeField] private Color lockedLedColor = new Color(0.95f, 0.15f, 0.15f, 1f);
        [SerializeField] private Color unlockedLedColor = new Color(0.15f, 0.95f, 0.35f, 1f);
        [SerializeField] private float ledEmissionIntensity = 2.4f;

        [Header("Events")]
        [SerializeField] private UnityEvent onHatchOpened;

        private Quaternion _closedLocalRotation;
        private bool _hasTriggered;

        public bool HasTriggered => _hasTriggered;
        public UnityEvent OnHatchOpened => onHatchOpened;

        private void Awake()
        {
            if (hatchPivot != null)
                _closedLocalRotation = hatchPivot.localRotation;
        }

        private void Start()
        {
            LedVisualUtility.ApplyColor(statusLedRenderer, lockedLedColor, ledEmissionIntensity);
            if (containedBlock != null && !_hasTriggered)
                containedBlock.PrepareHeldInDispenser();
        }

        public void ConfigureReferences(Transform pivot, Collider hatchCol, Renderer ledRenderer, ShapeBlock block)
        {
            hatchPivot = pivot;
            hatchCollider = hatchCol;
            statusLedRenderer = ledRenderer;
            containedBlock = block;
        }

        public void OpenAndDrop()
        {
            if (_hasTriggered)
                return;

            _hasTriggered = true;
            LedVisualUtility.ApplyColor(statusLedRenderer, unlockedLedColor, ledEmissionIntensity);
            StartCoroutine(OpenAndDropRoutine());
        }

        private IEnumerator OpenAndDropRoutine()
        {
            if (hatchCollider != null)
                hatchCollider.enabled = false;

            onHatchOpened?.Invoke();

            if (hatchPivot != null)
            {
                Vector3 axis = localOpenAxis.sqrMagnitude > 0.0001f ? localOpenAxis.normalized : Vector3.back;
                Quaternion targetRotation = _closedLocalRotation * Quaternion.AngleAxis(openAngle, axis);

                float duration = Mathf.Max(0.01f, openDuration);
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(elapsed / duration);
                    float smooth = u * u * (3f - 2f * u);
                    hatchPivot.localRotation = Quaternion.Slerp(_closedLocalRotation, targetRotation, smooth);
                    yield return null;
                }

                hatchPivot.localRotation = targetRotation;
            }

            if (containedBlock != null)
                containedBlock.ReleaseFromDispenser();
        }
    }
}
