using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Listens to <see cref="PlayerHealth"/>, <see cref="PlayerAttack"/>, and <see cref="PlayerDash"/> events
/// to update the crystal hearts, shatter VFX, mana bar fill, and spell/dash icon feedback.
/// </summary>
public class HUDController : MonoBehaviour
{
    [Header("Health References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private Image[] heartImages;
    [SerializeField] private GameObject heartShatterVFXPrefab;

    [Header("Heart Colors")]
    [SerializeField] private Color fullHeartColor = Color.white;
    [SerializeField] private Color lostHeartColor = new Color(0.15f, 0.2f, 0.3f, 0.45f);

    [Header("Mana & Spell References")]
    [SerializeField] private PlayerAttack playerAttack;
    [SerializeField] private Image manaFillImage;
    [SerializeField] private Image magicBoltIcon;

    [Header("Spell Icon Feedback")]
    [SerializeField] private Color readyIconColor = Color.white;
    [SerializeField] private Color lowManaIconColor = new Color(0.45f, 0.45f, 0.55f, 0.5f);

    [Header("Ancestral Dash References")]
    [SerializeField] private PlayerDash playerDash;
    [SerializeField] private Image ancestralDashIcon;
    [SerializeField] private Color dashLockedColor = new Color(0.25f, 0.25f, 0.35f, 0.4f);
    [SerializeField] private Color dashReadyColor = new Color(0.55f, 0.98f, 1f, 1f);

    private int lastKnownHealth = -1;
    private Canvas parentCanvas;
    private Coroutine iconPulseCoroutine;
    private bool isDashUnlocked;

    private void Awake()
    {
        parentCanvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged.AddListener(HandleHealthChanged);
        }

        if (playerAttack != null)
        {
            playerAttack.OnManaChanged.AddListener(HandleManaChanged);
            playerAttack.OnBoltFired.AddListener(HandleBoltFired);
        }

        if (playerDash != null)
        {
            playerDash.OnDashUnlocked.AddListener(HandleDashUnlocked);
            playerDash.OnDashCooldownChanged.AddListener(HandleDashCooldownChanged);
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged.RemoveListener(HandleHealthChanged);
        }

        if (playerAttack != null)
        {
            playerAttack.OnManaChanged.RemoveListener(HandleManaChanged);
            playerAttack.OnBoltFired.RemoveListener(HandleBoltFired);
        }

        if (playerDash != null)
        {
            playerDash.OnDashUnlocked.RemoveListener(HandleDashUnlocked);
            playerDash.OnDashCooldownChanged.RemoveListener(HandleDashCooldownChanged);
        }
    }

    private void Start()
    {
        if (playerHealth != null && lastKnownHealth < 0)
        {
            HandleHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }

        if (playerAttack != null)
        {
            HandleManaChanged(playerAttack.CurrentMana, playerAttack.MaxMana);
        }

        if (playerDash != null)
        {
            HandleDashUnlocked(playerDash.IsUnlocked);
            HandleDashCooldownChanged(playerDash.CooldownProgress);
        }
    }

    /// <summary>
    /// Updates heart tints and spawns shatter VFX at lost heart positions when health drops.
    /// </summary>
    public void HandleHealthChanged(int currentHealth, int maxHealth)
    {
        if (heartImages == null || heartImages.Length == 0)
        {
            return;
        }

        if (lastKnownHealth < 0)
        {
            lastKnownHealth = currentHealth;
        }

        if (currentHealth < lastKnownHealth && heartShatterVFXPrefab != null)
        {
            int startIdx = Mathf.Clamp(currentHealth, 0, heartImages.Length);
            int endIdx = Mathf.Clamp(lastKnownHealth, 0, heartImages.Length);
            for (int i = startIdx; i < endIdx; i++)
            {
                if (heartImages[i] != null)
                {
                    SpawnShatterAtHeart(heartImages[i].rectTransform);
                }
            }
        }

        for (int i = 0; i < heartImages.Length; i++)
        {
            if (heartImages[i] != null)
            {
                heartImages[i].color = i < currentHealth ? fullHeartColor : lostHeartColor;
            }
        }

        lastKnownHealth = currentHealth;
    }

    /// <summary>
    /// Updates the mana bar fill amount and dims Icon_MagicBolt when mana is insufficient.
    /// </summary>
    public void HandleManaChanged(float currentMana, float maxMana)
    {
        if (manaFillImage != null && maxMana > 0f)
        {
            manaFillImage.fillAmount = Mathf.Clamp01(currentMana / maxMana);
        }

        if (magicBoltIcon != null && playerAttack != null && iconPulseCoroutine == null)
        {
            magicBoltIcon.color = currentMana >= playerAttack.ManaCostPerShot
                ? readyIconColor
                : lowManaIconColor;
        }
    }

    /// <summary>
    /// Brightens Icon_AncestralDash when unlocked or keeps it dimmed while locked.
    /// </summary>
    public void HandleDashUnlocked(bool unlocked)
    {
        isDashUnlocked = unlocked;
        if (ancestralDashIcon == null)
        {
            return;
        }

        ancestralDashIcon.color = unlocked ? dashReadyColor : dashLockedColor;
        ancestralDashIcon.fillAmount = 1f;
    }

    /// <summary>
    /// Updates radial fill and alpha recovery on Icon_AncestralDash during dashCooldown.
    /// </summary>
    public void HandleDashCooldownChanged(float readiness)
    {
        if (ancestralDashIcon == null || !isDashUnlocked)
        {
            return;
        }

        float clamped = Mathf.Clamp01(readiness);
        ancestralDashIcon.fillAmount = clamped;
        ancestralDashIcon.color = new Color(
            dashReadyColor.r,
            dashReadyColor.g,
            dashReadyColor.b,
            Mathf.Lerp(0.35f, 1f, clamped)
        );
    }

    private void HandleBoltFired()
    {
        if (magicBoltIcon == null)
        {
            return;
        }

        if (iconPulseCoroutine != null)
        {
            StopCoroutine(iconPulseCoroutine);
        }
        iconPulseCoroutine = StartCoroutine(PulseSpellIconRoutine());
    }

    private IEnumerator PulseSpellIconRoutine()
    {
        magicBoltIcon.rectTransform.localScale = Vector3.one * 1.18f;
        magicBoltIcon.color = new Color(0.55f, 0.98f, 1f, 1f);
        yield return new WaitForSeconds(0.12f);

        magicBoltIcon.rectTransform.localScale = Vector3.one;
        iconPulseCoroutine = null;

        if (playerAttack != null)
        {
            HandleManaChanged(playerAttack.CurrentMana, playerAttack.MaxMana);
        }
    }

    private void SpawnShatterAtHeart(RectTransform heartRect)
    {
        Camera uiCamera = parentCanvas != null && parentCanvas.worldCamera != null
            ? parentCanvas.worldCamera
            : Camera.main;

        if (uiCamera == null)
        {
            Instantiate(heartShatterVFXPrefab, heartRect.position, Quaternion.identity);
            return;
        }

        Vector3 screenPos = RectTransformUtility.WorldToScreenPoint(uiCamera, heartRect.position);
        screenPos.z = parentCanvas != null ? parentCanvas.planeDistance : 5f;
        Vector3 worldPos = uiCamera.ScreenToWorldPoint(screenPos);
        Instantiate(heartShatterVFXPrefab, worldPos, Quaternion.identity);
    }
}
