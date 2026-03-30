using UnityEngine;
using Unity.Netcode;

public class Billboard : MonoBehaviour
{
    private Camera localCamera;

    void Start()
    {
        if (NetworkManager.Singleton.IsClient)
        {
            // Get all cameras in scene
            Camera[] cameras = FindObjectsOfType<Camera>();

            foreach (Camera cam in cameras)
            {
                // Make sure camera is assigned to local player
                if (cam.CompareTag("MainCamera") && cam.gameObject.GetComponentInParent<NetworkObject>().IsOwner)
                {
                    localCamera = cam;
                    break;
                }
                else
                {
                    return;
                }
            }
        }
    }

    void LateUpdate()
    {
        if (localCamera != null)
        {
            // Calculate direction from object to camera
            Vector3 direction = transform.position - localCamera.transform.position;

            // Turn direction to make it rotate the other way
            direction.y = 0f;

            // Update rotation so that object's forward is away from camera
            transform.rotation = Quaternion.LookRotation(-direction);

            transform.rotation = Quaternion.Euler(0f, transform.rotation.eulerAngles.y, 0f);
        }
    }
}
