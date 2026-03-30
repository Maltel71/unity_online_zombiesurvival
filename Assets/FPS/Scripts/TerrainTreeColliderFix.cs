using UnityEngine;

public class TerrainTreeColliderFix : MonoBehaviour
{
    private void Awake()
    {
        TerrainCollider terrainCollider = GetComponent<TerrainCollider>();

        if (terrainCollider != null)
        {
            terrainCollider.enabled = false;
            terrainCollider.enabled = true;

            Debug.Log("[TerrainTreeColliderFix] Tree colliders refreshed");
        }
        else
        {
            Debug.LogError("[TerrainTreeColliderFix] No TerrainCollider found on this GameObject!");
        }
    }
}