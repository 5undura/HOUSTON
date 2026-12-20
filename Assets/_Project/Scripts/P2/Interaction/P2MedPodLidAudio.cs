using UnityEngine;

// Add this to a NEW empty child of the MedPod (e.g. LidAudio).
// Uses the existing P2MedPodLid.Openness, not the interaction key or a new animation.
// Works for both the opening sequence and normal treatment sessions.
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
[DefaultExecutionOrder(1850)]
public sealed class P2MedPodLidAudio : MonoBehaviour
{
    public P2MedPodLid lid;
    public AudioClip openClip;
    public AudioClip closeClip;

    [Header("Playback")]
    [Range(0f, 1f)] public float openVolume = 0.65f;
    [Range(0f, 1f)] public float closeVolume = 0.75f;
    public bool matchAnimationDuration = true;

    // These are the movement durations, excluding the short tails of the WAVs.
    [Min(0.05f)] public float openClipMotionSeconds = 1.25f;
    [Min(0.05f)] public float closeClipMotionSeconds = 1.55f;

    private AudioSource audioSource;
    private float previousOpenness;
    private int previousDirection;

    private void Reset()
    {
        lid = GetComponentInParent<P2MedPodLid>();
        var src = GetComponent<AudioSource>();
        if (!src) return;
        src.playOnAwake = false;
        src.loop = false;
        src.spatialBlend = 1f;
        src.dopplerLevel = 0f;
        src.minDistance = 1.5f;
        src.maxDistance = 12f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
    }

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (!lid) lid = GetComponentInParent<P2MedPodLid>();
        // This AudioSource must be dedicated to the lid.
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        if (!lid)
        {
            Debug.LogWarning("[P2MedPodLidAudio] Assign the existing P2MedPodLid component.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        previousOpenness = lid ? lid.Openness : 0f;
        previousDirection = 0;
    }

    private void LateUpdate()
    {
        if (!lid || !audioSource) return;

        float openness = lid.Openness;
        float delta = openness - previousOpenness;
        previousOpenness = openness;

        if (!lid.isActiveAndEnabled)
        {
            previousDirection = 0;
            if (audioSource.isPlaying) audioSource.Stop();
            return;
        }

        // ForceClosed / teleports are state resets rather than audible motion.
        // A zero-lift configuration can legitimately jump by up to ~0.5.
        if (Mathf.Abs(delta) > 0.65f)
        {
            previousDirection = 0;
            audioSource.Stop();
            return;
        }

        int direction = delta > 0.00001f ? 1 : delta < -0.00001f ? -1 : 0;
        if (direction == 0)
        {
            if (lid.IsOpen || lid.IsClosed) previousDirection = 0;
            return; // Let the short mechanical tail finish.
        }

        if (direction == previousDirection) return;
        previousDirection = direction;
        PlayMovement(direction > 0);
    }

    private void PlayMovement(bool opening)
    {
        AudioClip clip = opening ? openClip : closeClip;
        // An immediate reversal cancels the previous movement audio.
        audioSource.Stop();
        if (!clip) return;

        audioSource.clip = clip;
        audioSource.loop = false;
        audioSource.volume = opening ? openVolume : closeVolume;
        audioSource.pitch = 1f;

        if (matchAnimationDuration)
        {
            bool hasLift = lid.liftHeightMeters > 0.0001f;
            float duration = opening
                ? lid.openSeconds + (hasLift ? lid.liftSeconds : 0f)
                : lid.closeSeconds + (hasLift ? lid.lowerSeconds : 0f);
            float reference = opening ? openClipMotionSeconds : closeClipMotionSeconds;
            audioSource.pitch = Mathf.Clamp(reference / Mathf.Max(0.05f, duration), 0.5f, 2f);
        }

        audioSource.Play();
    }

    private void OnDisable()
    {
        if (audioSource) audioSource.Stop();
        previousDirection = 0;
    }
}
