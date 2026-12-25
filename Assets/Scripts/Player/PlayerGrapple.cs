using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Strict GrappleHookRing Pull-and-Release system with braided two-layer ethereal silk web
/// visuals, gossamer side-branching filaments, impact burst, streaming rope particles,
/// procedural thwip/zip audio, and subtle camera shake.
/// </summary>
public class PlayerGrapple : MonoBehaviour
{
    [Header("Unlock & Grapple Settings")]
    [SerializeField] private bool isUnlocked = false;
    [SerializeField] private float maxRange = 8.5f;
    [SerializeField] private float pullSpeed = 18f;
    [SerializeField] private float releaseBoostY = 8.5f;
    [SerializeField] private float releaseBoostX = 4.0f;
    [SerializeField] private float grappleCooldown = 0.5f;
    [SerializeField] private float manaCost = 10f;
    [SerializeField] private float detachDistance = 1.1f;
    [SerializeField] private float maxPullTime = 1.2f;
    [SerializeField] private LayerMask grappleHookLayer;
    [SerializeField] private LayerMask solidGroundLayer;

    [Header("Visuals & Polish")]
    [SerializeField] private Transform webOrigin;
    [SerializeField] private Material outerWeaveMaterial;
    [SerializeField] private GameObject webImpactVFXPrefab;
    [SerializeField] private float textureScrollSpeed = 4.5f;
    [SerializeField] private float webWaveAmplitude = 0.14f;
    [SerializeField] private float webWaveFrequency = 14f;

    private const int LineSegments = 20;
    private static readonly Color CoreWhiteCyan = new Color(0.878f, 0.980f, 1.0f, 1f); // #E0FAFF
    private static readonly Color VibrantCyan = new Color(0.173f, 0.910f, 0.961f, 0.5f); // #2CE8F5 @ 0.5 alpha
    private static readonly Color SparkCyan = new Color(0.173f, 0.910f, 0.961f, 1f);

    private Rigidbody2D rb;
    private CapsuleCollider2D capsuleCol;
    private PlayerMovement playerMovement;
    private PlayerAttack playerAttack;
    private Camera cachedMainCamera;
    private CameraFollow cameraFollow;
    private AudioSource audioSource;
    private AudioClip thwipClip;

    private LineRenderer coreSilkLine;
    private LineRenderer outerWeaveLine;
    private Material runtimeOuterMat;
    private Material unlitSparkMat;
    private GameObject activeImpactVFX;

    private readonly List<Collider2D> hookResults = new List<Collider2D>(8);
    private ContactFilter2D hookFilter;

    private bool isGrappling;
    private float cooldownRemaining;
    private float pullElapsed;
    private float streamTimer;
    private float originalGravity = 2f;
    private float pullDirectionX = 1f;
    private GrappleHook highlightedHook;
    private GrappleHook activeHook;

    public bool IsUnlocked => isUnlocked;
    public bool IsGrappling => isGrappling;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        capsuleCol = GetComponent<CapsuleCollider2D>();
        playerMovement = GetComponent<PlayerMovement>();
        playerAttack = GetComponent<PlayerAttack>();
        cachedMainCamera = Camera.main;
        cameraFollow = cachedMainCamera != null ? cachedMainCamera.GetComponent<CameraFollow>() : null;

        if (grappleHookLayer.value == 0)
        {
            int mask = LayerMask.GetMask("GrappleHook");
            grappleHookLayer = mask != 0 ? mask : LayerMask.GetMask("Default");
        }

        if (solidGroundLayer.value == 0)
        {
            int gMask = LayerMask.GetMask("ground");
            solidGroundLayer = gMask != 0 ? gMask : LayerMask.GetMask("Default");
        }

        hookFilter = new ContactFilter2D
        {
            useLayerMask = true,
            layerMask = grappleHookLayer,
            useTriggers = true
        };

        if (webOrigin == null)
        {
            Transform fp = transform.Find("FirePoint");
            webOrigin = fp != null ? fp : transform;
        }

