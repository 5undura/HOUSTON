using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

// All objects reuse one manager, one player camera, and per-object focus transforms.
// LateUpdate executes AFTER P2CameraEffects (default order) so focus camera wins.
[DefaultExecutionOrder(500)]
public class P2InteractionManager : MonoBehaviour
{
    [Header("Player References")]
    [SerializeField] private P2FirstPersonController playerController;
    [SerializeField] private P2CameraEffects cameraEffects;
    [SerializeField] private P2InteractionProgress progress;
    [SerializeField] private Camera playerCamera;

    [Header("Targeting (crosshair/center of screen)")]
    [Min(0.1f)] public float maxRaycastDistance = 5f;
    public LayerMask interactiveLayers = ~0;
    public bool allowMouseClick = true;
    public bool allowEKey = true;
    public bool showDebugHint = true;

    [Header("Focus View")]
    [Range(0f, 1f)] public float focusSwayMultiplier = 0.6667f;

    private enum ViewState { Free, Entering, Focused, Exiting }
    private ViewState viewState;
    private P2Interactable activeObject;
    private P2IncubatorTreatment activeIncubator;
    private Transform chosenIncubatorApproach;
    private float relativeLookYaw, relativeLookPitch;
    private float displayLookYaw, displayLookPitch;
    private bool extraMotionEventSent;
    private Transform cameraTransform;
    private Transform cameraParent;
    private Vector3 originalCameraLocalPosition;
    private Quaternion originalCameraLocalRotation;
    private float originalCameraNearClip;
    private float originalCameraFov;
    private bool wasLockedLastFrame;
    private float transitionTimer;
    private float transitionDuration;
    private Vector3 fromWorldPosition;
    private Quaternion fromWorldRotation;
    private float fromFov;
    private float fromNearClip;
    private P2Interactable nearbyObject;

    // A short handcrafted motion profile is rolled once per transition.
    // These are not frame-to-frame random jitters.
    private float transitionInfection;
    private float transitionHumanMotion;
    private float transitionLeanSide;
    private bool pauseDuringEntry;
    private float pauseStartSeconds;
    private float pauseSeconds;
    private Quaternion startWorldRotation;
    private bool isEnteringTransition;

    // Optional per-device staged eye path. Normal puzzle devices still use the original blend.
    private Vector3[] transitionPositions;
    private Quaternion[] transitionRotations;

    public P2InteractionProgress Progress => progress;
    public P2Interactable CurrentObject => activeObject;
    public bool IsInFocusMode => viewState != ViewState.Free;

    private void Awake()
    {
        if (playerController == null) playerController = GetComponent<P2FirstPersonController>();
        if (cameraEffects == null) cameraEffects = GetComponent<P2CameraEffects>();
        if (progress == null) progress = GetComponent<P2InteractionProgress>();
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();

        if (playerController == null || playerCamera == null)
        {
            Debug.LogError("P2InteractionManager: Assign Player Controller and Player Camera.", this);
            enabled = false;
            return;
        }
        cameraTransform = playerCamera.transform;
        cameraParent = cameraTransform.parent;
        originalCameraLocalPosition = cameraTransform.localPosition;
        originalCameraLocalRotation = cameraTransform.localRotation;
        originalCameraNearClip = playerCamera.nearClipPlane;
        originalCameraFov = playerCamera.fieldOfView;
    }

    public void AbortForCollapse()
    {
        if (viewState == ViewState.Free) return;
        // Same cleanup as normal exit, but do not start a competing return motion.
        if (activeObject != null && viewState != ViewState.Exiting)
            activeObject.EndFocus();
        FinishExit();
        nearbyObject = null;
    }

