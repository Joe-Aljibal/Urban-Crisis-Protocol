using UnityEngine;

// Added when a player or AI places a building; references are resolved through the scene's card catalog.
public class CitySaveIdentity : MonoBehaviour
{
    public BuildingCard Card { get; private set; }
    public string Kind { get; private set; }
    public CityData Owner { get; private set; }
    public Vector3[] Occupied { get; private set; }
    public void Configure(BuildingCard card, string kind, CityData owner, Vector3[] occupied)
    { Card = card; Kind = kind; Owner = owner; Occupied = occupied ?? new Vector3[0]; }
}
