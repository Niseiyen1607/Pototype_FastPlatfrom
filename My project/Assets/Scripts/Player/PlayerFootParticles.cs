using UnityEngine;

public class PlayerFootParticles : MonoBehaviour
{
    [Header("Systèmes de particules")]
    public ParticleSystem jumpLandParticles;
    public ParticleSystem slideTrailParticles;

    [Header("Quantité de cubes")]
    public int jumpEmitCount = 8;
    public int minLandEmitCount = 6;
    public int maxLandEmitCount = 16;

    private PlayerMovement pm;
    private WallRunning wallRunning;

    void Awake()
    {
        pm = GetComponent<PlayerMovement>();
        wallRunning = GetComponent<WallRunning>();
    }

    void OnEnable()
    {
        if (pm != null)
        {
            pm.OnJump += HandleJump;
            pm.OnLand += HandleLand;
        }
        if (wallRunning != null)
        {
            wallRunning.OnWallJump += HandleJump;
        }
    }

    void OnDisable()
    {
        if (pm != null)
        {
            pm.OnJump -= HandleJump;
            pm.OnLand -= HandleLand;
        }
        if (wallRunning != null)
        {
            wallRunning.OnWallJump -= HandleJump;
        }
    }

    void Update()
    {
        if (pm == null || slideTrailParticles == null) return;

        bool shouldEmitTrail = (pm.IsSliding && pm.IsGrounded && pm.HorizontalSpeed > 5f) || pm.isWallRunning;

        if (shouldEmitTrail && !slideTrailParticles.isPlaying)
            slideTrailParticles.Play();
        else if (!shouldEmitTrail && slideTrailParticles.isPlaying)
            slideTrailParticles.Stop();
    }

    private void HandleJump()
    {
        if (jumpLandParticles != null)
            jumpLandParticles.Emit(jumpEmitCount);
    }

    private void HandleLand(float impactSpeed)
    {
        if (jumpLandParticles == null) return;

        int count = Mathf.Clamp(Mathf.RoundToInt(impactSpeed), minLandEmitCount, maxLandEmitCount);
        jumpLandParticles.Emit(count);
    }
}