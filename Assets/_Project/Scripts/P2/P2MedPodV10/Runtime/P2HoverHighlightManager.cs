using UnityEngine;

// Optional general-purpose outline detector, on P2_Player. Shares the same
// center-hit and unlock conditions as the existing interaction system.
[DefaultExecutionOrder(150)]
[DisallowMultipleComponent]
public sealed class P2HoverHighlightManager : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private P2FirstPersonController playerController;
    [SerializeField] private P2InteractionProgress progress;
    public LayerMask raycastLayers = ~0;
    [Min(0.1f)] public float maxRaycastDistance = 5f;
    [Range(0f, 0.3f)] public float targetLostDelay = 0.1f;

    private P2OutlineTarget active;
    private float lastFoundTime;

    private void Awake()
    {
        if (playerController == null) playerController = GetComponent<P2FirstPersonController>();
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (progress == null) progress = GetComponent<P2InteractionProgress>();
    }

    private void Update()
    {
        P2OutlineTarget detected = null;
        if (playerCamera != null && playerController != null &&
            !playerController.IsInteracting && Cursor.lockState == CursorLockMode.Locked)
        {
            RaycastHit hit;
            if (Physics.Raycast(playerCamera.transform.position, playerCamera.transform.forward,
                    out hit, maxRaycastDistance, raycastLayers, QueryTriggerInteraction.Ignore))
            {
                detected = hit.collider.GetComponentInParent<P2OutlineTarget>();
                P2Interactable interactable = hit.collider.GetComponentInParent<P2Interactable>();
                P2MedPodController medPod = hit.collider.GetComponentInParent<P2MedPodController>();
                if (detected != null && interactable != null &&
                    (hit.distance > interactable.interactionDistance || !interactable.IsAvailable(progress)))
                    detected = null;
                else if (detected != null && medPod != null &&
                    (hit.collider != medPod.ScreenCollider || !medPod.CanInteract ||
                     hit.distance > medPod.interactionDistance))
                    detected = null;
                else if (detected != null && interactable == null && medPod == null)
                    detected = null;
            }
        }

        if (detected != null)
        {
            lastFoundTime = Time.time;
            if (active != detected)
            {
                if (active != null) active.SetHighlighted(false);
                active = detected;
                active.SetHighlighted(true);
            }
        }
        else if (active != null &&
            (playerController == null || playerController.IsInteracting ||
             Cursor.lockState != CursorLockMode.Locked || Time.time - lastFoundTime >= targetLostDelay))
        {
            active.SetHighlighted(false);
            active = null;
        }
    }

    private void OnDisable()
    {
        if (active != null) active.SetHighlighted(false);
        active = null;
    }
}
