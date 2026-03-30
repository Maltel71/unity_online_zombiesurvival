using UnityEngine;
using Unity.Netcode;

public class Sheep : NetworkBehaviour
{
    [Header("Health")]
    [SerializeField] private float _maxHealth = 50f;
    private NetworkVariable<float> _currentHealth = new NetworkVariable<float>(50f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public float CurrentHealth => _currentHealth.Value;
    public float MaxHealth => _maxHealth;

    [Header("Hunger")]
    [SerializeField] private float _maxHunger = 100f;
    [SerializeField] private float _hungerDecayRate = 1f;
    private NetworkVariable<float> _currentHunger = new NetworkVariable<float>(100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public float CurrentHunger => _currentHunger.Value;
    public float MaxHunger => _maxHunger;

    [Header("Wandering")]
    [SerializeField] private float _moveSpeed = 1.5f;
    [SerializeField] private float _acceleration = 2f;
    [SerializeField] private float _deceleration = 3f;
    [SerializeField] private float _turnSpeed = 180f;
    [SerializeField] private float _minWanderTime = 1f;
    [SerializeField] private float _maxWanderTime = 3f;
    [SerializeField] private float _minGrazeTime = 2f;
    [SerializeField] private float _maxGrazeTime = 5f;

    [Header("Player Avoidance")]
    [SerializeField] private float _playerAvoidanceRadius = 3f;
    [SerializeField] private float _playerAvoidanceForce = 2f;

    [Header("Wall Avoidance")]
    [SerializeField] private LayerMask _wallLayer;
    [SerializeField] private float _wallDetectionDistance = 1.2f;
    [SerializeField] private float _wallAvoidanceForce = 2f;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem _bloodParticles;
    [SerializeField] private ParticleSystem _grazingParticles;

    [Header("Cheese Drop")]
    [SerializeField] private GameObject _cheesePickupPrefab;
    [SerializeField] private Transform _cheeseSpawnPoint;
    [SerializeField] private float _minDropInterval = 10f;
    [SerializeField] private float _maxDropInterval = 30f;

    private Rigidbody2D _rb;
    private Vector2 _wanderDirection;
    private Vector2 _currentVelocity;
    private float _targetAngle;
    private float _currentAngle;
    private float _stateTimer;
    private bool _isGrazing;
    private bool _gameStarted = false;
    private bool _isInGrazingArea = false;
    private bool _wasGrazing = false;
    private float _nextCheeseDropTime;
    public float CheeseDropMultiplier { get; set; } = 1f; // boosted by fertilizer

    // Rays cast in local space: forward, forward-left, forward-right, left, right
    private static readonly Vector2[] _rayDirections = new Vector2[]
    {
        Vector2.up,
        new Vector2(-0.5f, 1f),
        new Vector2(0.5f, 1f),
        Vector2.left,
        Vector2.right,
    };

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();

        if (_rb != null)
        {
            _rb.gravityScale = 0f;
            _rb.linearDamping = 0f;
            _rb.angularDamping = 0f;
            _rb.freezeRotation = true;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            _currentHealth.Value = _maxHealth;
            _currentHunger.Value = _maxHunger;
            _currentAngle = transform.eulerAngles.z;
            SetNewWanderDirection();
            ScheduleNextDrop();
        }
    }

    public void StartMoving()
    {
        _gameStarted = true;
    }

    private void Update()
    {
        if (!IsServer) return;
        if (!_gameStarted) return;

        if (!_isInGrazingArea)
        {
            _currentHunger.Value -= _hungerDecayRate * Time.deltaTime;
            if (_currentHunger.Value < 0) _currentHunger.Value = 0;
        }

        if (_currentHealth.Value <= 0 || _currentHunger.Value <= 0)
        {
            Die();
            return;
        }

        // Cheese drop
        if (_cheesePickupPrefab != null && Time.time >= _nextCheeseDropTime)
        {
            DropCheese();
            ScheduleNextDrop();
        }

        _stateTimer -= Time.deltaTime;
        if (_stateTimer <= 0)
        {
            if (_isGrazing)
                SetNewWanderDirection();
            else
                StartGrazing();
        }

        UpdateGrazingParticles();
    }

    private void FixedUpdate()
    {
        if (!IsServer || _rb == null) return;
        if (!_gameStarted) return;

        bool isFleeing = GetFleeDirection(out Vector2 fleeDirection);
        Vector2 wallSteering = GetWallAvoidance();

        Vector2 moveDirection = isFleeing ? fleeDirection : _wanderDirection;
        float speed = isFleeing ? _moveSpeed * _playerAvoidanceForce : _moveSpeed;

        // Blend wall avoidance into move direction
        if (wallSteering.sqrMagnitude > 0f)
        {
            moveDirection = (moveDirection + wallSteering * _wallAvoidanceForce).normalized;
            // Keep wander direction in sync so the sheep doesn't fight the wall correction
            if (!isFleeing)
                _wanderDirection = moveDirection;
        }

        if (isFleeing || !_isGrazing)
        {
            Vector2 targetVelocity = moveDirection * speed;
            _currentVelocity = Vector2.MoveTowards(_currentVelocity, targetVelocity, _acceleration * Time.fixedDeltaTime);

            if (moveDirection != Vector2.zero)
            {
                _targetAngle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg - 90f;
                _currentAngle = Mathf.MoveTowardsAngle(_currentAngle, _targetAngle, _turnSpeed * Time.fixedDeltaTime);
                transform.rotation = Quaternion.Euler(0, 0, _currentAngle);
            }
        }
        else
        {
            _currentVelocity = Vector2.MoveTowards(_currentVelocity, Vector2.zero, _deceleration * Time.fixedDeltaTime);
        }

        _rb.linearVelocity = _currentVelocity;
    }

    // Casts rays in local space and returns a steering vector away from nearby walls
    private Vector2 GetWallAvoidance()
    {
        Vector2 steering = Vector2.zero;

        foreach (var localDir in _rayDirections)
        {
            Vector2 worldDir = transform.TransformDirection(localDir).normalized;
            RaycastHit2D hit = Physics2D.Raycast(transform.position, worldDir, _wallDetectionDistance, _wallLayer);

            if (hit.collider != null)
            {
                float proximity = 1f - (hit.distance / _wallDetectionDistance);
                steering += -worldDir * proximity;
            }
        }

        return steering;
    }

    private bool GetFleeDirection(out Vector2 fleeDirection)
    {
        Vector2 avoidance = Vector2.zero;
        var players = GameObject.FindGameObjectsWithTag("Player");

        foreach (var player in players)
        {
            Vector2 diff = (Vector2)transform.position - (Vector2)player.transform.position;
            float distance = diff.magnitude;

            if (distance < _playerAvoidanceRadius && distance > 0f)
                avoidance += diff.normalized * (1f - distance / _playerAvoidanceRadius);
        }

        if (avoidance.sqrMagnitude > 0f)
        {
            fleeDirection = avoidance.normalized;
            return true;
        }

        fleeDirection = Vector2.zero;
        return false;
    }

    private void SetNewWanderDirection()
    {
        _isGrazing = false;
        _wanderDirection = Random.insideUnitCircle.normalized;
        _stateTimer = Random.Range(_minWanderTime, _maxWanderTime);
    }

    private void StartGrazing()
    {
        _isGrazing = true;
        _stateTimer = Random.Range(_minGrazeTime, _maxGrazeTime);
    }

    private void UpdateGrazingParticles()
    {
        bool shouldPlayParticles = _isGrazing && _isInGrazingArea;

        if (shouldPlayParticles && !_wasGrazing)
            PlayGrazingParticlesClientRpc();
        else if (!shouldPlayParticles && _wasGrazing)
            StopGrazingParticlesClientRpc();

        _wasGrazing = shouldPlayParticles;
    }

    [ClientRpc]
    private void PlayGrazingParticlesClientRpc()
    {
        if (_grazingParticles != null)
            _grazingParticles.Play();
    }

    [ClientRpc]
    private void StopGrazingParticlesClientRpc()
    {
        if (_grazingParticles != null)
            _grazingParticles.Stop();
    }

    public void SetInGrazingArea(bool inArea)
    {
        _isInGrazingArea = inArea;
    }

    public void RestoreHunger(float amount)
    {
        if (!IsServer) return;

        _currentHunger.Value += amount;
        if (_currentHunger.Value > _maxHunger)
            _currentHunger.Value = _maxHunger;
    }

    private void ScheduleNextDrop()
    {
        float interval = Random.Range(_minDropInterval, _maxDropInterval) / CheeseDropMultiplier;
        _nextCheeseDropTime = Time.time + interval;
    }

    private void DropCheese()
    {
        Vector3 spawnPos = _cheeseSpawnPoint != null ? _cheeseSpawnPoint.position : transform.position;
        var pickup = Instantiate(_cheesePickupPrefab, spawnPos, Quaternion.identity);
        var netObj = pickup.GetComponent<NetworkObject>();
        if (netObj != null) netObj.Spawn();
    }

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float damage)
    {
        _currentHealth.Value -= damage;
        if (_currentHealth.Value < 0) _currentHealth.Value = 0;

        PlayBloodEffectClientRpc();
    }

    [ClientRpc]
    private void PlayBloodEffectClientRpc()
    {
        if (_bloodParticles != null)
            _bloodParticles.Play();
    }

    private void Die()
    {
        if (NetworkObject.IsSpawned)
        {
            DetachParticlesClientRpc();
            NetworkObject.Despawn(true);
        }
    }

    [ClientRpc]
    private void DetachParticlesClientRpc()
    {
        ParticleSystem[] particles = GetComponentsInChildren<ParticleSystem>();

        foreach (var particle in particles)
        {
            if (particle != null)
            {
                particle.transform.SetParent(null);
                particle.Play();
                Destroy(particle.gameObject, 6f);
            }
        }
    }
}