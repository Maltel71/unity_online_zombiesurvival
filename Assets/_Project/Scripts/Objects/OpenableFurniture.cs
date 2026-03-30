using Unity.Netcode;
using UnityEngine;

public class OpenableFurniture : NetworkBehaviour
{
    private OpenableObject _openableComponent;
    
    private void Start()
    {
        _openableComponent = GetComponent<OpenableObject>();
    }
    
    public void ToggleDrawer()
    {
        if (_openableComponent != null)
        {
            _openableComponent.Toggle();
        }
    }
}