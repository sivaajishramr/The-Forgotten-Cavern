using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Handles the Blue Witch's Magic Bolt ranged attack, mana pool, passive regeneration,
/// and notifies UI listeners via <see cref="OnManaChanged"/> and <see cref="OnBoltFired"/>.
/// </summary>
public class PlayerAttack : MonoBehaviour
{
    [Header("Attack Settings")]
    [SerializeField] private GameObject magicBoltPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float fireCooldown = 0.35f;

    [Header("Mana Settings")]
    [SerializeField] private float maxMana = 100f;
    [SerializeField] private float manaCostPerShot = 20f;
    [SerializeField] private float passiveManaRegen = 12f;

    [Header("Events")]
    public UnityEvent<float, float> OnManaChanged;
    public UnityEvent OnBoltFired;

    private float currentMana;
    private float cooldownTimer;

    public float MaxMana => maxMana;
    public float CurrentMana => currentMana;
    public float ManaCostPerShot => manaCostPerShot;

    public bool TrySpendMana(float amount)
    {
        if (amount <= 0f)
        {
            return true;
        }

        if (currentMana < amount)
        {
            return false;
        }

        currentMana = Mathf.Max(0f, currentMana - amount);
        OnManaChanged?.Invoke(currentMana, maxMana);
        return true;
    }

    public void RestoreMana(float amount)
    {
        if (amount <= 0f || currentMana >= maxMana)
        {
            return;
        }

        currentMana = Mathf.Min(maxMana, currentMana + amount);
        OnManaChanged?.Invoke(currentMana, maxMana);
    }

    private void Awake()
    {
        currentMana = maxMana;

        if (firePoint == null)
        {
            Transform found = transform.Find("FirePoint");
            if (found != null)
            {
                firePoint = found;
            }
        }
    }

    private void Start()
    {
        OnManaChanged?.Invoke(currentMana, maxMana);
    }

    private void Update()
    {
        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        if (currentMana < maxMana)
        {
            currentMana = Mathf.Min(maxMana, currentMana + passiveManaRegen * Time.deltaTime);
            OnManaChanged?.Invoke(currentMana, maxMana);
        }

        if (IsAttackPressed() && cooldownTimer <= 0f && currentMana >= manaCostPerShot)
        {
            FireMagicBolt();
        }
    }

    private void FireMagicBolt()
    {
        if (magicBoltPrefab == null)
        {
            return;
        }

        currentMana = Mathf.Max(0f, currentMana - manaCostPerShot);
        cooldownTimer = fireCooldown;
        OnManaChanged?.Invoke(currentMana, maxMana);
        OnBoltFired?.Invoke();

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        GameObject boltObj = Instantiate(magicBoltPrefab, spawnPos, Quaternion.identity);

        if (boltObj.TryGetComponent<MagicBolt>(out var bolt))
        {
            float facingDir = transform.localScale.x >= 0f ? 1f : -1f;
            bolt.SetDirection(facingDir);
        }
    }

    private bool IsAttackPressed()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }

        if (Keyboard.current != null && (Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.zKey.wasPressedThisFrame))
        {
            return true;
        }

        try
        {
            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Z))
            {
                return true;
            }
        }
        catch
        {
            // Legacy Input disabled
        }

        return false;
    }
}
