using UnityEngine;

public class FlyingRobot : MonoBehaviour
{
    [Header("Animation de vol")]
    public float hoverAmplitude = 0.35f;
    public float hoverSpeed = 2.5f;
    public float lookSpeed = 5f;

    public Transform visual;
    public ParticleSystem explosionParticles;

    private Collider hitCollider;
    private Transform playerTarget;
    private Vector3 visualStartPos;
    private float randomPhase;
    private bool isAlive = true;

    void Awake()
    {
        hitCollider = GetComponent<Collider>();
        if (visual != null) visualStartPos = visual.localPosition;
        randomPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    void OnEnable()
    {
        PlayerRespawn.OnAnyRespawn += RespawnRobot;
    }

    void OnDisable()
    {
        PlayerRespawn.OnAnyRespawn -= RespawnRobot;
    }

    void Start()
    {
        PlayerMovement pm = FindFirstObjectByType<PlayerMovement>();
        if (pm != null) playerTarget = pm.transform;
    }

    void Update()
    {
        if (!isAlive || visual == null) return;

        float offsetY = Mathf.Sin(Time.time * hoverSpeed + randomPhase) * hoverAmplitude;
        visual.localPosition = visualStartPos + Vector3.up * offsetY;

        if (playerTarget != null)
        {
            Vector3 dir = playerTarget.position - transform.position;
            dir.y *= 0.4f;
            if (dir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir);
                visual.rotation = Quaternion.Slerp(visual.rotation, targetRot, Time.deltaTime * lookSpeed);
            }
        }
    }

    public void Die()
    {
        if (!isAlive) return;
        isAlive = false;

        if (visual != null) visual.gameObject.SetActive(false);
        if (hitCollider != null) hitCollider.enabled = false;
        if (explosionParticles != null) explosionParticles.Play();
    }

    private void RespawnRobot()
    {
        isAlive = true;
        if (visual != null) visual.gameObject.SetActive(true);
        if (hitCollider != null) hitCollider.enabled = true;
    }
}