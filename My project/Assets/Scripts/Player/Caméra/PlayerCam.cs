using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCam : MonoBehaviour
{
    [Header("Sensibilité")]
    public float sensX = 0.2f;
    public float sensY = 0.2f;

    [Header("FOV Dynamique")]
    public float baseFov = 80f;
    public float maxFov = 102f;
    public float minSpeedForFov = 12f;
    public float maxSpeedForFov = 26f;
    public float wallRunFovBonus = 5f;
    public float fovSmoothSpeed = 8f;

    [Header("Tilt")]
    public float wallTiltAngle = 12f;
    public float strafeTiltAngle = 2.5f;
    public float tiltSmoothSpeed = 10f;

    [Header("Headbob")]
    public float bobFrequency = 13f;
    public float bobAmplitudeY = 0.055f;
    public float bobAmplitudeX = 0.03f;

    [Header("Landing Impact")]
    public float landingDipMultiplier = 0.016f; 
    public float maxLandingDip = 0.28f;
    public float heavyLandingThreshold = 17f;  
    public float heavyLandingShake = 0.07f;

    [Header("Références")]
    public Transform orientation;
    public Camera cam;
    public PlayerMovement playerMovement;
    public WallRunning wallRunning;

    private Rigidbody playerRb;
    private float xRotation;
    private float yRotation;
    private float currentTilt;

    private float bobTimer;
    private Vector3 currentBobOffset;

    private float currentLandingY;
    private float landingTargetY;
    private float landingDipTimer;

    private float shakeTimer;
    private float shakeIntensity;
    private Vector3 camOriginalLocalPos;
    private float fovPunchOffset;

    void Awake()
    {
        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (playerMovement == null) playerMovement = GetComponentInParent<PlayerMovement>();
        if (wallRunning == null) wallRunning = GetComponentInParent<WallRunning>();
        if (playerMovement != null) playerRb = playerMovement.GetComponent<Rigidbody>();
    }

    void OnEnable()
    {
        if (playerMovement != null)
            playerMovement.OnLand += HandleLanding;
    }

    void OnDisable()
    {
        if (playerMovement != null)
            playerMovement.OnLand -= HandleLanding;
    }

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (cam != null)
        {
            cam.fieldOfView = baseFov;
            camOriginalLocalPos = cam.transform.localPosition;
        }
    }

    void Update()
    {
        HandleCameraTilt();
        HandleMouseLook();
        HandleDynamicFov();
        HandleHeadbob();
        UpdateLandingOffset();
        ApplyCameraOffsets();
    }

    public void ResetCamera()
    {
        xRotation = 0f;
        yRotation = 0f;
        currentTilt = 0f;
        landingDipTimer = 0f;
        currentLandingY = 0f;
        shakeTimer = 0f;
    }

    private void HandleCameraTilt()
    {
        float targetTilt = 0f;

        if (playerMovement != null && playerMovement.isWallRunning && wallRunning != null)
        {
            if (wallRunning.IsWallRight) targetTilt = wallTiltAngle;
            else if (wallRunning.IsWallLeft) targetTilt = -wallTiltAngle;
        }
        else if (playerMovement != null)
        {
            targetTilt = -playerMovement.MoveInput.x * strafeTiltAngle;
        }

        currentTilt = Mathf.Lerp(currentTilt, targetTilt, Time.deltaTime * tiltSmoothSpeed);
    }

    private void HandleMouseLook()
    {
        if (Mouse.current == null) return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();

        yRotation += mouseDelta.x * sensX;
        xRotation -= mouseDelta.y * sensY;
        xRotation = Mathf.Clamp(xRotation, -89f, 89f);

        transform.rotation = Quaternion.Euler(xRotation, yRotation, currentTilt);

        if (orientation != null)
            orientation.rotation = Quaternion.Euler(0f, yRotation, 0f);
    }

    private void HandleDynamicFov()
    {
        if (cam == null || playerRb == null) return;

        Vector3 flatVel = new Vector3(playerRb.linearVelocity.x, 0f, playerRb.linearVelocity.z);
        float speedRatio = Mathf.InverseLerp(minSpeedForFov, maxSpeedForFov, flatVel.magnitude);

        float targetFov = Mathf.Lerp(baseFov, maxFov, speedRatio);

        if (playerMovement != null && playerMovement.isWallRunning)
            targetFov += wallRunFovBonus;

        fovPunchOffset = Mathf.Lerp(fovPunchOffset, 0f, Time.unscaledDeltaTime * 10f);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov + fovPunchOffset, Time.unscaledDeltaTime * fovSmoothSpeed);
    }

    private void HandleHeadbob()
    {
        if (playerMovement == null) return;

        bool shouldBob = playerMovement.IsGrounded
                         && !playerMovement.IsSliding
                         && !playerMovement.isWallRunning
                         && playerMovement.HorizontalSpeed > 1.5f;

        if (shouldBob)
        {
            float speedMultiplier = playerMovement.IsCrouching ? 0.65f : 1f;
            bobTimer += Time.deltaTime * bobFrequency * speedMultiplier;

            Vector3 targetBob = new Vector3(
                Mathf.Cos(bobTimer * 0.5f) * bobAmplitudeX,
                Mathf.Sin(bobTimer) * bobAmplitudeY,
                0f
            );
            currentBobOffset = Vector3.Lerp(currentBobOffset, targetBob, Time.deltaTime * 12f);
        }
        else
        {
            bobTimer = 0f;
            currentBobOffset = Vector3.Lerp(currentBobOffset, Vector3.zero, Time.deltaTime * 10f);
        }
    }

    private void HandleLanding(float impactSpeed)
    {
        float dip = Mathf.Clamp(impactSpeed * landingDipMultiplier, 0.05f, maxLandingDip);
        landingTargetY = -dip;
        landingDipTimer = 0.07f;

        if (impactSpeed >= heavyLandingThreshold)
        {
            Shake(heavyLandingShake, 0.12f);
        }
    }

    private void UpdateLandingOffset()
    {
        if (landingDipTimer > 0f)
        {
            landingDipTimer -= Time.deltaTime;
            currentLandingY = Mathf.Lerp(currentLandingY, landingTargetY, Time.deltaTime * 28f);
        }
        else
        {
            currentLandingY = Mathf.Lerp(currentLandingY, 0f, Time.deltaTime * 10f);
        }
    }

    private void ApplyCameraOffsets()
    {
        if (cam == null) return;

        Vector3 shakeOffset = Vector3.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            shakeOffset = Random.insideUnitSphere * shakeIntensity;
        }

        Vector3 totalOffset = currentBobOffset + new Vector3(0f, currentLandingY, 0f) + shakeOffset;
        cam.transform.localPosition = camOriginalLocalPos + totalOffset;
    }

    public void Shake(float intensity, float duration)
    {
        shakeIntensity = intensity;
        shakeTimer = duration;
    }

    public void FovPunch(float amount)
    {
        fovPunchOffset = amount;
    }
}