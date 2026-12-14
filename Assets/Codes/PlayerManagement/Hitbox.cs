using UnityEngine;

public class Hitbox : MonoBehaviour
{
    private Movement playerMovement;
    private ParticleSystem punchParticles;

    void Start()
    {
        playerMovement = GetComponentInParent<Movement>();

        // ✅ Get punch particles from player
        if (playerMovement != null)
            punchParticles = playerMovement.punchParticles;
    }
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Wall") || collision.CompareTag("Enemy"))
        {
            // Notify player movement
            if (playerMovement != null)
            {
                if (gameObject.name.Contains("Punch"))
                    playerMovement.OnPunchHit();
                else if (gameObject.name.Contains("Uppercut"))
                    playerMovement.OnUppercutHit();
                else if (gameObject.name.Contains("Kick"))
                    playerMovement.OnKickHit();
                else
                    playerMovement.OnOtherHitboxHit(this);
            }

            // ✅ Play punch particles at hit point
            if (punchParticles != null)
            {
                punchParticles.transform.position = collision.bounds.center;
                punchParticles.Play();
            }
        }
        else if (collision.CompareTag("Sign"))
        {
            if (punchParticles != null)
            {
                punchParticles.transform.position = collision.bounds.center;
                punchParticles.Play();
            }
        }
    }
}