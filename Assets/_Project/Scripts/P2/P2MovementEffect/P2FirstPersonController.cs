using UnityEngine;
using UnityEngine.InputSystem;

// P2 movement & mouse look only. Camera effects belong to P2CameraEffects.
[RequireComponent(typeof(CharacterController))]
public class P2FirstPersonController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform viewRoot;

    [Header("Movement")]
    [Min(0f)] public float moveSpeed = 2.2f;
    [Min(0f)] public float acceleration = 8f;
    [Min(0f)] public float deceleration = 12f;
    public float gravity = -9.81f;

    [Header("Mouse Look")]
    [Min(0f)] public float mouseSensitivity = 0.12f;
    [Range(0f, 89f)] public float maxLookAngle = 80f;

    [Header("Mouse Look Inertia")]
    [Tooltip("Seconds for the view to catch up to mouse movement. Lower = snappier.")]
    [Range(0.01f, 0.20f)] public float lookSmoothTime = 0.07f;

    private CharacterController characterController;
    private Vector3 planarVelocity;
    private float verticalVelocity;
    private float cameraPitch;
    private float targetCameraPitch;
    private float currentYaw;
    private float targetYaw;
    private float pitchSmoothVelocity;
    private float yawSmoothVelocity;
    private bool isInteracting;

    // Status systems (infection, etc.) can alter movement without modifying this script.
    public float StatusSpeedMultiplier { get; set; } = 1f;
    // A transient reaction is applied AFTER the regular infection movement penalty.
    public float EpisodeSpeedMultiplier { get; set; } = 1f;
    public float EpisodeLookSensitivityMultiplier { get; set; } = 1f;
    public float PlanarSpeed { get; private set; }
    public bool IsWalking => PlanarSpeed > 0.12f;
    public bool IsInteracting => isInteracting;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (viewRoot == null)
            Debug.LogError("P2FirstPersonController: Assign ViewRoot in Inspector.", this);

        currentYaw = transform.localEulerAngles.y;
        targetYaw = currentYaw;
        if (viewRoot != null)
        {
            cameraPitch = Mathf.Clamp(
                Mathf.DeltaAngle(0f, viewRoot.localEulerAngles.x),
                -maxLookAngle, maxLookAngle);
            targetCameraPitch = cameraPitch;
        }
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        UpdateCursor();

        bool canMove = !isInteracting && Cursor.lockState == CursorLockMode.Locked;
        Vector2 input = canMove ? ReadMovementInput() : Vector2.zero;

        // Puzzle focus fully freezes player locomotion (including existing inertia).
        if (isInteracting)
        {
            planarVelocity = Vector3.zero;
            verticalVelocity = 0f;
            PlanarSpeed = 0f;
        }
        else
        {
            MovePlayer(input);
        }
        if (canMove)
            LookAround();
        else
            ResetLookInertia(); // Stop pending rotation while interacting or cursor unlocked.
    }

    private Vector2 ReadMovementInput()
    {
        if (Keyboard.current == null) return Vector2.zero;

        Vector2 input = Vector2.zero;
        if (Keyboard.current.wKey.isPressed) input.y += 1f;
        if (Keyboard.current.sKey.isPressed) input.y -= 1f;
        if (Keyboard.current.aKey.isPressed) input.x -= 1f;
        if (Keyboard.current.dKey.isPressed) input.x += 1f;
        return input.normalized;
    }

    private void MovePlayer(Vector2 input)
    {
        Vector3 direction = transform.TransformDirection(new Vector3(input.x, 0f, input.y));
        float effectiveSpeed = moveSpeed
            * Mathf.Clamp(StatusSpeedMultiplier, 0.1f, 1.5f)
            * Mathf.Clamp(EpisodeSpeedMultiplier, 0.05f, 1f);
        Vector3 desiredVelocity = direction * effectiveSpeed;
        float rate = input.sqrMagnitude > 0f ? acceleration : deceleration;

        planarVelocity = Vector3.MoveTowards(
            planarVelocity, desiredVelocity, rate * Time.deltaTime);

        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f; // keeps ground contact stable

        verticalVelocity += gravity * Time.deltaTime;
        Vector3 displacement = (planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime;
        CollisionFlags flags = characterController.Move(displacement);

        if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
            verticalVelocity = -2f;
        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            verticalVelocity = 0f;

        Vector3 measured = characterController.velocity;
        PlanarSpeed = new Vector2(measured.x, measured.z).magnitude;
    }

    private void LookAround()
    {
        if (Mouse.current == null || viewRoot == null) return;
        Vector2 delta = Mouse.current.delta.ReadValue();

        // Mouse input updates the target immediately. The view catches up smoothly.
        float adjustedSensitivity = mouseSensitivity
            * Mathf.Clamp(EpisodeLookSensitivityMultiplier, 0.1f, 1f);
        targetYaw += delta.x * adjustedSensitivity;
        targetCameraPitch = Mathf.Clamp(
            targetCameraPitch - delta.y * adjustedSensitivity,
            -maxLookAngle, maxLookAngle);

        currentYaw = Mathf.SmoothDampAngle(
            currentYaw, targetYaw, ref yawSmoothVelocity,
            lookSmoothTime, Mathf.Infinity, Time.deltaTime);
        cameraPitch = Mathf.SmoothDamp(
            cameraPitch, targetCameraPitch, ref pitchSmoothVelocity,
            lookSmoothTime, Mathf.Infinity, Time.deltaTime);

        transform.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
        viewRoot.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
    }

    private void ResetLookInertia()
    {
        // Prevent a delayed turn after leaving a puzzle UI or unlocking the cursor.
        targetYaw = currentYaw;
        targetCameraPitch = cameraPitch;
        yawSmoothVelocity = 0f;
        pitchSmoothVelocity = 0f;
    }

    private void UpdateCursor()
    {
        if (isInteracting) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
            Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // Later, call SetInteractionMode(true) on entering a monitor/puzzle UI;
    // call SetInteractionMode(false) on exiting it.
    public void SetInteractionMode(bool active)
    {
        isInteracting = active;
        ResetLookInertia();
        Cursor.lockState = active ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = active;
    }

    private void OnDisable()
    {
        StatusSpeedMultiplier = 1f;
        EpisodeSpeedMultiplier = 1f;
        EpisodeLookSensitivityMultiplier = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
