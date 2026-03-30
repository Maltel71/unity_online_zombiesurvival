using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class EnemySpawner : NetworkBehaviour
{
    [System.Serializable]
    public class EnemySpawnData
    {
        public GameObject enemyPrefab;
        [Range(0f, 100f)] public float spawnChance = 25f;
    }

    [Header("Spawn Points")]
    [SerializeField] private Transform[] _spawnPoints;

    [Header("Enemy Settings")]
    [SerializeField] private EnemySpawnData[] _enemySpawnData;
    [SerializeField] private int _maxEnemiesInArea = 10;
    [SerializeField] private float _spawnDelay = 2f;

    [Header("Trigger Settings")]
    [SerializeField] private bool _requirePlayerInTrigger = true;

    private BoxCollider2D _triggerCollider;
    private List<NetworkObject> _spawnedEnemies = new List<NetworkObject>();
    private float _lastSpawnTime;
    private bool _playerInZone = false;
    private bool _gameStarted = false;

    private void Awake()
    {
        _triggerCollider = GetComponent<BoxCollider2D>();

        if (_triggerCollider != null)
        {
            _triggerCollider.isTrigger = true;
        }
    }

    public void StartSpawning()
    {
        _gameStarted = true;
        Debug.Log("[SPAWNER] Game started - spawning enabled");
    }

    private void Update()
    {
        if (!IsServer) return;
        if (!_gameStarted) return;

        // Clean up null references (destroyed enemies)
        _spawnedEnemies.RemoveAll(enemy => enemy == null);

        // Check if we should spawn
        bool shouldSpawn = !_requirePlayerInTrigger || _playerInZone;

        if (shouldSpawn && Time.time >= _lastSpawnTime + _spawnDelay)
        {
            if (_spawnedEnemies.Count < _maxEnemiesInArea)
            {
                SpawnEnemy();
                _lastSpawnTime = Time.time;
            }
        }
    }

    private void SpawnEnemy()
    {
        if (_spawnPoints.Length == 0)
        {
            Debug.LogWarning("[SPAWNER] No spawn points assigned!");
            return;
        }

        if (_enemySpawnData.Length == 0)
        {
            Debug.LogWarning("[SPAWNER] No enemy spawn data assigned!");
            return;
        }

        // Pick random spawn point
        Transform spawnPoint = _spawnPoints[Random.Range(0, _spawnPoints.Length)];

        // Pick enemy based on weighted probability
        GameObject enemyPrefab = PickRandomEnemy();
        if (enemyPrefab == null)
        {
            Debug.LogWarning("[SPAWNER] No enemy prefab selected!");
            return;
        }

        // Spawn enemy
        GameObject enemy = Instantiate(enemyPrefab, spawnPoint.position, Quaternion.identity);

        NetworkObject netObj = enemy.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.Spawn();
            _spawnedEnemies.Add(netObj);
        }
    }

    private GameObject PickRandomEnemy()
    {
        // Calculate total weight
        float totalWeight = 0f;
        foreach (var data in _enemySpawnData)
        {
            if (data.enemyPrefab != null)
            {
                totalWeight += data.spawnChance;
            }
        }

        if (totalWeight <= 0f)
        {
            Debug.LogWarning("[SPAWNER] Total spawn chance is 0!");
            return null;
        }

        // Pick random value
        float randomValue = Random.Range(0f, totalWeight);

        // Find which enemy was selected
        float currentWeight = 0f;
        foreach (var data in _enemySpawnData)
        {
            if (data.enemyPrefab != null)
            {
                currentWeight += data.spawnChance;
                if (randomValue <= currentWeight)
                {
                    return data.enemyPrefab;
                }
            }
        }

        // Fallback (shouldn't happen)
        return _enemySpawnData[0].enemyPrefab;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Player"))
        {
            _playerInZone = true;
            Debug.Log("[SPAWNER] Player entered spawn zone");
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Player"))
        {
            // Check if any players are still in zone
            Collider2D[] colliders = Physics2D.OverlapBoxAll(
                _triggerCollider.bounds.center,
                _triggerCollider.bounds.size,
                0f
            );

            bool anyPlayerInZone = false;
            foreach (var col in colliders)
            {
                if (col.CompareTag("Player"))
                {
                    anyPlayerInZone = true;
                    break;
                }
            }

            _playerInZone = anyPlayerInZone;

            if (!_playerInZone)
            {
                Debug.Log("[SPAWNER] All players left spawn zone");
            }
        }
    }

    private void OnDrawGizmos()
    {
        // Draw spawn zone
        Gizmos.color = new Color(1f, 0f, 0f, 0.3f);
        if (_triggerCollider != null)
        {
            Gizmos.DrawCube(transform.position, _triggerCollider.size);
        }

        // Draw spawn points
        if (_spawnPoints != null)
        {
            Gizmos.color = Color.yellow;
            foreach (var point in _spawnPoints)
            {
                if (point != null)
                {
                    Gizmos.DrawWireSphere(point.position, 0.3f);
                }
            }
        }
    }
}