    private void Update()
    {
        if (playerController.CollapseActive)
        {
            nearbyObject = null;
            wasLockedLastFrame = false;
            return;
        }
        bool lockedNow = Cursor.lockState == CursorLockMode.Locked;
        if (viewState != ViewState.Free)
        {
            if (activeIncubator != null) UpdateIncubatorLook();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                ExitFocus();
            wasLockedLastFrame = false;
            return;
        }

        // Never take over other UIs that have already locked player control.
        if (playerController.IsInteracting)
        {
            wasLockedLastFrame = false;
            return;
        }

        nearbyObject = null;
        RaycastHit hit;
        if (lockedNow && FindTarget(out nearbyObject, out hit))
        {
            bool click = allowMouseClick && Mouse.current != null &&
                         Mouse.current.leftButton.wasPressedThisFrame;
            bool eKey = allowEKey && Keyboard.current != null &&
                        Keyboard.current.eKey.wasPressedThisFrame;

            // First click after an unlocked cursor only captures the mouse;
            // it must not also enter an interaction inadvertently.
            if (wasLockedLastFrame && (click || eKey))
                TryEnter(nearbyObject);
        }
        wasLockedLastFrame = lockedNow;
    }

    private bool FindTarget(out P2Interactable result, out RaycastHit hit)
    {
        result = null;
        Vector3 origin = cameraTransform.position;
        Ray ray = new Ray(origin, cameraTransform.forward);
        if (!Physics.Raycast(ray, out hit, maxRaycastDistance,
                interactiveLayers, QueryTriggerInteraction.Ignore))
            return false;

        result = hit.collider.GetComponentInParent<P2Interactable>();
        if (result == null || hit.distance > result.interactionDistance)
        {
            result = null;
            return false;
        }
        return true;
    }

