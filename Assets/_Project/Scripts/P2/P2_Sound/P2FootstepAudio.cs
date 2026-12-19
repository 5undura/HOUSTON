using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class P2FootstepAudio : MonoBehaviour
{
    [Header("Player")]
    public P2FirstPersonController controller;

    [Header("Footsteps")]
    public AudioClip walkingClip;

    [Tooltip("Metres of actual horizontal movement per footstep.")]
    [Min(0.1f)] public float stepDistance = 0.90f;

    [Tooltip("Distance before the first footstep when starting to walk.")]
    [Min(0.01f)] public float firstStepDistance = 0.18f;

    [Range(0f, 1f)] public float volume = 0.75f;

    [Min(0f)] public float minimumMovementSpeed = 0.08f;
    [Min(0.25f)] public float teleportDistance = 1.5f;

    private AudioSource footstepSource;
    private Vector3 lastPosition;
    private float travelled;
    private bool walking;
    private bool firstStep;

    private void Reset()
    {
        controller = GetComponent<P2FirstPersonController>();
    }

    private void Awake()
    {
        if (!controller)
            controller = GetComponent<P2FirstPersonController>();

        // Dedicated source: do not modify or reuse the existing P2 sound sources.
        footstepSource = gameObject.AddComponent<AudioSource>();
        footstepSource.playOnAwake = false;
        footstepSource.loop = false;
        footstepSource.spatialBlend = 0f;
        footstepSource.pitch = 1f;
        footstepSource.volume = Mathf.Clamp01(volume);

        if (!controller)
            Debug.LogWarning("[P2FootstepAudio] Assign the P2 player's controller.", this);
    }

    private void OnEnable()
    {
        lastPosition = transform.position;
        ResetDistance();
    }

    private void LateUpdate()
    {
        Vector3 current = transform.position;
        Vector3 displacement = current - lastPosition;
        lastPosition = current;
        displacement.y = 0f;

        float dt = Time.deltaTime;
        float distance = displacement.magnitude;
        if (!controller || !walkingClip || dt <= 0f ||
            controller.IsInteracting || controller.CollapseActive ||
            distance > Mathf.Max(0.25f, teleportDistance))
        {
            ResetDistance();
            if (footstepSource && footstepSource.isPlaying)
                footstepSource.Stop();
            return;
        }

        bool actuallyWalking = controller.IsWalking &&
            distance / dt >= minimumMovementSpeed;

        if (!actuallyWalking)
        {
            // No new footsteps while standing still or blocked by a wall.
            // Let the final short footstep finish naturally.
            ResetDistance();
            return;
        }

        if (!walking)
        {
            walking = true;
            firstStep = true;
            travelled = 0f;
        }

        travelled += distance;
        float spacing = Mathf.Max(0.1f, stepDistance);
        float threshold = firstStep
            ? Mathf.Clamp(firstStepDistance, 0.01f, spacing)
            : spacing;

        if (travelled < threshold) return;

        travelled = Mathf.Repeat(travelled - threshold, spacing);
        firstStep = false;
        PlayFootstep();
    }

    private void PlayFootstep()
    {
        if (!footstepSource || !walkingClip) return;

        // Restart instead of stacking multiple samples at high walking speeds.
        // The same clip, same volume and same pitch are used for every footstep.
        footstepSource.Stop();
        footstepSource.clip = walkingClip;
        footstepSource.volume = Mathf.Clamp01(volume);
        footstepSource.pitch = 1f;
        footstepSource.Play();
    }

    private void ResetDistance()
    {
        travelled = 0f;
        walking = false;
        firstStep = true;
    }

    private void OnDisable()
    {
        ResetDistance();
        if (footstepSource) footstepSource.Stop();
    }
}
