using UnityEngine;
using UnityEngine.Events;

// Attach this to each clickable 3D object (or to a parent of its Collider).
// Set a unique FocusViewPoint child transform as the desired exact inspection shot.
public class P2Interactable : MonoBehaviour
{
    [Header("Identity / Viewing")]
    public string displayName = "Puzzle Object";
    [Tooltip("Camera's WORLD position/rotation when the object is in focus. A child empty Transform works well.")]
    public Transform focusViewPoint;
    [Range(15f, 95f)] public float focusFieldOfView = 48f;
    [Tooltip("Parameter 1/3: Normal transition duration before infection and random variation (seconds).")]
    [Min(0.05f)] public float focusTransitionSeconds = 0.65f;
    [Header("Human-like Camera Transition (3 controls including Focus Transition Seconds)")]
    [Tooltip("Parameter 2/3: Body lean, small shoulder dip and delayed head turn. 0 = simple smooth camera transition.")]
    [Range(0f, 1f)] public float humanMotionAmount = 0.55f;
    [Tooltip("Parameter 3/3: Chance to pause and briefly lose focus at full infection. At low infection the chance is almost zero.")]
    [Range(0f, 1f)] public float hesitationChance = 0.60f;
    [Range(0.005f, 0.3f)] public float focusNearClipPlane = 0.02f;

    [Header("Optional Staged Camera Path (e.g. incubator bed)")]
    [Tooltip("Intermediate camera EYE poses, in entry order. Final pose is Focus View Point. Exit travels them in reverse. Leave empty for the original smooth transition.")]
    public Transform[] entryCameraWaypoints = new Transform[0];
    [Tooltip("Optional: several SAFE approach eye-points around an incubator. The nearest is chosen at entry, then all routes meet at the same bed waypoints/final pose. Only used by incubator.")]
    public Transform[] incubatorApproachCandidates = new Transform[0];

    [Min(0.1f)] public float interactionDistance = 3f;
    [Tooltip("Optional on-screen panel or canvas, activated AFTER the camera reaches the focus pose.")]
    public GameObject focusUI;

    [Header("Unlock Conditions")]
    [Tooltip("Empty means accessible from the start. These flags are earned from puzzle events.")]
    public string[] requiredFlags = new string[0];
    [Tooltip("ON = need every required flag; OFF = any one required flag is enough.")]
    public bool requireAllFlags = true;
    public string lockedMessage = "This device is not available yet.";

    [Header("Puzzle Completion / Next Step")]
    [Tooltip("Flag awarded ONLY when CompleteInteraction() is invoked by the puzzle's success event.")]
    public string flagAwardedOnCompletion = "";
    public bool closeOnCompletion = false;
    public bool allowRepeatCompletion = false;

    [Header("Optional Hooks For Future Special Effects / Mechanics")]
    public UnityEvent onFocusBegin;
    public UnityEvent onFocusReady;
    public UnityEvent onFocusEnd;
    public UnityEvent onPuzzleCompleted;

    private P2InteractionManager manager;
    private P2InteractionExtension[] extensions;
    private bool hasCompleted;
    public bool HasCompleted => hasCompleted;

    private void Awake()
    {
        extensions = GetComponents<P2InteractionExtension>();
        if (focusUI != null) focusUI.SetActive(false);
    }

    public bool IsAvailable(P2InteractionProgress progress)
    {
        if (requiredFlags == null || requiredFlags.Length == 0) return true;
        return progress != null && progress.MeetsRequirements(requiredFlags, requireAllFlags);
    }

    internal void BeginFocus(P2InteractionManager currentManager)
    {
        manager = currentManager;
        onFocusBegin?.Invoke();
        foreach (var ext in extensions)
            if (ext != null && ext.enabled) ext.OnFocusBegin(this);
    }

    internal void FocusReady()
    {
        if (focusUI != null) focusUI.SetActive(true);
        onFocusReady?.Invoke();
        foreach (var ext in extensions)
            if (ext != null && ext.enabled) ext.OnFocusReady(this);
    }

    internal void FocusTick(float dt, float infection01)
    {
        foreach (var ext in extensions)
            if (ext != null && ext.enabled) ext.OnFocusUpdate(this, dt, infection01);
    }

    internal void EndFocus()
    {
        if (focusUI != null) focusUI.SetActive(false);
        onFocusEnd?.Invoke();
        foreach (var ext in extensions)
            if (ext != null && ext.enabled) ext.OnFocusEnd(this);
        manager = null;
    }

    // Call this ONLY on success, e.g. correct access code / wire repair.
    // It unlocks the NEXT object through a flag, not merely by opening/closing the view.
    public void CompleteInteraction()
    {
        if (hasCompleted && !allowRepeatCompletion) return;
        hasCompleted = true;
        if (manager != null && manager.Progress != null &&
            !string.IsNullOrWhiteSpace(flagAwardedOnCompletion))
            manager.Progress.UnlockFlag(flagAwardedOnCompletion);

        onPuzzleCompleted?.Invoke();
        foreach (var ext in extensions)
            if (ext != null && ext.enabled) ext.OnPuzzleCompleted(this);
        if (closeOnCompletion && manager != null) manager.ExitFocus();
    }
}
