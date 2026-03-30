using Unity.Netcode;
using UnityEngine;
using System.Collections;

[RequireComponent(typeof(Rigidbody), typeof(NetworkObject))]
public class Projectile : NetworkBehaviour
{
    [Header("Damage Settings")]
    [SerializeField] private float _damage = 100f;
    [SerializeField] private float _explosionRadius = 5f;
    [SerializeField] private float _explosionForce = 700f;

    [Header("Impact Effects")]
    [SerializeField] private GameObject _explosionParticlePrefab;
    [SerializeField] private AudioClip _explosionSound;
    [SerializeField] private AudioSource _explosionAudioSource;
    [SerializeField] private float _effectDuration = 2f;

    [Header("References")]
    [SerializeField] private MeshRenderer _meshRenderer;
    [SerializeField] private GameObject _trailObject;

    private Rigidbody _rb;
    private ulong _shooterClientId;
    private bool _hasExploded = false;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();

        if (_meshRenderer == null)
        {
            _meshRenderer = GetComponentInChildren<MeshRenderer>();
        }
    }

    public void Initialize(Vector3 velocity, ulong shooterId)
    {
        _shooterClientId = shooterId;

        if (_rb != null)
        {
            _rb.linearVelocity = velocity;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServer || _hasExploded) return;

        _hasExploded = true;

        // Apply explosion damage
        Collider[] hits = Physics.OverlapSphere(transform.position, _explosionRadius);

        foreach (Collider hit in hits)
        {
            if (hit.TryGetComponent(out FPSPlayerController player))
            {
                float distance = Vector3.Distance(transform.position, hit.transform.position);
                float damageMultiplier = 1f - (distance / _explosionRadius);
                int finalDamage = Mathf.RoundToInt(_damage * damageMultiplier);

                player.TakeDamageServerRpc(finalDamage, _shooterClientId);
                player.ShowHitEffectClientRpc();
            }

            if (hit.TryGetComponent(out Rigidbody rb))
            {
                if (!rb.isKinematic)
                {
                    rb.AddExplosionForce(_explosionForce, transform.position, _explosionRadius);
                }
            }
        }

        ExplodeClientRpc(transform.position, collision.GetContact(0).normal);
    }

    [ClientRpc]
    private void ExplodeClientRpc(Vector3 position, Vector3 normal)
    {
        // Disable mesh
        if (_meshRenderer != null)
        {
            _meshRenderer.enabled = false;
        }

        // Disable trail object
        if (_trailObject != null)
        {
            _trailObject.SetActive(false);
        }

        // Spawn explosion effect
        if (_explosionParticlePrefab != null)
        {
            GameObject explosion = Instantiate(_explosionParticlePrefab, position, Quaternion.LookRotation(normal));
            Destroy(explosion, _effectDuration);
        }

        // Play explosion sound
        if (_explosionSound != null && _explosionAudioSource != null)
        {
            _explosionAudioSource.PlayOneShot(_explosionSound);
        }

        // Despawn after effect duration
        if (IsServer)
        {
            StartCoroutine(DespawnAfterDelay());
        }
    }

    private IEnumerator DespawnAfterDelay()
    {
        yield return new WaitForSeconds(_effectDuration);

        NetworkObject netObj = GetComponent<NetworkObject>();
        if (netObj != null && netObj.IsSpawned)
        {
            netObj.Despawn(true);
        }
    }
}