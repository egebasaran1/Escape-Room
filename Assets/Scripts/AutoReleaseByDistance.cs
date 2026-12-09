using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRBaseInteractable))]
public class AutoReleaseByDistance : MonoBehaviour
{
    [SerializeField] private float maxDistance = 1.2f;
    [SerializeField] private bool measureFromHead = true;

    private XRBaseInteractable _interactable;

    private void Awake()
    {
        _interactable = GetComponent<XRBaseInteractable>();
    }

    private void Update()
    {
        if (!_interactable.isSelected || _interactable.interactionManager == null)
            return;

        Vector3 referencePos = measureFromHead && Camera.main != null
            ? Camera.main.transform.position
            : _interactable.firstInteractorSelecting.GetAttachTransform(_interactable).position;

        if (Vector3.Distance(transform.position, referencePos) > maxDistance)
        {
            _interactable.interactionManager.CancelInteractableSelection((IXRSelectInteractable)_interactable);
        }
    }
}