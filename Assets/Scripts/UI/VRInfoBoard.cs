using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Odalara asılan World Space dijital laboratuvar bilgi/yönerge panosu.
/// - TR ve EN metinleri canlı olarak VRGameSettings dil ayarıyla senkronize olur.
/// - Edit Mode'da Inspector'dan anlık önizleme yapar.
/// </summary>
[ExecuteAlways]
public class VRInfoBoard : MonoBehaviour
{
    [Header("Türkçe Metinler")]
    [SerializeField] private string badgeTr = "ODA 01";
    [SerializeField] private string titleTr = "GÖREV";
    [TextArea(2, 5)]
    [SerializeField] private string messageTr = "Odadaki ipuçlarını incele ve çıkış kapısını aç.";

    [Header("İngilizce Metinler")]
    [SerializeField] private string badgeEn = "CHAMBER 01";
    [SerializeField] private string titleEn = "OBJECTIVE";
    [TextArea(2, 5)]
    [SerializeField] private string messageEn = "Inspect the clues in the room and unlock the exit door.";

    [Header("Vurgu Rengi")]
    [SerializeField] private Color accentColor = new Color(0.18f, 0.80f, 0.95f, 1f);

    [Header("Referanslar")]
    [SerializeField] private TMP_Text badgeText;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Image borderImage;
    [SerializeField] private Image topAccentImage;
    [SerializeField] private Image badgeBgImage;

    private void OnEnable()
    {
        if (Application.isPlaying)
            VRGameSettings.OnSettingsChanged += ApplyContent;

        ApplyContent();
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
            VRGameSettings.OnSettingsChanged -= ApplyContent;
    }

    private void OnValidate()
    {
        ApplyContent();
    }

    public void SetContent(string trBadge, string trTitle, string trMessage,
        string enBadge, string enTitle, string enMessage, Color accent)
    {
        badgeTr = trBadge;
        titleTr = trTitle;
        messageTr = trMessage;
        badgeEn = enBadge;
        titleEn = enTitle;
        messageEn = enMessage;
        accentColor = accent;
        ApplyContent();
    }

    public void ApplyContent()
    {
        bool en = Application.isPlaying && VRGameSettings.IsEnglish;

        if (badgeText != null)
            badgeText.text = en ? badgeEn : badgeTr;
        if (titleText != null)
            titleText.text = en ? titleEn : titleTr;
        if (messageText != null)
            messageText.text = en ? messageEn : messageTr;

        if (borderImage != null)
            borderImage.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.78f);
        if (topAccentImage != null)
            topAccentImage.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.95f);
        if (badgeBgImage != null)
            badgeBgImage.color = new Color(accentColor.r * 0.55f, accentColor.g * 0.55f, accentColor.b * 0.55f, 0.92f);
    }
}
