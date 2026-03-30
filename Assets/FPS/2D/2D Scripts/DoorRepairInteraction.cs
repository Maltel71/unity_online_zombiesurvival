using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Attach to the player prefab. Detects broken doors via trigger overlap and repairs on E-hold.
/// </summary>
public class DoorRepairInteraction : NetworkBehaviour
{
    private SlideDoor2D _currentDoor;
    private bool _isRepairing;

    public bool CanRepair => _currentDoor != null && _currentDoor.IsBroken;

    private void Update()
    {
        if (!IsOwner) return;
        if (_currentDoor == null) return;

        if (CanRepair)
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                _isRepairing = true;
                _currentDoor.StartRepairServerRpc();
            }
            else if (Input.GetKeyUp(KeyCode.E) && _isRepairing)
            {
                StopRepairing();
            }
        }
        else if (_isRepairing)
        {
            StopRepairing();
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!IsOwner) return;

        var door = collision.GetComponent<SlideDoor2D>();
        if (door != null)
        {
            _currentDoor = door;
            if (door.IsBroken)
                door.SetRepairIconVisible(true);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!IsOwner) return;

        var door = collision.GetComponent<SlideDoor2D>();
        if (door != null)
        {
            door.SetRepairIconVisible(false);

            if (door == _currentDoor)
            {
                StopRepairing();
                _currentDoor = null;
            }
        }
    }

    private void StopRepairing()
    {
        if (_isRepairing && _currentDoor != null)
            _currentDoor.StopRepairServerRpc();

        _isRepairing = false;
    }
}