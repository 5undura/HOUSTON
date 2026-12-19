using UnityEngine;
using UnityEngine.Audio;

[DisallowMultipleComponent]
[DefaultExecutionOrder(1600)] // after P2InfectionCollapse (1500)
public sealed class P2InfectionAudioController : MonoBehaviour
{
    public enum AudioState { Silent, Normal, Infection100, Collapsed }

    [Header("P2 player references")]
    public P2InfectionStatus infection;
    public P2InfectionCollapse collapse;
    [Tooltip("Optional: mutes these sounds during the title and after an ending.")]
    public Houston.P2.P2GameFlow gameFlow;

    [Header("Audio clips")]
    public AudioClip normalLoop;
    public AudioClip infection100Loop;
    public AudioClip collapsedLoop;
    public AudioClip collapseImpact;

    [Header("Volume")]
    [Range(0f, 1f)] public float normalVolume = 0.55f;
    [Range(0f, 1f)] public float infection100Volume = 0.65f;
    [Range(0f, 1f)] public float collapsedVolume = 0.70f;
    [Range(0f, 1f)] public float impactVolume = 0.70f;
    public AudioMixerGroup outputMixer;

    [Header("Crossfade (seconds)")]
    [Min(0.05f)] public float infectionFadeSeconds = 1.20f;
    [Min(0.05f)] public float collapseFadeSeconds = 1.00f;
    [Min(0.05f)] public float recoveryFadeSeconds = 1.50f;
    [Min(0.05f)] public float endFadeSeconds = 0.75f;

    public AudioState CurrentAudioState { get; private set; } = AudioState.Silent;

    private Transform runtimeRoot;
    private AudioSource normalSource, infectionSource, collapsedSource, impactSource;
    private float normalFrom, infectionFrom, collapsedFrom;
    private float normalTo, infectionTo, collapsedTo;
    private float fadeElapsed, fadeDuration;
    private bool fading;

    private void Reset()
    {
        infection = GetComponent<P2InfectionStatus>();
        collapse = GetComponent<P2InfectionCollapse>();
        gameFlow = GetComponent<Houston.P2.P2GameFlow>();
    }

    private void Awake()
    {
        if (!infection) infection = GetComponent<P2InfectionStatus>();
        if (!collapse) collapse = GetComponent<P2InfectionCollapse>();
        if (!gameFlow) gameFlow = GetComponent<Houston.P2.P2GameFlow>();

        var root = new GameObject("P2_InfectionAudio_Runtime");
        runtimeRoot = root.transform;
        runtimeRoot.SetParent(transform, false);
        normalSource = CreateSource("Normal_LOOP", normalLoop, true);
        infectionSource = CreateSource("Infection100_LOOP", infection100Loop, true);
        collapsedSource = CreateSource("Collapsed_LOOP", collapsedLoop, true);
        impactSource = CreateSource("Collapse_Impact_ONESHOT", collapseImpact, false);

        if (!infection || !collapse)
            Debug.LogWarning("[P2InfectionAudio] Assign P2InfectionStatus and P2InfectionCollapse.", this);
        if (!normalLoop || !infection100Loop || !collapsedLoop || !collapseImpact)
            Debug.LogWarning("[P2InfectionAudio] One or more audio clips are not assigned.", this);
    }

    private AudioSource CreateSource(string sourceName, AudioClip clip, bool looping)
    {
        var go = new GameObject(sourceName);
        go.transform.SetParent(runtimeRoot, false);
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.playOnAwake = false;
        source.loop = looping;
        source.spatialBlend = 0f;
        source.pitch = 1f;
        source.volume = 0f;
        source.outputAudioMixerGroup = outputMixer;
        return source;
    }

