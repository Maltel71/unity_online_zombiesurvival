using Unity.Netcode;
using UnityEngine;

public class LocalMeshHider : NetworkBehaviour
{
    [Header("Mesh to Hide from Local Player")]
    [SerializeField] private GameObject _eyeMeshObject;

    [Header("Settings")]
    [SerializeField] private string _localPlayerOnlyLayerName = "LocalPlayerOnly";
    [SerializeField] private int _localPlayerOnlyLayer = 31; // Default to layer 31

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (_eyeMeshObject == null)
        {
            Debug.LogError("LocalMeshHider: Eye mesh object reference is missing!");
            return;
        }

        if (IsOwner)
        {
            // Set the eye mesh to the LocalPlayerOnly layer
            SetLayerRecursively(_eyeMeshObject, _localPlayerOnlyLayer);

            // Fix ALL cameras in the player hierarchy (main camera + scope camera)
            Camera[] cameras = GetComponentsInChildren<Camera>();

            if (cameras.Length == 0)
            {
                Debug.LogError("LocalMeshHider: No cameras found in player hierarchy!");
                return;
            }

            foreach (Camera cam in cameras)
            {
                cam.cullingMask &= ~(1 << _localPlayerOnlyLayer);
            }

            Debug.Log($"LocalMeshHider: Eye mesh hidden from {cameras.Length} camera(s) on layer {_localPlayerOnlyLayer}");
        }
    }

    private void SetLayerRecursively(GameObject obj, int layer)
    {
        if (obj == null) return;

        obj.layer = layer;

        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }
}