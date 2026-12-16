using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Masadaki butonların doğru sırayla basılmasını kontrol eder.
/// Doğruysa: tüm butonlar unpressed olur, yeşile döner, kilitlenir ve kapı açılır.
/// Yanlışsa: tüm butonlar unpressed olur, kırmızıya döner, 1 sn sonra eski renklerine dönüp tekrar basılabilir olur.
/// </summary>
public class ButtonPuzzleManager : MonoBehaviour
{
    [Header("Butonlar")]
    [Tooltip("Bulmacaya dahil tüm butonlar. Boş bırakırsan bu objenin altındaki (child) tüm PuzzleButton'ları otomatik bulur.")]
    [SerializeField] private PuzzleButton[] buttons;

    [Header("Lambalar (Opsiyonel Geri Bildirim)")]
    [Tooltip("Doğru/yanlışta butonlarla birlikte renk değiştirecek sarkıt lambalar. Boş bırakırsan aynı oda içindeki tüm PendantLamp'ları otomatik bulur.")]
    [SerializeField] private PendantLampController[] lamps;

    [Tooltip("Lamps listesi boşsa aynı oda kökündeki (parent) lambaları otomatik bulur.")]
    [SerializeField] private bool autoFindLampsInRoom = true;

    [Tooltip("Açıksa otomatik bulmada sadece PuzzleLamp / özel renkli lambaları alır; normal PendantLamp ışıklarını değiştirmez.")]
    [SerializeField] private bool onlyPuzzleLamps = true;

    [Header("Şifre Sırası")]
    [Tooltip("Doğru basış sırası (butonların Button Id değerleri). Örn: 0, 2, 1")]
    [SerializeField] private int[] correctSequence = new int[] { 0, 1, 2 };

    [Header("Renk & Zamanlama Ayarları")]
    [SerializeField] private Color solvedColor = new Color(0.15f, 0.85f, 0.25f, 1f);
    [SerializeField] private Color wrongColor = new Color(0.9f, 0.15f, 0.15f, 1f);

    [Tooltip("Son butona bastıktan sonra kontrol edilmeden önce bekleme süresi (son basışın görünmesi için).")]
    [SerializeField] private float evaluationDelay = 0.25f;

    [Tooltip("Yanlış sırada butonların kırmızı kalma süresi (saniye).")]
    [SerializeField] private float wrongColorDuration = 1f;

    [Header("Kapı ve Olaylar")]
    [Tooltip("Puzzle çözülünce yukarı açılacak kapı.")]
    [SerializeField] private SlidingDoorController targetDoor;

    public UnityEvent onPuzzleSolved;
    public UnityEvent onPuzzleFailed;

    [Header("Ses (Opsiyonel)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip solvedClip;
    [SerializeField] private AudioClip wrongClip;

    private readonly List<int> _enteredSequence = new List<int>();
    private Coroutine _evaluationRoutine;
    private bool _isSolved;
    private bool _isEvaluating;

    public bool IsSolved => _isSolved;

    private void Awake()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.25f;
            audioSource.minDistance = 12f;
            audioSource.maxDistance = 40f;
        }

        if (buttons == null || buttons.Length == 0)
            buttons = GetComponentsInChildren<PuzzleButton>(true);

        if (autoFindLampsInRoom && (lamps == null || lamps.Length == 0))
        {
            Transform searchRoot = transform.parent != null ? transform.parent : transform;
            PendantLampController[] foundLamps = searchRoot.GetComponentsInChildren<PendantLampController>(true);

            if (onlyPuzzleLamps)
            {
                var filtered = new List<PendantLampController>();
                foreach (PendantLampController lamp in foundLamps)
                {
                    if (lamp != null && (lamp.UseCustomColor || lamp.name.StartsWith("PuzzleLamp")))
                        filtered.Add(lamp);
                }
                lamps = filtered.ToArray();
            }
            else
            {
                lamps = foundLamps;
            }
        }
    }

    private void OnEnable()
    {
        if (buttons == null)
            return;

        foreach (PuzzleButton button in buttons)
        {
            if (button != null)
                button.Pressed += OnButtonPressed;
        }
    }

    private void OnDisable()
    {
        if (buttons == null)
            return;

        foreach (PuzzleButton button in buttons)
        {
            if (button != null)
                button.Pressed -= OnButtonPressed;
        }
    }

