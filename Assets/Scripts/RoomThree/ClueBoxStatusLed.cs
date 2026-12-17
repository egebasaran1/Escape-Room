using UnityEngine;

/// <summary>
/// Switches the ClueBox status LED material from red (ready/locked) to green (dispensed).
/// Intended to be bound to ClueLeverBox.onPaperDispensed without modifying ClueLeverBox logic.
/// </summary>
public class ClueBoxStatusLed : MonoBehaviour
{
    [SerializeField] private Renderer ledRenderer;
    [SerializeField] private Material redMaterial;
    [SerializeField] private Material greenMaterial;

    private void Awake()
    {
        SetReadyRed();
    }

    public void SetReadyRed()
    {
        if (ledRenderer != null && redMaterial != null)
            ledRenderer.sharedMaterial = redMaterial;
    }

    public void SetDispensedGreen()
    {
        if (ledRenderer != null && greenMaterial != null)
            ledRenderer.sharedMaterial = greenMaterial;
    }
}
