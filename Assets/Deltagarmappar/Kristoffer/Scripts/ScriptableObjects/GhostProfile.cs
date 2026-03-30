using UnityEngine;

[CreateAssetMenu(fileName = "GhostProfile", menuName = "Scriptable Objects/GhostProfile")]
public class GhostProfile : ScriptableObject
{
    [Header("Movement")]
    public float MoveSpeed = 5.0f;
    public float Range = 10.0f;
}
