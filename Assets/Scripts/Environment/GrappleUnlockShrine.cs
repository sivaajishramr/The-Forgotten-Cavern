using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Glowing shrine trigger that unlocks <see cref="PlayerGrapple"/> on contact,
/// bursts cyan particles, and shows a brief floating prompt.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class GrappleUnlockShrine : MonoBehaviour
{
    [Header("Prompt Settings")]
    [SerializeField] private string unlockPrompt = "Spectral Web Unlocked — Press E or Middle-Click near Hook Rings to Pull & Vault";
    [SerializeField] private float promptDuration = 2.6f;
    [SerializeField] private Color activatedColor = new Color(0.45f, 0.55f, 0.75f, 0.65f);

    private bool hasUnlocked;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasUnlocked || !other.CompareTag("Player"))
        {
            return;
        }

        if (!other.TryGetComponent<PlayerGrapple>(out var playerGrapple))
        {
            return;
        }

        hasUnlocked = true;
        playerGrapple.UnlockGrapple();

        if (TryGetComponent<SpriteRenderer>(out var sr))
        {
            sr.color = activatedColor;
        }

        SpawnUnlockBurst();
        SpawnFloatingPrompt();
    }

    private void SpawnUnlockBurst()
    {
        var burstGo = new GameObject("GrappleShrineBurst");
        burstGo.transform.position = transform.position + Vector3.up * 0.5f;

        var ps = burstGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.173f, 0.910f, 0.961f, 1f),
            new Color(0.62f, 0.42f, 1f, 1f)
        );
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.4f;

        var rend = burstGo.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            rend.sortingOrder = 15;
            rend.material = new Material(Shader.Find("Sprites/Default"));
        }

        ps.Play();
        Destroy(burstGo, 1.5f);
    }

    private void SpawnFloatingPrompt()
    {
        var canvasGo = new GameObject("GrapplePromptCanvas");
        canvasGo.transform.position = transform.position + new Vector3(0f, 1.8f, 0f);
        canvasGo.transform.localScale = Vector3.one * 0.015f;

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;

        var rt = canvasGo.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(540f, 80f);

        var textGo = new GameObject("PromptText");
        textGo.transform.SetParent(canvasGo.transform, false);
        var text = textGo.AddComponent<Text>();
        text.text = unlockPrompt;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 24;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(0.45f, 0.98f, 1f, 1f);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;

        var textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        StartCoroutine(AnimatePromptRoutine(canvasGo, text));
    }

    private IEnumerator AnimatePromptRoutine(GameObject canvasGo, Text text)
    {
        float elapsed = 0f;
        Vector3 startPos = canvasGo.transform.position;
        Color startColor = text.color;

        while (elapsed < promptDuration && canvasGo != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / promptDuration);
            canvasGo.transform.position = startPos + new Vector3(0f, t * 0.9f, 0f);
            float alpha = t > 0.65f ? Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f) : 1f;
            text.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
            yield return null;
        }

        if (canvasGo != null)
        {
            Destroy(canvasGo);
        }
    }
}
