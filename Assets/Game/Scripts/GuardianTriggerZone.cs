using UnityEngine;

/// <summary>
/// Forwards Player trigger entry to ManipulatedGuardian for ZoneA_Warning or ZoneB_PushPast.
/// </summary>
public class GuardianTriggerZone : MonoBehaviour
{
    public enum ZoneType
    {
        ZoneA_Warning,
        ZoneB_PushPast
    }

    [SerializeField] private ZoneType zoneType;
    [SerializeField] private ManipulatedGuardian guardian;

    private bool triggered;

    private void Awake()
    {
        if (guardian == null)
        {
            guardian = GetComponentInParent<ManipulatedGuardian>();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (triggered || !other.CompareTag("Player")) return;

        triggered = true;
        if (guardian != null)
        {
            guardian.OnZoneEntered(zoneType);
        }
    }
}
