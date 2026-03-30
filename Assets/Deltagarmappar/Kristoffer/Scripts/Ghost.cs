using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(NetworkObject))]
public class Ghost : NetworkBehaviour
{
    [SerializeField] private GhostProfile _profile;
    [SerializeField] private Vector3 _destination;
    [SerializeField] private bool _debugMode = false;
    
    private GameObject _player;
    private NavMeshAgent _agent;
    private CharacterController _controller;
    private System.Action _onReachedCallback;
    
    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        // Check if destination is reached
        if (_onReachedCallback != null && _agent.remainingDistance <= _agent.stoppingDistance)
        {
            _onReachedCallback();
            _onReachedCallback = null;
        }
    }

    public void MoveTo(Vector3 target, System.Action onReached = null)
    {
        _agent.destination = target;
        _onReachedCallback = onReached;
    }

    public float GetRange()
    {
        return _profile.Range;
    }
}