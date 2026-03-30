using UnityEngine;
using Unity.Netcode;

public class ResourceManager : NetworkBehaviour
{
    [Header("Starting Resources")]
    [SerializeField] private int _startingScrapMetal = 0;
    [SerializeField] private int _startingCheese = 0;
    [SerializeField] private int _startingMoney = 100;

    [Header("Resources (Read Only)")]
    [SerializeField] private int _scrapMetalDisplay;
    [SerializeField] private int _cheeseDisplay;
    [SerializeField] private int _moneyDisplay;

    private NetworkVariable<int> _scrapMetal = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<int> _cheese = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<int> _money = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public int ScrapMetal => _scrapMetal.Value;
    public int Cheese => _cheese.Value;
    public int Money => _money.Value;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            _scrapMetal.Value = _startingScrapMetal;
            _cheese.Value = _startingCheese;
            _money.Value = _startingMoney;
        }

        _scrapMetal.OnValueChanged += (o, n) => _scrapMetalDisplay = n;
        _cheese.OnValueChanged += (o, n) => _cheeseDisplay = n;
        _money.OnValueChanged += (o, n) => _moneyDisplay = n;

        UpdateDisplayValues();
    }

    private void UpdateDisplayValues()
    {
        _scrapMetalDisplay = _scrapMetal.Value;
        _cheeseDisplay = _cheese.Value;
        _moneyDisplay = _money.Value;
    }

    [ServerRpc(RequireOwnership = false)]
    public void AddScrapMetalServerRpc(int amount) => _scrapMetal.Value += amount;

    [ServerRpc(RequireOwnership = false)]
    public void AddCheeseServerRpc(int amount) => _cheese.Value += amount;

    [ServerRpc(RequireOwnership = false)]
    public void AddMoneyServerRpc(int amount) => _money.Value += amount;
}