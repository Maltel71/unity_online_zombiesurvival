using UnityEngine;
using Unity.Netcode;

public class Train : NetworkBehaviour
{
    [Header("Waypoints")]
    [SerializeField] private Transform[] _waypoints;
    [SerializeField] private int _stationWaypointIndex = 3;

    [Header("Settings")]
    [SerializeField] private float _moveSpeed = 5f;
    [SerializeField] private float _stationStopDuration = 10f;
    [SerializeField] private int _daysBetweenTrips = 2;
    [SerializeField] private float _turnSpeed = 30f;

    [Header("References")]
    [SerializeField] private Transform _trainGraphics;

    private NetworkVariable<float> _splineT = new NetworkVariable<float>(0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private NetworkVariable<bool> _isActive = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private float _currentSpeed;
    private float _stationTimer;
    private bool _waitingAtStation;
    private int _lastTripDay = -1;
    private float _currentAngle;
    private DayAndNightManager _dayNight;
    private float _splineLength;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            _dayNight = FindFirstObjectByType<DayAndNightManager>();
            PlaceAtStart();
        }
    }

    private void Update()
    {
        if (!IsServer) return;

        CheckForNewTrip();

        if (!_isActive.Value) return;

        if (_waitingAtStation)
        {
            _stationTimer -= Time.deltaTime;
            if (_stationTimer <= 0f)
                _waitingAtStation = false;
            return;
        }

        AdvanceAlongSpline();
    }

    private void LateUpdate()
    {
        if (!_isActive.Value) return;
        if (_waypoints == null || _waypoints.Length < 2) return;

        // All clients update visual position from synced _splineT
        Vector3 pos = GetSplinePosition(_splineT.Value);
        transform.position = pos;

        // Smooth rotation towards movement direction
        if (_trainGraphics != null)
        {
            float lookAheadT = Mathf.Min(_splineT.Value + 0.01f, 1f);
            Vector3 ahead = GetSplinePosition(lookAheadT);
            Vector2 dir = ahead - pos;

            if (dir.sqrMagnitude > 0.0001f)
            {
                float targetAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                _currentAngle = Mathf.MoveTowardsAngle(_currentAngle, targetAngle, _turnSpeed * Time.deltaTime);
                _trainGraphics.rotation = Quaternion.Euler(0f, 0f, _currentAngle);
            }
        }
    }

    private void AdvanceAlongSpline()
    {
        if (_splineLength <= 0f) return;

        float stationT = (float)_stationWaypointIndex / (_waypoints.Length - 1);
        bool approachingStation = _splineT.Value < stationT;
        bool approachingEnd = _splineT.Value >= stationT;

        float targetT = approachingStation ? stationT : 1f;
        float distanceRemaining = (targetT - _splineT.Value) * _splineLength;

        // Decelerate based on distance remaining to next stop
        float decelerationDistance = _moveSpeed * 2f;
        float speedLimit = distanceRemaining < decelerationDistance
            ? Mathf.Lerp(0.1f, _moveSpeed, distanceRemaining / decelerationDistance)
            : _moveSpeed;

        _currentSpeed = Mathf.MoveTowards(_currentSpeed, speedLimit, 2f * Time.deltaTime);

        float tStep = (_currentSpeed * Time.deltaTime) / _splineLength;
        float newT = _splineT.Value + tStep;

        if (approachingStation && newT >= stationT)
        {
            _splineT.Value = stationT;
            _currentSpeed = 0f;
            _waitingAtStation = true;
            _stationTimer = _stationStopDuration;
            Debug.Log("[TRAIN] Stopped at station");
            return;
        }

        if (newT >= 1f)
        {
            _splineT.Value = 1f;
            _isActive.Value = false;
            Debug.Log("[TRAIN] Trip complete");
            return;
        }

        _splineT.Value = newT;
    }

    private void CheckForNewTrip()
    {
        if (_isActive.Value || _dayNight == null) return;

        int day = _dayNight.CurrentDay;
        if (day == 1 && _lastTripDay == -1)
        {
            StartTrip();
            return;
        }

        if (_daysBetweenTrips > 0 && day != _lastTripDay && (day - 1) % _daysBetweenTrips == 0)
            StartTrip();
    }

    private void StartTrip()
    {
        if (_waypoints == null || _waypoints.Length < 2) return;

        _lastTripDay = _dayNight.CurrentDay;
        _splineT.Value = 0f;
        _currentSpeed = 0f;
        _waitingAtStation = false;
        _splineLength = CalculateSplineLength();
        _isActive.Value = true;

        PlaceAtStart();
        Debug.Log("[TRAIN] Trip started");
    }

    private void PlaceAtStart()
    {
        if (_waypoints == null || _waypoints.Length == 0) return;
        transform.position = _waypoints[0].position;
    }

    // Catmull-Rom spline: t goes 0..1 across all waypoints
    private Vector3 GetSplinePosition(float t)
    {
        int n = _waypoints.Length;
        float scaledT = t * (n - 1);
        int i = Mathf.Clamp(Mathf.FloorToInt(scaledT), 0, n - 2);
        float localT = scaledT - i;

        Vector3 p0 = _waypoints[Mathf.Max(i - 1, 0)].position;
        Vector3 p1 = _waypoints[i].position;
        Vector3 p2 = _waypoints[Mathf.Min(i + 1, n - 1)].position;
        Vector3 p3 = _waypoints[Mathf.Min(i + 2, n - 1)].position;

        return CatmullRom(p0, p1, p2, p3, localT);
    }

    private Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t
        );
    }

    private float CalculateSplineLength(int samples = 100)
    {
        float length = 0f;
        Vector3 prev = GetSplinePosition(0f);
        for (int i = 1; i <= samples; i++)
        {
            Vector3 curr = GetSplinePosition((float)i / samples);
            length += Vector3.Distance(prev, curr);
            prev = curr;
        }
        return length;
    }

    private void OnDrawGizmos()
    {
        if (_waypoints == null || _waypoints.Length < 2) return;

        Gizmos.color = Color.cyan;
        Vector3 prev = _waypoints[0].position;
        for (int i = 1; i <= 50; i++)
        {
            Vector3 curr = GetSplinePosition((float)i / 50);
            Gizmos.DrawLine(prev, curr);
            prev = curr;
        }
    }
}