using UnityEngine;
using Unity.Netcode;

public class ScrapMetalPickup : NetworkBehaviour
{
    [Header("Pickup Settings")]
    [SerializeField] private int _scrapMetalAmount = 10;
    [SerializeField] private float _lifetime = 30f;

    private void Start()
    {
        if (IsServer)
        {
            Invoke(nameof(DespawnPickup), _lifetime);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Player"))
        {
            var resourceManager = collision.GetComponent<ResourceManager>();
            if (resourceManager != null)
            {
                resourceManager.AddScrapMetalServerRpc(_scrapMetalAmount);
                Debug.Log($"[PICKUP] Player collected {_scrapMetalAmount} scrap metal");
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