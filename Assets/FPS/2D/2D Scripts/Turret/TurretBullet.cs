using UnityEngine;
using Unity.Netcode;

public class TurretBullet : NetworkBehaviour
{
    [Header("Settings")]
    [SerializeField] private float _damage = 15f;
    [SerializeField] private float _lifetime = 5f;

    private void Start()
    {
        if (IsServer)
        {
            Destroy(gameObject, _lifetime);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Enemy"))
        {
            var enemy = collision.GetComponent<Enemy>();
            if (enemy != null)
            {
                enemy.TakeDamageServerRpc(_damage);
            }

            if (NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
            return;
        }

        // Hit any other collider (not player, turret, or bullet)
        if (!collision.CompareTag("Player") && !collision.CompareTag("Turret") && !collision.CompareTag("Bullet"))
        {
            if (NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
        }
    }
}