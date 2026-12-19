using TMPro;
using UnityEngine;

/// <summary>
/// Odalara asılabilen World Space dijital bilgi/yönerge tabelası.
/// Başlık ve açıklama metinlerini Inspector'dan anlık düzenlemeyi sağlar.
/// </summary>
[ExecuteAlways]
public class VRInfoBoard : MonoBehaviour
{
    [Header("Tabela Metinleri")]
    [SerializeField] private string boardTitle = "GÖREV";
    [TextArea(2, 5)]
    [SerializeField] private string boardMessage = "Odadaki ipuçlarını incele ve çıkış kapısını aç.";

    [Header("Referanslar")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text messageText;

    private void OnEnable()
    {
        ApplyTexts();
    }

    private void OnValidate()
    {
        ApplyTexts();
    }

    public void SetContent(string title, string message)
    {
        boardTitle = title;
        boardMessage = message;
        ApplyTexts();
    }

    private void ApplyTexts()
    {
        if (titleText != null)
            titleText.text = boardTitle;
        if (messageText != null)
            messageText.text = boardMessage;
    }
}
