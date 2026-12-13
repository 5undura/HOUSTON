using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A standalone med-pod interaction. Keep your existing P2InteractionManager for
// computers/puzzles, but DO NOT put P2Interactable/P2IncubatorTreatment on THIS screen.
// Camera path, treatment, exit and lid use a single explicit state machine.
[DefaultExecutionOrder(800)]
[DisallowMultipleComponent]
[RequireComponent(typeof(P2MedPodLid))]
public sealed class P2MedPodController : MonoBehaviour, IP2CollapseInterruptible
{
    public enum Phase { Idle, Opening, Entering, Reaction, Preparing, Treating, Resting, Exiting, Closing }
    public enum ReactionKind { None, HeadShake, Cough, HeavyPause }

    [Header("1. Target / Required Scene Objects")]
    [SerializeField] private Collider screenCollider;
    [SerializeField] private P2MedPodLid lid;
    [SerializeField] private P2FirstPersonController playerController;
    [SerializeField] private P2InfectionStatus infection;
    [SerializeField] private P2InfectionProgression progression;
    [SerializeField] private P2CameraEffects cameraEffects;
    [SerializeField] private Camera playerCamera;

    [Header("2. Eye Waypoints (WORLD eye poses, not feet positions)")]
    [SerializeField] private Transform[] approachCandidates = new Transform[0];
    [SerializeField] private Transform[] entryWaypoints = new Transform[0];
    [SerializeField] private Transform lyingEyePoint;

    [Header("3. Detection / Camera Motion")]
    [Range(0.5f, 5f)] public float interactionDistance = 1.8f;
    public LayerMask raycastLayers = ~0;
    [Min(1f)] public float enterCameraSeconds = 5.5f;
    [Min(0.5f)] public float exitCameraSeconds = 3.5f;
    [Range(35f, 90f)] public float lyingFieldOfView = 65f;
    [Range(0.005f, 0.1f)] public float lyingNearClipPlane = 0.025f;
    [Range(0f, 1f)] public float humanMotionAmount = 0.30f;

    [Header("3b. ESC Exit Stabilization")]
    [Tooltip("Use one continuous global speed curve, not a stop/start ease at EVERY RigPoint.")]
    public bool continuousExitMotion = true;
    [Tooltip("Blend the last part of standing up toward the live gameplay eye (camera-parent pose). Prevents a snap when giving control back.")]
    [Range(0.05f, 0.50f)] public float exitHandOffFraction = 0.25f;

    [Header("3c. Short Stand-Up Route (exit only)")]
    [Tooltip("When standing up after fully lying down, skip the Recline and Approach points. ESC during entry still reverses the visited path.")]
    public bool useShortExitRoute = true;
    [Tooltip("Stand up through Entry Waypoints[1] = Waypoint_02_Sit.")]
    public bool exitViaSit = true;
    [Tooltip("Then move through Entry Waypoints[0] = Waypoint_01_Bedside.")]
    public bool exitViaBedside = true;

    [Header("4. Mouse Look, available during entry and lying down")]
    [Range(0.05f, 1f)] public float mouseLookMultiplier = 0.4f;
    [Range(0f, 85f)] public float maxRelativeYaw = 30f;
    [Range(0f, 85f)] public float maxRelativePitch = 22f;
    [Min(0.5f)] public float mouseLookSmoothing = 12f;

    [Header("5. Medical Device Wait + Recovery")]
    [Tooltip("When enabled, begin reducing infection immediately after the lie-down camera motion finishes. The old preparation settings are ignored.")]
    public bool skipPreparationStage = true;
    [Min(0.1f)] public float healthyPreparationSeconds = 5f;
    [Min(0.1f)] public float infectedPreparationSeconds = 9f;
    [Range(1f, 3f)] public float preparationInfectionExponent = 1.8f;
    [Min(0.1f)] public float treatmentSeconds = 8f;
    [Range(0f, 100f)] public float targetInfection = 0f;
    public bool autoExitAfterTreatment = false;
    public Slider preparationSlider;
    public Slider treatmentSlider;

