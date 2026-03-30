using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class CameraControllerComponent : MonoBehaviour
{
    [Header("Camera Settings")]
    [SerializeField] private float _lookSensitivity;
    [SerializeField] private float _minXLook;
    [SerializeField] private float _maxXLook;
    [SerializeField] private float _smoothingSpeed = 10f;
    
    [Header("References")]
    [SerializeField] private Transform _cameraRoot;
    
    private InputAction _lookAction;
    private Vector2 _camRotation;
    private Vector2 _currentRotation;

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Start()
    {
        _lookAction = InputSystem.actions.FindAction("Look");
        if (_lookAction == null)
        {
            Debug.LogWarning("No look action found");
        }
        else
        {
            _lookAction.Enable();
        }
        
        _currentRotation = transform.eulerAngles;
        _camRotation = _currentRotation;
    }

    private void Update()
    {
        transform.position = _cameraRoot.position;
    }

    private void LateUpdate()
    {
        if (_lookAction == null) return;

        // Get input
        Vector2 lookInput = _lookAction.ReadValue<Vector2>();

        // Only update rotation if there is input
        if (lookInput.x != 0 || lookInput.y != 0)
        {
            // Update target rotation based on input
            _camRotation.y += lookInput.x * _lookSensitivity;
            _camRotation.x -= lookInput.y * _lookSensitivity;

            // Clamp the vertical rotation
            _camRotation.x = Mathf.Clamp(_camRotation.x, _minXLook, _maxXLook);
        }

        // Interpolate towards the target rotation
        _currentRotation = Vector2.Lerp(_currentRotation, _camRotation, _smoothingSpeed * Time.deltaTime);

        // Apply the interpolated rotation
        transform.eulerAngles = new Vector3(_currentRotation.x, _currentRotation.y, 0f);
    }
}
