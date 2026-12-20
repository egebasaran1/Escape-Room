using System.Collections;
using UnityEngine;

/// <summary>
/// Oda 2'de kuyunun duvara bakan arka yüzüne gizlenen sunum/acil durum basket butonu.
/// Oda 1'deki PuzzleButton bileşenini kullanır: her basışta Room2BasketChallenge üzerinde
/// 1 basket sayar, kısa bir bekleme sonrası tekrar basılabilir hale gelir ve 3/3 tamamlandığında
/// yeşile dönerek kilitlenir.
/// </summary>
[RequireComponent(typeof(PuzzleButton))]
public class BasketShortcutButton : MonoBehaviour
{
    [Header("Hedef Sistem")]
    [Tooltip("Boş bırakılırsa üst hiyerarşideki veya sahnedeki Room2BasketChallenge otomatik bulunur.")]
    [SerializeField] private Room2BasketChallenge basketChallenge;

    [Header("Geri Bildirim & Bekleme")]
    [Tooltip("Basıldıktan sonra butonun tekrar yukarı kalkıp basılabilir olması için bekleme süresi (saniye).")]
    [SerializeField] private float resetDelay = 0.45f;

    [Tooltip("Her basışta kısa süre gösterilecek onay rengi.")]
    [SerializeField] private Color pressFeedbackColor = new Color(0.15f, 0.85f, 0.25f, 1f);

    [Tooltip("Tüm basketler (3/3) tamamlandığında butonun kilitleneceği renk.")]
    [SerializeField] private Color completedColor = new Color(0.15f, 0.85f, 0.25f, 1f);

    private PuzzleButton _puzzleButton;
    private Coroutine _resetRoutine;
    private bool _lockedByCompletion;

    private void Awake()
    {
        _puzzleButton = GetComponent<PuzzleButton>();
        ResolveBasketChallenge();
    }

    private void OnEnable()
    {
        if (_puzzleButton != null)
            _puzzleButton.Pressed += OnButtonPressed;
    }

    private void OnDisable()
    {
        if (_puzzleButton != null)
            _puzzleButton.Pressed -= OnButtonPressed;

        if (_resetRoutine != null)
        {
            StopCoroutine(_resetRoutine);
            _resetRoutine = null;
        }
    }

    private void Start()
    {
        ResolveBasketChallenge();
        SyncCompletionState();
    }

    private void Update()
    {
        if (!_lockedByCompletion && _resetRoutine == null && basketChallenge != null && basketChallenge.IsCompleted)
            ApplyCompletedState();
    }

    private void ResolveBasketChallenge()
    {
        if (basketChallenge != null)
            return;

        basketChallenge = GetComponentInParent<Room2BasketChallenge>();
        if (basketChallenge == null)
            basketChallenge = FindFirstObjectByType<Room2BasketChallenge>();
    }

    private void OnButtonPressed(PuzzleButton button)
    {
        ResolveBasketChallenge();

        if (basketChallenge == null)
        {
            Debug.LogWarning("[BasketShortcutButton] Room2BasketChallenge bulunamadı.");
            RestartResetRoutine();
            return;
        }

        if (basketChallenge.IsCompleted)
        {
            ApplyCompletedState();
            return;
        }

        basketChallenge.OnBasketScored();
        Debug.Log($"[BasketShortcutButton] Gizli butonla basket sayıldı ({basketChallenge.CurrentStage}/{basketChallenge.TotalStages}).");

        if (_puzzleButton != null)
        {
            _puzzleButton.SetOverrideColor(pressFeedbackColor);
            _puzzleButton.SetLocked(true, disableInteractable: false);
        }

        RestartResetRoutine();
    }

    private void RestartResetRoutine()
    {
        if (_resetRoutine != null)
            StopCoroutine(_resetRoutine);

        _resetRoutine = StartCoroutine(ResetButtonRoutine());
    }

    private IEnumerator ResetButtonRoutine()
    {
        if (resetDelay > 0f)
            yield return new WaitForSeconds(resetDelay);

        _resetRoutine = null;

        if (basketChallenge != null && basketChallenge.IsCompleted)
        {
            ApplyCompletedState();
            yield break;
        }

        if (_puzzleButton != null)
        {
            _puzzleButton.SetPressedState(false);
            _puzzleButton.ResetOriginalColor();
            _puzzleButton.SetLocked(false, disableInteractable: false);
        }
    }

    private void SyncCompletionState()
    {
        if (basketChallenge != null && basketChallenge.IsCompleted)
            ApplyCompletedState();
    }

    private void ApplyCompletedState()
    {
        if (_lockedByCompletion)
            return;

        _lockedByCompletion = true;

        if (_resetRoutine != null)
        {
            StopCoroutine(_resetRoutine);
            _resetRoutine = null;
        }

        if (_puzzleButton != null)
        {
            _puzzleButton.SetPressedState(false);
            _puzzleButton.SetOverrideColor(completedColor);
            _puzzleButton.SetLocked(true, disableInteractable: true);
        }
    }
}
