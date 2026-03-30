using UnityEngine;
using UnityEngine.AI;

public class WanderAction : BaseAction
{
    private NavMeshAgent _agent;
    private Ghost _ghost;
    private bool _firstRun = true;
    [SerializeField] Transform _initialTarget;

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _ghost = GetComponent<Ghost>();
    }

    public override void Execute()
    {
        Vector3 point;
        if (GetRandomPoint(transform.position, _ghost.GetRange(), out point))
        {
            _ghost.MoveTo(point, () => CompleteAction());
        }
    }

    private bool GetRandomPoint(Vector3 center, float range, out Vector3 result)
    {
        Vector3 randomPoint = center + Random.insideUnitSphere * range;
        NavMeshHit hit;
        if (NavMesh.SamplePosition(randomPoint, out hit, 20.0f, NavMesh.AllAreas))
        { 
            result = hit.position;
            return true;
        }

        result = Vector3.zero;
        return false;
    }
}
