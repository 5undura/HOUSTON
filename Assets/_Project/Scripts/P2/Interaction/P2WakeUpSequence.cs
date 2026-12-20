using UnityEngine;
using Houston.P2;

// One-shot P2 scene intro. Existing MedPod treatment and infection audio stay unchanged.
[DisallowMultipleComponent]
[DefaultExecutionOrder(1800)]
public sealed class P2WakeUpSequence : MonoBehaviour
{
    [Header("Required player / pod references")]
    public P2FirstPersonController playerController;
    public Camera playerCamera;
    public P2MedPodController medPod;
    public P2MedPodLid lid;
    public Transform lyingEyePoint;       // RigPoints/FocusViewPoint (eye pose)
    public Transform sitEyePoint;         // RigPoints/Waypoint_02_Sit (eye pose)
    public Transform bedsideEyePoint;     // RigPoints/Waypoint_01_Bedside (eye pose)

    [Header("Combined scene references")]
    public P2GameFlow gameFlow;           // Optional: waits for title's Started
    public P2Interactor interactor;
    public P2HealthDriver health;
    public P2InfectionProgression progression;
    public Behaviour[] extraPauseDuringIntro; // Optional: legacy P2InteractionManager, etc.

    [Header("Timing (seconds)")]
    public bool playOnStart = true;
    [Min(0.1f)] public float blackSeconds = 1.4f;
    [Min(0.1f)] public float openEyesSeconds = 3.0f;
    [Min(0.1f)] public float lookAroundSeconds = 2.2f;
    [Min(0.1f)] public float standUpSeconds = 3.5f;
    [Min(0.1f)] public float lidWaitLimit = 3f;
    public bool closeLidAfterExit = true;
    [Range(0f, 35f)] public float glanceYaw = 16f;
    [Range(0f, 15f)] public float glancePitch = 5f;
    [Range(0.01f, 0.1f)] public float lyingNearClip = 0.025f;

    [Header("Soft eye opening")]
    [Tooltip("Width of the smooth eyelid transition. Higher values make the boundary more blurred.")]
    [Range(0.04f, 0.75f)] public float eyeEdgeFeather = 0.44f;
    [Tooltip("Darkness of the outer eyelids after vision starts returning. Lower values make the contrast gentler.")]
    [Range(0.3f, 1f)] public float eyeEdgeDarkness = 0.72f;
    [Tooltip("A faint full-screen tint that fades away as the eyes open.")]
    [Range(0f, 0.65f)] public float eyeOpeningVeil = 0.28f;

    [Header("Sound")]
    [Tooltip("Changes all sounds in this local Unity player, including 3D vital monitor. Disable for a shared P1/P2 audio output.")]
    public bool fadeListenerVolume = true;
    [Range(0f, 1f)] public float initialSoundFraction = 0.04f;
    [Min(0.1f)] public float soundFadeSeconds = 6f;
    [Tooltip("Optional existing/added Audio Low Pass Filter on the P2 Audio Listener. Leave empty for volume fade only.")]
    public AudioLowPassFilter introLowPass;
    [Range(100f, 5000f)] public float muffledCutoff = 450f;

    public bool IsPlaying { get; private set; }
    public bool HasPlayed { get; private set; }

    private bool ready, pendingBlack, podWasEnabled, healthWasEnabled, oldLock, oldInteracting;
    private bool lidRequested, standing, progressionPaused, finishedRestore;
    private bool[] extraWasEnabled;
    private float elapsed, standElapsed, holdElapsed, eyeOpening, veil;
    private float oldListenerVolume, oldCutoff, originalNearClip;
    private bool oldFilterEnabled, capturedAudio;
    private Vector3 cameraLocalPosition, standStartPosition;
    private Quaternion cameraLocalRotation, standStartRotation;
    private const float Epsilon = 0.001f;
    private const int EyeMaskResolution = 512;
    private Texture2D eyeMask;
    private Color32[] eyeMaskPixels;
    private float lastMaskOpening = -1f, lastMaskFeather = -1f, lastMaskDarkness = -1f;

