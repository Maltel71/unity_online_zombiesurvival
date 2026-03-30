using Unity.Netcode;
using UnityEngine;

public class PlayerStats : NetworkBehaviour
{
    private NetworkVariable<int> _kills = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<int> _deaths = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public int Kills => _kills.Value;
    public int Deaths => _deaths.Value;

    public static System.Action OnStatsChanged;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        _kills.OnValueChanged += (oldValue, newValue) => OnStatsChanged?.Invoke();
        _deaths.OnValueChanged += (oldValue, newValue) => OnStatsChanged?.Invoke();
    }

    [ServerRpc(RequireOwnership = false)]
    public void AddKillServerRpc()
    {
        _kills.Value++;
    }

    [ServerRpc(RequireOwnership = false)]
    public void AddDeathServerRpc()
    {
        _deaths.Value++;
    }
}