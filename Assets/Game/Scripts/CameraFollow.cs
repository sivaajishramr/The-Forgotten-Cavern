using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Camera Settings")]
    public Transform target;
    public float smoothSpeed = 5f;

    [Header("Camera Offset")]
    public Vector3 offset = new Vector3(0f, 0f, -10f);

    private float shakeTimer;
    private float shakeMagnitude;

    /// <summary>
    /// Triggers a brief screen shake for the specified duration and magnitude.
    /// </summary>
    public void Shake(float duration, float magnitude = 0.15f)
    {
        shakeTimer = Mathf.Max(shakeTimer, duration);
        shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        Vector3 targetPosition = target.position + offset;

        Vector3 smoothPosition = Vector3.Lerp(
            transform.position,
            targetPosition,
            smoothSpeed * Time.deltaTime
        );

        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.deltaTime;
            Vector2 jitter = Random.insideUnitCircle * shakeMagnitude;
            smoothPosition += new Vector3(jitter.x, jitter.y, 0f);
        }

        transform.position = smoothPosition;
    }
}