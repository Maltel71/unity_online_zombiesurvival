using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using System.Collections;

public class TopDownPlayerController : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float _moveSpeed = 5f;

    [Header("Shooting")]
    [SerializeField] private GameObject _bulletPrefab;
    [SerializeField] private Transform _bulletSpawnPoint;
    [SerializeField] private float _bulletSpeed = 10f;
    [SerializeField] private float _fireRate = 0.2f;
    [SerializeField] private float _minSpread = -5f;
    [SerializeField] private float _maxSpread = 5f;
    [SerializeField] private ParticleSystem _muzzleFlash;

    [Header("Shove")]
    [SerializeField] private CircleCollider2D _shoveCollider;
    [SerializeField] private float _shoveForce = 500f;
    [SerializeField] private float _shoveCooldown = 1f;

    [Header("Grenades")]
    [SerializeField] private GameObject _grenadePrefab;
    [SerializeField] private Transform _grenadeSpawnPoint;
    [SerializeField] private float _grenadeThrowForce = 10f;
    [SerializeField] private int _maxGrenades = 5;

    [Header("Audio")]
    [SerializeField] private AudioClip _shootSound;
    [SerializeField] private AudioSource _audioSource;
    [SerializeField][Range(0f, 1f)] private float _shootSoundVolume = 0.5f;
    [SerializeField] private float _minPitch = 0.9f;
    [SerializeField] private float _maxPitch = 1.1f;

    [Header("Camera")]
    [SerializeField] private Camera _playerCamera;

    private InputAction _moveAction;
    private ItemPlacementManager _placementManager;
    private InputAction _shootAction;
    private InputAction _shoveAction;
    private InputAction _grenadeAction;
    private Vector2 _moveInput;
    private Rigidbody2D _rb;
    private float _lastFireTime;
    private float _lastShoveTime;

    private NetworkVariable<int> _currentGrenades = new NetworkVariable<int>(5,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public int CurrentGrenades => _currentGrenades.Value;
    public int MaxGrenades => _maxGrenades;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _placementManager = GetComponent<ItemPlacementManager>();

        if (_playerCamera == null)
        {
            _playerCamera = GetComponentInChildren<Camera>();
        }

        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
        }

        _audioSource.playOnAwake = false;
        _audioSource.spatialBlend = 1f; // 3D sound for networked audio
        _audioSource.volume = _shootSoundVolume;
        _audioSource.minDistance = 1f;
        _audioSource.maxDistance = 20f;

        if (_shoveCollider != null)
        {
            _shoveCollider.isTrigger = true;
            _shoveCollider.enabled = false;
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            _currentGrenades.Value = _maxGrenades;
        }

        if (_playerCamera != null)
        {
            _playerCamera.enabled = IsOwner;

            AudioListener listener = _playerCamera.GetComponent<AudioListener>();
            if (listener != null)
            {
                listener.enabled = IsOwner;
            }
        }

        if (!IsOwner)
        {
            enabled = false;
            return;
        }

        _moveAction = InputSystem.actions.FindAction("Move");
        _moveAction?.Enable();

        _shootAction = InputSystem.actions.FindAction("Fire");
        _shootAction?.Enable();

        _shoveAction = InputSystem.actions.FindAction("Shove");
        _shoveAction?.Enable();

        _grenadeAction = InputSystem.actions.FindAction("Grenade");
        _grenadeAction?.Enable();
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (IsOwner)
        {
            _moveAction?.Disable();
            _shootAction?.Disable();
            _shoveAction?.Disable();
            _grenadeAction?.Disable();
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

        _moveInput = _moveAction?.ReadValue<Vector2>() ?? Vector2.zero;

        LookAtMouse();

        bool overUI = UnityEngine.EventSystems.EventSystem.current != null &&
                      UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

        bool isPlacing = _placementManager != null && _placementManager.IsPlacing;

        if (!overUI && !isPlacing)
        {
            if (_shootAction != null && _shootAction.IsPressed())
                TryShoot();

            if (_shoveAction != null && _shoveAction.WasPressedThisFrame())
                TryShove();

            if (_grenadeAction != null && _grenadeAction.WasPressedThisFrame())
                TryThrowGrenade();
        }
    }

    private void LateUpdate()
    {
        if (!IsOwner) return;

        if (_playerCamera != null)
        {
            _playerCamera.transform.rotation = Quaternion.identity;
        }
    }

    private void FixedUpdate()
    {
        if (!IsOwner) return;

        if (_rb != null)
        {
            _rb.linearVelocity = _moveInput * _moveSpeed;
        }
    }

    private void LookAtMouse()
    {
        if (_playerCamera == null) return;

        Vector3 mousePos = _playerCamera.ScreenToWorldPoint(Input.mousePosition);
        Vector2 direction = (mousePos - transform.position);

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle - 90);
    }

    private void TryShoot()
    {
        if (Time.time < _lastFireTime + _fireRate) return;
        if (_bulletPrefab == null || _bulletSpawnPoint == null) return;

        _lastFireTime = Time.time;

        PlayMuzzleFlash();

        // Play shoot sound on all clients
        if (IsServer)
        {
            PlayShootSoundClientRpc();
        }
        else
        {
            PlayShootSoundServerRpc();
        }

        // Spawn local bullet for instant feedback
        SpawnBulletLocal();

        // Spawn networked bullet on server
        if (IsServer)
        {
            SpawnBulletOnServer(_bulletSpawnPoint.position, _bulletSpawnPoint.rotation, _bulletSpawnPoint.up);
        }
        else
        {
            SpawnBulletServerRpc(_bulletSpawnPoint.position, _bulletSpawnPoint.rotation, _bulletSpawnPoint.up);
        }
    }

    private void TryShove()
    {
        if (Time.time < _lastShoveTime + _shoveCooldown) return;
        if (_shoveCollider == null) return;

        _lastShoveTime = Time.time;

        ShoveEnemiesServerRpc();
    }

    private void TryThrowGrenade()
    {
        if (_currentGrenades.Value <= 0)
        {
            Debug.Log("[GRENADE] No grenades left!");
            return;
        }

        if (_grenadePrefab == null || _grenadeSpawnPoint == null) return;

        if (IsServer)
        {
            ThrowGrenadeOnServer();
        }
        else
        {
            ThrowGrenadeServerRpc();
        }
    }

    [ServerRpc]
    private void ShoveEnemiesServerRpc()
    {
        if (_shoveCollider == null)
        {
            Debug.LogError("[SHOVE] Shove collider is null!");
            return;
        }

        Vector2 shoveCenter = (Vector2)transform.position + _shoveCollider.offset;

        Collider2D[] hitColliders = Physics2D.OverlapCircleAll(
            shoveCenter,
            _shoveCollider.radius
        );

        int pushedCount = 0;
        foreach (var hitCollider in hitColliders)
        {
            if (hitCollider.CompareTag("Enemy"))
            {
                Enemy enemy = hitCollider.GetComponent<Enemy>();
                if (enemy != null)
                {
                    Vector2 direction = ((Vector2)hitCollider.transform.position - shoveCenter).normalized;
                    enemy.ApplyKnockback(direction * _shoveForce, 0.3f);

                    pushedCount++;
                    Debug.Log($"[SHOVE] Pushed enemy {hitCollider.name} in direction {direction}");
                }
            }
        }

        Debug.Log($"[SHOVE] Total enemies pushed: {pushedCount}");
    }

    [ServerRpc]
    private void ThrowGrenadeServerRpc()
    {
        ThrowGrenadeOnServer();
    }

    private void ThrowGrenadeOnServer()
    {
        if (_currentGrenades.Value <= 0) return;

        _currentGrenades.Value--;

        GameObject grenade = Instantiate(_grenadePrefab, _grenadeSpawnPoint.position, Quaternion.identity);

        NetworkObject netObj = grenade.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.Spawn();
        }

        Rigidbody2D grenadeRb = grenade.GetComponent<Rigidbody2D>();
        if (grenadeRb != null)
        {
            Vector2 throwDirection = transform.up;
            grenadeRb.linearVelocity = throwDirection * _grenadeThrowForce;
        }

        Debug.Log($"[GRENADE] Thrown! Remaining: {_currentGrenades.Value}");
    }

    [ServerRpc(RequireOwnership = false)]
    public void AddGrenadesServerRpc(int amount)
    {
        _currentGrenades.Value += amount;

        // Optional: cap at max grenades
        if (_currentGrenades.Value > _maxGrenades)
        {
            _currentGrenades.Value = _maxGrenades;
        }

        Debug.Log($"[GRENADES] Added {amount} grenades. Total: {_currentGrenades.Value}");
    }

    private void PlayShootSound()
    {
        if (_audioSource != null && _shootSound != null)
        {
            _audioSource.pitch = Random.Range(_minPitch, _maxPitch);
            _audioSource.PlayOneShot(_shootSound, _shootSoundVolume);
        }
    }

    [ServerRpc]
    private void PlayShootSoundServerRpc()
    {
        PlayShootSoundClientRpc();
    }

    [ClientRpc]
    private void PlayShootSoundClientRpc()
    {
        PlayShootSound();
    }

    private void PlayMuzzleFlash()
    {
        if (_muzzleFlash != null)
        {
            _muzzleFlash.Play();
        }
    }

    private void SpawnBulletLocal()
    {
        GameObject bullet = Instantiate(_bulletPrefab, _bulletSpawnPoint.position, _bulletSpawnPoint.rotation);

        // Remove NetworkObject component so it's purely local
        NetworkObject netObj = bullet.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            Destroy(netObj);
        }

        Rigidbody2D bulletRb = bullet.GetComponent<Rigidbody2D>();
        if (bulletRb != null)
        {
            float spreadAngle = Random.Range(_minSpread, _maxSpread);
            Vector3 spreadDirection = Quaternion.Euler(0, 0, spreadAngle) * _bulletSpawnPoint.up;
            bulletRb.linearVelocity = spreadDirection * _bulletSpeed;
        }
    }

    [ServerRpc]
    private void SpawnBulletServerRpc(Vector3 position, Quaternion rotation, Vector3 direction)
    {
        SpawnBulletOnServer(position, rotation, direction);
    }

    private void SpawnBulletOnServer(Vector3 position, Quaternion rotation, Vector3 direction)
    {
        GameObject bullet = Instantiate(_bulletPrefab, position, rotation);

        NetworkObject netObj = bullet.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.SpawnWithOwnership(OwnerClientId);

            // Hide the networked bullet ONLY for the owner (who already has local bullet)
            HideServerBulletClientRpc(netObj.NetworkObjectId, new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { OwnerClientId }
                }
            });
        }

        Rigidbody2D bulletRb = bullet.GetComponent<Rigidbody2D>();
        if (bulletRb != null)
        {
            float spreadAngle = Random.Range(_minSpread, _maxSpread);
            Vector3 spreadDirection = Quaternion.Euler(0, 0, spreadAngle) * direction;
            bulletRb.linearVelocity = spreadDirection * _bulletSpeed;
        }
    }

    [ClientRpc]
    private void HideServerBulletClientRpc(ulong bulletNetworkId, ClientRpcParams clientRpcParams = default)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(bulletNetworkId, out NetworkObject bulletNetObj))
        {
            // Destroy the entire bullet for the owner since they have a local version
            Destroy(bulletNetObj.gameObject);
        }
    }
}