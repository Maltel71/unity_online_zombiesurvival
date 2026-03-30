using UnityEngine;
using UnityEngine.Rendering.Universal;
using Unity.Netcode;
using System.Collections.Generic;

public class DayAndNightManager : NetworkBehaviour
{
    [System.Serializable]
    public class NightEnemySpawnData
    {
        public GameObject enemyPrefab;
        [Range(0f, 100f)] public float spawnChance = 25f;
        [Tooltip("This enemy type starts spawning after this day number. 0 = active from the first night.")]
        public int unlockAfterDay = 0;
    }

    [Header("Light")]
    [SerializeField] private Light2D _globalLight;

    [Header("Day/Night Settings")]
    [SerializeField] private float _dayDuration = 120f;
    [SerializeField] private float _nightDuration = 60f;

    [Header("Spawn Points")]
    [SerializeField] private Transform[] _spawnPoints;

    [Header("Enemy Settings")]
    [SerializeField] private NightEnemySpawnData[] _enemySpawnData;
    [SerializeField] private int _baseMaxEnemies = 20;
    [SerializeField] private int _maxEnemiesIncreasePerDay = 5;
    [SerializeField] private float _spawnDelay = 2f;

    [Header("Debug (Read Only)")]
    [SerializeField] private int _currentDayDisplay;

    private static readonly Color _dayColor = Color.white;
    private static readonly Color _nightColor = new Color(0.843f, 0.463f, 0.212f);

    private NetworkVariable<float> _timeOfDay = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<int> _currentDay = new NetworkVariable<int>(1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);
    public int CurrentDay => _currentDay.Value;
    public float TimeOfDay => _timeOfDay.Value;

    private List<NetworkObject> _spawnedEnemies = new List<NetworkObject>();
    private float _lastSpawnTime;
    private bool _gameStarted = false;
    private bool _isNight = false;

    private int MaxEnemies => _baseMaxEnemies + (_currentDay.Value - 1) * _maxEnemiesIncreasePerDay;
    private float CycleDuration => _dayDuration + _nightDuration;

    public void StartCycle()
    {
        _timeOfDay.Value = 0f;
        _currentDay.Value = 1;
        _gameStarted = true;
        Debug.Log("[DAY_NIGHT] Cycle started - Day 1");
    }

    private void Update()
    {
        _currentDayDisplay = _currentDay.Value;

        if (!IsServer) return;
        if (!_gameStarted) return;

        _timeOfDay.Value = (_timeOfDay.Value + Time.deltaTime / CycleDuration) % 1f;

        bool wasNight = _isNight;
        _isNight = IsNightTime();

        if (_isNight && !wasNight)
        {
            Debug.Log($"[DAY_NIGHT] Night started - Day {_currentDay.Value} - Max enemies: {MaxEnemies}");
        }
        else if (!_isNight && wasNight)
        {
            _currentDay.Value++;
            Debug.Log($"[DAY_NIGHT] Day {_currentDay.Value} started");
        }

        if (_isNight)
        {
            _spawnedEnemies.RemoveAll(e => e == null);

            if (Time.time >= _lastSpawnTime + _spawnDelay && _spawnedEnemies.Count < MaxEnemies)
            {
                SpawnEnemy();
                _lastSpawnTime = Time.time;
            }
        }
    }

    private void LateUpdate()
    {
        if (_globalLight == null) return;

        float dayT = GetDayT();
        _globalLight.intensity = dayT;
        _globalLight.color = Color.Lerp(_nightColor, _dayColor, dayT);
    }

    private float GetDayT()
    {
        float dayFraction = _dayDuration / CycleDuration;
        float t = _timeOfDay.Value;

        if (t < dayFraction)
        {
            float dayT = t / dayFraction;
            return Mathf.Sin(dayT * Mathf.PI);
        }
        else
        {
            return 0f;
        }
    }

    private bool IsNightTime()
    {
        float dayFraction = _dayDuration / CycleDuration;
        return _timeOfDay.Value >= dayFraction;
    }

    private void SpawnEnemy()
    {
        if (_spawnPoints.Length == 0 || _enemySpawnData.Length == 0) return;

        Transform spawnPoint = _spawnPoints[Random.Range(0, _spawnPoints.Length)];
        GameObject prefab = PickRandomEnemy();
        if (prefab == null) return;

        GameObject enemy = Instantiate(prefab, spawnPoint.position, Quaternion.identity);
        NetworkObject netObj = enemy.GetComponent<NetworkObject>();
        if (netObj != null)
        {
            netObj.Spawn();
            _spawnedEnemies.Add(netObj);
        }
    }

    private GameObject PickRandomEnemy()
    {
        // Only consider enemies unlocked for the current day
        float totalWeight = 0f;
        foreach (var data in _enemySpawnData)
            if (data.enemyPrefab != null && _currentDay.Value > data.unlockAfterDay)
                totalWeight += data.spawnChance;

        if (totalWeight <= 0f) return null;

        float roll = Random.Range(0f, totalWeight);
        float current = 0f;
        foreach (var data in _enemySpawnData)
        {
            if (data.enemyPrefab != null && _currentDay.Value > data.unlockAfterDay)
            {
                current += data.spawnChance;
                if (roll <= current) return data.enemyPrefab;
            }
        }

        return null;
    }

    private void OnDrawGizmos()
    {
        if (_spawnPoints == null) return;
        Gizmos.color = Color.yellow;
        foreach (var point in _spawnPoints)
            if (point != null) Gizmos.DrawWireSphere(point.position, 0.3f);
    }
}