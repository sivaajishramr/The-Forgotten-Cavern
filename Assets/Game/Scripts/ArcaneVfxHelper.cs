using System.Collections;
using UnityEngine;

/// <summary>
/// Lightweight shared helper for spawning expanding arcane rune rings and
/// running a safe, self-restoring hit-stop effect.
/// </summary>
public class ArcaneVfxHelper : MonoBehaviour
{
    private static ArcaneVfxHelper hitStopRunner;
    private Coroutine hitStopCoroutine;
    private float preHitStopTimeScale = 1f;

    /// <summary>
    /// Spawns a brief expanding and fading sprite ring at <paramref name="position"/>.
    /// </summary>
    public static void SpawnExpandingRing(
        Vector3 position,
        Sprite ringSprite,
        Material material,
        float startScale,
        float endScale,
        float duration,
        Color color,
        int sortingOrder = 10)
    {
        if (ringSprite == null)
        {
            return;
        }

        var ringGo = new GameObject("ArcaneRuneRingFlash");
        ringGo.transform.position = position;
        ringGo.transform.localScale = Vector3.one * startScale;

        var sr = ringGo.AddComponent<SpriteRenderer>();
        sr.sprite = ringSprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        if (material != null)
        {
            sr.sharedMaterial = material;
        }

        var runner = ringGo.AddComponent<ArcaneVfxHelper>();
        runner.StartCoroutine(runner.AnimateRing(sr, startScale, endScale, duration, color));
    }

    /// <summary>
    /// Triggers a brief unscaled hit-stop pause (e.g. 0.03s) without risking a stuck timeScale.
    /// </summary>
    public static void TriggerHitStop(float duration)
    {
        if (duration <= 0f)
        {
            return;
        }

        if (hitStopRunner == null)
        {
            var go = new GameObject("ArcaneHitStopRunner");
            DontDestroyOnLoad(go);
            hitStopRunner = go.AddComponent<ArcaneVfxHelper>();
        }

        hitStopRunner.RunHitStop(duration);
    }

    private void RunHitStop(float duration)
    {
        if (hitStopCoroutine != null)
        {
            StopCoroutine(hitStopCoroutine);
        }
        else
        {
            preHitStopTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        }

        hitStopCoroutine = StartCoroutine(HitStopRoutine(duration));
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = preHitStopTimeScale;
        hitStopCoroutine = null;
    }

    private IEnumerator AnimateRing(
        SpriteRenderer sr,
        float startScale,
        float endScale,
        float duration,
        Color baseColor)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, eased);
            Color c = baseColor;
            c.a = baseColor.a * (1f - t);
            sr.color = c;
            yield return null;
        }

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (hitStopRunner == this && hitStopCoroutine != null)
        {
            Time.timeScale = preHitStopTimeScale;
            hitStopCoroutine = null;
        }
    }
}
