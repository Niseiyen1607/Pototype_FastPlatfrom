using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class KatanaController : MonoBehaviour
{
    private enum KatanaState
    {
        Sheathed,
        ReadyUp,
        Slashing,
        Cooldown
    }

    [Header("Dash (Boost de vitesse)")]
    public float dashSpeed = 30f;
    public float targetDashSpeed = 38f;        // Vitesse rapide quand tu fonces sur un robot verrouillé
    public float dashDuration = 0.18f;
    public float targetMaxDashDuration = 0.45f; // Laisse le temps d'atteindre un robot jusqu'à 14m
    public float cooldownDuration = 0.9f;
    public float groundMinUpwardAngle = 0.12f;

    [Header("Aim-Assist & Verrouillage")]
    public LayerMask whatIsEnemy;
    public float lockOnRange = 14f;
    public float lockOnMaxAngle = 30f;
    public float hitRadius = 1.9f;
    public float slashHitWindow = 0.25f;

    [Header("Récompense d'impact & Combo")]
    public float hitBounceUpVel = 10.5f;     // Vrai petit saut propre après chaque kill
    public float maxPostHitSpeed = 10f;      // Calme la vitesse horizontale pour ne pas dépasser le suivant
    public float hitStopDuration = 0.055f;
    public float readyUpSlowMoScale = 0.35f; // Ralenti UNIQUEMENT si un robot est verrouillé en l'air
    public float comboWindow = 1.5f;         // Temps pour enchaîner le coup inverse (bas -> haut)

    [Header("Animation & Positions")]
    public float slashAnimDuration = 0.11f;
    public float transitionSpeed = 16f;
    public float readyUpTremble = 0.004f;

    public Vector3 sheathePos = new Vector3(-0.48f, -0.52f, 0.42f);
    public Vector3 sheatheRot = new Vector3(-115f, 15f, -20f);
    public Vector3 emptyAirOffset = new Vector3(0f, -0.18f, -0.05f);

    public Vector3 readyUpPos = new Vector3(0.4f, -0.35f, 0.48f);
    public Vector3 readyUpRot = new Vector3(4f, 18f, 3f);

    public Vector3 slashStartPos = new Vector3(0.06f, 0.45f, 0.72f);
    public Vector3 slashStartRot = new Vector3(-30f, 0f, 8f);

    public Vector3 slashEndPos = new Vector3(0.02f, -0.52f, 0.72f);
    public Vector3 slashEndRot = new Vector3(115f, 0f, 8f);

    [Header("Weapon Sway")]
    public float swayAmount = 0.002f;
    public float maxSway = 0.04f;
    public float swaySmooth = 10f;

    [Header("Game Feel")]
    public float slashShakeIntensity = 0.09f;
    public float slashShakeDuration = 0.12f;
    public float hitShakeIntensity = 0.25f;
    public float hitShakeDuration = 0.18f;
    public float hitFovPunch = 12f;          // Boost visuel du FOV quand tu tranches un robot

    [Header("Références")]
    public Transform weaponHolder;
    public Transform katanaPivot;
    public TrailRenderer bladeTrail;
    public Transform camTransform;
    public RectTransform lockOnReticle;

    private Rigidbody rb;
    private PlayerMovement pm;
    private PlayerCam playerCam;
    private PlayerRespawn playerRespawn;
    private Camera cam;

    private KatanaState state = KatanaState.Sheathed;
    private float stateTimer;
    private float dashTimer;
    private float slashHitTimer;
    private float comboTimer;
    private bool useReverseSlash;
    private bool cooldownResetQueued;

    private bool hasDashCharge = true;
    private bool wasWallRunning;
    private Coroutine hitStopRoutine;

    private Collider currentAimTarget;
    private Collider activeDashTarget;
    private float currentDashSpeed;

    public bool HasDashCharge => hasDashCharge;

    private InputAction attackAction;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        pm = GetComponent<PlayerMovement>();
        playerCam = GetComponentInChildren<PlayerCam>();
        playerRespawn = GetComponent<PlayerRespawn>();
    }

    void OnEnable()
    {
        attackAction = new InputAction("Attack", binding: "<Mouse>/leftButton");
        attackAction.Enable();

        if (playerRespawn != null)
            playerRespawn.OnRespawn += HandleRespawn;
    }

    void OnDisable()
    {
        attackAction.Disable();

        if (playerRespawn != null)
            playerRespawn.OnRespawn -= HandleRespawn;

        StopHitStopImmediately();
        RestoreNormalTimeScale();
    }

    void Start()
    {
        if (playerCam != null && playerCam.cam != null)
        {
            cam = playerCam.cam;
            if (camTransform == null) camTransform = cam.transform;
        }

        if (bladeTrail != null)
            bladeTrail.emitting = false;

        if (katanaPivot != null)
        {
            katanaPivot.localPosition = sheathePos;
            katanaPivot.localRotation = Quaternion.Euler(sheatheRot);
        }

        if (lockOnReticle != null)
            lockOnReticle.gameObject.SetActive(false);
    }

    void Update()
    {
        UpdateTimers();
        UpdateDashRecharge();
        UpdateTargetLockOn();
        HandleWeaponSway();
        HandleInput();
        UpdateSlowMotion();
        UpdateDashTimer();
        CheckSlashHits();
        UpdateKatanaAnimation();
    }

    private void UpdateTimers()
    {
        if (comboTimer > 0f)
        {
            comboTimer -= Time.unscaledDeltaTime;
            if (comboTimer <= 0f)
                useReverseSlash = false;
        }
    }

    private void UpdateDashRecharge()
    {
        if (pm == null) return;

        if (pm.IsGrounded && !pm.isDashing && state != KatanaState.Slashing)
        {
            hasDashCharge = true;
        }

        if (pm.isWallRunning && !wasWallRunning && !pm.isDashing)
        {
            ResetCooldown();
        }

        wasWallRunning = pm.isWallRunning;
    }

    private void UpdateTargetLockOn()
    {
        currentAimTarget = hasDashCharge ? FindBestTarget() : null;

        if (lockOnReticle != null && cam != null)
        {
            if (currentAimTarget != null && currentAimTarget.enabled)
            {
                Vector3 screenPos = cam.WorldToScreenPoint(currentAimTarget.bounds.center);
                if (screenPos.z > 0f)
                {
                    lockOnReticle.gameObject.SetActive(true);
                    lockOnReticle.position = screenPos;
                    return;
                }
            }
            lockOnReticle.gameObject.SetActive(false);
        }
    }

    private Collider FindBestTarget()
    {
        if (camTransform == null) return null;

        Collider[] candidates = Physics.OverlapSphere(camTransform.position, lockOnRange, whatIsEnemy, QueryTriggerInteraction.Collide);
        Collider bestTarget = null;
        float bestAngle = lockOnMaxAngle;

        foreach (Collider col in candidates)
        {
            if (!col.enabled) continue;

            Vector3 dirToTarget = (col.bounds.center - camTransform.position).normalized;
            float angle = Vector3.Angle(camTransform.forward, dirToTarget);

            if (angle < bestAngle)
            {
                bestAngle = angle;
                bestTarget = col;
            }
        }

        return bestTarget;
    }

    private void HandleInput()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;

        if (state == KatanaState.Sheathed && hasDashCharge && attackAction.IsPressed())
        {
            state = KatanaState.ReadyUp;
        }
        else if (state == KatanaState.ReadyUp && !attackAction.IsPressed())
        {
            StartSlashAndDash();
        }
    }

    private void UpdateSlowMotion()
    {
        if (hitStopRoutine != null) return;

        // Ralenti UNIQUEMENT si on est en ReadyUp en l'air ET qu'un ennemi est verrouillé !
        bool shouldSlowMo = state == KatanaState.ReadyUp && !pm.IsGrounded && currentAimTarget != null;

        if (shouldSlowMo)
        {
            Time.timeScale = Mathf.Lerp(Time.timeScale, readyUpSlowMoScale, Time.unscaledDeltaTime * 15f);
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
        }
        else if (Time.timeScale < 0.99f)
        {
            RestoreNormalTimeScale();
        }
    }

    private void RestoreNormalTimeScale()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    private void StartSlashAndDash()
    {
        RestoreNormalTimeScale();

        state = KatanaState.Slashing;
        stateTimer = slashAnimDuration;
        cooldownResetQueued = false;
        hasDashCharge = false;

        Vector3 startP = useReverseSlash ? slashEndPos : slashStartPos;
        Vector3 startR = useReverseSlash ? slashEndRot : slashStartRot;

        if (katanaPivot != null)
        {
            katanaPivot.localPosition = startP;
            katanaPivot.localRotation = Quaternion.Euler(startR);
        }

        if (bladeTrail != null)
        {
            bladeTrail.Clear();
            bladeTrail.emitting = true;
        }

        if (playerCam != null)
            playerCam.Shake(slashShakeIntensity, slashShakeDuration);

        StartDash();
    }

    private void StartDash()
    {
        if (camTransform == null) return;

        pm.isDashing = true;
        pm.ForceStopCrouch();

        activeDashTarget = FindBestTarget();
        bool hasTarget = activeDashTarget != null;

        dashTimer = hasTarget ? targetMaxDashDuration : dashDuration;
        slashHitTimer = hasTarget ? targetMaxDashDuration : slashHitWindow;

        pm.TriggerExitSlope(dashTimer + 0.1f);
        rb.useGravity = false;

        Vector3 dashDir = camTransform.forward;

        if (hasTarget)
        {
            dashDir = (activeDashTarget.bounds.center - camTransform.position).normalized;
            currentDashSpeed = Mathf.Max(targetDashSpeed, rb.linearVelocity.magnitude);
        }
        else
        {
            if (pm.IsGrounded && dashDir.y < groundMinUpwardAngle)
            {
                dashDir.y = groundMinUpwardAngle;
                dashDir.Normalize();
            }
            currentDashSpeed = Mathf.Max(dashSpeed, rb.linearVelocity.magnitude);
        }

        rb.linearVelocity = dashDir * currentDashSpeed;
    }

    private void UpdateDashTimer()
    {
        if (!pm.isDashing) return;

        // Guide directement vers la cible verrouillée jusqu'à l'impact
        if (activeDashTarget != null && activeDashTarget.enabled && camTransform != null)
        {
            Vector3 toTarget = activeDashTarget.bounds.center - camTransform.position;
            if (toTarget.sqrMagnitude > 0.05f)
            {
                rb.linearVelocity = toTarget.normalized * currentDashSpeed;
            }
        }

        dashTimer -= Time.deltaTime;
        if (dashTimer <= 0f)
        {
            activeDashTarget = null;
            pm.isDashing = false;
            rb.useGravity = true;
        }
    }

    private void CheckSlashHits()
    {
        if (slashHitTimer <= 0f || camTransform == null) return;

        slashHitTimer -= Time.deltaTime;

        // Détecte autour du joueur et dans la direction du mouvement (marche même si on tourne déjà la caméra)
        Vector3 moveDir = rb.linearVelocity.sqrMagnitude > 1f ? rb.linearVelocity.normalized : camTransform.forward;
        Vector3 hitCenter = transform.position + moveDir * 0.8f;

        Collider[] hits = Physics.OverlapSphere(hitCenter, hitRadius, whatIsEnemy, QueryTriggerInteraction.Collide);

        bool hitAtLeastOne = false;

        foreach (Collider col in hits)
        {
            FlyingRobot robot = col.GetComponentInParent<FlyingRobot>();
            if (robot != null)
            {
                robot.Die();
                hitAtLeastOne = true;
            }
        }

        if (hitAtLeastOne)
        {
            OnEnemySliced();
        }
    }

    private void OnEnemySliced()
    {
        // 1. Termine le dash proprement
        activeDashTarget = null;
        slashHitTimer = 0f;
        pm.isDashing = false;
        dashTimer = 0f;
        rb.useGravity = true;

        // 2. Mini-Jump propre + vitesse horizontale contrôlée
        Vector3 horizontalVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        if (horizontalVel.magnitude > maxPostHitSpeed)
            horizontalVel = horizontalVel.normalized * maxPostHitSpeed;

        rb.linearVelocity = new Vector3(horizontalVel.x, hitBounceUpVel, horizontalVel.z);

        // 3. Alterne le prochain coup en combo + recharge immédiate du katana !
        useReverseSlash = !useReverseSlash;
        comboTimer = comboWindow;
        ResetCooldown();

        // 4. Gros Shake + FOV Punch + Hit-Stop
        if (playerCam != null)
        {
            playerCam.Shake(hitShakeIntensity, hitShakeDuration);
            playerCam.FovPunch(hitFovPunch);
        }

        TriggerHitStop();
    }

    private void TriggerHitStop()
    {
        if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
        hitStopRoutine = StartCoroutine(HitStopCoroutine());
    }

    private IEnumerator HitStopCoroutine()
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(hitStopDuration);
        hitStopRoutine = null;
        RestoreNormalTimeScale();
    }

    private void StopHitStopImmediately()
    {
        if (hitStopRoutine != null)
        {
            StopCoroutine(hitStopRoutine);
            hitStopRoutine = null;
        }
    }

    private void UpdateKatanaAnimation()
    {
        if (katanaPivot == null) return;

        float dt = Time.unscaledDeltaTime;
        Vector3 currentSheathePos = hasDashCharge ? sheathePos : sheathePos + emptyAirOffset;

        if (state == KatanaState.Sheathed)
        {
            katanaPivot.localPosition = Vector3.Lerp(katanaPivot.localPosition, currentSheathePos, dt * transitionSpeed);
            katanaPivot.localRotation = Quaternion.Slerp(katanaPivot.localRotation, Quaternion.Euler(sheatheRot), dt * transitionSpeed);
        }
        else if (state == KatanaState.ReadyUp)
        {
            Vector3 tremble = Random.insideUnitSphere * readyUpTremble;
            katanaPivot.localPosition = Vector3.Lerp(katanaPivot.localPosition, readyUpPos, dt * transitionSpeed) + tremble;
            katanaPivot.localRotation = Quaternion.Slerp(katanaPivot.localRotation, Quaternion.Euler(readyUpRot), dt * transitionSpeed);
        }
        else if (state == KatanaState.Slashing)
        {
            stateTimer -= dt;
            float t = 1f - Mathf.Clamp01(stateTimer / slashAnimDuration);
            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            Vector3 startP = useReverseSlash ? slashEndPos : slashStartPos;
            Vector3 endP = useReverseSlash ? slashStartPos : slashEndPos;
            Vector3 startR = useReverseSlash ? slashEndRot : slashStartRot;
            Vector3 endR = useReverseSlash ? slashStartRot : slashEndRot;

            katanaPivot.localPosition = Vector3.Lerp(startP, endP, easedT);
            katanaPivot.localRotation = Quaternion.Slerp(Quaternion.Euler(startR), Quaternion.Euler(endR), easedT);

            if (stateTimer <= 0f)
            {
                if (bladeTrail != null)
                    bladeTrail.emitting = false;

                if (cooldownResetQueued)
                {
                    cooldownResetQueued = false;
                    state = attackAction.IsPressed() ? KatanaState.ReadyUp : KatanaState.Sheathed;
                }
                else
                {
                    state = KatanaState.Cooldown;
                    stateTimer = cooldownDuration;
                }
            }
        }
        else if (state == KatanaState.Cooldown)
        {
            stateTimer -= dt;

            float elapsed = cooldownDuration - stateTimer;
            if (elapsed > 0.08f)
            {
                katanaPivot.localPosition = Vector3.Lerp(katanaPivot.localPosition, currentSheathePos, dt * 12f);
                katanaPivot.localRotation = Quaternion.Slerp(katanaPivot.localRotation, Quaternion.Euler(sheatheRot), dt * 12f);
            }

            if (stateTimer <= 0f)
            {
                state = KatanaState.Sheathed;
            }
        }
    }

    private void HandleWeaponSway()
    {
        if (weaponHolder == null || Mouse.current == null) return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        float swayX = Mathf.Clamp(-mouseDelta.x * swayAmount, -maxSway, maxSway);
        float swayY = Mathf.Clamp(-mouseDelta.y * swayAmount, -maxSway, maxSway);

        Vector3 targetSway = new Vector3(swayX, swayY, 0f);
        weaponHolder.localPosition = Vector3.Lerp(weaponHolder.localPosition, targetSway, Time.unscaledDeltaTime * swaySmooth);
    }

    private void HandleRespawn()
    {
        StopHitStopImmediately();
        RestoreNormalTimeScale();

        activeDashTarget = null;
        slashHitTimer = 0f;
        comboTimer = 0f;
        useReverseSlash = false;
        pm.isDashing = false;
        rb.useGravity = true;
        if (bladeTrail != null) bladeTrail.emitting = false;

        hasDashCharge = true;
        cooldownResetQueued = false;
        state = KatanaState.Sheathed;
    }

    public void ResetCooldown()
    {
        hasDashCharge = true;

        if (state == KatanaState.Cooldown)
        {
            state = attackAction.IsPressed() ? KatanaState.ReadyUp : KatanaState.Sheathed;
            stateTimer = 0f;
        }
        else if (state == KatanaState.Slashing)
        {
            cooldownResetQueued = true;
        }
    }
}