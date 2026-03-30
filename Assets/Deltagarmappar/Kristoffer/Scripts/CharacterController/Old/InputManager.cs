using UnityEngine;

public class InputManager : MonoBehaviour
{
    private PlayerControlsActions _playerControls;

    private void Awake()
    {
        _playerControls = new PlayerControlsActions();
    }

    private void OnEnable()
    {
        _playerControls.Enable();
    }

    private void OnDisable()
    {
        _playerControls.Disable();
    }

    public Vector2 GetPlayerMovement()
    {
        return _playerControls.Player.Move.ReadValue<Vector2>();
    }
    
    public Vector2 GetMouseDelta()
    {
        return _playerControls.Player.Look.ReadValue<Vector2>();
    }

    public bool PlayerCrouched()
    {
        return _playerControls.Player.Crouch.IsPressed();
    }
}