using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Optional independent interaction owners (MedPod, custom UI, etc.) implement this.
public interface IP2CollapseInterruptible
{
    void InterruptForCollapse(P2FirstPersonController owner);
}

[DefaultExecutionOrder(1500)] // after gameplay camera, focus manager (500), MedPod (800)
[DisallowMultipleComponent]
[RequireComponent(typeof(P2FirstPersonController), typeof(P2InfectionStatus), typeof(CharacterController))]
public sealed class P2InfectionCollapse : MonoBehaviour
{
    public enum Phase { Normal, Falling, Crawling, Recovering, Dying, Dead }
    [Header("References (auto when on P2_Player)")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private P2InteractionManager interactionManager;
    [SerializeField] private P2CameraEffects cameraEffects;

    [Header("Timing")]
    [Min(0.1f)] public float fullInfectionSeconds = 10f;
    [Min(0.2f)] public float fallSeconds = 1.0f;
    [Min(0f)] public float interruptedReturnSeconds = 0.40f;
    [Min(0.1f)] public float crawlSeconds = 5f;
    [Min(0.2f)] public float recoverSeconds = 1.25f;
    [Min(0.1f)] public float deathFadeSeconds = 1.15f;
    [Min(1)] public int fatalCollapseNumber = 3;

    [Header("Crawl / camera (standing collider is unchanged)")]
    [Min(0.12f)] public float eyeHeightAboveFeet = 0.32f;
    [Min(0.3f)] public float strokePeriod = 1.2f;
    [Min(0.05f)] public float strokePeakSpeed = 0.85f;
    [Range(0.05f, 1f)] public float crawlMouseMultiplier = 0.20f;
    [Range(0f, 35f)] public float crawlRollDegrees = 11f;
    [Range(0f, 30f)] public float fallRollDegrees = 25f;
    [Range(25f, 90f)] public float crawlFov = 47f;
    [Range(0.01f, 0.2f)] public float cameraSafetyRadius = 0.075f;
    public LayerMask cameraCollisionLayers = ~0;

    [Header("Independent URP volume")]
    [Range(0, 31)] public int volumeLayer = 0;
    public float volumePriority = 1000f;
    [Range(0f, 1f)] public float tunnelVision = 0.72f;
    [Range(0f, 1f)] public float chromaticStrength = 0.32f;
    [Range(-100f, 0f)] public float desaturation = -65f;
    [Range(-3f, 0f)] public float exposure = -0.75f;
    public bool showDeathBlackScreen = true;
    public bool showDebugStatus = false;

    [Header("Optional events / sound / game over")]
    public UnityEvent onCollapseStarted;
    public UnityEvent onCrawlStarted;
    public UnityEvent onStroke;
    public UnityEvent onRecovered;
    public UnityEvent onDeath;
    [Tooltip("For extra custom interactions not using P2InteractionManager or IP2CollapseInterruptible. Close their UI and stop their camera coroutines here.")]
    public UnityEvent onInterruptOtherInteraction;

    public Phase CurrentPhase { get; private set; } = Phase.Normal;
    public int CollapseCount { get; private set; }
    public float FullInfectionElapsed { get; private set; }
    public bool IsDead => CurrentPhase == Phase.Dead;
    public bool IsCollapsing => CurrentPhase != Phase.Normal;

    private P2FirstPersonController movement;
    private P2InfectionStatus infection;
    private CharacterController body;
    private Transform eye;
    private Transform eyeParent;
    private Vector3 normalLocalPosition;
    private Quaternion normalLocalRotation;
    private float normalNear, normalFov;
    private Vector3 entryPosition, recoverStartPosition;
    private Quaternion entryRotation, recoverStartRotation;
    private float entryFov, entryNear, recoverStartFov;
    private float phaseTime, handoffSeconds, fade, leanSide = 1f;
    private int lastStroke = -1;
    private float strokeBlend;
    private bool initialized;
    private Volume volume;
    private VolumeProfile profile;
    private Vignette vignette;
    private ColorAdjustments color;
    private ChromaticAberration chromatic;
    private readonly RaycastHit[] cameraHits = new RaycastHit[32];

    private void Awake()
    {
        movement = GetComponent<P2FirstPersonController>();
        infection = GetComponent<P2InfectionStatus>();
        body = GetComponent<CharacterController>();
        if (!playerCamera) playerCamera = GetComponentInChildren<Camera>();
        if (!interactionManager) interactionManager = GetComponent<P2InteractionManager>();
        if (!cameraEffects) cameraEffects = GetComponent<P2CameraEffects>();
        if (!playerCamera || !playerCamera.transform.parent)
        {
            Debug.LogError("P2InfectionCollapse: assign the gameplay camera under EffectPivot.", this);
            enabled = false;
            return;
        }
        eye = playerCamera.transform;
        eyeParent = eye.parent;
        normalLocalPosition = eye.localPosition;
        normalLocalRotation = eye.localRotation;
        normalNear = playerCamera.nearClipPlane;
        normalFov = playerCamera.fieldOfView;
        CreateVolume();
        initialized = true;
    }

    private void CreateVolume()
    {
        // Do not alter infection DOF / Vignette profiles or their weights.
        GameObject go = new GameObject("P2_Collapse_RuntimeVolume");
        go.transform.SetParent(transform, false);
        go.layer = volumeLayer;
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = volumePriority;
        volume.weight = 0f;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = profile;
        var dof = profile.Add<DepthOfField>(false);
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(0.05f);
        dof.gaussianEnd.Override(0.40f);
        dof.gaussianMaxRadius.Override(1.5f);
        dof.highQualitySampling.Override(true);
        vignette = profile.Add<Vignette>(false);
        vignette.color.Override(new Color(0.015f, 0.008f, 0.008f));
        vignette.intensity.Override(tunnelVision);
        vignette.smoothness.Override(0.95f);
        vignette.rounded.Override(false);
        chromatic = profile.Add<ChromaticAberration>(false);
        chromatic.intensity.Override(chromaticStrength);
        color = profile.Add<ColorAdjustments>(false);
        color.saturation.Override(desaturation);
        color.postExposure.Override(exposure);
    }

    private void LateUpdate()
    {
        if (!initialized) return;
        float dt = Time.deltaTime;
        if (CurrentPhase == Phase.Normal)
        {
            // Only consecutive time at 100 counts; recovery cancels the countdown.
            FullInfectionElapsed = infection.Level >= 100f ? FullInfectionElapsed + dt : 0f;
            if (FullInfectionElapsed >= fullInfectionSeconds) BeginCollapse();
            else return;
            dt = 0f; // first visible frame matches the camera pose captured above
        }
        phaseTime += dt;
        switch (CurrentPhase)
        {
            case Phase.Falling: TickFall(); break;
            case Phase.Crawling: TickCrawl(dt); break;
            case Phase.Recovering: TickRecover(); break;
            case Phase.Dying: TickDying(); break;
            case Phase.Dead: TickDead(); break;
        }
    }

    private void BeginCollapse()
    {
        CollapseCount++;
        FullInfectionElapsed = 0f;
        phaseTime = 0f;
        fade = 0f;
        lastStroke = -1;
        strokeBlend = 0f;
        leanSide = CollapseCount % 2 == 0 ? -1f : 1f;
        // Snapshot the ACTUAL visible pose before any cleanup resets the camera.
        entryPosition = eye.position;
        entryRotation = eye.rotation;
        entryFov = playerCamera.fieldOfView;
        entryNear = playerCamera.nearClipPlane;
        bool wasInteracting = movement.IsInteracting || (interactionManager && interactionManager.IsInFocusMode);
        handoffSeconds = wasInteracting ? interruptedReturnSeconds : 0f;
        CurrentPhase = Phase.Falling;
        movement.SetCollapseControl(true);
        if (interactionManager) interactionManager.AbortForCollapse();
        // Standalone MedPod has its own state machine, unlike ordinary puzzles.
        foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (behaviour is IP2CollapseInterruptible owner) owner.InterruptForCollapse(movement);
        if (wasInteracting) onInterruptOtherInteraction?.Invoke();
        movement.SetInteractionMode(false);
        if (cameraEffects) cameraEffects.SuppressTransientEpisodes();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        onCollapseStarted?.Invoke();
    }

    private Vector3 StandingPosition => eyeParent.TransformPoint(normalLocalPosition);
    private Quaternion StandingRotation => eyeParent.rotation * normalLocalRotation;
    private float StandingFov => cameraEffects ? cameraEffects.GameplayFov : normalFov;
    private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    private Vector3 SafeCameraPosition(Vector3 target)
    {
        Vector3 origin = StandingPosition;
        Vector3 delta = target - origin;
        float distance = delta.magnitude;
        if (distance < 0.0001f) return target;
        Vector3 direction = delta / distance;
        int count = Physics.SphereCastNonAlloc(origin, cameraSafetyRadius, direction,
            cameraHits, distance, cameraCollisionLayers, QueryTriggerInteraction.Ignore);
        // NonAlloc results are unordered; fall back if the fixed buffer was filled.
        RaycastHit[] hits = cameraHits;
        if (count == cameraHits.Length)
        {
            hits = Physics.SphereCastAll(origin, cameraSafetyRadius, direction, distance, cameraCollisionLayers, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }
        float safeDistance = distance;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (!hit.collider || hit.collider.transform.IsChildOf(transform)) continue;
            safeDistance = Mathf.Min(safeDistance, Mathf.Max(0f, hit.distance - 0.025f));
        }
        return origin + direction * safeDistance;
    }

    private void LowPose(float time, float stroke, float side, out Vector3 pos, out Quaternion rot)
    {
        float breath = Mathf.Sin(time * 7.4f);
        float wobble = Mathf.Sin(time * 3.2f);
        Vector3 standing = StandingPosition;
        Vector3 target = standing;
        target.y = Mathf.Min(standing.y, body.bounds.min.y + eyeHeightAboveFeet
            + 0.012f * breath + 0.042f * stroke);
        target += transform.right * (0.012f * wobble + side * 0.045f * stroke);
        target += transform.forward * (0.025f * stroke);
        pos = SafeCameraPosition(target);
        // Body yaw remains free during crawling. Limit vertical look in the rendered pose.
        float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, (Quaternion.Inverse(transform.rotation) * StandingRotation).eulerAngles.x), -65f, 65f);
        rot = transform.rotation * Quaternion.Euler(7f + pitch * 0.65f - 5f * stroke + 1.4f * breath,
            side * 2.0f * stroke, leanSide * 4f + side * crawlRollDegrees * stroke + 1.5f * wobble);
    }

    private void SetView(Vector3 position, Quaternion rotation, float fov, float near)
    {
        eye.SetPositionAndRotation(position, rotation);
        playerCamera.fieldOfView = Mathf.Clamp(fov, 20f, 110f);
        playerCamera.nearClipPlane = Mathf.Max(0.01f, near);
    }

    private void TickFall()
    {
        if (phaseTime < handoffSeconds)
        {
            // Focus cameras can be far from the physical player. Mask the rapid handoff
            // with a brief vision dropout, then fall from the actual player's body.
            float h = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, handoffSeconds));
            float u = Ease(Mathf.InverseLerp(0.32f, 0.68f, h));
            SetView(Vector3.Lerp(entryPosition, StandingPosition, u),
                Quaternion.Slerp(entryRotation, StandingRotation, u),
                Mathf.Lerp(entryFov, StandingFov, u), Mathf.Lerp(entryNear, normalNear, u));
            fade = Mathf.Min(Ease(h / 0.32f), 1f - Ease((h - 0.68f) / 0.32f));
            SetEffects(Mathf.Lerp(0f, 0.55f, u));
            return;
        }
        float f = Mathf.Clamp01((phaseTime - handoffSeconds) / Mathf.Max(0.01f, fallSeconds));
        float drop = Ease(Mathf.InverseLerp(0.10f, 0.88f, f));
        float kneel = Mathf.Sin(Mathf.PI * f);
        LowPose(0f, 0f, leanSide, out Vector3 low, out Quaternion lowRot);
        Vector3 start = handoffSeconds > 0f ? StandingPosition : entryPosition;
        Quaternion startRot = handoffSeconds > 0f ? StandingRotation : entryRotation;
        float startFov = handoffSeconds > 0f ? StandingFov : entryFov;
        Vector3 target = Vector3.Lerp(start, low, drop) + transform.right * (leanSide * 0.045f * kneel);
        Quaternion rot = Quaternion.Slerp(startRot, lowRot, drop) * Quaternion.Euler(17f * kneel, 0f, leanSide * fallRollDegrees * kneel);
        float impact = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.75f, 1f, f));
        SetView(SafeCameraPosition(target), rot, Mathf.Lerp(startFov, crawlFov, Ease(f)), Mathf.Lerp(handoffSeconds > 0f ? normalNear : entryNear, Mathf.Min(normalNear, 0.04f), drop));
        fade = 0.24f * impact;
        SetEffects(Mathf.Lerp(handoffSeconds > 0f ? 0.55f : 0f, 1f, Ease(f)));
        if (f < 1f) return;
        phaseTime = 0f;
        fade = 0f;
        if (CollapseCount >= fatalCollapseNumber) { CurrentPhase = Phase.Dying; return; }
        CurrentPhase = Phase.Crawling;
        movement.SetCollapseControl(true, true, 0f, strokePeakSpeed, crawlMouseMultiplier);
        onCrawlStarted?.Invoke();
    }

    private void TickCrawl(float dt)
    {
        float cycle = phaseTime / Mathf.Max(0.01f, strokePeriod);
        int index = Mathf.FloorToInt(cycle);
        float part = cycle - index;
        float activePart = Mathf.InverseLerp(0.12f, 0.68f, part);
        float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * activePart)), 1.5f);
        bool wantsMove = movement.HasMovementInput && Cursor.lockState == CursorLockMode.Locked;
        strokeBlend = Mathf.MoveTowards(strokeBlend, wantsMove ? 1f : 0f, dt * 9f);
        pulse *= strokeBlend;
        float side = (index % 2 == 0 ? 1f : -1f) * leanSide;
        if (pulse > 0.28f && wantsMove && lastStroke != index)
        {
            lastStroke = index;
            onStroke?.Invoke();
        }
        movement.SetCollapseControl(true, true, pulse, strokePeakSpeed, crawlMouseMultiplier);
        LowPose(phaseTime, pulse, side, out Vector3 pos, out Quaternion rot);
        SetView(pos, rot, crawlFov + 1.3f * Mathf.Sin(phaseTime * 4.1f) - 2.0f * pulse, Mathf.Min(normalNear, 0.04f));
        SetEffects(1f);
        fade = 0.06f + 0.08f * (0.5f + 0.5f * Mathf.Sin(phaseTime * 5.4f));
        if (phaseTime < crawlSeconds) return;
        recoverStartPosition = transform.InverseTransformPoint(eye.position);
        recoverStartRotation = Quaternion.Inverse(transform.rotation) * eye.rotation;
        recoverStartFov = playerCamera.fieldOfView;
        phaseTime = 0f;
        CurrentPhase = Phase.Recovering;
        movement.SetCollapseControl(true);
    }

    private void TickRecover()
    {
        float f = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, recoverSeconds));
        // Push off the floor, briefly pause in a crouched posture, then straighten.
        float rise = f < 0.52f ? 0.58f * Ease(f / 0.52f) : 0.58f + 0.42f * Ease((f - 0.52f) / 0.48f);
        float brace = Mathf.Sin(Mathf.PI * f);
        Vector3 target = Vector3.Lerp(transform.TransformPoint(recoverStartPosition), StandingPosition, rise)
            + transform.forward * (0.045f * brace);
        Quaternion rot = Quaternion.Slerp(transform.rotation * recoverStartRotation, StandingRotation, Ease(f))
            * Quaternion.Euler(9f * brace, 0f, -leanSide * 5f * brace);
        SetView(SafeCameraPosition(target), rot, Mathf.Lerp(recoverStartFov, StandingFov, Ease(f)), Mathf.Lerp(Mathf.Min(normalNear, 0.04f), normalNear, Ease(f)));
        SetEffects(1f - Ease(f));
        fade = 0.06f * (1f - Ease(f));
        if (f < 1f) return;
        RestoreView();
        movement.SetCollapseControl(false);
        CurrentPhase = Phase.Normal;
        phaseTime = FullInfectionElapsed = 0f;
        onRecovered?.Invoke();
    }

    private void TickDying()
    {
        float f = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, deathFadeSeconds));
        LowPose(0f, 0f, leanSide, out Vector3 pos, out Quaternion rot);
        SetView(pos, rot * Quaternion.Euler(0f, 0f, leanSide * 15f * Ease(f)), Mathf.Lerp(crawlFov, 35f, Ease(f)), Mathf.Min(normalNear, 0.04f));
        SetEffects(1f);
        fade = Ease(f);
        if (f < 1f) return;
        CurrentPhase = Phase.Dead;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        onDeath?.Invoke(); // exactly once, after the death transition; no global timeScale change
    }

    private void TickDead()
    {
        // Camera stays down even if another component updates its FOV every frame.
        LowPose(0f, 0f, leanSide, out Vector3 pos, out Quaternion rot);
        SetView(pos, rot * Quaternion.Euler(0f, 0f, leanSide * 15f), 35f, Mathf.Min(normalNear, 0.04f));
        SetEffects(1f);
        fade = 1f;
    }

    private void SetEffects(float strength)
    {
        strength = Mathf.Clamp01(strength);
        if (volume) volume.weight = strength;
        if (vignette != null) vignette.intensity.value = Mathf.Clamp01(tunnelVision + 0.055f * Mathf.Sin(phaseTime * 8f) * strength);
        if (chromatic != null) chromatic.intensity.value = Mathf.Clamp01(chromaticStrength + 0.045f * Mathf.Sin(phaseTime * 6f));
        if (color != null) color.postExposure.value = exposure - 0.18f * (0.5f + 0.5f * Mathf.Sin(phaseTime * 7f));
    }

    private void RestoreView()
    {
        eye.localPosition = normalLocalPosition;
        eye.localRotation = normalLocalRotation;
        playerCamera.nearClipPlane = normalNear;
        playerCamera.fieldOfView = StandingFov;
        if (volume) volume.weight = 0f;
        fade = 0f;
    }

    private void OnGUI()
    {
        if (!initialized) return;
        float alpha = showDeathBlackScreen || (CurrentPhase != Phase.Dying && CurrentPhase != Phase.Dead) ? fade : 0f;
        if (alpha > 0f)
        {
            Color oldColor = GUI.color;
            int oldDepth = GUI.depth;
            GUI.depth = -10000;
            GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;
            GUI.depth = oldDepth;
        }
        if (showDebugStatus)
            GUI.Label(new Rect(15f, Screen.height - 48f, 440f, 26f), $"Collapse: {CollapseCount}/{fatalCollapseNumber} | {CurrentPhase} | 100% timer: {FullInfectionElapsed:F1}s");
    }

    private void OnDisable()
    {
        if (!initialized) return;
        if (IsCollapsing && eye && playerCamera) RestoreView();
        if (movement) movement.SetCollapseControl(false);
        if (volume) volume.weight = 0f;
        CurrentPhase = Phase.Normal;
        phaseTime = FullInfectionElapsed = fade = 0f;
    }

    private void OnDestroy()
    {
        if (volume) Destroy(volume.gameObject);
        if (profile) Destroy(profile);
    }
}
