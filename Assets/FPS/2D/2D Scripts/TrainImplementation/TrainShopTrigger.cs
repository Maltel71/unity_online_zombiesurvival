using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Attach to the Train GameObject (with a trigger BoxCollider2D).
/// Server detects player entry, tells that player's client to open/close the shop.
/// </summary>
public class TrainShopTrigger : NetworkBehaviour
{
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsServer) return;
        if (!collision.CompareTag("Player")) return;

        var netObj = collision.GetComponent<NetworkObject>();
        if (netObj == null) return;

        NotifyShopClientRpc(true, new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new ulong[] { netObj.OwnerClientId }
            }
        });
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!IsServer) return;
        if (!collision.CompareTag("Player")) return;

        var netObj = collision.GetComponent<NetworkObject>();
        if (netObj == null) return;

        NotifyShopClientRpc(false, new ClientRpcParams
        {
            Send = new ClientRpcSendParams
            {
                TargetClientIds = new ulong[] { netObj.OwnerClientId }
            }
        });
    }

    [ClientRpc]
    private void NotifyShopClientRpc(bool open, ClientRpcParams clientRpcParams = default)
    {
        var localPlayer = NetworkManager.Singleton.LocalClient?.PlayerObject;
        if (localPlayer == null) return;

        var shopUI = localPlayer.GetComponent<TrainShopUI>();
        if (shopUI == null) return;

        if (open) shopUI.OpenShop();
        else shopUI.CloseShop();
    }
}