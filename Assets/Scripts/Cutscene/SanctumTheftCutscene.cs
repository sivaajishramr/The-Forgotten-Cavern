using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Orchestrates the Level 1 Sanctum stone-theft and cage-trap sequence:
/// 1. Locks Player input facing DormantStoneGuardian and fires discovery hook.
/// 2. BossPet swoops down to RareStone, grabs it into TalonHoldPoint, and escapes upward.
/// 3. SanctumTrapCage drops onto the Player's X position with gravity easing, slams to the floor,
///    triggers CameraShake + iron slam SFX, enables cage walls, dims Global Light 2D, and fires onWitchTrapped.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class SanctumTheftCutscene : MonoBehaviour
{
    private static readonly int GrabHash = Animator.StringToHash("Grab");
    private static readonly int IsCarryingHash = Animator.StringToHash("IsCarrying");
    private static readonly int StartFallHash = Animator.StringToHash("StartFall");
    private static readonly int ImpactHash = Animator.StringToHash("Impact");

    [Header("Actors")]
    [SerializeField] private Transform dormantStoneGuardian;
    [SerializeField] private Light2D hoodEyeLight;
    [SerializeField] private Transform rareStone;
    [SerializeField] private Light2D rareStoneLight;
    [SerializeField] private ParticleSystem rareStoneParticles;
    [SerializeField] private Transform bossPet;
    [SerializeField] private Animator bossPetAnimator;
    [SerializeField] private SpriteRenderer bossPetRenderer;
    [SerializeField] private Transform talonHoldPoint;
    [SerializeField] private Transform sanctumTrapCage;
    [SerializeField] private Animator trapCageAnimator;
    [SerializeField] private Collider2D[] trapCageWalls;
    [SerializeField] private Light2D globalLight;

    [Header("Anchors")]
    [SerializeField] private Transform stoneRestPoint;
    [SerializeField] private Transform petSpawnPoint;
    [SerializeField] private Transform petExitPoint;
    [SerializeField] private Transform cageStartPoint;
    [SerializeField] private Transform cageLandPoint;

    [Header("Timing & Motion")]
    [SerializeField] private float preSwoopDelay = 0.7f;
    [SerializeField] private float petSwoopDuration = 0.85f;
    [SerializeField] private float petEscapeDuration = 1.15f;
    [SerializeField] private float cageDropDelay = 0.35f;
    [SerializeField] private float cageGravity = 24f;
    [SerializeField] private float dimmedGlobalLightIntensity = 0.35f;
    [SerializeField] private float lightDimDuration = 1.2f;
    [SerializeField] private float bowlBobAmplitude = 0.05f;
    [SerializeField] private float bowlBobSpeed = 2.2f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip stealSfx;
    [SerializeField] private AudioClip cageSlamSfx;

    [Header("Events & Scene 3 Dialogue")]
    [SerializeField] private DialogueLineData scene3RescueDialogue;
    [SerializeField] private bool unlockCageAfterDialogue = true;
    public UnityEvent onDiscoveryDialogue;
    public UnityEvent onWitchTrapped;

    private bool hasTriggered;
    private bool isRareStoneStolen;
    private bool isCutsceneRunning;
    public bool IsCutsceneRunning => isCutsceneRunning;
    private bool isPlayerLocked;
    private Vector3 rareStoneRestLocalPos;
    private float initialGlobalLightIntensity = 1.0f;

    private GameObject playerObj;
    private PlayerMovement playerMovement;
    private PlayerAttack playerAttack;
    private PlayerDash playerDash;
    private PlayerGrapple playerGrapple;
    private Rigidbody2D playerRb;

    private void Awake()
    {
        BoxCollider2D trig = GetComponent<BoxCollider2D>();
        trig.isTrigger = true;

        if (rareStone != null)
        {
            rareStoneRestLocalPos = rareStone.localPosition;
        }

        if (bossPet != null)
        {
            bossPet.gameObject.SetActive(false);
        }

        if (sanctumTrapCage != null)
        {
            sanctumTrapCage.gameObject.SetActive(false);
        }

        SetCageWallsEnabled(false);

        if (globalLight != null)
        {
            initialGlobalLightIntensity = globalLight.intensity;
        }
    }

    private void OnDisable()
    {
        if (isPlayerLocked)
        {
            SetPlayerInputLocked(false);
        }
    }

    private void Update()
    {
        // Subtle hood eye breathing (0.05 - 0.45)
        if (hoodEyeLight != null)
        {
            float pulse = (Mathf.Sin(Time.time * 1.6f) * 0.5f + 0.5f);
            hoodEyeLight.intensity = Mathf.Lerp(0.05f, 0.45f, pulse);
        }

        // Gentle sine bob for RareStone while resting in the stone bowl
        if (!isRareStoneStolen && rareStone != null)
        {
            float bob = Mathf.Sin(Time.time * bowlBobSpeed) * bowlBobAmplitude;
            rareStone.localPosition = rareStoneRestLocalPos + new Vector3(0f, bob, 0f);
        }

        if (!isRareStoneStolen && rareStoneLight != null)
        {
            rareStoneLight.intensity = 1.6f + Mathf.Sin(Time.time * 2.8f) * 0.35f;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered || !other.CompareTag("Player"))
        {
            return;
        }

        if (other.TryGetComponent<PlayerHealth>(out var health) && health.IsDead)
        {
            return;
        }

        hasTriggered = true;
        CachePlayer(other.gameObject);
        StartCoroutine(RunCutsceneRoutine());
    }

    private void CachePlayer(GameObject p)
    {
        playerObj = p;
        playerMovement = p.GetComponent<PlayerMovement>();
        playerAttack = p.GetComponent<PlayerAttack>();
        playerDash = p.GetComponent<PlayerDash>();
        playerGrapple = p.GetComponent<PlayerGrapple>();
        playerRb = p.GetComponent<Rigidbody2D>();
    }

    private void SetPlayerInputLocked(bool locked)
    {
        isPlayerLocked = locked;
        if (playerObj == null) return;

        if (playerMovement != null) playerMovement.enabled = !locked;
        if (playerAttack != null) playerAttack.enabled = !locked;
        if (playerDash != null) playerDash.enabled = !locked;
        if (playerGrapple != null) playerGrapple.enabled = !locked;

        if (locked && playerRb != null)
        {
            playerRb.linearVelocity = new Vector2(0f, playerRb.linearVelocity.y);
        }

        if (locked && dormantStoneGuardian != null && playerObj.TryGetComponent<SpriteRenderer>(out var psr))
        {
            // Face the hooded statue
            float dx = dormantStoneGuardian.position.x - playerObj.transform.position.x;
            psr.flipX = dx < 0f;
        }
    }

    private void SetCageWallsEnabled(bool enabled)
    {
        if (trapCageWalls == null) return;
        for (int i = 0; i < trapCageWalls.Length; i++)
        {
            if (trapCageWalls[i] != null)
            {
                trapCageWalls[i].enabled = enabled;
            }
        }
    }

    private IEnumerator RunCutsceneRoutine()
    {
        isCutsceneRunning = true;
        SetPlayerInputLocked(true);
        onDiscoveryDialogue?.Invoke();

        yield return new WaitForSeconds(preSwoopDelay);

        // 1. Activate BossPet and swoop down to RareStone's own rest position
        Transform targetStoneAnchor = stoneRestPoint != null ? stoneRestPoint : rareStone;
        if (bossPet != null && petSpawnPoint != null && targetStoneAnchor != null)
        {
            bossPet.position = petSpawnPoint.position;
            bossPet.gameObject.SetActive(true);
            if (bossPetAnimator != null) bossPetAnimator.SetBool(IsCarryingHash, false);

            Vector3 startPos = petSpawnPoint.position;
            Vector3 targetPos = targetStoneAnchor.position;
            UpdatePetFacing(targetPos.x - startPos.x);

            bool firedGrab = false;
            float elapsed = 0f;
            while (elapsed < petSwoopDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / petSwoopDuration);
                float eased = t * t * (3f - 2f * t);

                // Curved swoop arc
                Vector3 pos = Vector3.Lerp(startPos, targetPos, eased);
                pos.y -= Mathf.Sin(t * Mathf.PI) * 0.9f;
                bossPet.position = pos;

                if (!firedGrab && t >= 0.72f)
                {
                    firedGrab = true;
                    if (bossPetAnimator != null) bossPetAnimator.SetTrigger(GrabHash);
                }
                yield return null;
            }
            bossPet.position = targetPos;
        }

        // 2. Grab RareStone into TalonHoldPoint
        isRareStoneStolen = true;
        if (rareStone != null && talonHoldPoint != null)
        {
            rareStone.SetParent(talonHoldPoint, false);
            rareStone.localPosition = Vector3.zero;
        }
        if (bossPetAnimator != null) bossPetAnimator.SetBool(IsCarryingHash, true);
        if (audioSource != null && stealSfx != null) audioSource.PlayOneShot(stealSfx);

        // 3. Climb away with stolen stone while launching the trap cage
        Coroutine cageRoutine = StartCoroutine(DropCageRoutine());

        if (bossPet != null && petExitPoint != null)
        {
            Vector3 startPos = bossPet.position;
            Vector3 endPos = petExitPoint.position;
            UpdatePetFacing(endPos.x - startPos.x);

            float elapsed = 0f;
            while (elapsed < petEscapeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / petEscapeDuration);
                float eased = t * t;
                Vector3 pos = Vector3.Lerp(startPos, endPos, eased);
                pos.y += Mathf.Sin(Time.time * 9f) * 0.06f; // heavy carry wingbeat bob
                bossPet.position = pos;
                yield return null;
            }
            bossPet.gameObject.SetActive(false);
        }

        if (cageRoutine != null)
        {
            yield return cageRoutine;
        }

        isCutsceneRunning = false;
        onWitchTrapped?.Invoke();

        if (scene3RescueDialogue != null && DialogueManager.Instance != null)
        {
            DialogueManager.Instance.PlaySequence(scene3RescueDialogue, lockPlayerInput: true, showUI: true, () =>
            {
                if (unlockCageAfterDialogue) UnlockCage();
            });
        }
    }

    private void UpdatePetFacing(float dx)
    {
        if (bossPetRenderer != null && Mathf.Abs(dx) > 0.01f)
        {
            // BossPet sheet faces RIGHT (+X) by default
            bossPetRenderer.flipX = dx < 0f;
        }
    }

    private IEnumerator DropCageRoutine()
    {
        yield return new WaitForSeconds(cageDropDelay);

        if (sanctumTrapCage == null || cageStartPoint == null || cageLandPoint == null)
        {
            yield break;
        }

        float targetX = playerObj != null ? playerObj.transform.position.x : cageLandPoint.position.x;
        float startY = cageStartPoint.position.y;
        float landY = cageLandPoint.position.y;

        sanctumTrapCage.position = new Vector3(targetX, startY, 0f);
        sanctumTrapCage.gameObject.SetActive(true);
        if (trapCageAnimator != null)
        {
            trapCageAnimator.ResetTrigger(ImpactHash);
            trapCageAnimator.SetTrigger(StartFallHash);
        }

        float vy = 0f;
        float currentY = startY;
        while (currentY > landY)
        {
            vy += cageGravity * Time.deltaTime;
            currentY -= vy * Time.deltaTime;
            if (currentY < landY) currentY = landY;
            sanctumTrapCage.position = new Vector3(targetX, currentY, 0f);
            yield return null;
        }

        // Exact ground slam snap
        sanctumTrapCage.position = new Vector3(targetX, landY, 0f);
        if (trapCageAnimator != null) trapCageAnimator.SetTrigger(ImpactHash);
        SetCageWallsEnabled(true);

        CameraShake.Instance?.Shake(0.45f, 0.30f, sanctumTrapCage.position, 24f);
        if (audioSource != null && cageSlamSfx != null) audioSource.PlayOneShot(cageSlamSfx);

        // Smoothly dim Global Light 2D as the living spore glow leaves the Sanctum
        if (globalLight != null)
        {
            float startInt = globalLight.intensity;
            float elapsed = 0f;
            while (elapsed < lightDimDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / lightDimDuration);
                globalLight.intensity = Mathf.Lerp(startInt, dimmedGlobalLightIntensity, t);
                yield return null;
            }
            globalLight.intensity = dimmedGlobalLightIntensity;
        }
    }

    /// <summary>
    /// Public hook for the Old Villager rescue cutscene to lift/disable the cage and restore Player control.
    /// </summary>
    public void UnlockCage()
    {
        SetCageWallsEnabled(false);
        SetPlayerInputLocked(false);
        if (sanctumTrapCage != null)
        {
            StartCoroutine(LiftAndHideCageRoutine());
        }
    }

    private IEnumerator LiftAndHideCageRoutine()
    {
        if (sanctumTrapCage == null) yield break;
        Vector3 startPos = sanctumTrapCage.position;
        Vector3 endPos = startPos + new Vector3(0f, 5.5f, 0f);
        SpriteRenderer sr = sanctumTrapCage.GetComponent<SpriteRenderer>();
        Color baseColor = sr != null ? sr.color : Color.white;

        float elapsed = 0f;
        const float dur = 0.65f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            sanctumTrapCage.position = Vector3.Lerp(startPos, endPos, t * t);
            if (sr != null)
            {
                sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - t);
            }
            yield return null;
        }
        sanctumTrapCage.gameObject.SetActive(false);
        if (sr != null) sr.color = baseColor;
    }
}