    [Header("6. Optional Symptom During Entry (max 2s)")]
    [Range(0f, 1f)] public float reactionChanceAt100 = 0.80f;
    [Range(1f, 3f)] public float reactionInfectionExponent = 1.65f;
    [Range(0.1f, 2f)] public float reactionMinSeconds = 0.75f;
    [Range(0.1f, 2f)] public float reactionMaxSeconds = 1.8f;
    [Range(0f, 10f)] public float headShakeDegrees = 3.2f;
    [Range(0f, 10f)] public float coughDegrees = 4f;
    [Range(0f, 1f)] public float heavyPauseBlurStrength = 0.85f;

    [Header("7. Optional Events / Debug")]
    public UnityEvent onOpened;
    public UnityEvent onLyingDown;
    public UnityEvent onPreparationStarted;
    public UnityEvent onTreatmentStarted;
    public UnityEvent onTreatmentFinished;
    public UnityEvent onTreatmentInterrupted;
    public UnityEvent onCough;
    public UnityEvent onHeadShake;
    public UnityEvent onHeavyPause;
    public UnityEvent onFullyExited;
    public bool showDebugHint = true;
    public bool showPhaseHud = true;

    private struct EyePose
    {
        public Vector3 position;
        public Quaternion rotation;
        public EyePose(Vector3 p, Quaternion r) { position = p; rotation = r; }
    }

    private Phase phase = Phase.Idle;
    private readonly List<EyePose> entryPath = new List<EyePose>();
    private readonly List<EyePose> exitPath = new List<EyePose>();
    private readonly List<float> pathWeights = new List<float>();
    private EyePose originalWorldPose;
    private EyePose visiblePose;
    private Vector3 originalCameraLocalPosition;
    private Quaternion originalCameraLocalRotation;
    private float originalNearClip;
    private float originalFov;
    private float progressSeconds;
    private float entrySecondsElapsed;
    private float reactionElapsed;
    private float selectedReactionSeconds;
    private ReactionKind selectedReaction;
    private bool reactionDone;
    private float initialInfection;
    private float goalInfection;
    private float preparationTotal;
    private float treatmentInitialInfection;
    private float viewYaw, viewPitch, smoothYaw, smoothPitch;
    private float treatmentBlend;
    private bool targetVisible;
    private bool sessionHeld;
    private Transform selectedApproach;
    private bool interruptedEventSent;
    private bool warnedLegacy;

    public Phase CurrentPhase => phase;
    public bool IsBusy => phase != Phase.Idle;
    public bool CanInteract => phase == Phase.Idle && lid != null && lid.IsClosed;
    public Collider ScreenCollider => screenCollider;
    public float PreparationProgress => Mathf.Clamp01(progressSeconds / Mathf.Max(0.01f, preparationTotal));
    public float TreatmentProgress => Mathf.Clamp01(progressSeconds / Mathf.Max(0.01f, treatmentSeconds));

    private void Awake()
    {
        if (lid == null) lid = GetComponent<P2MedPodLid>();
        if (playerController == null) playerController = FindFirstObjectByType<P2FirstPersonController>();
        if (playerController != null)
        {
            if (infection == null) infection = playerController.GetComponent<P2InfectionStatus>();
            if (progression == null) progression = playerController.GetComponent<P2InfectionProgression>();
            if (cameraEffects == null) cameraEffects = playerController.GetComponent<P2CameraEffects>();
            if (playerCamera == null) playerCamera = playerController.GetComponentInChildren<Camera>();
        }
        if (lid == null || screenCollider == null || playerController == null || infection == null ||
            progression == null || cameraEffects == null || playerCamera == null || lyingEyePoint == null)
        {
            Debug.LogError("P2MedPodController: Missing required reference. Run Tools > P2 > MedPod v10 > Setup Selected MedPod; then check references.", this);
            enabled = false;
            return;
        }
        if (screenCollider.GetComponentInParent<P2Interactable>() != null ||
            screenCollider.GetComponentInParent<P2IncubatorTreatment>() != null)
        {
            warnedLegacy = true;
            Debug.LogError("P2MedPodController: Remove LEGACY P2Interactable and P2IncubatorTreatment from this medpod/screen. They conflict with the new standalone input/state machine.", screenCollider);
            enabled = false;
            return;
        }
        visiblePose = GetCameraPose();
        SyncSliders(0f, 0f);
    }

