using UnityEngine;

public class ParticleAutoDestroy : MonoBehaviour
{
    [SerializeField] private float _destroyDelay = 1f;

    private void Start()
    {
        Destroy(gameObject, _destroyDelay);
    }
}