using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glowing cyan/violet rune anchor for <see cref="PlayerGrapple"/> with a pulsing highlight ring
/// when the player is within grapple range.
/// </summary>
public class GrapplePoint : MonoBehaviour
{
    public static readonly List<GrapplePoint> AllPoints = new List<GrapplePoint>();

    [Header("Highlight Settings")]
    [SerializeField] private SpriteRenderer highlightRing;
    [SerializeField] private float maxHighlightRange = 7.5f;
    [SerializeField] private float pulseSpeed = 4f;
    [SerializeField] private Color inRangeColor = new Color(0.173f, 0.910f, 0.961f, 0.95f);
    [SerializeField] private Color idleColor = new Color(0.55f, 0.35f, 0.95f, 0.3f);

    private Transform playerTransform;
    private Vector3 baseRingScale = Vector3.one * 1.8f;

    private void OnEnable()
    {
        if (!AllPoints.Contains(this))
        {
            AllPoints.Add(this);
        }
    }

    private void OnDisable()
    {
        AllPoints.Remove(this);
    }

    private void Start()
    {
        if (highlightRing == null)
        {
            Transform found = transform.Find("HighlightRing");
            if (found != null)
            {
                highlightRing = found.GetComponent<SpriteRenderer>();
            }
        }

        if (highlightRing != null)
        {
            baseRingScale = highlightRing.transform.localScale;
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
    }

    private void Update()
    {
        if (highlightRing == null || playerTransform == null)
        {
            return;
        }

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        bool inRange = dist <= maxHighlightRange;

        if (inRange)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
            highlightRing.transform.localScale = baseRingScale * Mathf.Lerp(0.9f, 1.25f, pulse);
            highlightRing.color = Color.Lerp(inRangeColor * 0.7f, inRangeColor, pulse);
        }
        else
        {
            highlightRing.transform.localScale = baseRingScale;
            highlightRing.color = idleColor;
        }
    }
}