    public void InterruptForCollapse(P2FirstPersonController owner)
    {
        if (owner != playerController || phase == Phase.Idle) return;
        if ((phase == Phase.Preparing || phase == Phase.Treating) && !interruptedEventSent)
        {
            interruptedEventSent = true;
            onTreatmentInterrupted?.Invoke();
        }
        lid.Close();
        FinishSession();
        targetVisible = false;
        SyncSliders(0f, 0f);
        onFullyExited?.Invoke();
    }

    private void Update()
    {
        if (playerController.CollapseActive)
        {
            targetVisible = false;
            return;
        }
        if (phase == Phase.Idle)
        {
            targetVisible = CheckScreenTarget();
            if (targetVisible && !playerController.IsInteracting &&
                Cursor.lockState == CursorLockMode.Locked &&
                ((Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
                 (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)))
                BeginSession();
            return;
        }

        // ESC always works, including midway through opening, entering and treatment.
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame &&
            phase != Phase.Exiting && phase != Phase.Closing)
        {
            RequestExit();
        }

        // Keep cursor locked even if another script attempts to unlock it.
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        // Do not accumulate mouse offsets while standing up. The starting exit
        // eye pose already contains the current relative look / infection sway.
        if (phase != Phase.Exiting && phase != Phase.Closing)
            UpdateMouseLook();
        float dt = Time.deltaTime;

        switch (phase)
        {
            case Phase.Opening:
                if (lid.IsOpen)
                {
                    onOpened?.Invoke();
                    BeginEntering();
                }
                break;
            case Phase.Entering:
                entrySecondsElapsed = Mathf.Min(enterCameraSeconds, entrySecondsElapsed + dt);
                if (!reactionDone && selectedReaction != ReactionKind.None &&
                    entrySecondsElapsed >= enterCameraSeconds * 0.55f)
                {
                    phase = Phase.Reaction;
                    reactionElapsed = 0f;
                    if (selectedReaction == ReactionKind.HeadShake) onHeadShake?.Invoke();
                    else if (selectedReaction == ReactionKind.Cough) onCough?.Invoke();
                    else if (selectedReaction == ReactionKind.HeavyPause) onHeavyPause?.Invoke();
                }
                else if (entrySecondsElapsed >= enterCameraSeconds)
                {
                    onLyingDown?.Invoke();
                    if (skipPreparationStage)
                    {
                        StartTreatment();
                    }
                    else
                    {
                        phase = Phase.Preparing;
                        progressSeconds = 0f;
                        onPreparationStarted?.Invoke();
                    }
                }
                break;
            case Phase.Reaction:
                reactionElapsed += dt;
                if (reactionElapsed >= selectedReactionSeconds)
                {
                    reactionElapsed = selectedReactionSeconds;
                    reactionDone = true;
                    phase = Phase.Entering;
                    cameraEffects.ApplyInteractionTransitionBlur(0f);
                }
                break;
            case Phase.Preparing:
                progressSeconds = Mathf.Min(preparationTotal, progressSeconds + dt);
                SyncSliders(PreparationProgress, 0f);
                if (progressSeconds >= preparationTotal)
                {
                    StartTreatment();
                }
                break;
            case Phase.Treating:
                progressSeconds = Mathf.Min(treatmentSeconds, progressSeconds + dt);
                float t = Mathf.Clamp01(progressSeconds / Mathf.Max(0.01f, treatmentSeconds));
                infection.SetInfection(Mathf.Lerp(treatmentInitialInfection, goalInfection, Mathf.SmoothStep(0f, 1f, t)));
                SyncSliders(1f, t);
                if (t >= 1f)
                {
                    phase = Phase.Resting;
                    onTreatmentFinished?.Invoke();
                    if (autoExitAfterTreatment) RequestExit();
                }
                break;
            case Phase.Exiting:
                progressSeconds = Mathf.Min(exitCameraSeconds, progressSeconds + dt);
                if (progressSeconds >= exitCameraSeconds)
                    FinishExitCamera();
                break;
            case Phase.Closing:
                if (lid.IsClosed) FinishSession();
                break;
        }
    }