    private void TryEnter(P2Interactable target)
    {
        if (target == null || target.focusViewPoint == null)
        {
            Debug.LogWarning("P2 interaction: Assign a Focus View Point to the object.", target);
            return;
        }
        if (!target.IsAvailable(progress))
        {
            Debug.Log(target.lockedMessage, target);
            return;
        }

        activeObject = target;
        activeIncubator = target.GetComponent<P2IncubatorTreatment>();
        chosenIncubatorApproach = null;
        relativeLookYaw = relativeLookPitch = 0f;
        displayLookYaw = displayLookPitch = 0f;
        // The optional approach array also supports the three-monitor chair.
        // A single nearest approach is chosen BEFORE the staged eye path is captured.
        ChooseIncubatorApproach(target);
        if (activeIncubator != null)
        {
            float inf = cameraEffects != null ? cameraEffects.NormalizedInfection : 0f;
            activeIncubator.PrepareSession(inf);
        }
        viewState = ViewState.Entering;
        CaptureHumanTransition(target, true);
        CaptureStagedPath(target, true);
        playerController.SetInteractionMode(true);
        // Unlike ordinary screen puzzles, the treatment pod uses locked cursor
        // so the player can freely look (at 40% sensitivity) while entering/lying/exiting.
        if (activeIncubator != null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        if (cameraEffects != null) cameraEffects.SuppressTransientEpisodes();
        wasLockedLastFrame = false;
        target.BeginFocus(this);
    }

    private void CaptureHumanTransition(P2Interactable target, bool entering)
    {
        transitionTimer = 0f;
        fromWorldPosition = cameraTransform.position;
        fromWorldRotation = cameraTransform.rotation;
        startWorldRotation = fromWorldRotation;
        fromFov = playerCamera.fieldOfView;
        fromNearClip = playerCamera.nearClipPlane;
        isEnteringTransition = entering;

        float inf = cameraEffects != null ? cameraEffects.NormalizedInfection : 0f;
        // Nonlinear effect: little variation at low infection, much more near 100%.
        float stress = inf * inf;
        transitionInfection = inf;
        transitionHumanMotion = target != null ?
            Mathf.Clamp01(target.humanMotionAmount) * Random.Range(0.85f, 1.15f) : 0.35f;
        transitionLeanSide = Random.value < 0.5f ? -1f : 1f;

        float baseSeconds = target != null ? target.focusTransitionSeconds : 0.65f;
        transitionDuration = Mathf.Max(0.15f, baseSeconds)
            * Random.Range(0.94f, 1.10f)
            + (entering ? 0.65f : 0.18f) * stress;
        // Heavily infected characters need a noticeably longer, heavier entry.
        if (entering && inf >= 0.75f)
            transitionDuration = Mathf.Max(1.30f, transitionDuration);

        float chance = entering && target != null
            ? Mathf.Lerp(0.01f, Mathf.Clamp01(target.hesitationChance),
                Mathf.Pow(inf, 1.65f))
            : 0f;
        pauseDuringEntry = entering && Random.value < chance;
        pauseSeconds = pauseDuringEntry ? Random.Range(0.18f, 0.40f)
                * Mathf.Lerp(0.65f, 1.35f, inf) : 0f;
        transitionDuration += pauseSeconds;
        pauseStartSeconds = (transitionDuration - pauseSeconds) * 0.43f;
        extraMotionEventSent = false;

        // Incubator timings are explicit: entry/exit physical motion is NOT
        // counted in its 5..9s device-preparation or 8s treatment timer.
        if (activeIncubator != null)
        {
            transitionDuration = entering ? activeIncubator.enterCameraSeconds
                                          : activeIncubator.exitCameraSeconds;
            pauseDuringEntry = entering && activeIncubator.HasExtraEntryReaction;
            pauseSeconds = pauseDuringEntry ? activeIncubator.ExtraEntryReactionSeconds : 0f;
            pauseStartSeconds = transitionDuration * 0.46f;
            transitionDuration += pauseSeconds;
            transitionDuration = Mathf.Max(0.25f, transitionDuration);
        }
        else if (target != null)
        {
            P2ThreeMonitorChair chair = target.GetComponent<P2ThreeMonitorChair>();
            if (chair != null)
            {
                // Exact Inspector timings, not the generic randomized focus duration.
                transitionDuration = Mathf.Max(0.15f,
                    entering ? chair.sitDownSeconds : chair.standUpSeconds);
                pauseDuringEntry = false;
                pauseSeconds = 0f;
            }
        }
    }

    private void ChooseIncubatorApproach(P2Interactable target)
    {
        if (target.incubatorApproachCandidates == null) return;
        float smallest = float.PositiveInfinity;
        // All possible entry points converge to the exact SAME sitting/reclined camera poses.
        foreach (Transform candidate in target.incubatorApproachCandidates)
        {
            if (candidate == null) continue;
            float distance = (candidate.position - cameraTransform.position).sqrMagnitude;
            if (distance < smallest)
            {
                smallest = distance;
                chosenIncubatorApproach = candidate;
            }
        }
    }

    private void UpdateIncubatorLook()
    {
        if (Mouse.current == null || activeIncubator == null) return;
        Vector2 delta = Mouse.current.delta.ReadValue();
        float sensitivity = playerController.mouseSensitivity * activeIncubator.mouseLookMultiplier;
        relativeLookYaw = Mathf.Clamp(relativeLookYaw + delta.x * sensitivity,
            -activeIncubator.maxRelativeYaw, activeIncubator.maxRelativeYaw);
        relativeLookPitch = Mathf.Clamp(relativeLookPitch - delta.y * sensitivity,
            -activeIncubator.maxRelativePitch, activeIncubator.maxRelativePitch);
        float k = 1f - Mathf.Exp(-13f * Time.deltaTime);
        displayLookYaw = Mathf.Lerp(displayLookYaw, relativeLookYaw, k);
        displayLookPitch = Mathf.Lerp(displayLookPitch, relativeLookPitch, k);
    }

    // Record staged WORLD camera eye poses once per transition. Regular screens,
    // which leave Entry Camera Waypoints empty, behave exactly as before.
    private void CaptureStagedPath(P2Interactable target, bool entering)
    {
        transitionPositions = null;
        transitionRotations = null;
        if (target == null || target.entryCameraWaypoints == null ||
            target.entryCameraWaypoints.Length == 0) return;

        List<Vector3> positions = new List<Vector3>();
        List<Quaternion> rotations = new List<Quaternion>();
        positions.Add(fromWorldPosition);
        rotations.Add(fromWorldRotation);

        if (entering && chosenIncubatorApproach != null)
        {
            positions.Add(chosenIncubatorApproach.position);
            rotations.Add(chosenIncubatorApproach.rotation);
        }

        if (entering)
        {
            for (int i = 0; i < target.entryCameraWaypoints.Length; i++)
            {
                Transform point = target.entryCameraWaypoints[i];
                if (point == null) continue;
                positions.Add(point.position);
                rotations.Add(point.rotation);
            }
        }
        else
        {
            for (int i = target.entryCameraWaypoints.Length - 1; i >= 0; i--)
            {
                Transform point = target.entryCameraWaypoints[i];
                if (point == null) continue;
                positions.Add(point.position);
                rotations.Add(point.rotation);
            }
            if (chosenIncubatorApproach != null)
            {
                positions.Add(chosenIncubatorApproach.position);
                rotations.Add(chosenIncubatorApproach.rotation);
            }
        }

        if (entering)
        {
            positions.Add(target.focusViewPoint.position);
            rotations.Add(target.focusViewPoint.rotation);
        }
        else
        {
            positions.Add(cameraParent != null
                ? cameraParent.TransformPoint(originalCameraLocalPosition)
                : originalCameraLocalPosition);
            rotations.Add(cameraParent != null
                ? cameraParent.rotation * originalCameraLocalRotation
                : originalCameraLocalRotation);
        }

        if (positions.Count <= 2) return;
        transitionPositions = positions.ToArray();
        transitionRotations = rotations.ToArray();
    }

    private void EvaluateStagedPath(float progress, out Vector3 position,
        out Quaternion rotation)
    {
        float scaled = Mathf.Clamp01(progress) * (transitionPositions.Length - 1);
        int segment = Mathf.Min(transitionPositions.Length - 2, Mathf.FloorToInt(scaled));
        float t = Mathf.Clamp01(scaled - segment);

        // Each stage eases gently in/out, like approaching, sitting, then reclining.
        float easedT = Mathf.SmoothStep(0f, 1f, t);
        position = Vector3.Lerp(transitionPositions[segment],
            transitionPositions[segment + 1], easedT);
        rotation = Quaternion.Slerp(transitionRotations[segment],
            transitionRotations[segment + 1], easedT);
    }

    // Smooth easing in/out of a brief hesitation. The camera eases to a stop
    // mid-lean, holds, then eases toward the monitor again.
    private float GetTransitionProgress(out float pauseBlur)
    {
        pauseBlur = 0f;
        if (!pauseDuringEntry || pauseSeconds <= 0f)
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transitionTimer / transitionDuration));

