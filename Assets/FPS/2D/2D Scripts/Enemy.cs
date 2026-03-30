using UnityEngine;
using Unity.Netcode;

public class Enemy : NetworkBehaviour
{
    [Header("Health")]
    [SerializeField] private float _maxHealth = 50f;

    private NetworkVariable<float> _currentHealth = new NetworkVariable<float>(50f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public float CurrentHealth => _currentHealth.Value;
    public float MaxHealth => _maxHealth;

    [Header("Movement")]
    [SerializeField] private float _moveSpeed = 2f;

    [Header("Damage")]
    [SerializeField] private float _damageAmount = 10f;
    [SerializeField] private float _damageRate = 1f;

    [Header("Target Update")]
    [SerializeField] private float _targetUpdateInterval = 0.5f;

    [System.Serializable]
    public class DropData
    {
        public GameObject prefab;
        [Range(0f, 1f)] public float dropChance = 0.3f;
    }

    [Header("Drops")]
    [SerializeField] private DropData[] _drops;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem _bloodParticles;

    [Header("Debug")]
    [SerializeField] private bool _showDebugLogs = true;

    private Transform _targetPlayer;
    private Rigidbody2D _rb;
    private float _lastDamageTime;
    private float _lastTargetUpdateTime;
    private bool _isKnockedBack = false;
    private float _knockbackEndTime;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();

        if (_rb == null)
        {
            Debug.LogError("[ENEMY] Rigidbody2D not found!");
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (_showDebugLogs)
        {
            Debug.Log($"[ENEMY] Spawned - IsServer: {IsServer}, NetworkObjectId: {NetworkObjectId}");
        }

        if (IsServer)
        {
            _currentHealth.Value = _maxHealth;
            FindClosestPlayer();
        }
    }

    private void Update()
    {
        if (!IsServer) return;

        if (Time.time >= _lastTargetUpdateTime + _targetUpdateInterval)
        {
            FindClosestPlayer();
            _lastTargetUpdateTime = Time.time;
        }
    }

    private void FixedUpdate()
    {
        if (!IsServer) return;
        if (_targetPlayer == null || _rb == null) return;

        // Don't move if knocked back
        if (_isKnockedBack)
        {
            if (Time.time >= _knockbackEndTime)
            {
                _isKnockedBack = false;
            }
            return;
        }

        Vector2 direction = (_targetPlayer.position - transform.position).normalized;
        _rb.linearVelocity = direction * _moveSpeed;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle - 90);
    }

