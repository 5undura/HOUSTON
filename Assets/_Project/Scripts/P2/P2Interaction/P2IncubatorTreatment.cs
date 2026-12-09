using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Add only to incubator objects (next to P2Interactable).
// Session phases: entry camera path -> 5..9s device preparation -> 8s treatment
// -> remain reclined until ESC -> reverse path. Growth is paused until full exit.
[RequireComponent(typeof(P2Interactable))]
public class P2IncubatorTreatment : P2InteractionExtension
{
    public enum EntryReaction { None, HeadShake, Cough, HeavyHesitation }
    public enum TreatmentState { Inactive, Entering, Preparing, Treating, Completed, Leaving }

    [Header("References")]
    [SerializeField] private P2InfectionStatus infection;
    [SerializeField] private P2InfectionProgression progression;
    [SerializeField] private Slider treatmentProgressSlider;
    [SerializeField] private Slider devicePreparationSlider;

    [Header("Time: Device Preparation / Treatment / Camera Motion are Separate")]
    [Min(0.1f)] public float healthyPreparationSeconds = 5f;
    [Min(0.1f)] public float infectedPreparationSeconds = 9f;
    [Tooltip("Higher value: preparation time grows more strongly near high infection.")]
    [Range(1f, 3f)] public float preparationInfectionExponent = 1.8f;
    [Min(0.1f)] public float treatmentSeconds = 8f;
    [Tooltip("Movement to the bed, not the 5..9s preparation interval.")]
    [Min(0.25f)] public float enterCameraSeconds = 2.8f;
    [Min(0.25f)] public float exitCameraSeconds = 2.4f;

    [Header("Mouse Look While Entering / Reclined / Exiting")]
    [Range(0.05f, 1f)] public float mouseLookMultiplier = 0.40f;
    [Range(5f, 75f)] public float maxRelativeYaw = 30f;
    [Range(5f, 60f)] public float maxRelativePitch = 22f;

    [Header("Infected Entry Reactions: At Most One, At Most 2 Seconds")]
    [Range(0f, 1f)] public float extraMotionChanceAt100 = 0.80f;
    [Range(0.1f, 2f)] public float extraMotionMinSeconds = 0.75f;
    [Range(0.1f, 2f)] public float extraMotionMaxSeconds = 1.8f;
    [Range(1f, 3f)] public float extraMotionInfectionExponent = 1.65f;
    [Range(0f, 10f)] public float headShakeDegrees = 3.2f;
    [Range(0f, 10f)] public float coughTiltDegrees = 4f;
    [Range(0f, 1f)] public float heavyPauseBlur = 0.85f;

    [Header("Recovery")]
    [Tooltip("On = recover to Target Infection. Off = reduce by Reduction Per Session.")]
    public bool restoreTowardTarget = true;
    [Range(0f, 100f)] public float targetInfectionLevel = 0f;
    [Range(0f, 100f)] public float reductionPerSession = 75f;
    public bool awardPuzzleCompletionFlag = false;

    [Header("Events for Future Door / Sound / Model Animations")]
    public UnityEvent onPreparationStarted;
    public UnityEvent onPreparationFinished;
    public UnityEvent onTreatmentStarted;
    public UnityEvent onTreatmentFinished;
    public UnityEvent onTreatmentInterrupted;
    public UnityEvent onCough;
    public UnityEvent onHeadShake;
    public UnityEvent onHeavyHesitation;

    private P2Interactable owner;
    private TreatmentState state = TreatmentState.Inactive;
    private float initialInfection;
    private float targetInfection;
    private float preparationElapsed;
    private float treatmentElapsed;
    private float preparationDuration;
    private bool entryEventSent;
    private EntryReaction entryReaction;
    private float extraDuration;

    public TreatmentState State => state;
    public bool IsSessionActive => state != TreatmentState.Inactive;
    public float PreparationDuration => preparationDuration;
    public EntryReaction SelectedEntryReaction => entryReaction;
    public bool HasExtraEntryReaction => entryReaction != EntryReaction.None;
    public float ExtraEntryReactionSeconds => extraDuration;
    public float PreparationProgress => Mathf.Clamp01(preparationElapsed / Mathf.Max(0.1f, preparationDuration));
    public float TreatmentProgress => Mathf.Clamp01(treatmentElapsed / Mathf.Max(0.1f, treatmentSeconds));

    private void Awake()
    {
        owner = GetComponent<P2Interactable>();
        if (infection == null) infection = FindFirstObjectByType<P2InfectionStatus>();
        if (progression == null) progression = FindFirstObjectByType<P2InfectionProgression>();
        RefreshUI();
    }

    // Run before the shared interaction manager calculates its entry-camera path.
    public void PrepareSession(float infection01)
    {
        float strength = Mathf.Pow(Mathf.Clamp01(infection01), preparationInfectionExponent);
        preparationDuration = Mathf.Lerp(healthyPreparationSeconds, infectedPreparationSeconds, strength);
        entryReaction = EntryReaction.None;
        extraDuration = 0f;
        entryEventSent = false;
        // Mildly infected players are not forced into a coughing/shaking animation.
        float chance = extraMotionChanceAt100 * Mathf.Pow(Mathf.Clamp01(infection01), extraMotionInfectionExponent);
        if (Random.value < chance)
        {
            float kind = Random.value;
            entryReaction = kind < 0.34f ? EntryReaction.HeadShake :
                            kind < 0.68f ? EntryReaction.Cough : EntryReaction.HeavyHesitation;
            float low = Mathf.Min(extraMotionMinSeconds, extraMotionMaxSeconds);
            float high = Mathf.Max(extraMotionMinSeconds, extraMotionMaxSeconds);
            extraDuration = Mathf.Clamp(Random.Range(low, high), 0.1f, 2f);
        }
    }