        unlitSparkMat = new Material(Shader.Find("Sprites/Default"));
        CreateWebLines();
        SetupAudio();
    }

    private void Update()
    {
        if (cooldownRemaining > 0f)
        {
            cooldownRemaining = Mathf.Max(0f, cooldownRemaining - Time.deltaTime);
        }

        if (isGrappling)
        {
            pullElapsed += Time.deltaTime;
            UpdateWebLinesVisual();

            if (activeImpactVFX != null)
            {
                activeImpactVFX.transform.Rotate(0f, 0f, 160f * Time.deltaTime);
            }

            streamTimer -= Time.deltaTime;
            if (streamTimer <= 0f)
            {
                streamTimer = 0.045f;
                SpawnRopeStreamSpark();
            }

            if (activeHook == null || IsJumpPressed() || pullElapsed >= maxPullTime)
            {
                EndGrapple(applyBoost: true);
            }
            return;
        }

        if (!isUnlocked)
        {
            SetHighlightedHook(null);
            return;
        }

        GrappleHook candidate = FindBestHook();
        SetHighlightedHook(candidate);

        if (candidate != null && cooldownRemaining <= 0f && IsGrapplePressed())
        {
            if (playerAttack == null || playerAttack.TrySpendMana(manaCost))
            {
                StartGrapple(candidate);
            }
        }
    }

    private void FixedUpdate()
    {
        if (!isGrappling || rb == null || activeHook == null)
        {
            return;
        }

        Vector2 toHook = (Vector2)activeHook.transform.position - rb.position;
        float dist = toHook.magnitude;

        if (dist <= detachDistance)
        {
            EndGrapple(applyBoost: true);
            return;
        }

        Vector2 dir = toHook / dist;
        if (Mathf.Abs(dir.x) > 0.05f)
        {
            pullDirectionX = Mathf.Sign(dir.x);
        }

        if (IsSurfaceBlocking(dir, pullSpeed * Time.fixedDeltaTime + 0.06f))
        {
            EndGrapple(applyBoost: true);
            return;
        }

        rb.linearVelocity = dir * pullSpeed;
    }

    /// <summary>
    /// Unlocks the Pull-and-Release Grapple Hook ability.
    /// </summary>
    public void UnlockGrapple()
    {
        isUnlocked = true;
        cooldownRemaining = 0f;
    }

    private void StartGrapple(GrappleHook hook)
    {
        activeHook = hook;
        isGrappling = true;
        pullElapsed = 0f;
        streamTimer = 0f;
        cooldownRemaining = grappleCooldown;

        float dx = hook.transform.position.x - transform.position.x;
        pullDirectionX = Mathf.Abs(dx) > 0.05f ? Mathf.Sign(dx) : (transform.localScale.x >= 0f ? 1f : -1f);
        transform.localScale = new Vector3(pullDirectionX, 1f, 1f);

        if (playerMovement != null)
        {
            playerMovement.enabled = false;
        }

        if (rb != null)
        {
            originalGravity = rb.gravityScale;
            rb.gravityScale = 0f;
        }

        if (coreSilkLine != null) coreSilkLine.enabled = true;
        if (outerWeaveLine != null) outerWeaveLine.enabled = true;

        UpdateWebLinesVisual();
        SpawnConnectEffects(hook.transform.position);
        SpawnGossamerBranches(webOrigin != null ? webOrigin.position : transform.position, hook.transform.position);

        if (audioSource != null && thwipClip != null)
        {
            audioSource.PlayOneShot(thwipClip, 0.55f);
        }

        if (cameraFollow != null)
        {
            cameraFollow.Shake(0.05f, 0.08f);
        }
    }

    private void EndGrapple(bool applyBoost)
    {
        if (!isGrappling)
        {
            return;
        }

        isGrappling = false;
        activeHook = null;

        if (coreSilkLine != null) coreSilkLine.enabled = false;
        if (outerWeaveLine != null) outerWeaveLine.enabled = false;

        if (activeImpactVFX != null)
        {
            Destroy(activeImpactVFX);
            activeImpactVFX = null;
        }

        if (rb != null)
        {
            rb.gravityScale = originalGravity;
            if (applyBoost)
            {
                rb.linearVelocity = new Vector2(pullDirectionX * releaseBoostX, releaseBoostY);
            }
        }

        if (playerMovement != null)
        {
            playerMovement.enabled = true;
        }
    }

    private void UpdateWebLinesVisual()
    {
        if (coreSilkLine == null || outerWeaveLine == null || activeHook == null)
        {
            return;
        }

        Vector2 start = webOrigin != null ? (Vector2)webOrigin.position : (Vector2)transform.position;
        Vector2 end = activeHook.transform.position;
        Vector2 delta = end - start;
        Vector2 perp = delta.sqrMagnitude > 0.0001f ? new Vector2(-delta.y, delta.x).normalized : Vector2.up;

        // Animate braided silk texture tiling offset
        if (runtimeOuterMat != null)
        {
            runtimeOuterMat.mainTextureOffset = new Vector2(-Time.time * textureScrollSpeed, 0f);
        }

        // Stronger ripple at initial cast, settling into subtle organic weave
        float env = pullElapsed < 0.12f ? Mathf.Lerp(1.6f, 0.5f, pullElapsed / 0.12f) : 0.5f;

        for (int i = 0; i < LineSegments; i++)
        {
            float t = i / (float)(LineSegments - 1);
            float pin = Mathf.Sin(t * Mathf.PI); // 0 at endpoints so both ends stay anchored
            Vector2 basePos = Vector2.Lerp(start, end, t);

            float waveCore = Mathf.Sin(t * webWaveFrequency - Time.time * 18f) * webWaveAmplitude * env * pin;
            float waveOuter = Mathf.Cos(t * (webWaveFrequency * 0.85f) + Time.time * 14f) * (webWaveAmplitude * 1.2f) * env * pin;

            coreSilkLine.SetPosition(i, basePos + perp * waveCore);
            outerWeaveLine.SetPosition(i, basePos + perp * waveOuter);
        }
    }

    private void SpawnConnectEffects(Vector3 hookPos)
    {
        // 1. Instant 18-particle cyan silk & spark burst
        var burstGo = new GameObject("WebConnectBurst");
        burstGo.transform.position = hookPos;
        var ps = burstGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.4f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startColor = new ParticleSystem.MinMaxGradient(CoreWhiteCyan, SparkCyan);
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;

        var rend = burstGo.GetComponent<ParticleSystemRenderer>();
        rend.sortingOrder = 10;
        rend.material = unlitSparkMat;

        ps.Play();
        Destroy(burstGo, 0.6f);

        // 2. Persistent WebImpactVFX wrap around the hook ring while tethered
        if (webImpactVFXPrefab != null)
        {
            activeImpactVFX = Instantiate(webImpactVFXPrefab, hookPos, Quaternion.identity);
        }
    }

    private void SpawnGossamerBranches(Vector3 handPos, Vector3 hookPos)
    {
        // 2 small branches near hand, 3 near hook ring
        for (int i = 0; i < 5; i++)
        {
            Vector3 origin = i < 2 ? handPos : hookPos;
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float len = Random.Range(0.45f, 0.9f);
            Vector3 tip = origin + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * len;
            StartCoroutine(FadeBranchRoutine(origin, tip));
        }
    }

    private IEnumerator FadeBranchRoutine(Vector3 start, Vector3 end)
    {
        var branchGo = new GameObject("WebGossamerBranch");
        var lr = branchGo.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startWidth = 0.03f;
        lr.endWidth = 0.005f;
        lr.useWorldSpace = true;
        lr.sortingOrder = 7;
        lr.material = unlitSparkMat;

        float elapsed = 0f;
        const float duration = 0.22f;
        while (elapsed < duration && lr != null)
        {
            elapsed += Time.deltaTime;
            float a = Mathf.Lerp(0.85f, 0f, elapsed / duration);
            Color c = new Color(CoreWhiteCyan.r, CoreWhiteCyan.g, CoreWhiteCyan.b, a);
            lr.startColor = c;
            lr.endColor = new Color(SparkCyan.r, SparkCyan.g, SparkCyan.b, a * 0.5f);
            yield return null;
        }

        if (branchGo != null)
        {
            Destroy(branchGo);
        }
    }

    private void SpawnRopeStreamSpark()
    {
        if (activeHook == null)
        {
            return;
        }

        Vector3 handPos = webOrigin != null ? webOrigin.position : transform.position;
        Vector3 hookPos = activeHook.transform.position;
        Vector3 spawnPos = Vector3.Lerp(hookPos, handPos, Random.Range(0.1f, 0.5f));
        Vector3 dirToHand = (handPos - hookPos).normalized;

        var sparkGo = new GameObject("WebStreamSpark");
        sparkGo.transform.position = spawnPos;
        var ps = sparkGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.startLifetime = 0.22f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        main.startColor = SparkCyan;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = dirToHand.x * 7f;
        vel.y = dirToHand.y * 7f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });

        var rend = sparkGo.GetComponent<ParticleSystemRenderer>();
        rend.sortingOrder = 9;
        rend.material = unlitSparkMat;

        ps.Play();
        Destroy(sparkGo, 0.35f);
    }

    private void CreateWebLines()
    {
        var webVisual = new GameObject("WebVisual");
        webVisual.transform.SetParent(transform, false);

        coreSilkLine = webVisual.AddComponent<LineRenderer>();
        coreSilkLine.positionCount = LineSegments;
        coreSilkLine.startWidth = 0.08f;
        coreSilkLine.endWidth = 0.04f;
        coreSilkLine.useWorldSpace = true;
        coreSilkLine.sortingOrder = 7;
        coreSilkLine.material = unlitSparkMat;
        coreSilkLine.startColor = CoreWhiteCyan;
        coreSilkLine.endColor = CoreWhiteCyan;
        coreSilkLine.enabled = false;

        var outerGo = new GameObject("WebOuterGlow");
        outerGo.transform.SetParent(webVisual.transform, false);
        outerWeaveLine = outerGo.AddComponent<LineRenderer>();
        outerWeaveLine.positionCount = LineSegments;
        outerWeaveLine.startWidth = 0.24f;
        outerWeaveLine.endWidth = 0.12f;
        outerWeaveLine.useWorldSpace = true;
        outerWeaveLine.textureMode = LineTextureMode.Tile;
        outerWeaveLine.sortingOrder = 6;
        runtimeOuterMat = outerWeaveMaterial != null
            ? new Material(outerWeaveMaterial)
            : new Material(Shader.Find("Sprites/Default"));
        outerWeaveLine.material = runtimeOuterMat;
        outerWeaveLine.startColor = VibrantCyan;
        outerWeaveLine.endColor = VibrantCyan;
        outerWeaveLine.enabled = false;
    }

    private void SetupAudio()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        // Crisp procedural thwip/zip sound (0.12s)
        const int sampleRate = 22050;
        int samples = (int)(sampleRate * 0.12f);
        thwipClip = AudioClip.Create("WebThwip", samples, 1, sampleRate, false);
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)samples;
            float freq = Mathf.Lerp(1400f, 380f, t);
            float env = (1f - t) * (1f - t);
            float noise = Random.Range(-0.25f, 0.25f);
            data[i] = (Mathf.Sin(2f * Mathf.PI * freq * (i / (float)sampleRate)) * 0.65f + noise) * env;
        }
        thwipClip.SetData(data, 0);
    }

    private bool IsSurfaceBlocking(Vector2 dir, float distance)
    {
        if (capsuleCol == null)
        {
            return false;
        }

        Vector2 center = (Vector2)transform.position + Vector2.Scale(capsuleCol.offset, transform.lossyScale);
        Vector2 size = new Vector2(
            Mathf.Max(0.1f, Mathf.Abs(capsuleCol.size.x * transform.lossyScale.x) - 0.08f),
            Mathf.Max(0.1f, Mathf.Abs(capsuleCol.size.y * transform.lossyScale.y) - 0.08f)
        );
        RaycastHit2D hit = Physics2D.CapsuleCast(center, size, capsuleCol.direction, 0f, dir, distance, solidGroundLayer);
        return hit.collider != null && !hit.collider.isTrigger;
    }

    private GrappleHook FindBestHook()
    {
        hookResults.Clear();
        Physics2D.OverlapCircle(transform.position, maxRange, hookFilter, hookResults);

        if (hookResults.Count == 0)
        {
            return null;
        }

        Camera cam = cachedMainCamera != null ? cachedMainCamera : (cachedMainCamera = Camera.main);
        bool hasMouse = cam != null && Mouse.current != null;
        Vector2 mouseWorld = Vector2.zero;
        if (hasMouse)
        {
            Vector2 ms = Mouse.current.position.ReadValue();
            mouseWorld = cam.ScreenToWorldPoint(new Vector3(ms.x, ms.y, -cam.transform.position.z));
        }

        GrappleHook best = null;
        float bestScore = float.MaxValue;
        float facingDir = transform.localScale.x >= 0f ? 1f : -1f;

        foreach (Collider2D col in hookResults)
        {
            if (col == null || !col.TryGetComponent<GrappleHook>(out var hook))
            {
                continue;
            }

            Vector2 pos = hook.transform.position;
            float distToPlayer = Vector2.Distance(transform.position, pos);
            if (distToPlayer > maxRange)
            {
                continue;
            }

            float score = hasMouse
                ? Vector2.Distance(mouseWorld, pos)
                : distToPlayer - ((pos.x - transform.position.x) * facingDir > 0f ? 1.5f : 0f);

            if (score < bestScore)
            {
                bestScore = score;
                best = hook;
            }
        }

        return best;
    }

    private void SetHighlightedHook(GrappleHook next)
    {
        if (highlightedHook == next)
        {
            return;
        }

        if (highlightedHook != null)
        {
            highlightedHook.SetTargeted(false);
        }

        highlightedHook = next;

        if (highlightedHook != null)
        {
            highlightedHook.SetTargeted(true);
        }
    }

    private bool IsGrapplePressed()
    {
        if (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame) return true;
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(2) || Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }

    private bool IsJumpPressed()
    {
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) return true;

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetButtonDown("Jump") || Input.GetKeyDown(KeyCode.Space);
#else
        return false;
#endif
    }
}
