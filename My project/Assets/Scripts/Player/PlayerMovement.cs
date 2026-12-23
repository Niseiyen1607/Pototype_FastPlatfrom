using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [Header("Mouvement")]
    public float maxSpeed = 12f;
    public float crouchSpeed = 6f;
    public float groundResponsiveness = 14f;
    public float airAcceleration = 25f;

    [Header("Saut")]
    public float jumpForce = 11f;
    public float gravityMultiplier = 2.2f;
    public float coyoteTime = 0.15f;
    public float jumpBufferTime = 0.15f;

    [Header("Pentes (Slopes)")]
    public float maxSlopeAngle = 45f;

    [Header("Glissade & Accroupissement")]
    public float slideBoostForce = 12f;
    public float slideDownhillForce = 35f;
    public float slideFriction = 1.2f;
    public float slideMinSpeed = 7f;
    public float slideCooldown = 0.5f;

    [Header("Caméra & Hitbox")]
    public Transform cameraHolder;
    public float standCamY = 0.6f;
    public float crouchCamY = -0.2f;
    public float camLerpSpeed = 12f;

    [Header("Détection du sol")]
    public Transform groundCheck;
    public float groundRadius = 0.35f;
    public LayerMask groundMask;

    [Header("Références")]
    public Transform orientation;

    private Rigidbody rb;
    private CapsuleCollider col;
    private Vector3 moveDirection;

    [HideInInspector] public bool isWallRunning;
    private bool isGrounded;
    private bool wasGrounded;
    private bool isCrouching;
    private bool isSliding;
    private bool exitingSlope;
    [HideInInspector] public bool isDashing;

    private float coyoteCounter;
    private float jumpBufferCounter;
    private float exitSlopeTimer;
    private float slideCooldownTimer;
    private float lastAirVelY;

    private RaycastHit slopeHit;

    private readonly float standHeight = 2f;
    private readonly float crouchHeight = 1f;
    private readonly float crouchCenterY = -0.5f;

    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction crouchAction;

    public event Action OnJump;
    public event Action<float> OnLand;

    public Vector2 MoveInput => moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
    public bool JumpPressedThisFrame => jumpAction != null && jumpAction.WasPressedThisFrame();
    public bool IsGrounded => isGrounded;
    public bool IsSliding => isSliding;
    public bool IsCrouching => isCrouching;
    public float HorizontalSpeed => rb != null ? new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude : 0f;

    void OnEnable()
    {
        moveAction = new InputAction("Move");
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
        moveAction.Enable();

        jumpAction = new InputAction("Jump", binding: "<Keyboard>/space");
        jumpAction.Enable();

        crouchAction = new InputAction("Crouch");
        crouchAction.AddBinding("<Keyboard>/leftCtrl");
        crouchAction.AddBinding("<Keyboard>/c");
        crouchAction.Enable();
    }

    void OnDisable()
    {
        moveAction.Disable();
        jumpAction.Disable();
        crouchAction.Disable();
    }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();
    }

    void Update()
    {
        GetInputs();
        CheckGround();
        HandleTimers();
        HandleCrouchAndSlide();
        HandleJump();
        HandleCameraHeight();
    }

    void FixedUpdate()
    {
        if (isWallRunning || isDashing) return;

        MovePlayer();
        ApplyExtraGravity();
    }

    private void GetInputs()
    {
        Vector2 input = MoveInput;
        moveDirection = (orientation.forward * input.y + orientation.right * input.x).normalized;
    }

    private void CheckGround()
    {
        isGrounded = Physics.CheckSphere(groundCheck.position, groundRadius, groundMask);

        if (!isGrounded)
        {
            lastAirVelY = rb.linearVelocity.y;
        }
        else if (!wasGrounded && lastAirVelY < -3.5f)
        {
            OnLand?.Invoke(-lastAirVelY);
        }

        wasGrounded = isGrounded;
    }

    private void HandleTimers()
    {
        if (isWallRunning)
        {
            coyoteCounter = 0f;
        }
        else if (isGrounded)
        {
            coyoteCounter = coyoteTime;
        }
        else
        {
            coyoteCounter -= Time.deltaTime;
        }

        if (JumpPressedThisFrame)
            jumpBufferCounter = jumpBufferTime;
        else
            jumpBufferCounter -= Time.deltaTime;

        if (exitSlopeTimer > 0f)
        {
            exitSlopeTimer -= Time.deltaTime;
            exitingSlope = true;
        }
        else
        {
            exitingSlope = false;
        }

        if (slideCooldownTimer > 0f)
            slideCooldownTimer -= Time.deltaTime;
    }

    private void HandleCrouchAndSlide()
    {
        if (isWallRunning || isDashing) return;

        bool wantsToCrouch = crouchAction.IsPressed();

        if (wantsToCrouch)
        {
            if (!isCrouching && !isSliding)
            {
                SetCrouchHitbox(true);

                Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                if (isGrounded && moveDirection != Vector3.zero && flatVel.magnitude >= slideMinSpeed && slideCooldownTimer <= 0f)
                {
                    StartSlide();
                }
                else
                {
                    isCrouching = true;
                }
            }

            if (isSliding && isGrounded)
            {
                float speed = rb.linearVelocity.magnitude;
                bool goingDownhill = OnSlope() && rb.linearVelocity.y < -0.5f;

                if (speed < crouchSpeed && !goingDownhill)
                {
                    isSliding = false;
                    isCrouching = true;
                }
            }
        }
        else
        {
            if ((isCrouching || isSliding) && CanStandUp())
            {
                StopCrouchAndSlide();
            }
        }
    }

    private void StartSlide()
    {
        isSliding = true;
        isCrouching = false;
        slideCooldownTimer = slideCooldown;

        Vector3 slideDir = OnSlope() ? GetSlopeMoveDirection(moveDirection) : moveDirection;
        rb.AddForce(slideDir * slideBoostForce, ForceMode.Impulse);
    }

    public void ForceStopCrouch()
    {
        if ((isCrouching || isSliding) && CanStandUp())
        {
            StopCrouchAndSlide();
        }
    }

    private void StopCrouchAndSlide()
    {
        isCrouching = false;
        isSliding = false;
        SetCrouchHitbox(false);
    }

    private void SetCrouchHitbox(bool crouched)
    {
        if (crouched)
        {
            col.height = crouchHeight;
            col.center = new Vector3(0f, crouchCenterY, 0f);
        }
        else
        {
            col.height = standHeight;
            col.center = Vector3.zero;
        }
    }

    private bool CanStandUp()
    {
        Vector3 checkPos = transform.position + Vector3.up * 0.55f;
        return !Physics.CheckSphere(checkPos, 0.42f, groundMask);
    }

    private void HandleCameraHeight()
    {
        if (cameraHolder == null) return;

        float targetY = (isCrouching || isSliding) ? crouchCamY : standCamY;
        Vector3 pos = cameraHolder.localPosition;
        pos.y = Mathf.Lerp(pos.y, targetY, Time.deltaTime * camLerpSpeed);
        cameraHolder.localPosition = pos;
    }

    private void HandleJump()
    {
        if (isWallRunning) return;

        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            exitingSlope = true;
            exitSlopeTimer = 0.2f;
            rb.useGravity = true;

            if ((isSliding || isCrouching) && CanStandUp())
            {
                StopCrouchAndSlide();
            }

            Vector3 vel = rb.linearVelocity;
            vel.y = 0f;
            rb.linearVelocity = vel;

            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
            OnJump?.Invoke();

            coyoteCounter = 0f;
            jumpBufferCounter = 0f;
        }
    }

    private void MovePlayer()
    {
        bool onSlope = OnSlope();
        float currentTargetSpeed = isCrouching ? crouchSpeed : maxSpeed;

        if (isSliding)
        {
            rb.useGravity = true;

            if (isGrounded)
            {
                Vector3 sideInput = onSlope ? GetSlopeMoveDirection(moveDirection) : moveDirection;
                rb.AddForce(sideInput * (airAcceleration * 0.5f), ForceMode.Acceleration);

                if (onSlope && rb.linearVelocity.y < -0.1f)
                {
                    Vector3 downhillDir = Vector3.ProjectOnPlane(Vector3.down, slopeHit.normal).normalized;
                    rb.AddForce(downhillDir * slideDownhillForce, ForceMode.Acceleration);
                }
                else
                {
                    Vector3 flatVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                    rb.AddForce(-flatVel * slideFriction, ForceMode.Acceleration);
                }
            }
            return;
        }

        if (onSlope && !exitingSlope)
        {
            rb.useGravity = false;

            Vector3 slopeDir = GetSlopeMoveDirection(moveDirection);
            Vector3 targetVel = slopeDir * currentTargetSpeed;

            if (rb.linearVelocity.magnitude <= currentTargetSpeed || moveDirection == Vector3.zero)
            {
                Vector3 velocityChange = targetVel - rb.linearVelocity;
                rb.AddForce(velocityChange * groundResponsiveness, ForceMode.Acceleration);
            }

            if (moveDirection != Vector3.zero)
            {
                rb.AddForce(-slopeHit.normal * 20f, ForceMode.Acceleration);
            }
            return;
        }

        rb.useGravity = true;
        Vector3 horizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);

        if (isGrounded)
        {
            Vector3 targetVel = moveDirection * currentTargetSpeed;

            if (horizontalVel.magnitude <= currentTargetSpeed || moveDirection == Vector3.zero)
            {
                Vector3 velocityChange = targetVel - horizontalVel;
                rb.AddForce(velocityChange * groundResponsiveness, ForceMode.Acceleration);
            }
            else
            {
                rb.AddForce(-horizontalVel * 2f, ForceMode.Acceleration);
                rb.AddForce(moveDirection * airAcceleration, ForceMode.Acceleration);
            }
        }
        else
        {
            if (horizontalVel.magnitude < maxSpeed || Vector3.Dot(horizontalVel.normalized, moveDirection) < 0.8f)
            {
                rb.AddForce(moveDirection * airAcceleration, ForceMode.Acceleration);
            }
        }
    }

    private void ApplyExtraGravity()
    {
        if (!isGrounded && rb.useGravity)
        {
            rb.AddForce(Physics.gravity * (gravityMultiplier - 1f), ForceMode.Acceleration);
        }
    }

    public void TriggerExitSlope(float duration)
    {
        exitingSlope = true;
        exitSlopeTimer = duration;
    }

    private bool OnSlope()
    {
        if (!isGrounded) return false;

        if (Physics.Raycast(transform.position, Vector3.down, out slopeHit, 1.5f, groundMask))
        {
            float angle = Vector3.Angle(Vector3.up, slopeHit.normal);
            return angle < maxSlopeAngle && angle > 0.1f;
        }
        return false;
    }

    private Vector3 GetSlopeMoveDirection(Vector3 direction)
    {
        return Vector3.ProjectOnPlane(direction, slopeHit.normal).normalized;
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundRadius);
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.55f, 0.42f);
    }
}