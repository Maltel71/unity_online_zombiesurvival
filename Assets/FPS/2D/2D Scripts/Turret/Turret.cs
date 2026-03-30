using UnityEngine;
using Unity.Netcode;

public class Turret : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Transform _turretHead;
    [SerializeField] private Transform _bulletSpawnPoint;
    [SerializeField] private GameObject _turretBulletPrefab;
    [SerializeField] private ParticleSystem _muzzleFlash;
    [SerializeField] private AudioSource _audioSource;

    [Header("Settings")]
    [SerializeField] private float _range = 10f;
    [SerializeField] private float _turnSpeed = 180f;
    [SerializeField] private float _fireRate = 0.5f;
    [SerializeField] private float _bulletSpeed = 15f;
    [SerializeField] private LayerMask _wallLayer;

    [Header("Audio")]
    [SerializeField] private AudioClip _shootSound;
    [SerializeField][Range(0f, 1f)] private float _shootSoundVolume = 0.5f;
    [SerializeField] private float _minPitch = 0.9f;
    [SerializeField] private float _maxPitch = 1.1f;

    private NetworkVariable<float> _turretHeadRotation = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private Transform _currentTarget;
    private float _lastFireTime;

    private void Update()
    {
        if (IsServer)
        {
            FindTarget();

            if (_currentTarget != null)
            {
                RotateTowardsTarget();
                TryShoot();
            }
        }
        else
        {
            // Clients apply the synced rotation
            if (_turretHead != null)
            {
                _turretHead.rotation = Quaternion.Euler(0, 0, _turretHeadRotation.Value);
            }
        }
    }

    private void FindTarget()
    {
        var enemies = GameObject.FindGameObjectsWithTag("Enemy");

        float closestDistance = _range;
        Transform closestEnemy = null;

        foreach (var enemy in enemies)
        {
            float distance = Vector3.Distance(transform.position, enemy.transform.position);
            if (distance < closestDistance)
            {
                // Check line of sight
                if (HasLineOfSight(enemy.transform))
                {
                    closestDistance = distance;
                    closestEnemy = enemy.transform;
                }
            }
        }

        _currentTarget = closestEnemy;
    }

    private bool HasLineOfSight(Transform target)
    {
        Vector2 direction = (target.position - transform.position).normalized;
        float distance = Vector2.Distance(transform.position, target.position);

        RaycastHit2D hit = Physics2D.Raycast(transform.position, direction, distance, _wallLayer);

        // If raycast hits nothing (or doesn't hit a wall), we have line of sight
        return hit.collider == null;
    }

    private void RotateTowardsTarget()
    {
        if (_turretHead == null || _currentTarget == null) return;

        Vector2 direction = (_currentTarget.position - _turretHead.position).normalized;
        float targetAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        float currentAngle = _turretHead.eulerAngles.z;
        float newAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, _turnSpeed * Time.deltaTime);

        _turretHead.rotation = Quaternion.Euler(0, 0, newAngle);
        _turretHeadRotation.Value = newAngle; // Sync to clients
    }

    private void TryShoot()
    {
        if (Time.time < _lastFireTime + _fireRate) return;
        if (_bulletSpawnPoint == null || _turretBulletPrefab == null) return;

        // Double-check line of sight before shooting
        if (_currentTarget == null || !HasLineOfSight(_currentTarget))
        {
            _currentTarget = null;
            return;
        }

        _lastFireTime = Time.time;

        // Play effects on all clients
        PlayShootEffectsClientRpc();

        // Spawn bullet
        GameObject bullet = Instantiate(_turretBulletPrefab, _bulletSpawnPoint.position, _bulletSpawnPoint.rotation);

        NetworkObject netObj = bullet.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.Spawn();
        }

        Rigidbody2D bulletRb = bullet.GetComponent<Rigidbody2D>();
        if (bulletRb != null)
        {
            bulletRb.linearVelocity = _bulletSpawnPoint.up * _bulletSpeed;
        }
    }

    [ClientRpc]
    private void PlayShootEffectsClientRpc()
    {
        // Play muzzle flash
        if (_muzzleFlash != null)
        {
            _muzzleFlash.Play();
        }

        // Play shoot sound with pitch variation
        if (_audioSource != null && _shootSound != null)
        {
            _audioSource.pitch = Random.Range(_minPitch, _maxPitch);
            _audioSource.PlayOneShot(_shootSound, _shootSoundVolume);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _range);

        // Draw line of sight to current target
        if (_currentTarget != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, _currentTarget.position);
        }
    }
}