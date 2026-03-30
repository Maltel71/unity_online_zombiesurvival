using Unity.Netcode;
using UnityEngine;

public class Lamp : NetworkBehaviour
{
    [SerializeField] private bool _lampOn = true;
    private Light _light;
    private GameState _gameState;
    
    // Network variable to keep state synchronized
    private NetworkVariable<bool> _isLightOn = new NetworkVariable<bool>(true);

    private void Start()
    {
        _isLightOn.Value = _lampOn;
        _light = GetComponentInChildren<Light>();
        
        // Subscribe to network variable changes
        _isLightOn.OnValueChanged += OnLightStateChanged;
        
        // Set initial state
        _light.enabled = _isLightOn.Value;
    }

    public void ToggleLamp()
    {
        if (IsServer)
        {
            _isLightOn.Value = !_isLightOn.Value;
        }
    }
    
    private void OnLightStateChanged(bool previousValue, bool newValue)
    {
        _light.enabled = newValue;
    }

    public override void OnDestroy()
    {
        if (_isLightOn != null)
        {
            _isLightOn.OnValueChanged -= OnLightStateChanged;
        }
        base.OnDestroy();
    }
}