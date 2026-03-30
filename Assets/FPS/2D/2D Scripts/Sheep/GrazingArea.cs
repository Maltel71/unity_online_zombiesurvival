using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class GrazingArea : NetworkBehaviour
{
    [Header("Grazing Settings")]
    [SerializeField] private float _hungerRestoreRate = 5f; // Hunger restored per second

    private CircleCollider2D _grazingCollider;
    private float _totalFertilizerBoost = 0f;
    private HashSet<Sheep> _sheepInArea = new HashSet<Sheep>();
    private bool _hasCheckedInitialSheep = false;

    private void Awake()
    {
        _grazingCollider = GetComponent<CircleCollider2D>();

        if (_grazingCollider != null)
        {
            _grazingCollider.isTrigger = true;
        }
    }

    private void Update()
    {
        if (!IsServer) return;

        // Check for sheep already inside on first frame
        if (!_hasCheckedInitialSheep)
        {
            CheckForInitialSheep();
            _hasCheckedInitialSheep = true;
        }

        // Restore hunger for all sheep in the grazing area
        foreach (var sheep in _sheepInArea)
        {
            if (sheep != null)
            {
                sheep.RestoreHunger(_hungerRestoreRate * Time.deltaTime);
            }
        }
    }

    private void CheckForInitialSheep()
    {
        if (_grazingCollider == null) return;

        // Find all colliders within the grazing area
        Collider2D[] colliders = Physics2D.OverlapCircleAll(
            transform.position,
            _grazingCollider.radius
        );

        foreach (var collider in colliders)
        {
            if (collider.CompareTag("Sheep"))
            {
                Sheep sheep = collider.GetComponent<Sheep>();
                if (sheep != null && !_sheepInArea.Contains(sheep))
                {
                    _sheepInArea.Add(sheep);
                    sheep.SetInGrazingArea(true);
                    sheep.CheeseDropMultiplier = 1f + _totalFertilizerBoost;
                    Debug.Log($"[GRAZING] Found sheep already in area on start. Total: {_sheepInArea.Count}");
                }
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Sheep"))
        {
            Sheep sheep = collision.GetComponent<Sheep>();
            if (sheep != null)
            {
                _sheepInArea.Add(sheep);
                sheep.SetInGrazingArea(true);
                sheep.CheeseDropMultiplier = 1f + _totalFertilizerBoost;
                Debug.Log($"[GRAZING] Sheep entered grazing area. Total: {_sheepInArea.Count}");
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!IsServer) return;

        if (collision.CompareTag("Sheep"))
        {
            Sheep sheep = collision.GetComponent<Sheep>();
            if (sheep != null)
            {
                _sheepInArea.Remove(sheep);
                sheep.SetInGrazingArea(false);
                sheep.CheeseDropMultiplier = 1f;
                Debug.Log($"[GRAZING] Sheep left grazing area. Total: {_sheepInArea.Count}");
            }
        }
    }

    public void AddFertilizer(float boost)
    {
        _totalFertilizerBoost += boost;
        ApplyBoostToSheep();
    }

    public void RemoveFertilizer(float boost)
    {
        _totalFertilizerBoost = Mathf.Max(0f, _totalFertilizerBoost - boost);
        ApplyBoostToSheep();
    }

    private void ApplyBoostToSheep()
    {
        foreach (var sheep in _sheepInArea)
        {
            if (sheep != null)
                sheep.CheeseDropMultiplier = 1f + _totalFertilizerBoost;
        }
    }

    private void OnDrawGizmos()
    {
        if (_grazingCollider != null)
        {
            Gizmos.color = new Color(0f, 1f, 0f, 0.3f);
            Gizmos.DrawSphere(transform.position, _grazingCollider.radius);
        }
    }
}