    public void NotifyEntryReactionStarted()
    {
        if (entryEventSent || entryReaction == EntryReaction.None) return;
        entryEventSent = true;
        if (entryReaction == EntryReaction.HeadShake) onHeadShake?.Invoke();
        else if (entryReaction == EntryReaction.Cough) onCough?.Invoke();
        else onHeavyHesitation?.Invoke();
    }

    public void GetEntryReactionPose(float normalizedTime, out Vector3 positionOffset,
        out Vector3 angleOffset, out float blur)
    {
        positionOffset = Vector3.zero;
        angleOffset = Vector3.zero;
        blur = 0f;
        if (entryReaction == EntryReaction.None) return;
        float t = Mathf.Clamp01(normalizedTime);
        float envelope = Mathf.Sin(Mathf.PI * t); // continuous: starts/ends at zero
        if (entryReaction == EntryReaction.HeadShake)
        {
            angleOffset.y = Mathf.Sin(t * Mathf.PI * 7f) * envelope * headShakeDegrees;
            angleOffset.z = Mathf.Sin(t * Mathf.PI * 7f) * envelope * headShakeDegrees * 0.3f;
            blur = 0.26f * envelope;
        }
        else if (entryReaction == EntryReaction.Cough)
        {
            float doublePulse = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 5f)) * envelope;
            angleOffset.x = coughTiltDegrees * doublePulse;
            positionOffset = new Vector3(0f, -0.023f * doublePulse, 0.013f * doublePulse);
            blur = 0.35f * doublePulse;
        }
        else
        {
            angleOffset.x = 1.2f * envelope;
            positionOffset = new Vector3(0f, -0.035f * envelope, 0f);
            blur = heavyPauseBlur * envelope;
        }
    }

    public override void OnFocusBegin(P2Interactable focusedObject)
    {
        state = TreatmentState.Entering;
        preparationElapsed = 0f;
        treatmentElapsed = 0f;
        if (progression != null) progression.SetTreatmentPaused(true);
        RefreshUI();
    }

    public override void OnFocusReady(P2Interactable focusedObject)
    {
        if (state != TreatmentState.Entering) return;
        state = TreatmentState.Preparing;
        onPreparationStarted?.Invoke();
    }

    public override void OnFocusUpdate(P2Interactable focusedObject, float dt, float infection01)
    {
        if (infection == null) return;
        if (state == TreatmentState.Preparing)
        {
            preparationElapsed = Mathf.Min(preparationDuration, preparationElapsed + Mathf.Max(0f, dt));
            if (preparationElapsed >= preparationDuration)
            {
                onPreparationFinished?.Invoke();
                BeginTreatment();
            }
        }
        else if (state == TreatmentState.Treating)
        {
            treatmentElapsed += Mathf.Max(0f, dt);
            float ratio = TreatmentProgress;
            infection.SetInfection(Mathf.Lerp(initialInfection, targetInfection,
                Mathf.SmoothStep(0f, 1f, ratio)));
            if (ratio >= 1f)
            {
                state = TreatmentState.Completed;
                onTreatmentFinished?.Invoke();
                if (awardPuzzleCompletionFlag && owner != null) owner.CompleteInteraction();
            }
        }
        RefreshUI();
    }

    private void BeginTreatment()
    {
        if (infection == null || state != TreatmentState.Preparing) return;
        initialInfection = infection.Level;
        targetInfection = restoreTowardTarget
            ? Mathf.Min(initialInfection, targetInfectionLevel)
            : Mathf.Max(0f, initialInfection - reductionPerSession);
        state = TreatmentState.Treating;
        treatmentElapsed = 0f;
        onTreatmentStarted?.Invoke();
    }

    public override void OnFocusEnd(P2Interactable focusedObject)
    {
        // Called BEFORE exit animation; infection growth remains paused until player stands up.
        bool interrupted = state == TreatmentState.Preparing || state == TreatmentState.Treating;
        state = TreatmentState.Leaving;
        if (interrupted) onTreatmentInterrupted?.Invoke();
    }

    // Shared interaction manager invokes this AFTER the reverse standing-up path finishes.
    public void NotifyFullyExited()
    {
        state = TreatmentState.Inactive;
        if (progression != null) progression.SetTreatmentPaused(false);
        entryReaction = EntryReaction.None;
        entryEventSent = false;
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (devicePreparationSlider != null)
        {
            devicePreparationSlider.minValue = 0f;
            devicePreparationSlider.maxValue = 1f;
            devicePreparationSlider.value = PreparationProgress;
        }
        if (treatmentProgressSlider != null)
        {
            treatmentProgressSlider.minValue = 0f;
            treatmentProgressSlider.maxValue = 1f;
            treatmentProgressSlider.value = TreatmentProgress;
        }
    }

    private void OnDisable()
    {
        if (progression != null) progression.SetTreatmentPaused(false);
        state = TreatmentState.Inactive;
    }
}
