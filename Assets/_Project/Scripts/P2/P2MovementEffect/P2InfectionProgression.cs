using UnityEngine;
using UnityEngine.Events;

// Attach to P2_Player next to P2InfectionStatus.
// Adds infection over time; does NOT replace the existing status or debug UI.
[RequireComponent(typeof(P2InfectionStatus))]
public class P2InfectionProgression : MonoBehaviour
{
    [Header("Basic Infection Growth")]
    [SerializeField] private P2InfectionStatus infection;
    [Tooltip("At multiplier 1.0, infection grows from 0 to 100 in this many seconds.")]
    [Min(1f)] public float secondsFromZeroToFull = 120f;
    public bool enableGrowth = true;

    [Header("Story Event Multiplier")]
    [Tooltip("1.0 = normal, 1.5 = 50% faster, 2.0 = twice as fast. Can be changed by UnityEvent.")]
    [Min(0f)] public float eventSpeedMultiplier = 1f;

    [Header("Optional Infection Max Event")]
    public UnityEvent onInfectionReachedMax;

    private bool pausedByTreatment;
    private bool maxReachedEventSent;

    public float InfectionPerSecond =>
        100f / Mathf.Max(1f, secondsFromZeroToFull) * Mathf.Max(0f, eventSpeedMultiplier);

    public float SecondsToFullAtCurrentRate
    {
        get
        {
            if (infection == null || InfectionPerSecond <= 0f) return float.PositiveInfinity;
            return Mathf.Max(0f, 100f - infection.Level) / InfectionPerSecond;
        }
    }

    private void Awake()
    {
        if (infection == null) infection = GetComponent<P2InfectionStatus>();
        if (infection == null)
        {
            Debug.LogError("P2InfectionProgression needs P2InfectionStatus.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (infection == null) return;

        if (infection.Level >= 100f - 0.0001f)
        {
            if (!maxReachedEventSent)
            {
                maxReachedEventSent = true;
                onInfectionReachedMax?.Invoke();
            }
            return;
        }
        maxReachedEventSent = false;

        if (!enableGrowth || pausedByTreatment) return;
        infection.AddInfection(InfectionPerSecond * Time.deltaTime);

        // Fire the threshold event in the same frame we first reach 100%.
        if (infection.Level >= 100f - 0.0001f && !maxReachedEventSent)
        {
            maxReachedEventSent = true;
            onInfectionReachedMax?.Invoke();
        }
    }

    // Bind this directly from a puzzle's UnityEvent or Timeline signal receiver.
    public void SetEventSpeedMultiplier(float value)
    {
        eventSpeedMultiplier = Mathf.Max(0f, value);
    }

    public void MultiplyEventSpeed(float factor)
    {
        eventSpeedMultiplier = Mathf.Max(0f, eventSpeedMultiplier * Mathf.Max(0f, factor));
    }

    public void ResetEventSpeed()
    {
        eventSpeedMultiplier = 1f;
    }

    public void SetGrowthEnabled(bool value)
    {
        enableGrowth = value;
    }

    // Separate pause reason: the incubator disables only its own growth suppression.
    public void SetTreatmentPaused(bool value)
    {
        pausedByTreatment = value;
    }

    private void OnDisable()
    {
        pausedByTreatment = false;
    }

    private void OnValidate()
    {
        secondsFromZeroToFull = Mathf.Max(1f, secondsFromZeroToFull);
        eventSpeedMultiplier = Mathf.Max(0f, eventSpeedMultiplier);
    }
}
