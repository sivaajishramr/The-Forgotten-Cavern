using UnityEngine;

/// <summary>
/// Grapple Hook Ring target that displays a glowing cyan indicator when the Blue Witch
/// enters <see cref="maxRange"/>.
/// </summary>
public class GrappleHook : MonoBehaviour
{
    [Header("Range & Indicator")]
    [SerializeField] private float maxRange = 8.5f;
    [SerializeField] private SpriteRenderer targetIndicator;
    [SerializeField] private Color inRangeColor = new Color(0.173f, 0.910f, 0.961f, 0.85f);
    [SerializeField] private Color targetedColor = new Color(0.75f, 1f, 1f, 1f);
    [SerializeField] private float pulseSpeed = 4.5f;

    private Transform playerTransform;
    private bool isTargeted;
    private Vector3 baseIndicatorScale = Vector3.one * 2.2f;

    private void Start()
    {
        if (targetIndicator == null)
        {
            Transform found = transform.Find("TargetIndicator");
            if (found != null)
            {
                targetIndicator = found.GetComponent<SpriteRenderer>();
            }
        }

        if (targetIndicator == null)
        {
            var indGo = new GameObject("TargetIndicator");
            indGo.transform.SetParent(transform, false);
            indGo.transform.localScale = baseIndicatorScale;
            targetIndicator = indGo.AddComponent<SpriteRenderer>();
            targetIndicator.sprite = CreateRingSprite();
            targetIndicator.sortingOrder = 2;
        }
        else
        {
            baseIndicatorScale = targetIndicator.transform.localScale;
        }

        targetIndicator.enabled = false;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
    }

    public void SetTargeted(bool targeted)
    {
        isTargeted = targeted;
    }

    private void Update()
    {
        if (targetIndicator == null || playerTransform == null)
        {
            return;
        }

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        bool inRange = dist <= maxRange;
        targetIndicator.enabled = inRange;

        if (!inRange)
        {
            isTargeted = false;
            return;
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
        float scaleMult = isTargeted ? Mathf.Lerp(1.05f, 1.32f, pulse) : Mathf.Lerp(0.92f, 1.12f, pulse);
        targetIndicator.transform.localScale = baseIndicatorScale * scaleMult;
        targetIndicator.color = isTargeted ? targetedColor : inRangeColor * Mathf.Lerp(0.65f, 1f, pulse);
    }

    private static Sprite CreateRingSprite()
    {
        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center) / (size * 0.5f);
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.72f) * 6f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, ring));
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
    }
}