    private void Reset()
    {
        playerController = GetComponent<P2FirstPersonController>();
        playerCamera = GetComponentInChildren<Camera>(true);
        gameFlow = GetComponent<P2GameFlow>();
        interactor = GetComponent<P2Interactor>();
        health = GetComponent<P2HealthDriver>();
        progression = GetComponent<P2InfectionProgression>();
    }

    private void Awake()
    {
        if (!playerController) playerController = GetComponent<P2FirstPersonController>();
        if (!playerCamera && playerController) playerCamera = playerController.GetComponentInChildren<Camera>();
        if (!gameFlow && playerController) gameFlow = playerController.GetComponent<P2GameFlow>();
        if (!interactor && playerController) interactor = playerController.GetComponent<P2Interactor>();
        if (!health && playerController) health = playerController.GetComponent<P2HealthDriver>();
        if (!progression && playerController) progression = playerController.GetComponent<P2InfectionProgression>();
        if (!lid && medPod) lid = medPod.GetComponent<P2MedPodLid>();
        ready = playerController && playerCamera && medPod && lid && lyingEyePoint && sitEyePoint && bedsideEyePoint;
        if (!ready)
        {
            Debug.LogError("[P2WakeUp] Assign Player Controller, Player Camera, MedPod, Lid and all three eye points.", this);
            enabled = false;
            return;
        }
        // A separate opening scene often loads P2 with no additional title.
        pendingBlack = playOnStart && (!gameFlow || !gameFlow.showTitle);
    }

    private void LateUpdate()
    {
        if (!ready) return;
        if (!IsPlaying)
        {
            if (playOnStart && !HasPlayed && (!gameFlow || (gameFlow.Started && !gameFlow.Ended)))
                BeginIntro();
            if (!IsPlaying) return;
        }

        if (gameFlow && gameFlow.Ended) { Restore(false); return; }
        float dt = Time.deltaTime;
        elapsed += dt;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        float eyesEnd = blackSeconds + openEyesSeconds;
        float lookEnd = eyesEnd + lookAroundSeconds;
        eyeOpening = Ease(Mathf.InverseLerp(blackSeconds, eyesEnd, elapsed));
        veil = eyeOpeningVeil * (1f - eyeOpening);
        ApplySound(Ease(elapsed / Mathf.Max(Epsilon, soundFadeSeconds)));

        if (!lidRequested && elapsed >= eyesEnd)
        {
            lidRequested = true;
            lid.Open();
        }

        if (!standing)
        {
            float lookT = Mathf.Clamp01((elapsed - eyesEnd) / Mathf.Max(Epsilon, lookAroundSeconds));
            // A gentle left then right glance, returning exactly to the authored lying pose.
            float yaw = Mathf.Sin(lookT * 2f * Mathf.PI) * glanceYaw * -1f;
            float pitch = Mathf.Sin(lookT * Mathf.PI) * glancePitch;
            float breath = Mathf.Sin(elapsed * 1.8f) * 0.003f * eyeOpening;
            playerCamera.transform.SetPositionAndRotation(
                lyingEyePoint.position + lyingEyePoint.up * breath,
                lyingEyePoint.rotation * Quaternion.Euler(pitch, yaw, 0f));
            playerCamera.nearClipPlane = lyingNearClip;

            if (elapsed < lookEnd) return;
            holdElapsed += dt;
            if (!lid.IsOpen && holdElapsed < lidWaitLimit) return;
            standing = true;
            standStartPosition = playerCamera.transform.position;
            standStartRotation = playerCamera.transform.rotation;
            return;
        }

        standElapsed += dt;
        float t = Mathf.Clamp01(standElapsed / Mathf.Max(Epsilon, standUpSeconds));
        GetGameplayPose(out Vector3 endPos, out Quaternion endRot);
        // Existing MedPod short exit route: lying -> sit -> bedside -> live FPS eye.
        if (t < 0.42f)
            SetPose(standStartPosition, standStartRotation, sitEyePoint.position, sitEyePoint.rotation, t / 0.42f);
        else if (t < 0.75f)
            SetPose(sitEyePoint.position, sitEyePoint.rotation, bedsideEyePoint.position, bedsideEyePoint.rotation, (t - 0.42f) / 0.33f);
        else
            SetPose(bedsideEyePoint.position, bedsideEyePoint.rotation, endPos, endRot, (t - 0.75f) / 0.25f);

        playerCamera.nearClipPlane = Mathf.Lerp(lyingNearClip, originalNearClip, t);
        if (t >= 1f) Restore(true);
    }

