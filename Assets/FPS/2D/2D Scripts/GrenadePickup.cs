using UnityEngine;
using Unity.Netcode;

public class GrenadePickup : NetworkBehaviour
{
    [Header("Grenade Settings")]
    [SerializeField] private int _grenadeAmount = 3;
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
            var playerController = collision.GetComponent<TopDownPlayerController>();
            if (playerController != null)
            {
                playerController.AddGrenadesServerRpc(_grenadeAmount);
                Debug.Log($"[PICKUP] Player collected {_grenadeAmount} grenades");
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