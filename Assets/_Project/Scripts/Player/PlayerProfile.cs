using UnityEngine;

[CreateAssetMenu(fileName = "PlayerProfile", menuName = "Scriptable Objects/PlayerProfile")]
public class PlayerProfile : ScriptableObject
{
    [Header("Movement")]
    public float PlayerSpeed = 5.0f;
    public float RunSpeed = 8.0f;
    public float CrouchSpeed = 2.0f;
    public float GravityValue = -9.81f;
    public float RotationSmoothingSpeed = 10f;
    
    [Header("Sanity")]
    public float MaxSanity = 100f;
}
