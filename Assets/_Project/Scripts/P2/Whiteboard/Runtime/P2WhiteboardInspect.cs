using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// Uses the EXISTING P2Interactable + P2InteractionManager (v9).
// Enter with E via the existing manager; move its focusViewPoint smoothly
// between the whole-board eye pose and individual note eye poses.
// No new player controller, no second camera, no replacement of other scripts.
[DisallowMultipleComponent]
[RequireComponent(typeof(P2Interactable))]
public sealed class P2WhiteboardInspect : P2InteractionExtension
{
    [Header("WHITEBOARD OBJECTS")]
    [Tooltip("The actual whole whiteboard scene object. Does not move during inspection.")]
    public Transform boardRoot;
    [Tooltip("Child object holding board and clue focus points.")]
    public Transform whiteboardRig;
    [Tooltip("The CAMERA EYE pose for viewing the whole board.")]
    public Transform boardViewPoint;
    [Tooltip("The DYNAMIC eye pose: must be assigned to P2Interactable.Focus View Point.")]
    public Transform activeFocusPoint;
    [Tooltip("The player's actual P2 camera; not a newly created Camera.")]
    public Camera viewingCamera;

    [Header("CLUE ZOOM")]
    [Min(0.08f)] public float zoomSeconds = 0.75f;
    [Min(0.5f)] public float maxClueClickDistance = 8f;
    [Tooltip("Usually Everything. Only actual objects with P2WhiteboardClue will respond.")]
    public LayerMask clueClickLayers = ~0;

    [Header("OPTIONAL SCREEN UI")]
    public Button backButton;
    public TMP_Text statusText;

    private P2Interactable owner;
    private Coroutine movement;
    private bool focused;
    private bool ready;
    private P2WhiteboardClue currentClue;

    private void Awake()
    {
        owner = GetComponent<P2Interactable>();
        if (viewingCamera == null)
        {
            P2InteractionManager manager = FindFirstObjectByType<P2InteractionManager>();
            if (manager != null) viewingCamera = manager.GetComponentInChildren<Camera>();
        }
        if (viewingCamera == null) viewingCamera = Camera.main;
        if (owner != null && activeFocusPoint != null && owner.focusViewPoint != activeFocusPoint)
            Debug.LogWarning("[P2Whiteboard] P2Interactable.Focus View Point must reference BoardActiveFocusPoint.", this);
        if (backButton != null) backButton.onClick.AddListener(ReturnToBoard);
        SnapToBoard();
    }

    public override void OnFocusBegin(P2Interactable target)
    {
        focused = true;
        ready = false;
        currentClue = null;
        StopMotion();
        SnapToBoard();
        RefreshStatus();
    }

    public override void OnFocusReady(P2Interactable target)
    {
        ready = true;
        RefreshStatus();
    }

    public override void OnFocusEnd(P2Interactable target)
    {
        focused = false;
        ready = false;
        currentClue = null;
        StopMotion();
        // The manager captures the currently shown camera pose and blends back to FPS.
        // Reset the movable target for the next visit, without changing real clues.
        SnapToBoard();
        RefreshStatus();
    }

    private void Update()
    {
        if (!focused || !ready || movement != null || viewingCamera == null) return;
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        if (mouse.rightButton.wasPressedThisFrame && currentClue != null)
        {
            ReturnToBoard();
            return;
        }
        if (!mouse.leftButton.wasPressedThisFrame) return;

        // Let the normal Canvas BACK button handle its own clicks.
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        Ray ray = viewingCamera.ScreenPointToRay(mouse.position.ReadValue());
        RaycastHit[] hits = Physics.RaycastAll(ray, maxClueClickDistance,
            clueClickLayers, QueryTriggerInteraction.Collide);
        P2WhiteboardClue selected = null;
        float nearest = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            P2WhiteboardClue clue = hit.collider.GetComponentInParent<P2WhiteboardClue>();
            if (clue == null || !clue.isActiveAndEnabled || clue.whiteboard != this ||
                clue.closeupViewPoint == null || hit.distance >= nearest)
                continue;
            selected = clue;
            nearest = hit.distance;
        }
        if (selected != null) ZoomToClue(selected);
    }

    private void ZoomToClue(P2WhiteboardClue clue)
    {
        if (!focused || !ready || activeFocusPoint == null || clue == null || clue.closeupViewPoint == null)
            return;
        currentClue = clue;
        StartMotion(clue.closeupViewPoint);
        RefreshStatus();
    }

    public void ReturnToBoard()
    {
        if (!focused || !ready || boardViewPoint == null) return;
        currentClue = null;
        StartMotion(boardViewPoint);
        RefreshStatus();
    }

    private void StartMotion(Transform destination)
    {
        StopMotion();
        if (activeFocusPoint != null && destination != null)
            movement = StartCoroutine(MoveEye(destination.position, destination.rotation));
    }

    private IEnumerator MoveEye(Vector3 destPosition, Quaternion destRotation)
    {
        Vector3 startPosition = activeFocusPoint.position;
        Quaternion startRotation = activeFocusPoint.rotation;
        float elapsed = 0f;
        float duration = Mathf.Max(0.08f, zoomSeconds);
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            activeFocusPoint.SetPositionAndRotation(
                Vector3.Lerp(startPosition, destPosition, t),
                Quaternion.Slerp(startRotation, destRotation, t));
            yield return null;
        }
        activeFocusPoint.SetPositionAndRotation(destPosition, destRotation);
        movement = null;
    }

    private void StopMotion()
    {
        if (movement != null) StopCoroutine(movement);
        movement = null;
    }

    private void SnapToBoard()
    {
        if (activeFocusPoint != null && boardViewPoint != null)
            activeFocusPoint.SetPositionAndRotation(boardViewPoint.position, boardViewPoint.rotation);
    }

    private void RefreshStatus()
    {
        if (statusText == null) return;
        statusText.text = currentClue != null
            ? currentClue.clueTitle + "   /   RIGHT CLICK OR BACK: WHOLE BOARD   /   ESC: EXIT"
            : "CLICK A CLUE TO INSPECT   /   ESC: EXIT";
        if (backButton != null) backButton.interactable = focused && ready && currentClue != null;
    }

    private void OnDestroy()
    {
        if (backButton != null) backButton.onClick.RemoveListener(ReturnToBoard);
    }
}
