using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// HOUSTON P2: a single chair interaction with three authored eye poses.
// Requires the existing v9 P2Interactable / P2InteractionManager / P2InteractionExtension.
// The shared manager owns E, ESC, entering/exiting and the actual camera transform.
// This extension ONLY animates the focus proxy (P2Interactable.focusViewPoint).
[DisallowMultipleComponent]
[RequireComponent(typeof(P2Interactable))]
public sealed class P2ThreeMonitorChair : P2InteractionExtension
{
    public enum ScreenSlot { Left = 0, Center = 1, Right = 2 }

    [Header("Camera eye poses (WORLD position + rotation)")]
    public Transform leftMonitorView;
    public Transform centerMonitorView;
    public Transform rightMonitorView;
    [Tooltip("Camera target shared with P2Interactable.Focus View Point. An empty Transform; do not put a camera here.")]
    public Transform activeFocusProxy;

    [Header("Chair Enter / Exit Motion (seconds)")]
    [Tooltip("Total camera time when sitting down. Does not include monitor switching.")]
    [Min(0.15f)] public float sitDownSeconds = 4.8f;
    [Tooltip("Total camera time when standing up with ESC.")]
    [Min(0.15f)] public float standUpSeconds = 2.6f;

    [Header("Switching")]
    [Min(0.05f)] public float switchSeconds = 0.65f;
    [Tooltip("If enabled, pressing Right on the rightmost monitor opens the leftmost monitor, and vice versa.")]
    public bool wrapAround = false;
    public ScreenSlot startScreen = ScreenSlot.Center;

    [Header("Temporary UI (until real monitor interfaces are added)")]
    public bool showMouseArrowButtons = true;
    public bool showKeyboardHint = true;

    [Header("Events for the actual monitor content later (optional)")]
    public UnityEvent onLeftScreenSelected;
    public UnityEvent onCenterScreenSelected;
    public UnityEvent onRightScreenSelected;

    private P2Interactable owner;
    private bool focusStarted;
    private bool focusReady;
    private ScreenSlot selected;
    private bool switching;
    private float switchElapsed;
    private Vector3 switchFromPosition;
    private Quaternion switchFromRotation;
    private Transform switchDestination;

    public ScreenSlot CurrentScreen => selected;
    public bool IsSeated => focusStarted && focusReady;
    public bool IsSwitching => switching;

    private void Awake()
    {
        owner = GetComponent<P2Interactable>();
        if (activeFocusProxy == null && owner != null)
            activeFocusProxy = owner.focusViewPoint;
        if (owner != null && activeFocusProxy != null && owner.focusViewPoint != activeFocusProxy)
        {
            Debug.LogWarning("P2ThreeMonitorChair: Focus View Point must point to ActiveFocusProxy; correcting at runtime.", this);
            owner.focusViewPoint = activeFocusProxy;
        }
        selected = startScreen;
        SnapProxyTo(selected);
    }

    private void OnValidate()
    {
        switchSeconds = Mathf.Max(0.05f, switchSeconds);
        sitDownSeconds = Mathf.Max(0.15f, sitDownSeconds);
        standUpSeconds = Mathf.Max(0.15f, standUpSeconds);
    }

    public override void OnFocusBegin(P2Interactable interactable)
    {
        focusStarted = true;
        focusReady = false;
        switching = false;
        selected = startScreen;
        // This runs AFTER P2InteractionManager captures the entry path.
        // OnFocusEnd already resets the proxy, so the captured entry target is correct.
        SnapProxyTo(selected);
    }

    public override void OnFocusReady(P2Interactable interactable)
    {
        focusReady = true;
        NotifyScreenSelected();
    }

    public override void OnFocusEnd(P2Interactable interactable)
    {
        // The manager has captured the camera's current WORLD pose before returning.
        // The active proxy is not used for the exit endpoint, so it may safely reset here.
        focusReady = false;
        focusStarted = false;
        switching = false;
        selected = startScreen;
        SnapProxyTo(selected);
    }

    private void OnDisable()
    {
        focusReady = false;
        focusStarted = false;
        switching = false;
        selected = startScreen;
        SnapProxyTo(selected);
    }

    private void Update()
    {
        if (!focusStarted || !focusReady) return;

        if (switching)
        {
            switchElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(switchElapsed / Mathf.Max(0.05f, switchSeconds));
            float eased = t * t * (3f - 2f * t);
            if (activeFocusProxy != null && switchDestination != null)
            {
                activeFocusProxy.position = Vector3.Lerp(switchFromPosition, switchDestination.position, eased);
                activeFocusProxy.rotation = Quaternion.Slerp(switchFromRotation, switchDestination.rotation, eased);
            }
            if (t >= 1f)
            {
                switching = false;
                SnapProxyTo(selected);
                NotifyScreenSelected();
            }
        }

        // Keyboard input uses the new Input System, just like P2FirstPersonController.
        // The manager handles ESC; do not handle ESC again here.
        if (switching || Keyboard.current == null) return;
        if (Keyboard.current.leftArrowKey.wasPressedThisFrame) PreviousScreen();
        else if (Keyboard.current.rightArrowKey.wasPressedThisFrame) NextScreen();
    }

