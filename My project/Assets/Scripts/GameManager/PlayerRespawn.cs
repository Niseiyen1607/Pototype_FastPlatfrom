using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerRespawn : MonoBehaviour
{
    public float fallLimitY = -15f;     
    public Transform customSpawnPoint;  

    public event Action OnRespawn;
    public static event Action OnAnyRespawn;

    private Vector3 startPosition;
    private Rigidbody rb;
    private PlayerMovement pm;
    private PlayerCam playerCam;

    private InputAction restartAction;

    void OnEnable()
    {
        restartAction = new InputAction("Restart", binding: "<Keyboard>/r");
        restartAction.Enable();
    }

    void OnDisable()
    {
        restartAction.Disable();
    }

    void Start()
    {
        startPosition = transform.position;
        rb = GetComponent<Rigidbody>();
        pm = GetComponent<PlayerMovement>();
        playerCam = GetComponentInChildren<PlayerCam>();
    }

    void Update()
    {
        if (restartAction.WasPressedThisFrame() || transform.position.y < fallLimitY)
        {
            Respawn();
        }
    }

    public void Respawn()
    {
        Vector3 targetPos = customSpawnPoint != null ? customSpawnPoint.position : startPosition;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.useGravity = true;
        rb.position = targetPos;
        transform.position = targetPos;

        if (pm != null)
        {
            pm.isWallRunning = false;
            pm.ForceStopCrouch();
        }

        if (playerCam != null)
        {
            playerCam.ResetCamera();
        }

        OnRespawn?.Invoke();
        OnAnyRespawn?.Invoke();
    }
}