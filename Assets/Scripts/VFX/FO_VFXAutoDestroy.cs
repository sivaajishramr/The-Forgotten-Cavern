using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Auto-destroys one-shot boss VFX objects and optionally flares + fades a child Light2D.
/// </summary>
public class FO_VFXAutoDestroy : MonoBehaviour
{
    [SerializeField] private float lifetime = 0.55f;
    [SerializeField] private Light2D impactLight;
    [SerializeField] private float peakLightIntensity = 3.2f;
    [SerializeField] private float flareHoldTime = 0.08f;
    [SerializeField] private float lightFadeEndTime = 0.35f;

    private float elapsed;

    private void Awake()
    {
        if (impactLight != null)
        {
            impactLight.intensity = peakLightIntensity;
        }
    }

    private void Update()
    {
        elapsed += Time.deltaTime;

        if (impactLight != null)
        {
            if (elapsed <= flareHoldTime)
            {
                impactLight.intensity = peakLightIntensity;
            }
            else if (elapsed <= lightFadeEndTime)
            {
                float t = Mathf.InverseLerp(flareHoldTime, lightFadeEndTime, elapsed);
                impactLight.intensity = Mathf.Lerp(peakLightIntensity, 0f, t);
            }
            else
            {
                impactLight.intensity = 0f;
            }
        }

        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
        }
    }
}
