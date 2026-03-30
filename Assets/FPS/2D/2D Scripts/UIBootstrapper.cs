using UnityEngine;

public class UIBootstrapper : MonoBehaviour
{
    [SerializeField] private GameObject _canvasNetwork;
    [SerializeField] private GameObject _canvasWaitingRoom;

    private void Awake()
    {
        if (_canvasNetwork != null) _canvasNetwork.SetActive(true);
        if (_canvasWaitingRoom != null) _canvasWaitingRoom.SetActive(true);
    }
}