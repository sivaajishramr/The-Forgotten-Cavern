using UnityEngine;

/// <summary>
/// Distance-scaled camera tremor applied cleanly after CameraFollow.LateUpdate
/// and restored before the next frame's follow calculation so the camera never drifts.
/// </summary>
[DefaultExecutionOrder(100)]
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    [Header("Shake Tuning")]
    [SerializeField] private float noiseFrequency = 26f;
    [SerializeField] private float fullIntensityRadius = 6f;

    private float shakeIntensity;
    private float shakeDuration;
    private float shakeTimer;
    private float noiseSeedX;
    private float noiseSeedY;
    private Vector3 lastAppliedOffset;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        noiseSeedX = Random.Range(0f, 100f);
        noiseSeedY = Random.Range(100f, 200f);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnDisable()
    {
        if (lastAppliedOffset != Vector3.zero)
        {
            transform.position -= lastAppliedOffset;
            lastAppliedOffset = Vector3.zero;
        }
        shakeTimer = 0f;
        shakeIntensity = 0f;
    }

    /// <summary>
    /// Triggers a damped tremor scaled by distance from the camera/listener position.
    /// </summary>
    public void Shake(float intensity, float duration, Vector3 sourceWorldPos, float maxHearRadius = 18f)
    {
        if (intensity <= 0f || duration <= 0f)
        {
            return;
        }

        Vector2 camXY = new Vector2(transform.position.x, transform.position.y);
        Vector2 srcXY = new Vector2(sourceWorldPos.x, sourceWorldPos.y);
        float dist = Vector2.Distance(camXY, srcXY);

        if (dist >= maxHearRadius)
        {
            return;
        }

        float falloff = 1f;
        if (dist > fullIntensityRadius)
        {
            float t = Mathf.InverseLerp(maxHearRadius, fullIntensityRadius, dist);
            falloff = t * t; // smooth quadratic taper to zero
        }

        float scaledIntensity = intensity * falloff;
        if (scaledIntensity <= 0.001f)
        {
            return;
        }

        if (scaledIntensity >= shakeIntensity || shakeTimer <= 0f)
        {
            shakeIntensity = scaledIntensity;
        }
        else
        {
            shakeIntensity = Mathf.Max(shakeIntensity, scaledIntensity);
        }

        shakeDuration = Mathf.Max(shakeDuration, duration);
        shakeTimer = Mathf.Max(shakeTimer, duration);
    }

    private void Update()
    {
        // Strip the previous frame's offset before CameraFollow reads transform.position in LateUpdate.
        if (lastAppliedOffset != Vector3.zero)
        {
            transform.position -= lastAppliedOffset;
            lastAppliedOffset = Vector3.zero;
        }
    }

    private void LateUpdate()
    {
        if (shakeTimer <= 0f)
        {
            shakeIntensity = 0f;
            return;
        }

        shakeTimer -= Time.unscaledDeltaTime;
        float progress = shakeDuration > 0f ? Mathf.Clamp01(shakeTimer / shakeDuration) : 0f;
        float damper = progress * progress;

        float timeSample = Time.unscaledTime * noiseFrequency;
        float nx = (Mathf.PerlinNoise(noiseSeedX, timeSample) * 2f - 1f);
        float ny = (Mathf.PerlinNoise(noiseSeedY, timeSample) * 2f - 1f);

        Vector3 offset = new Vector3(nx, ny, 0f) * (shakeIntensity * damper);
        transform.position += offset;
        lastAppliedOffset = offset;
    }
}
