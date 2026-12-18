using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class KeypadController : MonoBehaviour
{
    [Header("PIN Ayarları")]
    [SerializeField] private string correctPin = "1234";
    [SerializeField] private int maxDigits = 4;
    [SerializeField] private bool maskInput = false;
    [SerializeField] private bool lockOnSuccess = true;

    [Header("LCD Referansı ve Renkler")]
    [SerializeField] private TMP_Text lcdText;
    [SerializeField] private Color normalColor = new Color(0.22f, 1f, 0.08f);
    [SerializeField] private Color errorColor = new Color(1f, 0.2f, 0.2f);
    [SerializeField] private Color successColor = new Color(0.2f, 1f, 0.6f);

    [Header("Olaylar (Kapı / Ses / Işık)")]
    public UnityEvent onKeyPressed;
    public UnityEvent onPinCorrect;
    public UnityEvent onPinWrong;

    [Header("Sesler (Opsiyonel)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip keyPressClip;
    [SerializeField] private AudioClip pinCorrectClip;
    [SerializeField] private AudioClip pinWrongClip;
    [Range(0f, 1f)]
    [SerializeField] private float keyPressVolume = 0.75f;
    [Range(0f, 1f)]
    [SerializeField] private float resultVolume = 0.9f;

    private string _currentInput = "";
    private bool _isSolved;
    private Coroutine _feedbackRoutine;

    private void Awake()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.85f;
            audioSource.minDistance = 1.5f;
            audioSource.maxDistance = 14f;
        }
    }

    private void Start()
    {
        ResetDisplay();
    }

    public void PressKey(string key)
    {
        if (_isSolved && lockOnSuccess) return;

        if (_feedbackRoutine != null)
        {
            StopCoroutine(_feedbackRoutine);
            _feedbackRoutine = null;
            ResetDisplay();
        }

        onKeyPressed?.Invoke();

        if (key == "C")
        {
            PlayClip(keyPressClip, keyPressVolume, pitch: 0.85f);
            _currentInput = "";
            ResetDisplay();
            return;
        }

        if (key == "OK")
        {
            CheckPin();
            return;
        }

        if (_currentInput.Length < maxDigits)
        {
            PlayClip(keyPressClip, keyPressVolume, pitch: 1.0f);
            _currentInput += key;
            UpdateDisplay();
        }
    }

    private void CheckPin()
    {
        if (_currentInput == correctPin)
        {
            _isSolved = true;
            SetLcd("OPEN", successColor);
            PlayClip(pinCorrectClip, resultVolume, pitch: 1.0f);
            Debug.Log("[KeypadController] PIN doğru!");
            onPinCorrect?.Invoke();
        }
        else
        {
            _currentInput = "";
            SetLcd("ERR", errorColor);
            PlayClip(pinWrongClip, resultVolume, pitch: 1.0f);
            Debug.Log("[KeypadController] Hatalı PIN!");
            onPinWrong?.Invoke();
            _feedbackRoutine = StartCoroutine(ResetAfterDelay(1f));
        }
    }

    private void PlayClip(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || audioSource == null)
            return;

        audioSource.pitch = pitch;
        audioSource.PlayOneShot(clip, volume);
    }

    private void UpdateDisplay()
    {
        string shown = maskInput ? new string('*', _currentInput.Length) : _currentInput;
        SetLcd(shown.PadRight(maxDigits, '-'), normalColor);
    }

    private void ResetDisplay()
    {
        SetLcd(new string('-', maxDigits), normalColor);
    }

    private void SetLcd(string text, Color color)
    {
        if (lcdText == null) return;
        lcdText.text = text;
        lcdText.color = color;
    }

    private IEnumerator ResetAfterDelay(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        ResetDisplay();
        _feedbackRoutine = null;
    }
}