    // This runs AFTER P2CameraEffects and the existing generic interaction manager.
    private void LateUpdate()
    {
        if (phase == Phase.Idle || playerCamera == null) return;
        float desiredBlend = phase == Phase.Opening ? 0f :
            phase == Phase.Entering || phase == Phase.Reaction ? entrySecondsElapsed / Mathf.Max(0.01f, enterCameraSeconds) :
            phase == Phase.Exiting ? 1f - progressSeconds / Mathf.Max(0.01f, exitCameraSeconds) :
            phase == Phase.Closing ? 0f : 1f;
        treatmentBlend = Mathf.MoveTowards(treatmentBlend, Mathf.Clamp01(desiredBlend), Time.deltaTime * 1.8f);
        cameraEffects.SetTreatmentBlend(treatmentBlend);
        float pathT = 0f;
        if (phase == Phase.Entering || phase == Phase.Reaction)
        {
            pathT = entrySecondsElapsed / Mathf.Max(0.01f, enterCameraSeconds);
            visiblePose = EvaluatePath(entryPath, pathT);
        }
        else if (phase == Phase.Preparing || phase == Phase.Treating || phase == Phase.Resting)
            visiblePose = new EyePose(lyingEyePoint.position, lyingEyePoint.rotation);
        else if (phase == Phase.Exiting)
        {
            pathT = progressSeconds / Mathf.Max(0.01f, exitCameraSeconds);
            EyePose gameplayPose = GetGameplayEyePose();
            if (exitPath.Count > 0)
                exitPath[exitPath.Count - 1] = gameplayPose; // camera pivot can sway during exit
            if (continuousExitMotion)
            {
                // Smooth once over the WHOLE exit, rather than pausing at every waypoint.
                float easedWhole = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pathT));
                visiblePose = EvaluatePath(exitPath, easedWhole, false);
                // Match the actual FPS camera pose BEFORE returning controller ownership.
                float handoff = Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(1f - exitHandOffFraction, 1f, pathT));
                visiblePose = new EyePose(
                    Vector3.Lerp(visiblePose.position, gameplayPose.position, handoff),
                    Quaternion.Slerp(visiblePose.rotation, gameplayPose.rotation, handoff));
            }
            else
                visiblePose = EvaluatePath(exitPath, pathT);
        }
        else if (phase == Phase.Closing)
            visiblePose = originalWorldPose;

        Vector3 offsetPosition = Vector3.zero;
        Quaternion offsetRotation = Quaternion.identity;
        if (phase == Phase.Reaction)
        {
            float rt = Mathf.Clamp01(reactionElapsed / Mathf.Max(0.01f, selectedReactionSeconds));
            float envelope = Mathf.Sin(Mathf.PI * rt);
            float angle = Mathf.Sin(rt * Mathf.PI * 7f) * envelope;
            if (selectedReaction == ReactionKind.HeadShake)
                offsetRotation = Quaternion.Euler(0f, headShakeDegrees * angle, headShakeDegrees * angle * 0.25f);
            else if (selectedReaction == ReactionKind.Cough)
            {
                float cough = Mathf.Max(0f, Mathf.Sin(rt * Mathf.PI * 5f)) * envelope;
                offsetRotation = Quaternion.Euler(cough * coughDegrees, 0f, 0f);
                offsetPosition = new Vector3(0f, -0.025f * cough, 0f);
            }
            else
            {
                offsetRotation = Quaternion.Euler(1.2f * envelope, 0f, 0f);
                offsetPosition = Vector3.down * (0.035f * envelope);
            }
            float blur = selectedReaction == ReactionKind.HeavyPause ? heavyPauseBlurStrength : 0.30f;
            cameraEffects.ApplyInteractionTransitionBlur(blur * envelope);
        }

        // Handcrafted small body lean between authored eye poses; zero at endpoints.
        if (phase == Phase.Entering)
        {
            float amp = Mathf.Sin(Mathf.PI * Mathf.Clamp01(pathT)) * humanMotionAmount;
            offsetPosition += visiblePose.rotation * new Vector3(0.014f * amp, -0.020f * amp, 0f);
            offsetRotation = offsetRotation * Quaternion.Euler(1f * amp, 0f, 0.7f * amp);
        }
        float lookScale = phase == Phase.Exiting ? 1f - Mathf.Clamp01(pathT) : 1f;
        float fovT = phase == Phase.Entering || phase == Phase.Reaction
            ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(entrySecondsElapsed / Mathf.Max(0.01f, enterCameraSeconds)))
            : phase == Phase.Exiting ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pathT))
            : phase == Phase.Opening || phase == Phase.Closing ? 0f : 1f;

        // Preserve v9 infection-driven breathing/sway/FOV instead of wiping them
        // out when the medpod takes control of the world-space camera pose.
        Quaternion infectionSway = cameraEffects.CurrentVisualSway;
        // ESC starts from the PREVIOUSLY RENDERED world eye pose (which already
        // includes infection sway and mouse look). Reapplying those effects at t=0
        // caused the very first frame of exit to jump.
        Quaternion blendedSway = phase == Phase.Exiting ? Quaternion.identity :
            Quaternion.Slerp(Quaternion.identity, infectionSway,
                Mathf.Lerp(0.70f, 0.45f, treatmentBlend));
        float breathsPerMinute = Mathf.Lerp(cameraEffects.healthyBreathsPerMinute,
            cameraEffects.infectedBreathsPerMinute, infection.Normalized);
        float slowBreathing = Mathf.Lerp(1f, cameraEffects.incubatorBreathingRateMultiplier, treatmentBlend);
        float subtleBob = Mathf.Sin(Time.time * breathsPerMinute * slowBreathing * Mathf.PI * 2f / 60f)
            * 0.0025f * Mathf.Lerp(1f, cameraEffects.incubatorBreathingMotionMultiplier, treatmentBlend);
        playerCamera.transform.position = visiblePose.position + visiblePose.rotation * offsetPosition +
            visiblePose.rotation * Vector3.up * (phase == Phase.Exiting ? 0f : subtleBob * fovT);
        // No secondary mouse offset in Exiting: exitPath[0] has already captured it.
        playerCamera.transform.rotation = visiblePose.rotation * offsetRotation * blendedSway *
            (phase == Phase.Exiting ? Quaternion.identity :
             Quaternion.Euler(smoothPitch * lookScale, smoothYaw * lookScale, 0f));
        float baseFov = cameraEffects.GameplayFov;
        float infectionFovDelta = cameraEffects.GameplayFov - cameraEffects.BaseGameplayFov;
        float targetFov = lyingFieldOfView + infectionFovDelta * Mathf.Lerp(1f, 0.60f, treatmentBlend);
        playerCamera.fieldOfView = Mathf.Lerp(baseFov, targetFov, fovT);
        playerCamera.nearClipPlane = Mathf.Lerp(originalNearClip, lyingNearClipPlane, fovT);
    }

    private bool CheckScreenTarget()
    {
        if (screenCollider == null || playerCamera == null || playerController == null ||
            lid == null || !lid.IsClosed ||
            playerController.IsInteracting || Cursor.lockState != CursorLockMode.Locked) return false;
        RaycastHit hit;
        if (!Physics.Raycast(playerCamera.transform.position, playerCamera.transform.forward, out hit,
                interactionDistance, raycastLayers, QueryTriggerInteraction.Ignore)) return false;
        return hit.collider == screenCollider;
    }

    // Both entry paths share the exact same recovery initialization.
    private void StartTreatment()
    {
        phase = Phase.Treating;
        progressSeconds = 0f;
        treatmentInitialInfection = infection.Level;
        goalInfection = Mathf.Min(treatmentInitialInfection, targetInfection);
        SyncSliders(1f, 0f);
        onTreatmentStarted?.Invoke();
    }

    private void BeginSession()
    {
        if (playerController.CollapseActive) return;
        if (phase != Phase.Idle || screenCollider == null) return;
        if (GetComponentInChildren<P2Interactable>() != null || GetComponentInChildren<P2IncubatorTreatment>() != null)
        {
            if (!warnedLegacy)
            {
                warnedLegacy = true;
                Debug.LogError("MedPod v10 cannot share the same model with legacy P2Interactable/P2IncubatorTreatment. Remove the old medpod-only components first.", this);
            }
            return;
        }
        originalCameraLocalPosition = playerCamera.transform.localPosition;
        originalCameraLocalRotation = playerCamera.transform.localRotation;
        originalWorldPose = GetCameraPose();
        originalFov = playerCamera.fieldOfView;
        originalNearClip = playerCamera.nearClipPlane;
        visiblePose = originalWorldPose;
        selectedReaction = ReactionKind.None;
        selectedReactionSeconds = 0f;
        reactionDone = false;
        interruptedEventSent = false;
        viewYaw = smoothYaw = viewPitch = smoothPitch = 0f;
        treatmentBlend = 0f;
        initialInfection = infection.Level;
        preparationTotal = Mathf.Lerp(healthyPreparationSeconds, infectedPreparationSeconds,
            Mathf.Pow(Mathf.Clamp01(initialInfection / 100f), preparationInfectionExponent));
        float chance = reactionChanceAt100 * Mathf.Pow(Mathf.Clamp01(initialInfection / 100f), reactionInfectionExponent);
        if (Random.value < chance)
        {
            float roll = Random.value;
            selectedReaction = roll < 0.34f ? ReactionKind.HeadShake :
                               roll < 0.68f ? ReactionKind.Cough : ReactionKind.HeavyPause;
            selectedReactionSeconds = Random.Range(Mathf.Min(reactionMinSeconds, reactionMaxSeconds),
                Mathf.Max(reactionMinSeconds, reactionMaxSeconds));
        }
        progression.SetTreatmentPaused(true);
        sessionHeld = true;
        playerController.SetInteractionMode(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        cameraEffects.SuppressTransientEpisodes();
        phase = Phase.Opening;
        lid.Open();
        SyncSliders(0f, 0f);
    }

    private void BeginEntering()
    {
        entryPath.Clear();
        entryPath.Add(originalWorldPose);
        selectedApproach = FindNearestApproach();
        if (selectedApproach != null) entryPath.Add(new EyePose(selectedApproach.position, selectedApproach.rotation));
        if (entryWaypoints != null)
            foreach (Transform tr in entryWaypoints)
                if (tr != null) entryPath.Add(new EyePose(tr.position, tr.rotation));
        entryPath.Add(new EyePose(lyingEyePoint.position, lyingEyePoint.rotation));
        BuildWeights(entryPath);
        entrySecondsElapsed = 0f;
        progressSeconds = 0f;
        phase = Phase.Entering;
    }

    private Transform FindNearestApproach()
    {
        float dist = float.MaxValue;
        Transform best = null;
        if (approachCandidates != null)
            foreach (Transform tr in approachCandidates)
            {
                if (tr == null) continue;
                float d = (tr.position - originalWorldPose.position).sqrMagnitude;
                if (d < dist) { dist = d; best = tr; }
            }
        return best;
    }

    private void UpdateMouseLook()
    {
        if (Mouse.current == null) return;
        Vector2 delta = Mouse.current.delta.ReadValue();
        float sensitivity = playerController.mouseSensitivity * mouseLookMultiplier;
        viewYaw = Mathf.Clamp(viewYaw + delta.x * sensitivity, -maxRelativeYaw, maxRelativeYaw);
        viewPitch = Mathf.Clamp(viewPitch - delta.y * sensitivity, -maxRelativePitch, maxRelativePitch);
        float k = 1f - Mathf.Exp(-mouseLookSmoothing * Time.deltaTime);
        smoothYaw = Mathf.Lerp(smoothYaw, viewYaw, k);
        smoothPitch = Mathf.Lerp(smoothPitch, viewPitch, k);
    }

    private EyePose GetCameraPose() =>
        new EyePose(playerCamera.transform.position, playerCamera.transform.rotation);

    // Real gameplay camera pose, accounting for the constantly updating EffectPivot.
    // The player stays physically at the original spot while the pod controls the camera.
    private EyePose GetGameplayEyePose()
    {
        Transform parent = playerCamera.transform.parent;
        if (parent == null)
            return new EyePose(originalCameraLocalPosition, originalCameraLocalRotation);
        return new EyePose(parent.TransformPoint(originalCameraLocalPosition),
                           parent.rotation * originalCameraLocalRotation);
    }

    private void BuildWeights(List<EyePose> path)
    {
        pathWeights.Clear();
        float sum = 0f;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            // Includes rotational displacement, so reclining is not an instant head flip.
            float distance = Vector3.Distance(path[i].position, path[i + 1].position);
            float degrees = Quaternion.Angle(path[i].rotation, path[i + 1].rotation);
            float w = Mathf.Max(0.60f, distance + degrees / 95f * 0.9f);
            pathWeights.Add(w);
            sum += w;
        }
        if (sum > 0f)
            for (int i = 0; i < pathWeights.Count; i++) pathWeights[i] /= sum;
    }

    private EyePose EvaluatePath(List<EyePose> path, float time01, bool smoothEverySegment = true)
    {
        if (path.Count == 0) return originalWorldPose;
        if (path.Count == 1 || time01 <= 0f) return path[0];
        if (time01 >= 1f) return path[path.Count - 1];
        float cumulative = 0f;
        for (int i = 0; i < path.Count - 1; i++)
        {
            float weight = pathWeights[i];
            if (time01 <= cumulative + weight || i == path.Count - 2)
            {
                float t = Mathf.Clamp01((time01 - cumulative) / Mathf.Max(0.001f, weight));
                float eased = smoothEverySegment ? Mathf.SmoothStep(0f, 1f, t) : t;
                return new EyePose(Vector3.Lerp(path[i].position, path[i + 1].position, eased),
                                   Quaternion.Slerp(path[i].rotation, path[i + 1].rotation, eased));
            }
            cumulative += weight;
        }
        return path[path.Count - 1];
    }

    private int CurrentEntrySegmentIndex(float progress01)
    {
        float cumulative = 0f;
        for (int i = 0; i < pathWeights.Count; i++)
        {
            cumulative += pathWeights[i];
            if (progress01 <= cumulative) return i;
        }
        return Mathf.Max(0, entryPath.Count - 2);
    }

    public void RequestExit()
    {
        if (phase == Phase.Idle || phase == Phase.Closing || phase == Phase.Exiting) return;
        if ((phase == Phase.Treating || phase == Phase.Preparing) && !interruptedEventSent)
        {
            interruptedEventSent = true;
            onTreatmentInterrupted?.Invoke();
        }
        cameraEffects.ApplyInteractionTransitionBlur(0f);
        if (phase == Phase.Opening)
        {
            visiblePose = originalWorldPose;
            phase = Phase.Closing;
            lid.Close();
            return;
        }
        // Current world orientation includes the mouse offset: return begins exactly here.
        EyePose current = GetCameraPose();
        exitPath.Clear();
        exitPath.Add(current);
        // Short route after the player is fully lying down:
        // current (FocusViewPoint) -> Waypoint_02_Sit -> Waypoint_01_Bedside -> gameplay eye.
        // The entrance path and its timing are intentionally unchanged.
        // If ESC is pressed DURING entry, reverse the actually visited points as before.
        bool fullyLying = phase == Phase.Preparing || phase == Phase.Treating || phase == Phase.Resting;
        bool hasShortRoutePoints = entryWaypoints != null && entryWaypoints.Length >= 2 &&
            entryWaypoints[0] != null && entryWaypoints[1] != null;
        bool useShortRouteNow = useShortExitRoute && fullyLying && hasShortRoutePoints &&
            (exitViaSit || exitViaBedside);

        if (useShortRouteNow)
        {
            if (exitViaSit)
            {
                Transform sit = entryWaypoints[1];
                exitPath.Add(new EyePose(sit.position, sit.rotation));
            }
            if (exitViaBedside)
            {
                Transform bedside = entryWaypoints[0];
                exitPath.Add(new EyePose(bedside.position, bedside.rotation));
            }
        }
        else
        {
            // Original exit behavior is preserved as a safe fallback.
            int lastVisited = phase == Phase.Entering || phase == Phase.Reaction
                ? CurrentEntrySegmentIndex(entrySecondsElapsed / Mathf.Max(0.01f, enterCameraSeconds))
                : Mathf.Max(0, entryPath.Count - 2);
            for (int i = lastVisited; i >= 1; i--) exitPath.Add(entryPath[i]);
        }
        exitPath.Add(GetGameplayEyePose());
        BuildWeights(exitPath);
        progressSeconds = 0f;
        phase = Phase.Exiting;
    }

    private void FinishExitCamera()
    {
        // The camera has reached the captured gameplay eye pose.
        // The lid is driven by its OWN Update(), so it can close after player control returns.
        lid.Close();
        FinishSession();   // Restore camera locals exactly once and release FPS input NOW.
        onFullyExited?.Invoke();
    }

    private void FinishSession()
    {
        // Used by normal exit and by cancellation while the lid is still opening.
        // No LateUpdate world-space override after this method: Phase.Idle is set here.
        cameraEffects.EndTreatmentBlend();
        cameraEffects.ApplyInteractionTransitionBlur(0f);
        if (sessionHeld) { progression.SetTreatmentPaused(false); sessionHeld = false; }
        playerCamera.transform.localPosition = originalCameraLocalPosition;
        playerCamera.transform.localRotation = originalCameraLocalRotation;
        playerCamera.nearClipPlane = originalNearClip;
        playerCamera.fieldOfView = cameraEffects.GameplayFov;
        playerController.SetInteractionMode(false);
        phase = Phase.Idle;

        // Do not trigger a second, post-exit head-shake here. Infection's normal idle
        // camera effects still work, but the abrupt exit reaction is intentionally removed.
    }

    private void SyncSliders(float prep, float treat)
    {
        if (preparationSlider != null) preparationSlider.value = prep;
        if (treatmentSlider != null) treatmentSlider.value = treat;
    }

    private void OnGUI()
    {
        if (!showDebugHint || playerController == null || playerController.CollapseActive || phase == Phase.Idle && !targetVisible) return;
        if (phase == Phase.Idle)
        {
            GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height * 0.5f + 22f, 250f, 25f),
                "[E / LMB]  Medical Pod");
        }
        else if (showPhaseHud)
        {
            string label = phase == Phase.Preparing ? "Preparing  " + Mathf.CeilToInt(preparationTotal - progressSeconds) + "s" :
                           phase == Phase.Treating ? "Recovery  " + Mathf.CeilToInt(treatmentSeconds - progressSeconds) + "s" :
                           phase == Phase.Resting ? "Recovery complete  [ESC]" : phase + "  [ESC]";
            GUI.Label(new Rect(Screen.width * 0.5f - 135f, Screen.height - 85f, 300f, 30f), label);
        }
    }

    private void OnDisable()
    {
        if (!Application.isPlaying || phase == Phase.Idle) return;
        if (sessionHeld && progression != null) progression.SetTreatmentPaused(false);
        if (cameraEffects != null)
        {
            cameraEffects.EndTreatmentBlend();
            cameraEffects.ApplyInteractionTransitionBlur(0f);
        }
        if (playerCamera != null)
        {
            playerCamera.transform.localPosition = originalCameraLocalPosition;
            playerCamera.transform.localRotation = originalCameraLocalRotation;
            playerCamera.fieldOfView = originalFov;
            playerCamera.nearClipPlane = originalNearClip;
        }
        if (lid != null) lid.ForceClosed();
        if (playerController != null) playerController.SetInteractionMode(false);
        sessionHeld = false;
        phase = Phase.Idle;
    }

    private void OnDrawGizmosSelected()
    {
        if (lyingEyePoint == null) return;
        Gizmos.color = Color.green;
        Vector3 last = lyingEyePoint.position;
        Gizmos.DrawWireSphere(last, 0.09f);
        Gizmos.DrawRay(last, lyingEyePoint.forward * 0.35f);
        if (entryWaypoints != null)
        {
            for (int i = entryWaypoints.Length - 1; i >= 0; i--)
            {
                if (entryWaypoints[i] == null) continue;
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(entryWaypoints[i].position, last);
                Gizmos.DrawWireSphere(entryWaypoints[i].position, 0.07f);
                Gizmos.DrawRay(entryWaypoints[i].position, entryWaypoints[i].forward * 0.25f);
                last = entryWaypoints[i].position;
            }
        }
        if (approachCandidates != null)
            foreach (Transform approach in approachCandidates)
                if (approach != null)
                {
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawLine(approach.position, last);
                    Gizmos.DrawWireSphere(approach.position, 0.08f);
                }
    }
}
