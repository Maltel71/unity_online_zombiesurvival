using UnityEngine;

public enum GroundType
{
    Grass,
    Concrete,
    Wood,
    Metal,
    Dirt
}

public class SFX_GroundType : MonoBehaviour
{
    [SerializeField] private GroundType _groundType = GroundType.Concrete;

    public GroundType GetGroundType() => _groundType;
}