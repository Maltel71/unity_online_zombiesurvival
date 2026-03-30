// Filename: CinemachineCameraHandler.cs

// Description: A script to toggle a Cinemachine camera to "live" when the player object is spawned.

//

// This script should be attached to the Player Prefab that is spawned by the NetworkManager.

// It uses the OnNetworkSpawn callback to ensure the logic runs only after the object is fully

// initialized on the network, and uses the IsOwner property to confirm the player belongs to

// the local client, preventing other players from controlling each other's cameras.

//

using System;
using UnityEngine;

using Unity.Netcode;

using Unity.Cinemachine;
 
public class CinemachineCameraHandler : NetworkBehaviour

{

    // === Public Variables ===

    // Drag your Cinemachine Virtual Camera into this field in the Inspector.

    [Tooltip("The virtual camera that should become live for this player.")]

    [SerializeField]

    private CinemachineCamera playerVirtualCamera;
    [SerializeField] private Transform _cameraRoot;
 
    // === NetworkBehaviour Methods ===
 
    /// <summary>

    /// Called when the NetworkObject is spawned and active.

    /// This is the ideal place to perform initialization logic that depends on network state.

    /// </summary>

    public override void OnNetworkSpawn()

    {

        // Only proceed if this is the object owned by the local client.

        // This is crucial for a multiplayer game to ensure each client controls their

        // own camera and not the cameras of other players.

        if (IsOwner)

        {

            // First, ensure we have a valid reference to the virtual camera.

            if (playerVirtualCamera != null)

            {

                Debug.Log($"Client {OwnerClientId} is now the owner. Activating their virtual camera.");
 
                // Set the virtual camera to "Live". This tells the CinemachineBrain to

                // make this camera the primary camera for the scene.

                playerVirtualCamera.Priority = 10; // A high priority value makes the camera live.

                // Note: There is no direct "isLive" property to set. Instead, Cinemachine

                // determines the live camera based on priority. Setting a high priority

                // value (e.g., 10 or greater) will make it the live camera, while others

                // with lower priority (e.g., 0) will be inactive.

            }

            else

            {

                Debug.LogError("Cinemachine Virtual Camera reference is not set in the Inspector.");

            }

        }

        else

        {

            // For other clients, ensure this virtual camera is not live.

            if (playerVirtualCamera != null)

            {

                playerVirtualCamera.Priority = 0; // Low priority to keep it inactive.

            }

        }

    }

    private void LateUpdate()
    {
        playerVirtualCamera.transform.position = _cameraRoot.position;
    }
}

 