    private AudioState ReadState()
    {
        if (!infection || !collapse) return AudioState.Silent;
        if (gameFlow && (!gameFlow.Started || gameFlow.Ended)) return AudioState.Silent;

        var phase = collapse.CurrentPhase;
        if (phase == P2InfectionCollapse.Phase.Dead) return AudioState.Silent;
        if (phase != P2InfectionCollapse.Phase.Normal) return AudioState.Collapsed;
        return infection.Level >= 100f ? AudioState.Infection100 : AudioState.Normal;
    }

    private void LateUpdate()
    {
        AudioState next = ReadState();
        if (next != CurrentAudioState)
        {
            AudioState previous = CurrentAudioState;
            BeginFade(next, previous);

            // Falling begins only once per collapse. Crawling and recovering do not replay it.
            if (next == AudioState.Collapsed &&
                collapse && collapse.CurrentPhase == P2InfectionCollapse.Phase.Falling)
                PlayImpact();
        }

        float dt = Time.unscaledDeltaTime;
        if (fading)
        {
            fadeElapsed += dt;
            float t = Mathf.Clamp01(fadeElapsed / fadeDuration);
            normalSource.volume = Mathf.Lerp(normalFrom, normalTo, t);
            infectionSource.volume = Mathf.Lerp(infectionFrom, infectionTo, t);
            collapsedSource.volume = Mathf.Lerp(collapsedFrom, collapsedTo, t);
            if (t >= 1f)
            {
                fading = false;
                StopIfSilent(normalSource, normalTo);
                StopIfSilent(infectionSource, infectionTo);
                StopIfSilent(collapsedSource, collapsedTo);
            }
        }

        // The long impact tail may overlap the collapsed loop, but not the next recovery/end.
        if (CurrentAudioState != AudioState.Collapsed && impactSource.isPlaying)
        {
            impactSource.volume = Mathf.MoveTowards(impactSource.volume, 0f,
                dt / Mathf.Max(0.05f, endFadeSeconds));
            if (impactSource.volume <= 0f) impactSource.Stop();
        }
    }

    private void BeginFade(AudioState next, AudioState previous)
    {
        CurrentAudioState = next;
        normalFrom = normalSource.volume;
        infectionFrom = infectionSource.volume;
        collapsedFrom = collapsedSource.volume;
        normalTo = next == AudioState.Normal ? Mathf.Clamp01(normalVolume) : 0f;
        infectionTo = next == AudioState.Infection100 ? Mathf.Clamp01(infection100Volume) : 0f;
        collapsedTo = next == AudioState.Collapsed ? Mathf.Clamp01(collapsedVolume) : 0f;

        StartIfNeeded(normalSource, normalTo);
        StartIfNeeded(infectionSource, infectionTo);
        StartIfNeeded(collapsedSource, collapsedTo);

        float duration = next == AudioState.Silent ? endFadeSeconds :
            next == AudioState.Collapsed ? collapseFadeSeconds :
            previous == AudioState.Collapsed ? recoveryFadeSeconds : infectionFadeSeconds;
        fadeDuration = Mathf.Max(0.05f, duration);
        fadeElapsed = 0f;
        fading = true;
    }

    private static void StartIfNeeded(AudioSource source, float target)
    {
        if (target > 0f && source.clip && !source.isPlaying)
        {
            source.volume = 0f;
            source.Play();
        }
    }

    private static void StopIfSilent(AudioSource source, float target)
    {
        if (target <= 0f && source.isPlaying)
            source.Stop();
    }

    private void PlayImpact()
    {
        if (!impactSource.clip) return;
        impactSource.Stop();
        impactSource.volume = Mathf.Clamp01(impactVolume);
        impactSource.Play();
    }

    private void OnDisable()
    {
        StopSource(normalSource);
        StopSource(infectionSource);
        StopSource(collapsedSource);
        StopSource(impactSource);
        CurrentAudioState = AudioState.Silent;
        fading = false;
    }

    private static void StopSource(AudioSource source)
    {
        if (!source) return;
        source.Stop();
        source.volume = 0f;
    }

    private void OnDestroy()
    {
        if (runtimeRoot) Destroy(runtimeRoot.gameObject);
    }
}