        float firstDuration = pauseStartSeconds;
        float resumeTime = firstDuration + pauseSeconds;
        if (transitionTimer <= firstDuration)
            return Mathf.Lerp(0f, 0.43f,
                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transitionTimer / firstDuration)));
        if (transitionTimer < resumeTime)
        {
            float hold = Mathf.Clamp01((transitionTimer - firstDuration) / pauseSeconds);
            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(hold / 0.28f));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((hold - 0.66f) / 0.34f));
            // Only the eye's DOF changes here; no blinding overlays or teleportation.
            pauseBlur = fadeIn * fadeOut * Mathf.Lerp(0.25f, 0.95f, transitionInfection);
            return 0.43f;
        }
        float remaining = Mathf.Max(0.01f, transitionDuration - resumeTime);
        return Mathf.Lerp(0.43f, 1f,
            Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((transitionTimer - resumeTime) / remaining)));
    }

    public void ExitFocus()
    {
        if (viewState == ViewState.Free || viewState == ViewState.Exiting) return;
        P2Interactable previousObject = activeObject;
        if (previousObject != null) previousObject.EndFocus();
        CaptureHumanTransition(previousObject, false);
        CaptureStagedPath(previousObject, false);
        if (cameraEffects != null) cameraEffects.ApplyInteractionTransitionBlur(0f);
        viewState = ViewState.Exiting;
        // Player movement/mouse look are still frozen until the return is complete.
    }

    private void LateUpdate()
    {
        if (viewState == ViewState.Free || cameraTransform == null) return;

        if ((viewState == ViewState.Entering || viewState == ViewState.Focused) &&
            (activeObject == null || activeObject.focusViewPoint == null))
        {
            ExitFocus();
            return;
        }

        if (viewState == ViewState.Focused)
        {
            if (cameraEffects != null && activeIncubator != null)
                cameraEffects.SetTreatmentBlend(1f);
            if (activeObject == null || activeObject.focusViewPoint == null)
            {
                ExitFocus();
                return;
            }
            ApplyFocusedView(activeObject);
            float infection = cameraEffects != null ? cameraEffects.NormalizedInfection : 0f;
            activeObject.FocusTick(Time.deltaTime, infection);
            return;
        }

        transitionTimer += Time.deltaTime;
        float fraction = Mathf.Clamp01(transitionTimer / transitionDuration);
        float pauseBlur;
        float eased = GetTransitionProgress(out pauseBlur);
        if (cameraEffects != null && activeIncubator != null)
            cameraEffects.SetTreatmentBlend(viewState == ViewState.Entering ? eased : 1f - eased);

        Vector3 targetPos;
        Quaternion targetRot;
        float targetFov;
        float targetNearClip;

        if (viewState == ViewState.Entering && activeObject != null && activeObject.focusViewPoint != null)
        {
            targetPos = activeObject.focusViewPoint.position;
            targetRot = activeObject.focusViewPoint.rotation;
            targetFov = GetFocusFov(activeObject);
            targetNearClip = activeObject.focusNearClipPlane;
        }
        else
        {
            // Follow the camera's current parent pose while returning.
            targetPos = cameraParent != null
                ? cameraParent.TransformPoint(originalCameraLocalPosition) : originalCameraLocalPosition;
            targetRot = cameraParent != null
                ? cameraParent.rotation * originalCameraLocalRotation : originalCameraLocalRotation;
            targetFov = GetGameplayFov();
            targetNearClip = originalCameraNearClip;
        }

        // Body-and-head illusion: a shallow dip, lateral weight shift and delayed
        // head turn. All offsets are exactly zero at either endpoint.
        float midTravel = Mathf.Sin(Mathf.PI * eased);
        float motion = transitionHumanMotion * Mathf.Lerp(0.80f, 1.25f, transitionInfection);
        Vector3 shoulderShift = (startWorldRotation * Vector3.right) *
            (transitionLeanSide * 0.028f * motion * midTravel);
        Vector3 headDip = Vector3.down * (0.045f * motion * midTravel);
        Vector3 smoothPosition = Vector3.Lerp(fromWorldPosition, targetPos, eased);
        float rotationProgress = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01((eased - 0.045f) / 0.955f));
        Quaternion viewRotation = Quaternion.Slerp(fromWorldRotation, targetRot, rotationProgress);
        if (transitionPositions != null && transitionRotations != null)
            EvaluateStagedPath(eased, out smoothPosition, out viewRotation);

        float pitch = 1.35f * motion * midTravel;
        float roll = -transitionLeanSide * 1.2f * motion * midTravel;
        Vector3 extraLocalPosition = Vector3.zero;
        Vector3 extraAngles = Vector3.zero;
        if (activeIncubator != null && viewState == ViewState.Entering && pauseDuringEntry &&
            transitionTimer >= pauseStartSeconds && transitionTimer <= pauseStartSeconds + pauseSeconds)
        {
            if (!extraMotionEventSent)
            {
                activeIncubator.NotifyEntryReactionStarted();
                extraMotionEventSent = true;
            }
            float reactionT = Mathf.Clamp01((transitionTimer - pauseStartSeconds) /
                                               Mathf.Max(0.01f, pauseSeconds));
            float specialBlur;
            activeIncubator.GetEntryReactionPose(reactionT,
                out extraLocalPosition, out extraAngles, out specialBlur);
            pauseBlur = Mathf.Max(pauseBlur, specialBlur);
        }
        cameraTransform.position = smoothPosition + shoulderShift + headDip +
                                   viewRotation * extraLocalPosition;
        // Mouse-look is relative to the authored pose; the final BED LOCATION is fixed.
        float lookWeight = activeIncubator != null && viewState == ViewState.Exiting
            ? (1f - eased) : 1f;
        Quaternion look = activeIncubator != null
            ? Quaternion.Euler(displayLookPitch * lookWeight, displayLookYaw * lookWeight, 0f)
            : Quaternion.identity;
        cameraTransform.rotation = viewRotation *
            Quaternion.Euler(pitch + extraAngles.x, extraAngles.y, roll + extraAngles.z) * look;
        playerCamera.fieldOfView = Mathf.Lerp(fromFov, targetFov, eased);
        playerCamera.nearClipPlane = Mathf.Lerp(fromNearClip, targetNearClip, eased);
        if (cameraEffects != null)
            cameraEffects.ApplyInteractionTransitionBlur(isEnteringTransition ? pauseBlur : 0f);

        if (fraction < 1f) return;
        if (viewState == ViewState.Entering)
        {
            if (cameraEffects != null) cameraEffects.ApplyInteractionTransitionBlur(0f);
            viewState = ViewState.Focused;
            activeObject.FocusReady();
        }
        else if (viewState == ViewState.Exiting)
        {
            FinishExit();
        }
    }

    private void ApplyFocusedView(P2Interactable target)
    {
        cameraTransform.position = target.focusViewPoint.position;
        Quaternion sway = cameraEffects != null ? cameraEffects.CurrentVisualSway : Quaternion.identity;
        Quaternion look = activeIncubator != null
            ? Quaternion.Euler(displayLookPitch, displayLookYaw, 0f)
            : Quaternion.identity;
        cameraTransform.rotation = target.focusViewPoint.rotation *
            Quaternion.Slerp(Quaternion.identity, sway, focusSwayMultiplier) * look;
        playerCamera.fieldOfView = GetFocusFov(target);
        playerCamera.nearClipPlane = target.focusNearClipPlane;
    }

    private float GetFocusFov(P2Interactable target)
    {
        // Per-object shot framing + remaining infection-related FOV fluctuations.
        float gameDelta = cameraEffects != null
            ? cameraEffects.GameplayFov - cameraEffects.BaseGameplayFov : 0f;
        return Mathf.Clamp(target.focusFieldOfView + gameDelta, 15f, 100f);
    }

    private float GetGameplayFov()
    {
        return cameraEffects != null ? cameraEffects.GameplayFov : originalCameraFov;
    }

    private void FinishExit()
    {
        // Restore exact local camera pose to avoid accumulating camera drift.
        cameraTransform.localPosition = originalCameraLocalPosition;
        cameraTransform.localRotation = originalCameraLocalRotation;
        playerCamera.nearClipPlane = originalCameraNearClip;
        playerCamera.fieldOfView = GetGameplayFov();
        if (activeIncubator != null) activeIncubator.NotifyFullyExited();
        activeObject = null;
        activeIncubator = null;
        chosenIncubatorApproach = null;
        viewState = ViewState.Free;
        transitionPositions = null;
        transitionRotations = null;
        if (cameraEffects != null)
        {
            cameraEffects.ApplyInteractionTransitionBlur(0f);
            cameraEffects.EndTreatmentBlend();
        }
        playerController.SetInteractionMode(false);
        if (cameraEffects != null) cameraEffects.TryTriggerPostInteractionReaction();
        wasLockedLastFrame = false;
    }

    private void OnDisable()
    {
        if (viewState != ViewState.Free && cameraTransform != null)
        {
            if (activeObject != null && viewState != ViewState.Exiting)
                activeObject.EndFocus();
            cameraTransform.localPosition = originalCameraLocalPosition;
            cameraTransform.localRotation = originalCameraLocalRotation;
            playerCamera.nearClipPlane = originalCameraNearClip;
            playerCamera.fieldOfView = GetGameplayFov();
            if (playerController != null) playerController.SetInteractionMode(false);
        }
        if (activeIncubator != null) activeIncubator.NotifyFullyExited();
        activeObject = null;
        activeIncubator = null;
        chosenIncubatorApproach = null;
        viewState = ViewState.Free;
        transitionPositions = null;
        transitionRotations = null;
        if (cameraEffects != null)
        {
            cameraEffects.ApplyInteractionTransitionBlur(0f);
            cameraEffects.EndTreatmentBlend();
        }
    }

    private void OnGUI()
    {
        if (!showDebugHint || playerController == null || playerController.CollapseActive || viewState != ViewState.Free || nearbyObject == null ||
            Cursor.lockState != CursorLockMode.Locked) return;
        string label = nearbyObject.IsAvailable(progress)
            ? "[LMB / E]  " + nearbyObject.displayName
            : "[LOCKED]  " + nearbyObject.displayName;
        GUI.Label(new Rect(Screen.width * 0.5f - 150f,
            Screen.height * 0.5f + 22f, 300f, 24f), label);
    }
}
