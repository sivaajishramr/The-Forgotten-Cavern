using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Lightweight, zero-allocation off-screen sleeper that disables distant enemies,
/// Animators, ParticleSystems, and local Point Light2Ds outside the camera radius.
/// </summary>
public class CameraProximityActivator : MonoBehaviour
{
    [System.Serializable]
    public struct ManagedTarget
    {
        public GameObject rootObject;
        public bool toggleWholeGameObject;
        public Animator animator;
        public Light2D localLight;
        public ParticleSystem particleSys;
        [HideInInspector] public bool isActive;
    }

    [Header("Proximity Settings")]
    [SerializeField] private float wakeRadius = 18f;
    [SerializeField] private float sleepRadius = 21f;
    [SerializeField] private float checkInterval = 0.2f;
    [SerializeField] private ManagedTarget[] targets;

    private Transform cameraTransform;
    private float checkTimer;

    private void Start()
    {
        if (Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        for (int i = 0; i < (targets != null ? targets.Length : 0); i++)
        {
            targets[i].isActive = true;
        }

        EvaluateProximity();
    }

    private void Update()
    {
        if (cameraTransform == null || targets == null || targets.Length == 0)
        {
            return;
        }

        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer <= 0f)
        {
            checkTimer = checkInterval;
            EvaluateProximity();
        }
    }

    private void EvaluateProximity()
    {
        if (cameraTransform == null || targets == null) return;

        Vector2 camPos = new Vector2(cameraTransform.position.x, cameraTransform.position.y);
        float wakeSq = wakeRadius * wakeRadius;
        float sleepSq = sleepRadius * sleepRadius;

        for (int i = 0; i < targets.Length; i++)
        {
            GameObject go = targets[i].rootObject;
            if (go == null) continue;

            Vector3 p = go.transform.position;
            float dx = p.x - camPos.x;
            float dy = p.y - camPos.y;
            float distSq = dx * dx + dy * dy;

            bool shouldBeActive = targets[i].isActive ? (distSq <= sleepSq) : (distSq <= wakeSq);
            if (shouldBeActive == targets[i].isActive) continue;

            targets[i].isActive = shouldBeActive;

            if (targets[i].toggleWholeGameObject)
            {
                if (go.activeSelf != shouldBeActive) go.SetActive(shouldBeActive);
            }
            else
            {
                if (targets[i].animator != null) targets[i].animator.enabled = shouldBeActive;
                if (targets[i].localLight != null) targets[i].localLight.enabled = shouldBeActive;
                if (targets[i].particleSys != null)
                {
                    if (shouldBeActive) targets[i].particleSys.Play();
                    else targets[i].particleSys.Pause();
                }
            }
        }
    }
}
