using UnityEngine;
using UnityEngine.Events;

namespace RoomFive
{
    public class SlidingExitDoor : MonoBehaviour
    {
        [Header("Door References")]
        [SerializeField] private Transform doorLeaf;
        [SerializeField] private Renderer statusLedRenderer;

        [Header("Motion Settings")]
        [SerializeField] private Vector3 openOffset = new Vector3(0f, 2.45f, 0f);
        [SerializeField] private float openDuration = 1.4f;

        [Header("Status LED")]
        [SerializeField] private Color lockedLedColor = new Color(0.95f, 0.15f, 0.15f, 1f);
        [SerializeField] private Color unlockedLedColor = new Color(0.15f, 0.95f, 0.35f, 1f);
        [SerializeField] private float ledEmissionIntensity = 2.4f;

        [Header("Audio (Optional)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip openClip;

        [Header("Events")]
        [SerializeField] private UnityEvent onDoorOpened = new UnityEvent();

        private Vector3 _closedLocalPos;
        private bool _isOpening;
        private bool _hasCompleted;
        private float _elapsed;

        public bool IsOpen => _isOpening;
        public UnityEvent OnDoorOpened => onDoorOpened;

        private void Awake()
        {
            if (doorLeaf != null)
                _closedLocalPos = doorLeaf.localPosition;
        }

        private void Start()
        {
            LedVisualUtility.ApplyColor(statusLedRenderer, lockedLedColor, ledEmissionIntensity);
        }

        public void ConfigureReferences(Transform leaf, Renderer ledRenderer, AudioSource source = null)
        {
            doorLeaf = leaf;
            statusLedRenderer = ledRenderer;
            audioSource = source;
        }

        public void OpenDoor()
        {
            if (_isOpening)
                return;

            _isOpening = true;
            _elapsed = 0f;

            LedVisualUtility.ApplyColor(statusLedRenderer, unlockedLedColor, ledEmissionIntensity);

            if (audioSource != null)
            {
                if (openClip != null)
                    audioSource.PlayOneShot(openClip);
                else if (audioSource.clip != null)
                    audioSource.Play();
            }

            onDoorOpened?.Invoke();
        }

        private void Update()
        {
            if (!_isOpening || _hasCompleted || doorLeaf == null)
                return;

            float duration = Mathf.Max(0.05f, openDuration);
            _elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(_elapsed / duration);
            float smooth = u * u * (3f - 2f * u);
            doorLeaf.localPosition = _closedLocalPos + openOffset * smooth;

            if (u >= 1f)
                _hasCompleted = true;
        }
    }
}
