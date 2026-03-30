using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Place on the Fertilizer prefab.
/// Must be placed inside a GrazingArea. Boosts sheep cheese drop rate while active.
/// Stacks with other fertilizers in the same area.
/// </summary>
public class Fertilizer : NetworkBehaviour
{
    [Header("Settings")]
    [SerializeField] private float _dropRateBoost = 0.5f; // Added to CheeseDropMultiplier per fertilizer

    private GrazingArea _grazingArea;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsServer) return;

        // Find which grazing area we're inside
        _grazingArea = FindGrazingAreaAtPosition(transform.position);

        if (_grazingArea != null)
            _grazingArea.AddFertilizer(_dropRateBoost);
        else
            Debug.LogWarning("[FERTILIZER] Placed outside grazing area — no effect.");
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (!IsServer) return;

        if (_grazingArea != null)
            _grazingArea.RemoveFertilizer(_dropRateBoost);
    }

    private GrazingArea FindGrazingAreaAtPosition(Vector3 position)
    {
        var areas = FindObjectsByType<GrazingArea>(FindObjectsSortMode.None);
        foreach (var area in areas)
        {
            var col = area.GetComponent<CircleCollider2D>();
            if (col == null) continue;

            float dist = Vector2.Distance(position, area.transform.position);
            if (dist <= col.radius * area.transform.lossyScale.x)
                return area;
        }
        return null;
    }
}