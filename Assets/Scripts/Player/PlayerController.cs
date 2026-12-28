using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    private const float PointerDeltaScale = 0.1f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float gravity = -9.81f;
    [SerializeField] private bool enableJump = true;
    [SerializeField] private float jumpHeight = 1.25f;

    [Header("Mouse Look")]
    [SerializeField] private Transform playerCamera;
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxLookAngle = 80f;

    [Header("Input Actions (Optional Overrides)")]
    [SerializeField] private InputActionReference moveActionReference;
    [SerializeField] private InputActionReference lookActionReference;
    [SerializeField] private InputActionReference jumpActionReference;

    private CharacterController controller;
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction jumpAction;
    private InputAction unlockCursorAction;
    private InputAction lockCursorAction;

    private bool ownsMoveAction;
    private bool ownsLookAction;
    private bool ownsJumpAction;

    private float verticalVelocity;
    private float cameraRotationX;
    private bool isControlEnabled = true;

    public bool IsControlEnabled => isControlEnabled;
    public float MoveSpeedMultiplier { get; private set; } = 1f;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        InitializeInputActions();
    }

    private void OnEnable()
    {
        MoveSpeedMultiplier = 1f;
        moveAction?.Enable();
        lookAction?.Enable();
        jumpAction?.Enable();
        unlockCursorAction?.Enable();
        lockCursorAction?.Enable();
    }

    private void OnDisable()
    {
        MoveSpeedMultiplier = 1f;
        moveAction?.Disable();
        lookAction?.Disable();
        jumpAction?.Disable();
        unlockCursorAction?.Disable();
        lockCursorAction?.Disable();
    }

    private void OnDestroy()
    {
        if (ownsMoveAction) moveAction?.Dispose();
        if (ownsLookAction) lookAction?.Dispose();
        if (ownsJumpAction) jumpAction?.Dispose();

        unlockCursorAction?.Dispose();
        lockCursorAction?.Dispose();
    }

    private void Start()
    {
        MoveSpeedMultiplier = 1f;

        if (playerCamera == null)
        {
            Debug.LogError("Player Camera не назначена!", this);
            enabled = false;
            return;
        }

        ApplyCursorState(locked: isControlEnabled);
    }

    private void Update()
    {
        if (!isControlEnabled)
        {
            return;
        }

        HandleCursorToggle();

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            HandleMouseLook();
        }

        HandleMovement();
    }

    public void SetControlEnabled(bool enabledState)
    {
        isControlEnabled = enabledState;

        if (!enabledState)
        {
            verticalVelocity = 0f;
            MoveSpeedMultiplier = 1f;
            ApplyCursorState(locked: false);
        }
        else
        {
            ApplyCursorState(locked: true);
        }
    }

    public void SetMoveSpeedMultiplier(float multiplier)
    {
        MoveSpeedMultiplier = Mathf.Clamp(multiplier, 0.25f, 2f);
    }

    public void ResetMoveSpeedMultiplier()
    {
        MoveSpeedMultiplier = 1f;
    }

    private void InitializeInputActions()
    {
        if (moveActionReference != null && moveActionReference.action != null)
        {
            moveAction = moveActionReference.action;
        }
        else if (InputSystem.actions != null)
        {
            moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: false);
        }

        if (moveAction == null)
        {
            ownsMoveAction = true;
            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
        }

        if (lookActionReference != null && lookActionReference.action != null)
        {
            lookAction = lookActionReference.action;
        }
        else if (InputSystem.actions != null)
        {
            lookAction = InputSystem.actions.FindAction("Player/Look", throwIfNotFound: false);
        }

        if (lookAction == null)
        {
            ownsLookAction = true;
            lookAction = new InputAction("Look", InputActionType.Value, "<Pointer>/delta");
        }

        if (jumpActionReference != null && jumpActionReference.action != null)
        {
            jumpAction = jumpActionReference.action;
        }
        else if (InputSystem.actions != null)
        {
            jumpAction = InputSystem.actions.FindAction("Player/Jump", throwIfNotFound: false);
        }

        if (jumpAction == null)
        {
            ownsJumpAction = true;
            jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        }

        unlockCursorAction = new InputAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
        lockCursorAction = new InputAction("LockCursor", InputActionType.Button, "<Mouse>/leftButton");
    }

    private void HandleCursorToggle()
    {
        if (unlockCursorAction != null && unlockCursorAction.WasPressedThisFrame())
        {
            ApplyCursorState(locked: false);
        }
        else if (lockCursorAction != null &&
                 lockCursorAction.WasPressedThisFrame() &&
                 Cursor.lockState != CursorLockMode.Locked &&
                 (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
        {
            ApplyCursorState(locked: true);
        }
    }

    private void ApplyCursorState(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void HandleMovement()
    {
        Vector2 input = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;

        Vector3 movement =
            transform.right * input.x +
            transform.forward * input.y;

        movement = Vector3.ClampMagnitude(movement, 1f);

        if (controller.isGrounded)
        {
            if (verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            if (enableJump && jumpAction != null && jumpAction.WasPressedThisFrame())
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = movement * (moveSpeed * MoveSpeedMultiplier);
        velocity.y = verticalVelocity;

        controller.Move(velocity * Time.deltaTime);
    }

    private void HandleMouseLook()
    {
        Vector2 lookDelta = lookAction != null ? lookAction.ReadValue<Vector2>() : Vector2.zero;

        float scale = mouseSensitivity * PointerDeltaScale;
        float mouseX = lookDelta.x * scale;
        float mouseY = lookDelta.y * scale;

        transform.Rotate(Vector3.up * mouseX);

        cameraRotationX -= mouseY;
        cameraRotationX = Mathf.Clamp(cameraRotationX, -maxLookAngle, maxLookAngle);

        playerCamera.localRotation = Quaternion.Euler(cameraRotationX, 0f, 0f);
    }
}
