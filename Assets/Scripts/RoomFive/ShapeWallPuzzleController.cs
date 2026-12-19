using UnityEngine;
using UnityEngine.Events;

namespace RoomFive
{
    public class ShapeWallPuzzleController : MonoBehaviour
    {
        [Header("Sockets")]
        [SerializeField] private ShapeSocketInteractor[] sockets = new ShapeSocketInteractor[0];
        [SerializeField] private bool lockBlocksOnSolve = true;

        [Header("Main Status LED")]
        [SerializeField] private Renderer mainStatusLedRenderer;
        [SerializeField] private Color lockedLedColor = new Color(0.95f, 0.15f, 0.15f, 1f);
        [SerializeField] private Color solvedLedColor = new Color(0.15f, 0.95f, 0.35f, 1f);
        [SerializeField] private float ledEmissionIntensity = 2.5f;

        [Header("Events")]
        [SerializeField] private UnityEvent onAllShapesPlaced = new UnityEvent();

        private bool _isSolved;

        public bool IsSolved => _isSolved;
        public UnityEvent OnAllShapesPlaced => onAllShapesPlaced;

        private void Start()
        {
            LedVisualUtility.ApplyColor(mainStatusLedRenderer, lockedLedColor, ledEmissionIntensity);
        }

        public void ConfigureReferences(ShapeSocketInteractor[] wallSockets, Renderer mainLed)
        {
            sockets = wallSockets ?? new ShapeSocketInteractor[0];
            mainStatusLedRenderer = mainLed;
        }

        public void NotifySocketStateChanged()
        {
            if (_isSolved || sockets == null || sockets.Length == 0)
                return;

            for (int i = 0; i < sockets.Length; i++)
            {
                if (sockets[i] == null || !sockets[i].IsSatisfied)
                    return;
            }

            _isSolved = true;
            LedVisualUtility.ApplyColor(mainStatusLedRenderer, solvedLedColor, ledEmissionIntensity);

            for (int i = 0; i < sockets.Length; i++)
                sockets[i].LockSolvedBlock(lockBlocksOnSolve);

            onAllShapesPlaced?.Invoke();
        }
    }
}