    private void FindClosestPlayer()
    {
        var targets = new System.Collections.Generic.List<GameObject>();
        targets.AddRange(GameObject.FindGameObjectsWithTag("Player"));
        targets.AddRange(GameObject.FindGameObjectsWithTag("Sheep"));
        targets.AddRange(GameObject.FindGameObjectsWithTag("Turret"));

        if (targets.Count == 0)
        {
            if (_showDebugLogs && _targetPlayer != null)
            {
                Debug.Log("[ENEMY] No targets found!");
            }
            _targetPlayer = null;
            return;
        }

        float closestDistance = Mathf.Infinity;
        Transform closestTarget = null;

        foreach (var target in targets)
        {
            // Skip dead players
            PlayerHealth playerHealth = target.GetComponent<PlayerHealth>();
            if (playerHealth != null && (playerHealth.IsDead || playerHealth.IsDowned))
            {
                continue;
            }

            float distance = Vector3.Distance(transform.position, target.transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestTarget = target.transform;
            }
        }

        if (_showDebugLogs && _targetPlayer != closestTarget)
        {
            Debug.Log($"[ENEMY] Target changed to: {closestTarget?.name}, Distance: {closestDistance:F2}");
        }

        _targetPlayer = closestTarget;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (_showDebugLogs)
        {
            Debug.Log($"[ENEMY] Collision ENTER - Object: {collision.gameObject.name}, Tag: '{collision.gameObject.tag}', IsServer: {IsServer}");
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (!IsServer) return;

        if (_showDebugLogs)
        {
            Debug.Log($"[ENEMY] Collision STAY - Object: {collision.gameObject.name}, Tag: '{collision.gameObject.tag}'");
        }

        if (collision.gameObject.CompareTag("Player"))
        {
            if (_showDebugLogs)
            {
                Debug.Log("[ENEMY] Player tag matched!");
            }

            // Skip dead players
            var playerHealth = collision.gameObject.GetComponent<PlayerHealth>();
            if (playerHealth != null && playerHealth.IsDead)
            {
                return;
            }

            if (Time.time >= _lastDamageTime + _damageRate)
            {
                if (playerHealth != null)
                {
                    if (_showDebugLogs)
                    {
                        Debug.Log($"[ENEMY] Dealing {_damageAmount} damage to player!");
                    }

                    playerHealth.TakeDamageServerRpc(_damageAmount);
                    _lastDamageTime = Time.time;
                }
                else
                {
                    Debug.LogError($"[ENEMY] PlayerHealth component not found on {collision.gameObject.name}!");
                }
            }
            else
            {
                if (_showDebugLogs)
                {
                    float timeUntilNextDamage = (_lastDamageTime + _damageRate) - Time.time;
                    Debug.Log($"[ENEMY] Damage on cooldown. Next damage in: {timeUntilNextDamage:F2}s");
                }
            }
        }
        else if (collision.gameObject.CompareTag("Sheep"))
        {
            if (_showDebugLogs)
            {
                Debug.Log("[ENEMY] Sheep tag matched!");
            }

            var sheep = collision.gameObject.GetComponent<Sheep>();
            if (sheep != null)
            {
                if (Time.time >= _lastDamageTime + _damageRate)
                {
                    if (_showDebugLogs)
                    {
                        Debug.Log($"[ENEMY] Dealing {_damageAmount} damage to sheep!");
                    }

                    sheep.TakeDamageServerRpc(_damageAmount);
                    _lastDamageTime = Time.time;
                }
                else
                {
                    if (_showDebugLogs)
                    {
                        float timeUntilNextDamage = (_lastDamageTime + _damageRate) - Time.time;
                        Debug.Log($"[ENEMY] Damage on cooldown. Next damage in: {timeUntilNextDamage:F2}s");
                    }
                }
            }
        }
        else if (collision.gameObject.CompareTag("Turret"))
        {
            if (_showDebugLogs)
            {
                Debug.Log("[ENEMY] Turret tag matched!");
            }

            var turretHealth = collision.gameObject.GetComponent<TurretHealth>();
            if (turretHealth != null)
            {
                if (Time.time >= _lastDamageTime + _damageRate)
                {
                    if (_showDebugLogs)
                    {
                        Debug.Log($"[ENEMY] Dealing {_damageAmount} damage to turret!");
                    }

                    turretHealth.TakeDamageServerRpc(_damageAmount);
                    _lastDamageTime = Time.time;
                }
                else
                {
                    if (_showDebugLogs)
                    {
                        float timeUntilNextDamage = (_lastDamageTime + _damageRate) - Time.time;
                        Debug.Log($"[ENEMY] Damage on cooldown. Next damage in: {timeUntilNextDamage:F2}s");
                    }
                }
            }
        }
        else if (collision.gameObject.CompareTag("Door"))
        {
            if (_showDebugLogs)
            {
                Debug.Log("[ENEMY] Door tag matched!");
            }

            var slideDoor = collision.gameObject.GetComponentInParent<SlideDoor2D>();
            if (slideDoor != null)
            {
                if (Time.time >= _lastDamageTime + _damageRate)
                {
                    if (_showDebugLogs)
                    {
                        Debug.Log($"[ENEMY] Dealing {_damageAmount} damage to door!");
                    }

                    slideDoor.TakeDamageServerRpc(_damageAmount);
                    _lastDamageTime = Time.time;
                }
                else
                {
                    if (_showDebugLogs)
                    {
                        float timeUntilNextDamage = (_lastDamageTime + _damageRate) - Time.time;
                        Debug.Log($"[ENEMY] Damage on cooldown. Next damage in: {timeUntilNextDamage:F2}s");
                    }
                }
            }
        }
        else
        {
            if (_showDebugLogs)
            {
                Debug.Log($"[ENEMY] Tag mismatch - Expected 'Player', 'Sheep', 'Turret', or 'Door', got '{collision.gameObject.tag}'");
            }
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (_showDebugLogs)
        {
            Debug.Log($"[ENEMY] Collision EXIT - Object: {collision.gameObject.name}");
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float damage)
    {
        _currentHealth.Value -= damage;

        if (_showDebugLogs)
        {
            Debug.Log($"[ENEMY] Took {damage} damage. Health: {_currentHealth.Value}/{_maxHealth}");
        }

        // Play blood effect on all clients
        PlayBloodEffectClientRpc();

        if (_currentHealth.Value <= 0)
        {
            Die();
        }
    }

    [ClientRpc]
    private void PlayBloodEffectClientRpc()
    {
        if (_bloodParticles != null)
        {
            _bloodParticles.Play();
        }
    }

    public void ApplyKnockback(Vector2 force, float stunDuration = 0.5f)
    {
        if (!IsServer) return;

        _isKnockedBack = true;
        _knockbackEndTime = Time.time + stunDuration;

        if (_rb != null)
        {
            _rb.AddForce(force, ForceMode2D.Impulse);
        }
    }

    private void Die()
    {
        if (IsServer && NetworkObject.IsSpawned)
        {
            if (_showDebugLogs)
            {
                Debug.Log("[ENEMY] Dying...");
            }

            // Detach and play death particles on all clients
            DetachParticlesClientRpc();

            TryDropLoot();
            NetworkObject.Despawn(true);
        }
    }

    [ClientRpc]
    private void DetachParticlesClientRpc()
    {
        // Find all particle systems in children
        ParticleSystem[] particles = GetComponentsInChildren<ParticleSystem>();

        foreach (var particle in particles)
        {
            if (particle != null)
            {
                // Detach from parent
                particle.transform.SetParent(null);

                // Play the particle system
                particle.Play();

                // Destroy after 6 seconds
                Destroy(particle.gameObject, 6f);
            }
        }
    }

    private void TryDropLoot()
    {
        if (_drops == null || _drops.Length == 0) return;

        foreach (var drop in _drops)
        {
            if (drop.prefab == null) continue;

            float roll = Random.Range(0f, 1f);

            if (_showDebugLogs)
                Debug.Log($"[ENEMY] Drop roll for {drop.prefab.name}: {roll:F2} (need <= {drop.dropChance:F2})");

            if (roll <= drop.dropChance)
            {
                GameObject pickup = Instantiate(drop.prefab, transform.position, Quaternion.identity);
                NetworkObject netObj = pickup.GetComponent<NetworkObject>();
                if (netObj != null)
                    netObj.Spawn();

                if (_showDebugLogs)
                    Debug.Log($"[ENEMY] {drop.prefab.name} dropped!");
            }
        }
    }
}