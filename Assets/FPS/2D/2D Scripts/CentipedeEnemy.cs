using UnityEngine;
using Unity.Netcode;

public class CentipedeEnemy : NetworkBehaviour
{
    [Header("Health")]
    [SerializeField] private float _maxHealth = 100f;

    private NetworkVariable<float> _currentHealth = new NetworkVariable<float>(100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public float CurrentHealth => _currentHealth.Value;
    public float MaxHealth => _maxHealth;

    [Header("Movement")]
    [SerializeField] private float _moveSpeed = 2f;

    [Header("Snake Movement")]
    [SerializeField] private float _sineFrequency = 2f;   // How fast it strафes
    [SerializeField] private float _sineAmplitude = 1.5f; // How wide it strафes

    [Header("Damage")]
    [SerializeField] private float _damageAmount = 10f;
    [SerializeField] private float _damageRate = 1f;

    [Header("Target Update")]
    [SerializeField] private float _targetUpdateInterval = 0.5f;

    [Header("Centipede Segments")]
    [SerializeField] private Transform[] _bodySegments;
    [SerializeField] private float _segmentFollowSpeed = 10f;
    [SerializeField] private float _segmentDistance = 0.5f;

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

    private Transform _targetPlayer;
    private Rigidbody2D _rb;
    private float _lastDamageTime;
    private float _lastTargetUpdateTime;
    private bool _isKnockedBack;
    private float _knockbackEndTime;

    private Vector3[] _positionHistory;
    private readonly int _historyLength = 200;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            _currentHealth.Value = _maxHealth;
            FindClosestPlayer();
        }

        _positionHistory = new Vector3[_historyLength];
        for (int i = 0; i < _historyLength; i++)
            _positionHistory[i] = transform.position;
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
        if (_rb == null) return;

        if (_isKnockedBack)
        {
            if (Time.time >= _knockbackEndTime)
                _isKnockedBack = false;
            return;
        }

        if (_targetPlayer != null)
        {
            Vector2 directionToTarget = (_targetPlayer.position - transform.position).normalized;

            // Perpendicular direction for sine strafe
            Vector2 perpendicular = new Vector2(-directionToTarget.y, directionToTarget.x);
            float sineOffset = Mathf.Sin(Time.time * _sineFrequency) * _sineAmplitude;

            Vector2 finalDirection = (directionToTarget + perpendicular * sineOffset).normalized;
            _rb.linearVelocity = finalDirection * _moveSpeed;

            float angle = Mathf.Atan2(finalDirection.y, finalDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, 0, angle - 90);
        }

        UpdateSegments();
    }

    private void UpdateSegments()
    {
        if (_bodySegments == null || _bodySegments.Length == 0) return;

        float movedDistance = Vector3.Distance(transform.position, _positionHistory[0]);
        if (movedDistance > 0.001f)
        {
            for (int i = _positionHistory.Length - 1; i > 0; i--)
                _positionHistory[i] = _positionHistory[i - 1];
            _positionHistory[0] = transform.position;
        }

        for (int i = 0; i < _bodySegments.Length; i++)
        {
            if (_bodySegments[i] == null) continue;

            // Walk the history until we've covered segmentDistance * (i+1) in world space
            float distanceNeeded = _segmentDistance * (i + 1);
            float distanceCovered = 0f;
            int historyIndex = 0;

            for (int h = 0; h < _positionHistory.Length - 1; h++)
            {
                float step = Vector3.Distance(_positionHistory[h], _positionHistory[h + 1]);
                if (distanceCovered + step >= distanceNeeded)
                {
                    historyIndex = h;
                    break;
                }
                distanceCovered += step;
                historyIndex = h;
            }

            _bodySegments[i].position = _positionHistory[historyIndex];

            // Rotate based on trail direction
            int nextIndex = Mathf.Clamp(historyIndex + 1, 0, _positionHistory.Length - 1);
            Vector2 dir = _positionHistory[historyIndex] - _positionHistory[nextIndex];
            if (dir.sqrMagnitude > 0.001f)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                _bodySegments[i].rotation = Quaternion.Euler(0, 0, angle - 90);
            }
        }
    }

    private void FindClosestPlayer()
    {
        var targets = new System.Collections.Generic.List<GameObject>();
        targets.AddRange(GameObject.FindGameObjectsWithTag("Player"));
        targets.AddRange(GameObject.FindGameObjectsWithTag("Sheep"));
        targets.AddRange(GameObject.FindGameObjectsWithTag("Turret"));

        float closestDistance = Mathf.Infinity;
        Transform closestTarget = null;

        foreach (var target in targets)
        {
            PlayerHealth ph = target.GetComponent<PlayerHealth>();
            if (ph != null && (ph.IsDead || ph.IsDowned)) continue;

            float distance = Vector3.Distance(transform.position, target.transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestTarget = target.transform;
            }
        }

        _targetPlayer = closestTarget;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (!IsServer) return;
        if (Time.time < _lastDamageTime + _damageRate) return;

        if (collision.gameObject.CompareTag("Player"))
        {
            var ph = collision.gameObject.GetComponent<PlayerHealth>();
            if (ph != null && !ph.IsDead)
            {
                ph.TakeDamageServerRpc(_damageAmount);
                _lastDamageTime = Time.time;
            }
        }
        else if (collision.gameObject.CompareTag("Sheep"))
        {
            var sheep = collision.gameObject.GetComponent<Sheep>();
            if (sheep != null)
            {
                sheep.TakeDamageServerRpc(_damageAmount);
                _lastDamageTime = Time.time;
            }
        }
        else if (collision.gameObject.CompareTag("Turret"))
        {
            var turret = collision.gameObject.GetComponent<TurretHealth>();
            if (turret != null)
            {
                turret.TakeDamageServerRpc(_damageAmount);
                _lastDamageTime = Time.time;
            }
        }
        else if (collision.gameObject.CompareTag("Door"))
        {
            var door = collision.gameObject.GetComponentInParent<SlideDoor2D>();
            if (door != null)
            {
                door.TakeDamageServerRpc(_damageAmount);
                _lastDamageTime = Time.time;
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float damage)
    {
        _currentHealth.Value -= damage;
        PlayBloodEffectClientRpc();

        if (_currentHealth.Value <= 0)
            Die();
    }

    [ClientRpc]
    private void PlayBloodEffectClientRpc()
    {
        if (_bloodParticles != null)
            _bloodParticles.Play();
    }

    public void ApplyKnockback(Vector2 force, float stunDuration = 0.5f)
    {
        if (!IsServer) return;

        _isKnockedBack = true;
        _knockbackEndTime = Time.time + stunDuration;

        if (_rb != null)
            _rb.AddForce(force, ForceMode2D.Impulse);
    }

    private void Die()
    {
        if (!NetworkObject.IsSpawned) return;

        DetachParticlesClientRpc();
        TryDropLoot();
        NetworkObject.Despawn(true);
    }

    [ClientRpc]
    private void DetachParticlesClientRpc()
    {
        foreach (var ps in GetComponentsInChildren<ParticleSystem>())
        {
            if (ps == null) continue;
            ps.transform.SetParent(null);
            ps.Play();
            Destroy(ps.gameObject, 6f);
        }
    }

    private void TryDropLoot()
    {
        if (_drops == null) return;

        foreach (var drop in _drops)
        {
            if (drop.prefab == null) continue;
            if (Random.Range(0f, 1f) <= drop.dropChance)
            {
                var pickup = Instantiate(drop.prefab, transform.position, Quaternion.identity);
                var netObj = pickup.GetComponent<NetworkObject>();
                if (netObj != null) netObj.Spawn();
            }
        }
    }
}