    private void OnButtonPressed(PuzzleButton button)
    {
        if (_isSolved || _isEvaluating)
            return;

        if (correctSequence == null || correctSequence.Length == 0)
        {
            Debug.LogWarning("[ButtonPuzzleManager] Correct Sequence boş! Inspector'dan şifre sırasını girin.");
            return;
        }

        _enteredSequence.Add(button.ButtonId);
        Debug.Log($"[ButtonPuzzleManager] Buton basıldı: {button.ButtonId} ({_enteredSequence.Count}/{correctSequence.Length})");

        if (_enteredSequence.Count >= correctSequence.Length)
        {
            if (_evaluationRoutine != null)
                StopCoroutine(_evaluationRoutine);

            _evaluationRoutine = StartCoroutine(EvaluateSequenceRoutine());
        }
    }

    private IEnumerator EvaluateSequenceRoutine()
    {
        _isEvaluating = true;
        SetAllButtonsLocked(true, disableInteractable: false);

        if (evaluationDelay > 0f)
            yield return new WaitForSeconds(evaluationDelay);

        if (IsSequenceCorrect())
        {
            HandleSolved();
        }
        else
        {
            yield return HandleWrongRoutine();
        }

        _evaluationRoutine = null;
        _isEvaluating = false;
    }

    private bool IsSequenceCorrect()
    {
        if (_enteredSequence.Count != correctSequence.Length)
            return false;

        for (int i = 0; i < correctSequence.Length; i++)
        {
            if (_enteredSequence[i] != correctSequence[i])
                return false;
        }

        return true;
    }

    private void HandleSolved()
    {
        _isSolved = true;
        Debug.Log("[ButtonPuzzleManager] Doğru sıra! Puzzle çözüldü, kapı açılıyor.");

        foreach (PuzzleButton button in buttons)
        {
            if (button == null)
                continue;

            button.SetPressedState(false);
            button.SetOverrideColor(solvedColor);
            button.SetLocked(true, disableInteractable: true);
        }

        SetAllLampsColor(solvedColor);

        PlaySound(solvedClip);

        if (targetDoor != null)
            targetDoor.OpenDoor();

        onPuzzleSolved?.Invoke();
    }

    private IEnumerator HandleWrongRoutine()
    {
        Debug.Log("[ButtonPuzzleManager] Yanlış sıra! Butonlar sıfırlanıyor.");

        foreach (PuzzleButton button in buttons)
        {
            if (button == null)
                continue;

            button.SetPressedState(false);
            button.SetOverrideColor(wrongColor);
            button.SetLocked(true, disableInteractable: false);
        }

        SetAllLampsColor(wrongColor);

        PlaySound(wrongClip);
        onPuzzleFailed?.Invoke();

        if (wrongColorDuration > 0f)
            yield return new WaitForSeconds(wrongColorDuration);

        foreach (PuzzleButton button in buttons)
        {
            if (button == null)
                continue;

            button.ResetOriginalColor();
            button.SetLocked(false, disableInteractable: false);
        }

        ResetAllLampsColor();

        _enteredSequence.Clear();
    }

    private void SetAllLampsColor(Color color)
    {
        if (lamps == null)
            return;

        foreach (PendantLampController lamp in lamps)
        {
            if (lamp != null)
                lamp.SetOverrideColor(color);
        }
    }

    private void ResetAllLampsColor()
    {
        if (lamps == null)
            return;

        foreach (PendantLampController lamp in lamps)
        {
            if (lamp != null)
                lamp.ResetOriginalColor();
        }
    }

    private void SetAllButtonsLocked(bool locked, bool disableInteractable)
    {
        foreach (PuzzleButton button in buttons)
        {
            if (button != null)
                button.SetLocked(locked, disableInteractable);
        }
    }

    /// <summary>
    /// Test sırasında bulmacayı başlangıç haline döndürür.
    /// </summary>
    [ContextMenu("Test: Bulmacayı Sıfırla")]
    public void ResetPuzzle()
    {
        if (_evaluationRoutine != null)
        {
            StopCoroutine(_evaluationRoutine);
            _evaluationRoutine = null;
        }

        _isSolved = false;
        _isEvaluating = false;
        _enteredSequence.Clear();

        foreach (PuzzleButton button in buttons)
        {
            if (button == null)
                continue;

            button.SetPressedState(false);
            button.ResetOriginalColor();
            button.SetLocked(false, disableInteractable: false);
        }

        ResetAllLampsColor();
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null)
            return;

        if (audioSource != null)
            audioSource.PlayOneShot(clip);
        else
            AudioSource.PlayClipAtPoint(clip, transform.position);
    }
}
