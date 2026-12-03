using System.Collections.Generic;
using UnityEngine;

// Emergency-service buildings placed from the integrated city's Events menu.
public class CityPreparednessFacility : MonoBehaviour
{
    private static readonly List<CityPreparednessFacility> facilities = new List<CityPreparednessFacility>();
    public const float CoverageRadius = 45f;
    private bool shelter;
    public bool IsShelter => shelter;
    private CityStructure structure;
    private bool wasReady;
    public void Configure(bool isShelter) { shelter = isShelter; }
    private void Awake() { structure = GetComponent<CityStructure>(); facilities.Add(this); }
    private void OnDestroy() { facilities.Remove(this); RefreshCities(); }
    public bool Ready => structure != null && !structure.IsDestroyed && !structure.IsUnderConstruction && !structure.IsRepairing;
    private void Update()
    {
        bool ready = Ready;
        if (ready == wasReady) return;
        wasReady = ready;
        RefreshCities();
    }
    private static void RefreshCities()
    {
        foreach (CityData city in Cities.cities.Values) city.RecalculateBuildings();
    }
    public static CityPreparednessFacility Find(Vector3 position, bool shelter)
    {
        CityPreparednessFacility nearest = null;
        float distance = CoverageRadius * CoverageRadius;
        foreach (var facility in facilities)
        {
            if (facility == null || !facility.Ready || facility.shelter != shelter) continue;
            Vector3 offset = facility.transform.position - position; offset.y = 0f;
            if (offset.sqrMagnitude > distance) continue;
            distance = offset.sqrMagnitude; nearest = facility;
        }
        return nearest;
    }
    public static bool HasBackup(Component building) => building != null && Find(building.transform.position, false) != null;
    public static bool HasShelter(Vector3 position) => Find(position, true) != null;
}
