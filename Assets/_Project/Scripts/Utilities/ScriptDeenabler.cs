using Unity.Netcode;
using UnityEngine;

public class ScriptDeenabler : NetworkBehaviour
{
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        
        if (!IsOwner)
        {
            gameObject.SetActive(false);
            return;
        }
    }
}
