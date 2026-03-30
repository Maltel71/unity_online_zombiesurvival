using Unity.Netcode;
using UnityEngine;
using System.Collections;

public class OpenableObject : NetworkBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private float _animationDuration = 0.5f;
    [SerializeField] private AnimationCurve _animationCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    
    [Header("Movement Configuration")]
    [SerializeField] private Transform _movingPart;
    [SerializeField] private Vector3 _openOffset;
    [SerializeField] private bool _useLocalPosition = true;
    
    private Vector3 _closedPosition;
    private Vector3 _openPosition;
    private NetworkVariable<bool> _isOpen = new NetworkVariable<bool>(false);
    
    private void Start()
    {
        _isOpen.OnValueChanged += OnOpenStateChanged;
        
        if (_movingPart == null)
            _movingPart = transform;
            
        // Store positions
        _closedPosition = _useLocalPosition ? _movingPart.localPosition : _movingPart.position;
        _openPosition = _closedPosition + _openOffset;
    }
    
    public void Toggle()
    {
        if (IsServer)
        {
            _isOpen.Value = !_isOpen.Value;
        }
    }
    
    private void OnOpenStateChanged(bool previousValue, bool newValue)
    {
        StopAllCoroutines();
        Vector3 targetPosition = newValue ? _openPosition : _closedPosition;
        StartCoroutine(AnimateToPosition(targetPosition));
    }
    
    private IEnumerator AnimateToPosition(Vector3 targetPosition)
    {
        Vector3 startPosition = _useLocalPosition ? _movingPart.localPosition : _movingPart.position;
        float elapsedTime = 0f;
        
        while (elapsedTime < _animationDuration)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / _animationDuration;
            float curveValue = _animationCurve.Evaluate(progress);
            
            Vector3 currentPosition = Vector3.Lerp(startPosition, targetPosition, curveValue);
            
            if (_useLocalPosition)
                _movingPart.localPosition = currentPosition;
            else
                _movingPart.position = currentPosition;
                
            yield return null;
        }
        
        // Ensure exact final position
        if (_useLocalPosition)
            _movingPart.localPosition = targetPosition;
        else
            _movingPart.position = targetPosition;
    }
    
    public override void OnDestroy()
    {
        if (_isOpen != null)
        {
            _isOpen.OnValueChanged -= OnOpenStateChanged;
        }
        base.OnDestroy();
    }
}