using UnityEngine;
using UnityEngine.InputSystem;

public class CharacterMovementScript : MonoBehaviour
{
    private float playerSpeed = 5.0f;
    private float gravityValue = -9.81f;
    
    [Header("Look Settings")]
    public float mouseSensitivity = 2.0f;
    public float verticalLookLimit = 80f;

    private CharacterController controller;
    private Camera cam;
    private Animator animator;
    private Vector3 playerVelocity;
    private bool groundedPlayer;
    
    // Look rotation variables
    private float xRotation = 0f;
    private float yRotation = 0f;

    [Header("Input Actions")]
    public InputActionReference moveAction;
    public InputActionReference lookAction;

    private void Awake()
    {
        controller = gameObject.GetComponent<CharacterController>();
        cam = gameObject.GetComponentInChildren<Camera>();
        animator = gameObject.GetComponent<Animator>();
        
        // Lock cursor to center of screen
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void OnEnable()
    {
        moveAction.action.Enable();
        lookAction.action.Enable();
    }

    private void OnDisable()
    {
        moveAction.action.Disable();
        lookAction.action.Disable();
    }

    void Update()
    {
        HandleLook();
        HandleMovement();
    }
    
    private void HandleLook()
    {
        // Read mouse input
        Vector2 lookInput = lookAction.action.ReadValue<Vector2>();
        
        // Apply sensitivity
        float mouseX = lookInput.x * mouseSensitivity;
        float mouseY = lookInput.y * mouseSensitivity;
        
        // Update rotations
        yRotation += mouseX;
        xRotation -= mouseY;
        
        // Clamp vertical rotation to prevent over-rotation
        xRotation = Mathf.Clamp(xRotation, -verticalLookLimit, verticalLookLimit);
        
        // Apply rotations
        transform.rotation = Quaternion.Euler(0f, yRotation, 0f); // Horizontal rotation (player body)
        cam.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f); // Vertical rotation (camera)
    }
    
    private void HandleMovement()
    {
        groundedPlayer = true;
        if (groundedPlayer && playerVelocity.y < 0)
        {
            playerVelocity.y = 0f;
        }

        if (playerVelocity.y > 0f)
        {
            animator.SetBool("isWalking", true);
        }
        else
        {
            animator.SetBool("isWalking", false);
        }

        // Read input
        Vector2 input = moveAction.action.ReadValue<Vector2>();
        
        // Create movement relative to where the player is looking
        Vector3 move = (transform.right * input.x) + (transform.forward * input.y);
        move = Vector3.ClampMagnitude(move, 1f);

        // Apply gravity
        playerVelocity.y += gravityValue * Time.deltaTime;

        // Combine horizontal and vertical movement
        Vector3 finalMove = (move * playerSpeed) + (playerVelocity.y * Vector3.up);
        controller.Move(finalMove * Time.deltaTime);
    }
    
    // Optional: Allow toggling cursor lock with Escape key
    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            Cursor.lockState = CursorLockMode.Locked;
        }
    }
}