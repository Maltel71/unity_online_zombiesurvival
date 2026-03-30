using UnityEngine;
using Unity.Netcode;

public class HealthPickup : NetworkBehaviour
{
    [Header("Health Settings")]
    [SerializeField] private float _healAmount = 25f;
    [SerializeField] private float _lifetime = 10f; // Despawn after 10 seconds

    private void Start()
    {
        if (IsServer)
        {
            Invoke(nameof(DespawnPickup), _lifetime);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return; // Only server handles pickup logic

        if (collision.CompareTag("Player"))
        {
            var playerHealth = collision.GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.HealServerRpc(_healAmount);
                DespawnPickup();
            }
        }
    }

    private void DespawnPickup()
    {
        if (IsServer && NetworkObject != null && NetworkObject.IsSpawned)
        {
            NetworkObject.Despawn(true);
        }
    }
}