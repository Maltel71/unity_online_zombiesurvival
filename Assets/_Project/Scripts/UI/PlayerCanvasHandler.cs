using Unity.Netcode;
using UnityEngine;

public class PlayerCanvasHandler : NetworkBehaviour
{

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsOwner)
        {
            enabled = false;
            return;
        }
    }

}
