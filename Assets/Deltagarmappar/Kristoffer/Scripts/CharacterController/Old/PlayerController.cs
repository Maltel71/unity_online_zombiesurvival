using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [SerializeField] private float _playerSpeed = 5.0f;
    [SerializeField] private float _gravityValue = -9.81f;
    private CharacterController _controller;
    private InputManager _inputManager;
    private Vector3 _playerVelocity;
    private bool _groundedPlayer;

    private void Awake()
    {
        _controller = gameObject.GetComponent<CharacterController>();
        _inputManager = gameObject.GetComponent<InputManager>();
    }

    void Update()
    {
        _groundedPlayer = _controller.isGrounded;
        if (_groundedPlayer && _playerVelocity.y < 0)
        {
            _playerVelocity.y = 0f;
        }

        // Read input
        Vector2 input = _inputManager.GetPlayerMovement();
        Vector3 move = new Vector3(input.x, 0, input.y);
        move = Vector3.ClampMagnitude(move, 1f);

        if (move != Vector3.zero)
        {
            transform.forward = move;
        }

        // Crouch
        if (_inputManager.PlayerCrouched() && _groundedPlayer)
        {
            print("Player crouches");
        }

        // Apply gravity
        _playerVelocity.y += _gravityValue * Time.deltaTime;

        // Combine horizontal and vertical movement
        Vector3 finalMove = (move * _playerSpeed) + (_playerVelocity.y * Vector3.up);
        _controller.Move(finalMove * Time.deltaTime);
    }
}
