using System.Collections.Generic;
using UnityEngine;

// Placement is shared with the player; only the owner and bounded scan differ.
public class AiController : MonoBehaviour
{
    private BuildingManager manager;
    private Grid grid;
    private Bounds territory;
    private BuildingCard[] cards;
    public CityData City => Cities.cities["AI"];
    public string Status { get; private set; } = "Waiting";
    public bool Ready => manager != null && grid != null && cards != null;
    public Bounds Territory => territory;

    public void Configure(BuildingManager buildingManager, Grid buildGrid, Bounds area, BuildingCard[] catalog)
    {
        manager = buildingManager; grid = buildGrid; territory = area; cards = catalog;
    }

    public int Count(BuildingTypes type)
    {
        int count = 0;
        foreach (var item in FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
        {
            if (item.Owner != City || item.Card == null || item.Card.completPrefab == null) continue;
            var building = item.Card.completPrefab.GetComponent<IBuilding>();
            if (building?.GetBuildingSO() != null && building.GetBuildingSO().GetBuildingType() == type) count++;
        }
        return count;
    }

    private BuildingCard FindCard(BuildingTypes type)
    {
        if (cards == null) return null;
        foreach (var card in cards)
        {
            if (card == null || card.completPrefab == null) continue;
            var building = card.completPrefab.GetComponent<IBuilding>();
            if (building?.GetBuildingSO() != null && building.GetBuildingSO().GetBuildingType() == type) return card;
        }
        return null;
    }

    // The AI city only uses what its own research has unlocked (the same lists the player uses).
    public bool IsUnlocked(BuildingTypes type) =>
        City.housesUnlocked.Contains(type) || City.businessesUnlocked.Contains(type) ||
        City.electricityUnlocked.Contains(type) || City.waterUnlocked.Contains(type) || City.militaryUnlocked.Contains(type);

    // Paid from the AI city's budget only.
    public bool CanAfford(BuildingTypes type)
    {
        var card = FindCard(type);
        var building = card != null ? card.completPrefab.GetComponent<IBuilding>() : null;
        return building != null && building.GetPrice() <= City.GetMoney;
    }

    public bool TryBuild(BuildingTypes type)
    {
        if (!Ready) return false;
        if (!IsUnlocked(type)) { Status = "Not unlocked: " + type; return false; }
        var card = FindCard(type);
        if (card != null) return TryPlaceBuilding(card);
        Status = "Building unavailable: " + type;
        return false;
    }

    // Same rule as the player's repair button: max($25, 10% of the price), 6 seconds, paid by the owner city.
    public const float RepairDuration = 6f;
    public static int RepairCost(IBuilding building) => Mathf.Max(25, Mathf.CeilToInt(building.GetPrice() * .1f));

    // Destroyed buildings first, then the most damaged one.
    private CityStructure FindRepairTarget(out IBuilding building)
    {
        CityStructure best = null; building = null;
        float worst = float.MaxValue;
        foreach (var identity in FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
        {
            if (identity == null || identity.Owner != City) continue;
            var structure = identity.GetComponent<CityStructure>();
            var candidate = identity.GetComponent<IBuilding>();
            if (structure == null || candidate == null || !structure.IsDamaged || structure.IsUnderConstruction || structure.IsRepairing) continue;
            float priority = structure.IsDestroyed ? -1f : structure.Condition;
            if (priority < worst) { worst = priority; best = structure; building = candidate; }
        }
        return best;
    }

    public bool CanRepair()
    {
        var target = FindRepairTarget(out IBuilding building);
        return target != null && RepairCost(building) <= City.GetMoney;
    }

    public bool TryRepair()
    {
        var target = FindRepairTarget(out IBuilding building);
        if (target == null) { Status = "Nothing to repair"; return false; }
        int cost = RepairCost(building);
        if (!City.TrySpend(cost)) { Status = "Insufficient funds for repair"; return false; }
        if (!target.BeginRepair(RepairDuration)) { City.AddMoney(cost); Status = "Repair refused"; return false; }
        Status = "Repairing " + target.name;
        return true;
    }

    // Training and evaluation episodes start from an empty AI city. The player's city is never touched.
    public void ResetCity()
    {
        foreach (var identity in FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
        {
            if (identity == null || identity.Owner != City) continue;
            identity.gameObject.SetActive(false);
            Destroy(identity.gameObject);
        }
        City.ResetForNewGame();
        Status = "New episode";
    }

    public bool TryPlaceBuilding(BuildingCard card)
    {
        if (!Ready || card == null || card.completPrefab == null) return false;
        var building = card.completPrefab.GetComponent<IBuilding>();
        if (building == null || building.GetPrice() > City.GetMoney) { Status = "Insufficient funds"; return false; }
        var scan = new FindPositionWithScan(grid, territory, 4f);
        var occupied = new List<Vector3>();
        foreach (CityData city in Cities.cities.Values) occupied.AddRange(city.GetAllPositionStored());
        for (int i = 0; i < scan.CellCount; i++)
        {
            Vector3? position = scan.FindPosition();
            if (!position.HasValue) break;
            for (int r = 0; r < 2; r++)
            {
                Vector3[] cells = card.GetOccupiedCells(position.Value, occupied, grid, r == 1);
                if (cells == null) continue;
                bool inside = true;
                foreach (Vector3 cell in cells)
                    if (cell.x < territory.min.x || cell.x > territory.max.x || cell.z < territory.min.z || cell.z > territory.max.z) { inside = false; break; }
                if (!inside) continue;
                if (manager.TryPlaceForCitySilently(card, position.Value, Quaternion.Euler(0, r * 90, 0), City, grid))
                { Status = "Building " + typeName(card); return true; }
            }
        }
        Status = "No valid site for " + card.name;
        return false;
    }

    private static string typeName(BuildingCard card) => card.name;
}
