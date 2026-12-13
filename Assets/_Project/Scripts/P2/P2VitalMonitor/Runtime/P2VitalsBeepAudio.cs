using UnityEngine;

// A short synthetic monitor chirp: no external audio clip required.
// Audio plays once for each beat raised by P2VitalsState.
[RequireComponent(typeof(AudioSource))]
public sealed class P2VitalsBeepAudio : MonoBehaviour
{
    [SerializeField] private P2VitalsState state;
    [SerializeField, Range(0f, 1f)] private float beepVolume = 0.16f;
    [SerializeField, Range(500f, 1800f)] private float beepFrequencyHz = 1000f;
    [SerializeField, Range(0.03f, 0.15f)] private float beepDurationSeconds = 0.07f;

    private AudioSource source;
    private AudioClip beepClip;

    public void Bind(P2VitalsState newState) { state = newState; }

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        source.minDistance = 0.8f;
        source.maxDistance = 8f;
        beepClip = MakeBeep();
    }

    private void OnEnable()
    {
        if (state != null) state.Beat += OnBeat;
    }

    private void OnDisable()
    {
        if (state != null) state.Beat -= OnBeat;
    }

    private void OnBeat(float timestamp)
    {
        if (source != null && beepClip != null && beepVolume > 0f)
            source.PlayOneShot(beepClip, beepVolume);
    }

    private AudioClip MakeBeep()
    {
        const int sampleRate = 44100;
        int count = Mathf.Max(32, Mathf.CeilToInt(sampleRate * beepDurationSeconds));
        float[] data = new float[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float inGain = Mathf.Clamp01(t / 0.003f);
            float outGain = Mathf.Pow(Mathf.Clamp01(1f - t / beepDurationSeconds), 2.2f);
            float sine = Mathf.Sin(2f * Mathf.PI * beepFrequencyHz * t);
            data[i] = 0.35f * sine * inGain * outGain;
        }
        AudioClip clip = AudioClip.Create("P2_VitalBeat_Synth", count, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void OnDestroy()
    {
        if (beepClip != null) Destroy(beepClip);
    }
}
