using UnityEngine;
using Unity.Netcode;
using UnityEngine.Rendering.Universal;

public class Grenade : NetworkBehaviour
{
    [Header("Explosion")]
    [SerializeField] private float _explosionDelay = 2f;
    [SerializeField] private float _explosionRadius = 3f;
    [SerializeField] private float _explosionDamage = 50f;
    [SerializeField] private float _explosionForce = 1000f;

    [Header("References")]
    [SerializeField] private CircleCollider2D _blastRadiusCollider;

    [Header("Visual")]
    [SerializeField] private ParticleSystem _explosionParticles;
    [SerializeField] private float _explosionVisualDuration = 0.5f;
    [SerializeField] private SpriteRenderer _grenadeSprite;
    [SerializeField] private TrailRenderer _grenadeTrail;
    [SerializeField] private Light2D _warningLight;

    [Header("Physics")]
    [SerializeField] private float _drag = 2f;
    [SerializeField] private float _angularDrag = 0.5f;

    [Header("Beep Settings")]
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioClip _beepSound;
    [SerializeField][Range(0f, 1f)] private float _beepVolume = 0.5f;
    [SerializeField] private float _minBeepFrequency = 1f; // Beeps per second at start
    [SerializeField] private float _maxBeepFrequency = 10f; // Beeps per second near explosion
    [SerializeField] private float _minPitch = 0.8f;
    [SerializeField] private float _maxPitch = 1.5f;

    [Header("Audio")]
    [SerializeField] private AudioClip _explosionSound;
    [SerializeField][Range(0f, 1f)] private float _explosionSoundVolume = 0.7f;

    private float _spawnTime;
    private bool _hasExploded = false;
    private float _nextBeepTime;

    private void Start()
    {
        // Set spawn time for all clients
        _spawnTime = Time.time;

        if (IsServer)
        {
            if (_blastRadiusCollider != null)
            {
                _blastRadiusCollider.enabled = false;
                _blastRadiusCollider.radius = _explosionRadius;
            }
        }

        // Turn off light initially
        if (_warningLight != null)
        {
            _warningLight.enabled = false;
        }

        // Apply drag to slow down the grenade
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearDamping = _drag;
            rb.angularDamping = _angularDrag;
        }

        // Schedule first beep
        _nextBeepTime = Time.time;
    }

    private void Update()
    {
        if (_hasExploded) return; // Add this check at the very start for all clients

        // Calculate time until explosion
        float timeUntilExplosion = (_spawnTime + _explosionDelay) - Time.time;
        float normalizedTime = 1f - (timeUntilExplosion / _explosionDelay); // 0 to 1

        // Handle beeping and flashing
        if (Time.time >= _nextBeepTime)
        {
            Beep(normalizedTime);

            // Calculate next beep time based on normalized time
            float currentFrequency = Mathf.Lerp(_minBeepFrequency, _maxBeepFrequency, normalizedTime);
            float beepInterval = 1f / currentFrequency;
            _nextBeepTime = Time.time + beepInterval;
        }

        // Server handles explosion
        if (IsServer && Time.time >= _spawnTime + _explosionDelay)
        {
            Explode();
        }
    }

    private void Beep(float normalizedTime)
    {
        // Play beep sound
        if (_audioSource != null && _beepSound != null)
        {
            float pitch = Mathf.Lerp(_minPitch, _maxPitch, normalizedTime);
            _audioSource.pitch = pitch;
            _audioSource.PlayOneShot(_beepSound, _beepVolume);
        }

        // Flash light
        if (_warningLight != null)
        {
            _warningLight.enabled = true;
            Invoke(nameof(TurnOffLight), 0.1f); // Quick flash
        }
    }

    private void TurnOffLight()
    {
        if (_warningLight != null)
        {
            _warningLight.enabled = false;
        }
    }

    private void Explode()
    {
        if (!IsServer) return;
        if (_hasExploded) return;

        _hasExploded = true;

        Debug.Log("[GRENADE] Exploding!");

        // Play explosion sound on all clients
        PlayExplosionSoundClientRpc();

        // Show explosion particles on all clients
        PlayExplosionParticlesClientRpc();

        // Find all colliders in explosion radius
        Collider2D[] hitColliders = Physics2D.OverlapCircleAll(transform.position, _explosionRadius);

        foreach (var hitCollider in hitColliders)
        {
            // Calculate distance and falloff
            float distance = Vector2.Distance(transform.position, hitCollider.transform.position);
            float falloff = 1f - (distance / _explosionRadius); // 1.0 at center, 0.0 at edge
            falloff = Mathf.Clamp01(falloff);

            // Damage enemies
            if (hitCollider.CompareTag("Enemy"))
            {
                Enemy enemy = hitCollider.GetComponent<Enemy>();
                if (enemy != null)
                {
                    float scaledDamage = _explosionDamage * falloff;
                    enemy.TakeDamageServerRpc(scaledDamage);

                    // Apply knockback with falloff
                    Vector2 direction = ((Vector2)hitCollider.transform.position - (Vector2)transform.position).normalized;
                    enemy.ApplyKnockback(direction * _explosionForce * falloff, 0.5f);
                }
            }
            // Damage players
            else if (hitCollider.CompareTag("Player"))
            {
                PlayerHealth playerHealth = hitCollider.GetComponent<PlayerHealth>();
                if (playerHealth != null)
                {
                    float scaledDamage = _explosionDamage * falloff;
                    playerHealth.TakeDamageServerRpc(scaledDamage);

                    // Only apply knockback if player is still alive
                    if (!playerHealth.IsDead)
                    {
                        Rigidbody2D playerRb = hitCollider.GetComponent<Rigidbody2D>();
                        if (playerRb != null)
                        {
                            Vector2 direction = ((Vector2)hitCollider.transform.position - (Vector2)transform.position).normalized;
                            playerRb.AddForce(direction * _explosionForce * falloff, ForceMode2D.Impulse);
                        }
                    }
                }
            }
        }

        // Destroy grenade after visual effect plays
        Invoke(nameof(DestroyGrenade), _explosionVisualDuration);
    }

    [ClientRpc]
    private void PlayExplosionSoundClientRpc()
    {
        if (_explosionSound != null)
        {
            AudioSource.PlayClipAtPoint(_explosionSound, transform.position, _explosionSoundVolume);
        }
    }

    [ClientRpc]
    private void PlayExplosionParticlesClientRpc()
    {
        _hasExploded = true;

        // Hide grenade sprite
        if (_grenadeSprite != null)
        {
            _grenadeSprite.enabled = false;
        }

        // Hide grenade trail
        if (_grenadeTrail != null)
        {
            _grenadeTrail.enabled = false;
        }

        // Turn off warning light
        if (_warningLight != null)
        {
            _warningLight.enabled = false;
        }

        // Play explosion particles
        if (_explosionParticles != null)
        {
            _explosionParticles.Play();
        }
    }

    private void DestroyGrenade()
    {
        if (NetworkObject != null && NetworkObject.IsSpawned)
        {
            NetworkObject.Despawn(true);
        }
    }

    private void OnDrawGizmos()
    {
        // Visualize explosion radius in editor
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _explosionRadius);
    }
}