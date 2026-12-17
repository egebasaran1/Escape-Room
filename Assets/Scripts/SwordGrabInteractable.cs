using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class SwordGrabInteractable : XRGrabInteractable
{
    [Header("Ters Tutuş")]
    [Tooltip("Bilek ters çevrildiğinde kullanılacak tutuş noktası.")]
    [SerializeField] private Transform reverseAttachTransform;

    private Transform _normalAttach;

    protected override void Awake()
    {
        base.Awake();
        _normalAttach = attachTransform;
    }

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        // Yalnızca ilk el tutarken bilek açısına bak (2. el Secondary Attach kullanır)
        if (interactorsSelecting.Count == 0 && _normalAttach != null && reverseAttachTransform != null)
        {
            Transform handAttach = args.interactorObject.GetAttachTransform(this);
            float normalDot = Vector3.Dot(handAttach.up, _normalAttach.up);
            float reverseDot = Vector3.Dot(handAttach.up, reverseAttachTransform.up);

            attachTransform = reverseDot > normalDot ? reverseAttachTransform : _normalAttach;
        }

        base.OnSelectEntering(args);
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);

        if (interactorsSelecting.Count == 0 && _normalAttach != null)
            attachTransform = _normalAttach;
    }
}