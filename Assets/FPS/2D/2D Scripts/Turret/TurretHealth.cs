using UnityEngine;
using Unity.Netcode;

public class TurretHealth : NetworkBehaviour
{
    [Header("Health")]
    [SerializeField] private float _maxHealth = 100f;

    private NetworkVariable<float> _currentHealth = new NetworkVariable<float>(100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public float CurrentHealth => _currentHealth.Value;
    public float MaxHealth => _maxHealth;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem _damageParticles;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            _currentHealth.Value = _maxHealth;
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void TakeDamageServerRpc(float damage)
    {
        _currentHealth.Value -= damage;

        if (_currentHealth.Value < 0)
        {
            _currentHealth.Value = 0;
        }

        // Play damage effect on all clients
        PlayDamageEffectClientRpc();

        if (_currentHealth.Value <= 0)
        {
            Die();
        }
    }

    [ClientRpc]
    private void PlayDamageEffectClientRpc()
    {
        if (_damageParticles != null)
        {
            _damageParticles.Play();
        }
    }

    private void Die()
    {
        if (NetworkObject != null && NetworkObject.IsSpawned)
        {
            // Detach and play death particles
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