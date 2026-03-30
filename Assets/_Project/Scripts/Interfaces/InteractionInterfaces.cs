using UnityEngine;

public interface IInteractable
{
    void OnLookEnter();
    void OnLookExit();
    void Interact(ulong playerId, Transform carryPosition = null);
    void SetLayers(string layerName);
}

public interface IPickupable
{
    void PickUp(ulong playerId, Transform carryPosition);
    void Drop();
}

public interface IUsable
{
    void Use(ulong playerId);
}

public interface IExaminable
{
    string GetDescription();
    void Examine(ulong playerId);
}