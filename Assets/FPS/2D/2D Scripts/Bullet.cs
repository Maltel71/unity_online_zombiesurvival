using UnityEngine;
using Unity.Netcode;

public class Bullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float _damage = 25f;
    [SerializeField] private float _lifetime = 3f;

    private void Start()
    {
        Destroy(gameObject, _lifetime);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // Hit enemy
        if (collision.CompareTag("Enemy"))
        {
            var enemy = collision.GetComponent<Enemy>();
            if (enemy != null)
            {
                // Reduce damage to 1/4 for clients (to compensate for double bullets)
                float actualDamage = _damage;

                // Check if this bullet belongs to a client player
                var netObj = GetComponent<NetworkObject>();
                if (netObj != null && NetworkManager.Singleton != null)
                {
                    if (netObj.OwnerClientId != NetworkManager.ServerClientId)
                    {
                        actualDamage = _damage * 0.25f; // Quarter damage for clients
                    }
                }

                enemy.TakeDamageServerRpc(actualDamage);
            }
            Destroy(gameObject);
            return;
        }

        // Hit wall or any other collider (not the player)
        if (!collision.CompareTag("Player") && !collision.CompareTag("Bullet"))
        {
            Destroy(gameObject);
        }
    }
}