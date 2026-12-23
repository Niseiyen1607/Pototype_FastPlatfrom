using UnityEngine;
using System;

public class WallRunning : MonoBehaviour
{
    [Header("Layers")]
    public LayerMask whatIsWall;
    public LayerMask groundMask;

    [Header("Détection")]
    public float wallCheckDistance = 0.75f;
    public float minHeightAboveGround = 1.6f; 

    [Header("Wall-Run")]
    public float wallRunSpeed = 15f;
    public float wallStickForce = 15f;

    [Header("Wall-Jump")]
    public float wallJumpUpForce = 11f;
    public float wallJumpSideForce = 12f;
    public float exitWallTime = 0.25f;

    public Transform orientation;

    private Rigidbody rb;
    private PlayerMovement pm;

    private RaycastHit leftWallHit;
    private RaycastHit rightWallHit;
    private bool wallLeft;
    private bool wallRight;

    private bool exitingWall;
    private float exitWallTimer;

    public bool IsWallLeft => wallLeft;
    public bool IsWallRight => wallRight;

    public event Action OnWallJump;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        pm = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        CheckForWall();
        StateMachine();
    }

    void FixedUpdate()
    {
        if (pm.isWallRunning)
        {
            WallRunningMovement();
        }
    }

    private void CheckForWall()
    {
        wallRight = Physics.Raycast(transform.position, orientation.right, out rightWallHit, wallCheckDistance, whatIsWall);
        wallLeft = Physics.Raycast(transform.position, -orientation.right, out leftWallHit, wallCheckDistance, whatIsWall);
    }

    private bool AboveGround()
    {
        return !Physics.Raycast(transform.position, Vector3.down, minHeightAboveGround, groundMask);
    }

    private void StateMachine()
    {
        float verticalInput = pm.MoveInput.y;
        
        if (pm.isDashing)
        {
            if (pm.isWallRunning) StopWallRun();
            return;
        }

        if ((wallLeft || wallRight) && verticalInput > 0f && AboveGround() && !exitingWall)
        {
            if (!pm.isWallRunning)
                StartWallRun();

            if (pm.JumpPressedThisFrame)
                WallJump();
        }
        else if (exitingWall)
        {
            if (pm.isWallRunning)
                StopWallRun();

            exitWallTimer -= Time.deltaTime;
            if (exitWallTimer <= 0f)
                exitingWall = false;
        }
        else
        {
            if (pm.isWallRunning)
                StopWallRun();
        }
    }

    private void StartWallRun()
    {
        pm.isWallRunning = true;
        pm.ForceStopCrouch();
        rb.useGravity = false;
    }

    private void StopWallRun()
    {
        pm.isWallRunning = false;
        rb.useGravity = true;
    }

    private void WallRunningMovement()
    {
        rb.useGravity = false;

        Vector3 wallNormal = wallRight ? rightWallHit.normal : leftWallHit.normal;
        Vector3 wallForward = Vector3.Cross(wallNormal, transform.up);

        if (Vector3.Dot(orientation.forward, wallForward) < 0f)
            wallForward = -wallForward;

        Vector3 horizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        float targetSpeed = Mathf.Max(wallRunSpeed, horizontalVel.magnitude);

        float newVelY = rb.linearVelocity.y > 0f
            ? Mathf.Lerp(rb.linearVelocity.y, 0f, Time.fixedDeltaTime * 8f)
            : 0f;

        rb.linearVelocity = new Vector3(rb.linearVelocity.x, newVelY, rb.linearVelocity.z);

        Vector3 currentAlongWall = Vector3.Project(horizontalVel, wallForward);
        Vector3 velDiff = (wallForward * targetSpeed) - currentAlongWall;
        rb.AddForce(velDiff * 15f, ForceMode.Acceleration);

        float horizontalInput = pm.MoveInput.x;
        bool pushingAway = (wallLeft && horizontalInput > 0.1f) || (wallRight && horizontalInput < -0.1f);

        if (!pushingAway)
        {
            rb.AddForce(-wallNormal * wallStickForce, ForceMode.Acceleration);
        }
        else
        {
            rb.AddForce(wallNormal * 10f, ForceMode.Acceleration);
        }
    }

    private void WallJump()
    {
        exitingWall = true;
        exitWallTimer = exitWallTime;
        StopWallRun();

        Vector3 wallNormal = wallRight ? rightWallHit.normal : leftWallHit.normal;

        Vector3 vel = rb.linearVelocity;
        vel.y = 0f;
        rb.linearVelocity = vel;

        Vector3 forceToApply = transform.up * wallJumpUpForce + wallNormal * wallJumpSideForce;
        rb.AddForce(forceToApply, ForceMode.Impulse);

        OnWallJump?.Invoke();
    }

    private void OnDrawGizmosSelected()
    {
        if (orientation == null) return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position, orientation.right * wallCheckDistance);
        Gizmos.DrawRay(transform.position, -orientation.right * wallCheckDistance);

        Gizmos.color = Color.green;
        Gizmos.DrawRay(transform.position, Vector3.down * minHeightAboveGround);
    }
}