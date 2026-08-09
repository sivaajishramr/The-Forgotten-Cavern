using UnityEngine;

public class JumpPlant : MonoBehaviour
{
    [Header("Bounce Settings")]
    public float bounceForce = 16f;

    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!collision.gameObject.CompareTag("Player"))
        {
            return;
        }

        Rigidbody2D playerRb = collision.gameObject.GetComponent<Rigidbody2D>();

        if (playerRb == null)
        {
            return;
        }

        playerRb.linearVelocity = new Vector2(
            playerRb.linearVelocity.x,
            bounceForce
        );

        animator.SetTrigger("Bounce");
    }
}