    public void PreviousScreen()
    {
        if (!IsSeated || switching) return;
        int next = (int)selected - 1;
        if (next < 0) next = wrapAround ? 2 : 0;
        GoToScreen((ScreenSlot)next);
    }

    public void NextScreen()
    {
        if (!IsSeated || switching) return;
        int next = (int)selected + 1;
        if (next > 2) next = wrapAround ? 0 : 2;
        GoToScreen((ScreenSlot)next);
    }

    public void GoToLeft() { GoToScreen(ScreenSlot.Left); }
    public void GoToCenter() { GoToScreen(ScreenSlot.Center); }
    public void GoToRight() { GoToScreen(ScreenSlot.Right); }

    public void GoToScreen(ScreenSlot target)
    {
        if (!IsSeated || switching || target == selected) return;
        Transform targetView = GetView(target);
        if (activeFocusProxy == null || targetView == null)
        {
            Debug.LogWarning("P2ThreeMonitorChair: Missing target View or ActiveFocusProxy for " + target, this);
            return;
        }

        selected = target;
        switchFromPosition = activeFocusProxy.position;
        switchFromRotation = activeFocusProxy.rotation;
        switchDestination = targetView;
        switchElapsed = 0f;
        switching = true;
    }

    private Transform GetView(ScreenSlot slot)
    {
        switch (slot)
        {
            case ScreenSlot.Left: return leftMonitorView;
            case ScreenSlot.Right: return rightMonitorView;
            default: return centerMonitorView;
        }
    }

    private void SnapProxyTo(ScreenSlot slot)
    {
        Transform target = GetView(slot);
        if (activeFocusProxy == null || target == null) return;
        activeFocusProxy.SetPositionAndRotation(target.position, target.rotation);
    }

    private void NotifyScreenSelected()
    {
        switch (selected)
        {
            case ScreenSlot.Left: onLeftScreenSelected?.Invoke(); break;
            case ScreenSlot.Right: onRightScreenSelected?.Invoke(); break;
            default: onCenterScreenSelected?.Invoke(); break;
        }
    }

    // Prototype controls only. Replace with your UI Canvas later and wire Buttons
    // to PreviousScreen() / NextScreen(); no new camera logic is needed.
    private void OnGUI()
    {
        if (!focusReady || !focusStarted) return;
        float scale = Mathf.Clamp(Screen.height / 800f, 0.82f, 1.25f);
        float w = 76f * scale;
        float h = 56f * scale;
        float side = 20f * scale;
        float y = Screen.height * 0.72f;

        GUIStyle heading = new GUIStyle(GUI.skin.label);
        heading.fontSize = Mathf.RoundToInt(17f * scale);
        heading.alignment = TextAnchor.MiddleCenter;
        heading.normal.textColor = new Color(0.83f, 0.92f, 0.93f, 1f);
        GUIStyle small = new GUIStyle(GUI.skin.label);
        small.fontSize = Mathf.RoundToInt(12f * scale);
        small.alignment = TextAnchor.MiddleCenter;
        small.normal.textColor = new Color(0.70f, 0.83f, 0.84f, 0.95f);
        string name = selected == ScreenSlot.Left ? "LEFT  |  TERMINAL" :
            selected == ScreenSlot.Right ? "RIGHT  |  P2 VITALS" :
            "CENTER  |  NAVIGATION";
        GUI.Label(new Rect(Screen.width * 0.5f - 220f, y - 44f, 440f, 32f), name, heading);

        if (showMouseArrowButtons)
        {
            bool canLeft = !switching && (wrapAround || selected != ScreenSlot.Left);
            bool canRight = !switching && (wrapAround || selected != ScreenSlot.Right);
            bool old = GUI.enabled;
            GUI.enabled = canLeft;
            if (GUI.Button(new Rect(side, y, w, h), "<")) PreviousScreen();
            GUI.enabled = canRight;
            if (GUI.Button(new Rect(Screen.width - side - w, y, w, h), ">")) NextScreen();
            GUI.enabled = old;
        }
        if (showKeyboardHint)
            GUI.Label(new Rect(Screen.width * 0.5f - 240f, y + h + 12f, 480f, 25f),
                "LEFT / RIGHT : SWITCH      ESC : STAND UP", small);
    }

    private void OnDrawGizmosSelected()
    {
        DrawPose(leftMonitorView, new Color(0.45f, 0.90f, 1f), "L");
        DrawPose(centerMonitorView, new Color(0.45f, 1f, 0.70f), "C");
        DrawPose(rightMonitorView, new Color(1f, 0.72f, 0.45f), "R");
        if (leftMonitorView != null && centerMonitorView != null && rightMonitorView != null)
        {
            Gizmos.color = new Color(.7f, .7f, .9f, .55f);
            Gizmos.DrawLine(leftMonitorView.position, centerMonitorView.position);
            Gizmos.DrawLine(centerMonitorView.position, rightMonitorView.position);
        }
    }

    private static void DrawPose(Transform t, Color c, string _)
    {
        if (t == null) return;
        Gizmos.color = c;
        Gizmos.DrawWireSphere(t.position, .055f);
        Gizmos.DrawRay(t.position, t.forward * .26f);
    }
}
