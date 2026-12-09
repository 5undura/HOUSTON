using UnityEngine;

// MedPod lid motion: lift vertically, then rotate around a lifted hinge.
// Closing does the reverse: rotate shut, then lower vertically.
// Compatible with the original v10 P2MedPodController.Open/Close/IsOpen/IsClosed API.
// Does not reparent prefab children or require an Animator.
[DisallowMultipleComponent]
public sealed class P2MedPodLid : MonoBehaviour
{
    [Header("Existing Prefab Lid / New Hinge Transform")]
    [SerializeField] private Transform lidMesh;
    [SerializeField] private Transform hingePoint;

    [Header("Step 1 - Lift Vertically (World Y)")]
    [Tooltip("How far the lid rises BEFORE it rotates, in Unity world units (meters at 1 unit = 1 m). 0 disables lifting.")]
    [Min(0f)] public float liftHeightMeters = 0.12f;
    [Tooltip("Time for the initial upward movement, excluding rotation time.")]
    [Min(0.01f)] public float liftSeconds = 0.35f;
    [Tooltip("Time for the final downward movement after closing rotation.")]
    [Min(0.01f)] public float lowerSeconds = 0.45f;

    [Header("Step 2 - Rotate Around the Raised Hinge")]
    [Tooltip("Rotation axis expressed in the Hinge Transform's LOCAL space.")]
    public Vector3 hingeAxisLocal = Vector3.right;
    [Range(-170f, 170f)] public float openAngleDegrees = -70f;
    [Tooltip("Rotation time AFTER the lid has risen.")]
    [Min(0.01f)] public float openSeconds = 0.9f;
    [Tooltip("Rotation time BEFORE the lid lowers.")]
    [Min(0.01f)] public float closeSeconds = 1.1f;
    [Tooltip("Easing used for each motion stage (lift / rotate).")]
    public AnimationCurve easing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private Vector3 closedWorldPosition;
    private Quaternion closedWorldRotation;
    private float liftProgress;
    private float rotateProgress;
    private bool desiredOpen;
    private bool captured;

    public Transform LidTransform => lidMesh;
    public bool IsOpen => captured &&
        (liftHeightMeters <= 0.0001f || liftProgress >= 0.9999f) &&
        rotateProgress >= 0.9999f;
    public bool IsClosed => captured &&
        (liftHeightMeters <= 0.0001f || liftProgress <= 0.0001f) &&
        rotateProgress <= 0.0001f;
    public float Openness => Mathf.Clamp01((liftProgress + rotateProgress) * 0.5f);

    private void Awake()
    {
        if (lidMesh == null || hingePoint == null)
        {
            Debug.LogError("P2MedPodLid: Assign Lid Mesh and Hinge Point.", this);
            enabled = false;
            return;
        }

        // IMPORTANT: the lid must be in its CLOSED position at scene start.
        closedWorldPosition = lidMesh.position;
        closedWorldRotation = lidMesh.rotation;
        captured = true;
        liftProgress = 0f;
        rotateProgress = 0f;
        desiredOpen = false;
        ApplyPose();

        if (lidMesh.GetComponent<Animator>() != null ||
            lidMesh.GetComponentInParent<Animator>() != null)
        {
            Debug.LogWarning("P2MedPodLid: Animator may overwrite the lid pose. Disable the old lid Animator when using script-driven lid.", this);
        }
    }

    // P2MedPodController calls these unchanged from v10.
    public void Open()
    {
        if (captured) desiredOpen = true;
    }

    public void Close()
    {
        if (captured) desiredOpen = false;
    }

    private void Update()
    {
        if (!captured) return;
        float dt = Time.deltaTime;

        if (desiredOpen)
        {
            // 1. Lift first. 2. Rotate only after lifting is complete.
            if (liftHeightMeters > 0.0001f && liftProgress < 1f)
            {
                liftProgress = Mathf.MoveTowards(liftProgress, 1f,
                    dt / Mathf.Max(0.01f, liftSeconds));
            }
            else
            {
                if (liftHeightMeters <= 0.0001f) liftProgress = 1f;
                rotateProgress = Mathf.MoveTowards(rotateProgress, 1f,
                    dt / Mathf.Max(0.01f, openSeconds));
            }
        }
        else
        {
            // Closing is the exact reverse, including an ESC mid-animation:
            // 1. Rotate shut. 2. Lower only once rotation is fully closed.
            if (rotateProgress > 0f)
            {
                rotateProgress = Mathf.MoveTowards(rotateProgress, 0f,
                    dt / Mathf.Max(0.01f, closeSeconds));
            }
            else if (liftProgress > 0f)
            {
                liftProgress = Mathf.MoveTowards(liftProgress, 0f,
                    dt / Mathf.Max(0.01f, lowerSeconds));
            }
        }

        ApplyPose();
    }

    private float Ease(float t)
    {
        float clamped = Mathf.Clamp01(t);
        return easing != null && easing.length > 0
            ? Mathf.Clamp01(easing.Evaluate(clamped))
            : Mathf.SmoothStep(0f, 1f, clamped);
    }

    private void ApplyPose()
    {
        if (!captured || lidMesh == null || hingePoint == null) return;

        // Vertical displacement is applied to BOTH lid and hinge-pivot.
        // This guarantees the second stage rotates around the RAISED hinge,
        // rather than unintentionally swinging the lid down toward the original hinge.
        Vector3 liftOffset = Vector3.up * (liftHeightMeters * Ease(liftProgress));
        Vector3 raisedHinge = hingePoint.position + liftOffset;
        Vector3 axis = hingePoint.TransformDirection(
            hingeAxisLocal.sqrMagnitude > 0.0001f ? hingeAxisLocal.normalized : Vector3.right).normalized;
        Quaternion relativeRotation = Quaternion.AngleAxis(openAngleDegrees * Ease(rotateProgress), axis);

        Vector3 position = raisedHinge + relativeRotation * (closedWorldPosition - hingePoint.position);
        Quaternion rotation = relativeRotation * closedWorldRotation;
        lidMesh.SetPositionAndRotation(position, rotation);
    }

    public void ForceClosed()
    {
        if (!captured) return;
        desiredOpen = false;
        liftProgress = 0f;
        rotateProgress = 0f;
        ApplyPose();
    }

    private void OnDrawGizmosSelected()
    {
        if (hingePoint == null || liftHeightMeters <= 0f) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(hingePoint.position, 0.035f);
        Gizmos.DrawLine(hingePoint.position, hingePoint.position + Vector3.up * liftHeightMeters);
        Gizmos.DrawWireSphere(hingePoint.position + Vector3.up * liftHeightMeters, 0.035f);
    }

    [ContextMenu("TEST: Open Lid (during Play)")]
    private void TestOpen()
    {
        if (Application.isPlaying) Open();
    }

    [ContextMenu("TEST: Close Lid (during Play)")]
    private void TestClose()
    {
        if (Application.isPlaying) Close();
    }
}