    // Public for optional UnityEvent/manual start instead of playOnStart.
    public void BeginIntro()
    {
        if (!ready || !isActiveAndEnabled || HasPlayed || IsPlaying || medPod.IsBusy ||
            (gameFlow && gameFlow.Ended)) return;

        HasPlayed = true;
        IsPlaying = true;
        finishedRestore = false;
        eyeOpening = veil = 0f;
        elapsed = standElapsed = holdElapsed = 0f;
        standing = lidRequested = false;
        pendingBlack = false;

        cameraLocalPosition = playerCamera.transform.localPosition;
        cameraLocalRotation = playerCamera.transform.localRotation;
        originalNearClip = playerCamera.nearClipPlane;
        oldInteracting = playerController.IsInteracting;
        oldLock = interactor && interactor.Locked;
        podWasEnabled = medPod.enabled;
        healthWasEnabled = health && health.enabled;

        // No treatment session is started: no treatment events or infection recovery.
        medPod.enabled = false;
        lid.ForceClosed();
        playerController.SetInteractionMode(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (interactor) interactor.Locked = true;
        if (health) health.enabled = false;
        if (progression) { progression.SetTreatmentPaused(true); progressionPaused = true; }

        extraWasEnabled = new bool[extraPauseDuringIntro == null ? 0 : extraPauseDuringIntro.Length];
        for (int i = 0; i < extraWasEnabled.Length; i++)
        {
            Behaviour b = extraPauseDuringIntro[i];
            if (!b || b == this || b == playerController || b == playerCamera || b == health ||
                b == medPod || b == lid || b == interactor || b == gameFlow || b == progression) continue;
            extraWasEnabled[i] = b.enabled;
            b.enabled = false;
        }

        oldListenerVolume = AudioListener.volume;
        if (introLowPass)
        {
            oldCutoff = introLowPass.cutoffFrequency;
            oldFilterEnabled = introLowPass.enabled;
            introLowPass.enabled = true;
        }
        capturedAudio = true;
        ApplySound(0f);
        playerCamera.transform.SetPositionAndRotation(lyingEyePoint.position, lyingEyePoint.rotation);
        playerCamera.nearClipPlane = lyingNearClip;
    }

    private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

    private void SetPose(Vector3 from, Quaternion fromRot, Vector3 to, Quaternion toRot, float t)
    {
        t = Ease(t);
        playerCamera.transform.SetPositionAndRotation(Vector3.Lerp(from, to, t), Quaternion.Slerp(fromRot, toRot, t));
    }

    private void GetGameplayPose(out Vector3 position, out Quaternion rotation)
    {
        Transform p = playerCamera.transform.parent;
        position = p ? p.TransformPoint(cameraLocalPosition) : cameraLocalPosition;
        rotation = p ? p.rotation * cameraLocalRotation : cameraLocalRotation;
    }

    private void ApplySound(float t)
    {
        if (!capturedAudio) return;
        if (fadeListenerVolume)
            AudioListener.volume = oldListenerVolume * Mathf.Lerp(initialSoundFraction, 1f, t);
        if (introLowPass)
            introLowPass.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Clamp(muffledCutoff, 10f, 22000f)),
                Mathf.Log(Mathf.Clamp(oldFilterEnabled ? oldCutoff : 22000f, 10f, 22000f)), t));
    }

    // A continuous alpha gradient replaces the hard rectangles and the old 18px feather.
    // The center becomes visible first and the dark outer regions gradually lighten.
    private void UpdateEyeMask(float opening)
    {
        float feather = Mathf.Clamp(eyeEdgeFeather, 0.04f, 0.75f);
        float darkness = Mathf.Clamp01(eyeEdgeDarkness);
        if (!eyeMask)
        {
            eyeMask = new Texture2D(1, EyeMaskResolution, TextureFormat.RGBA32, false);
            eyeMask.name = "P2_WakeUp_SoftEyeMask";
            eyeMask.wrapMode = TextureWrapMode.Clamp;
            eyeMask.filterMode = FilterMode.Bilinear;
            eyeMaskPixels = new Color32[EyeMaskResolution];
            lastMaskOpening = -1f;
        }

        if (Mathf.Approximately(lastMaskOpening, opening) &&
            Mathf.Approximately(lastMaskFeather, feather) &&
            Mathf.Approximately(lastMaskDarkness, darkness))
            return;

        // Extend the moving edge past both ends so closed = fully opaque and
        // open = fully transparent, without an abrupt jump at either endpoint.
        float edge = Mathf.Lerp(-feather, 1f + feather, opening);
        float outerOpacity = Mathf.Lerp(1f, darkness, Ease(opening * 2f));
        for (int i = 0; i < EyeMaskResolution; i++)
        {
            float y = i / (EyeMaskResolution - 1f);
            float distanceFromCenter = Mathf.Abs(y - 0.5f) * 2f;
            float gradient = Ease(Mathf.InverseLerp(edge - feather, edge + feather, distanceFromCenter));
            eyeMaskPixels[i] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(255f * gradient * outerOpacity));
        }

        eyeMask.SetPixels32(eyeMaskPixels);
        eyeMask.Apply(false, false);
        lastMaskOpening = opening;
        lastMaskFeather = feather;
        lastMaskDarkness = darkness;
    }

    private void OnGUI()
    {
        if (!pendingBlack && !IsPlaying) return;
        if (Event.current.type != EventType.Repaint) return;
        int previousDepth = GUI.depth;
        Color previousColor = GUI.color;
        GUI.depth = -10000;

        float opening = IsPlaying ? Mathf.Clamp01(eyeOpening) : 0f;
        Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);

        if (opening <= 0f)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
        }
        else if (opening < 1f)
        {
            UpdateEyeMask(opening);
            GUI.color = Color.white;
            GUI.DrawTexture(screen, eyeMask, ScaleMode.StretchToFill, true);

            if (veil > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(veil));
                GUI.DrawTexture(screen, Texture2D.whiteTexture);
            }
        }
        GUI.color = previousColor;
        GUI.depth = previousDepth;
    }

    private void Restore(bool completed)
    {
        if (finishedRestore || !IsPlaying) return;
        finishedRestore = true;
        IsPlaying = false;
        pendingBlack = false;

        if (playerCamera)
        {
            playerCamera.transform.localPosition = cameraLocalPosition;
            playerCamera.transform.localRotation = cameraLocalRotation;
            playerCamera.nearClipPlane = originalNearClip;
        }
        if (capturedAudio)
        {
            if (fadeListenerVolume) AudioListener.volume = oldListenerVolume;
            if (introLowPass)
            {
                introLowPass.cutoffFrequency = oldCutoff;
                introLowPass.enabled = oldFilterEnabled;
            }
            capturedAudio = false;
        }

        if (lid && closeLidAfterExit) lid.Close();
        bool ending = gameFlow && gameFlow.Ended;
        if (progressionPaused && progression) progression.SetTreatmentPaused(false);
        progressionPaused = false;
        if (ending) return; // Endings own movement, interaction and health.

        // Release control before re-enabling interaction components.
        if (playerController) playerController.SetInteractionMode(completed ? false : oldInteracting);
        if (interactor) interactor.Locked = completed ? false : oldLock;
        if (health) health.enabled = healthWasEnabled;
        if (medPod) medPod.enabled = podWasEnabled;
        if (extraWasEnabled != null)
            for (int i = 0; i < extraWasEnabled.Length; i++)
                if (extraWasEnabled[i] && extraPauseDuringIntro[i])
                    extraPauseDuringIntro[i].enabled = true;
    }

    private void OnDestroy()
    {
        if (eyeMask) Destroy(eyeMask);
        eyeMask = null;
        eyeMaskPixels = null;
    }

    private void OnDisable()
    {
        pendingBlack = false;
        Restore(false);
    }
}
