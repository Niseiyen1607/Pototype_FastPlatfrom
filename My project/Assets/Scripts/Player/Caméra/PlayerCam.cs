using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCam : MonoBehaviour
{
    [Header("Sensibilité (mets ~0.2 dans l'Inspector)")]
    public float sensX = 0.2f;
    public float sensY = 0.2f;

    [Header("FOV Dynamique")]
    public float baseFov = 80f;
    public float maxFov = 102f;
    public float minSpeedForFov = 12f;
    public float maxSpeedForFov = 26f; 
    public float wallRunFovBonus = 5f;
    public float fovSmoothSpeed = 8f;

    [Header("Inclinaison Caméra (Tilt)")]
    public float wallTiltAngle = 12f;
    public float strafeTiltAngle = 2.5f;
    public float tiltSmoothSpeed = 10f;

    [Header("Références (auto-détectées si vides)")]
    public Transform orientation;
    public Camera cam;
    public PlayerMovement playerMovement;
    public WallRunning wallRunning;

    private Rigidbody playerRb;
    private float xRotation;
    private float yRotation;
    private float currentTilt;

    private float shakeTimer;
    private float shakeIntensity;
    private Vector3 camOriginalLocalPos;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (cam == null) cam = GetComponentInChildren<Camera>();
        if (playerMovement == null) playerMovement = GetComponentInParent<PlayerMovement>();
        if (wallRunning == null) wallRunning = GetComponentInParent<WallRunning>();
        if (playerMovement != null) playerRb = playerMovement.GetComponent<Rigidbody>();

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
        HandleCameraShake();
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

        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Time.deltaTime * fovSmoothSpeed);
    }

    private void HandleCameraShake()
    {
        if (cam == null) return;

        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.deltaTime;
            Vector3 randomOffset = Random.insideUnitSphere * shakeIntensity;
            cam.transform.localPosition = camOriginalLocalPos + randomOffset;
        }
        else
        {
            cam.transform.localPosition = Vector3.Lerp(cam.transform.localPosition, camOriginalLocalPos, Time.deltaTime * 20f);
        }
    }

    public void Shake(float intensity, float duration)
    {
        shakeIntensity = intensity;
        shakeTimer = duration;
    }
}