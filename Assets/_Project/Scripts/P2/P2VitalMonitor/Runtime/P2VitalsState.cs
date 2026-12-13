using System;
using System.Collections.Generic;
using UnityEngine;

// Shared source of truth for P2 vital monitor, sound, and future facility lighting.
// Reads the EXISTING P2InfectionStatus; does not alter infection growth or treatment.
[DefaultExecutionOrder(-100)]
public sealed class P2VitalsState : MonoBehaviour
{
    [Header("Existing P2 infection component")]
    [SerializeField] private P2InfectionStatus infectionStatus;

    [Header("Heart rate")]
    [SerializeField, Min(1f)] private float minBpm = 60f;
    [SerializeField, Min(1f)] private float maxBpm = 170f;
    [SerializeField, Range(1f, 3f)] private float infectionCurvePower = 1.6f;
    [SerializeField, Min(0.01f)] private float bpmResponseSeconds = 0.3f;

    [Header("Facility state (modifiable by future events)")]
    [SerializeField, Range(0f, 25f)] private float facilityOxygenPercent = 20.9f;

    [Header("Optional future lighting link")]
    [SerializeField] private float lightEffectStartsAtBpm = 100f;

    public P2InfectionStatus InfectionSource => infectionStatus;
    public float InfectionPercent { get; private set; }
    public float Infection01 => InfectionPercent * 0.01f;
    public float HeartRateBpm { get; private set; } = 60f;
    public float FacilityOxygenPercent => facilityOxygenPercent;
    public float LightingStress01 { get; private set; }
    public float ClockSeconds { get; private set; }
    public float NextBeatTime { get; private set; }
    public IReadOnlyList<float> BeatTimes => beatTimes;

    // Beep and ECG both consume this SAME beat event and timestamp.
    public event Action<float> Beat;
    // Can be consumed by future environment/light controllers without touching this UI.
    public event Action<float, float, float> VitalsChanged;

    private const float BeatHistorySeconds = 12f;
    private readonly List<float> beatTimes = new List<float>(42);
    private float beatPhase;

    public void SetInfectionSource(P2InfectionStatus source) { infectionStatus = source; }

    public void SetFacilityOxygen(float percent)
    {
        facilityOxygenPercent = Mathf.Clamp(percent, 0f, 25f);
    }

    public void AddFacilityOxygen(float delta)
    {
        SetFacilityOxygen(facilityOxygenPercent + delta);
    }

    private void Awake()
    {
        if (infectionStatus == null)
            infectionStatus = FindFirstObjectByType<P2InfectionStatus>();

        InfectionPercent = infectionStatus != null ? infectionStatus.Level : 0f;
        HeartRateBpm = CalculateBpm(InfectionPercent);
        LightingStress01 = CalculateLightingStress(HeartRateBpm);
        NextBeatTime = 60f / HeartRateBpm;
        if (infectionStatus == null)
            Debug.LogWarning("[P2Vitals] No P2InfectionStatus found. Assign P2_Player in P2_VitalsSystem.", this);
    }

    private void Update()
    {
        float dt = Mathf.Max(0f, Time.deltaTime);
        if (dt <= 0f) return;

        InfectionPercent = infectionStatus != null ? Mathf.Clamp(infectionStatus.Level, 0f, 100f) : 0f;
        float targetBpm = CalculateBpm(InfectionPercent);
        // Smooth frame-to-frame numerical changes without lagging behind by seconds.
        float alpha = 1f - Mathf.Exp(-dt / bpmResponseSeconds);
        HeartRateBpm = Mathf.Lerp(HeartRateBpm, targetBpm, alpha);
        LightingStress01 = CalculateLightingStress(HeartRateBpm);

        float previousTime = ClockSeconds;
        ClockSeconds += dt;

        float beatsPerSecond = HeartRateBpm / 60f;
        float nextPhase = beatPhase + dt * beatsPerSecond;
        int beatsThisFrame = 0;
        while (nextPhase >= 1f && beatsThisFrame < 4)
        {
            float fraction = (1f - beatPhase) / Mathf.Max(0.001f, nextPhase - beatPhase);
            float beatTime = Mathf.Lerp(previousTime, ClockSeconds, Mathf.Clamp01(fraction));
            beatTimes.Add(beatTime);
            Beat?.Invoke(beatTime);
            nextPhase -= 1f;
            beatPhase = 0f;
            beatsThisFrame++;
        }
        beatPhase = Mathf.Repeat(nextPhase, 1f);
        NextBeatTime = ClockSeconds + (1f - beatPhase) * 60f / Mathf.Max(1f, HeartRateBpm);

        while (beatTimes.Count > 0 && beatTimes[0] < ClockSeconds - BeatHistorySeconds)
            beatTimes.RemoveAt(0);

        VitalsChanged?.Invoke(InfectionPercent, HeartRateBpm, LightingStress01);
    }

    private float CalculateBpm(float infectionPercent)
    {
        float t = Mathf.Clamp01(infectionPercent / 100f);
        return Mathf.Lerp(minBpm, maxBpm, Mathf.Pow(t, infectionCurvePower));
    }

    private float CalculateLightingStress(float bpm)
    {
        if (maxBpm <= lightEffectStartsAtBpm) return bpm >= maxBpm ? 1f : 0f;
        return Mathf.Clamp01((bpm - lightEffectStartsAtBpm) / (maxBpm - lightEffectStartsAtBpm));
    }

    private void OnValidate()
    {
        minBpm = Mathf.Max(1f, minBpm);
        maxBpm = Mathf.Max(minBpm, maxBpm);
        bpmResponseSeconds = Mathf.Max(0.01f, bpmResponseSeconds);
        facilityOxygenPercent = Mathf.Clamp(facilityOxygenPercent, 0f, 25f);
    }
}
