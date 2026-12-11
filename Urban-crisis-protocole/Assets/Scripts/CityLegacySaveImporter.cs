using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

// Converts CEGEP saves to the current data model without modifying either save file.
public static class CityLegacySaveImporter
{
    [Serializable] private sealed class LegacyBuilding
    {
        public string card;
        public Vector3 position;
        public float rotationY;
        public Vector3[] cells;
        public int level, residents;
        public float condition, construction;
    }
    [Serializable] private sealed class LegacyData
    {
        public int version;
        public float money, research;
        public int[] resourceTypes, resourceAmounts;
        public int[] houses, businesses, electricity, water, military;
        public LegacyBuilding[] buildings;
        public Vector3[] stations;
        public float[] stationConditions;
        public bool[] missions;
        public int deliveredWood;
    }
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
    private static bool Number(JToken token) => token != null && (token.Type == JTokenType.Integer || token.Type == JTokenType.Float);
    private static bool Vector(JToken token) => token is JObject obj && Number(obj["x"]) && Number(obj["y"]) && Number(obj["z"]);
    private static void ValidateJson(string json)
    {
        var document = JObject.Parse(json);
        if (document["version"]?.Type != JTokenType.Integer || !Number(document["money"]) || !Number(document["research"]) ||
            !(document["buildings"] is JArray buildings)) throw new InvalidDataException("invalid or incomplete legacy save");
        foreach (var token in buildings)
        {
            if (!(token is JObject b) || b["card"]?.Type != JTokenType.String || !Vector(b["position"]) || !Number(b["rotationY"]) ||
                !(b["cells"] is JArray cells) || cells.Count == 0 || b["level"]?.Type != JTokenType.Integer ||
                b["residents"]?.Type != JTokenType.Integer || !Number(b["condition"]) || !Number(b["construction"]))
                throw new InvalidDataException("invalid or incomplete legacy building");
            foreach (var cell in cells) if (!Vector(cell)) throw new InvalidDataException("invalid legacy building cell");
        }
    }
    private static List<BuildingTypes> Unlocks(int[] values, List<BuildingTypes> fallback)
    {
        if (values == null) return new List<BuildingTypes>(fallback);
        var result = new List<BuildingTypes>();
        foreach (int value in values)
        {
            if (!Enum.IsDefined(typeof(BuildingTypes), value)) throw new InvalidDataException("invalid legacy unlock");
            var type = (BuildingTypes)value;
            if (!result.Contains(type)) result.Add(type);
        }
        return result;
    }
    private static BuildingCard FindCard(CityConstruction construction, string name)
    {
        BuildingCard found = null;
        foreach (var card in construction.Cards)
        {
            if (card == null || card.name != name) continue;
            if (found != null && found != card) throw new InvalidDataException("ambiguous legacy building: " + name);
            found = card;
        }
        if (found == null || found.completPrefab == null || found.completPrefab.GetComponent<IBuilding>() == null)
            throw new InvalidDataException("unknown legacy building: " + name);
        return found;
    }
    public static CitySaveData Convert(string json, CityConstruction construction, CitySaveData current)
    {
        ValidateJson(json);
        var old = JsonUtility.FromJson<LegacyData>(json);
        if (old == null || old.version != 1 || old.buildings == null || old.buildings.Length > 10000 ||
            !Finite(old.money) || !Finite(old.research) || old.deliveredWood < 0 || construction == null || current?.ai == null)
            throw new InvalidDataException("invalid or incomplete legacy save");
        if ((old.resourceTypes == null) != (old.resourceAmounts == null) ||
            (old.resourceTypes != null && old.resourceTypes.Length != old.resourceAmounts.Length))
            throw new InvalidDataException("invalid legacy resources");
        if (old.stations != null && old.stationConditions != null && old.stations.Length != old.stationConditions.Length)
            throw new InvalidDataException("invalid legacy stations");
        var player = new CityData().CaptureEconomy();
        player.money = old.money; player.research = old.research;
        player.houses = Unlocks(old.houses, player.houses); player.businesses = Unlocks(old.businesses, player.businesses);
        player.electricity = Unlocks(old.electricity, player.electricity); player.water = Unlocks(old.water, player.water);
        player.military = Unlocks(old.military, player.military);
        var resourceTypes = (ResourceType[])Enum.GetValues(typeof(ResourceType));
        var seenTypes = new HashSet<int>();
        if (old.resourceTypes != null)
            for (int i = 0; i < old.resourceTypes.Length; i++)
            {
                int index = Array.IndexOf(resourceTypes, (ResourceType)old.resourceTypes[i]);
                if (index < 0 || !seenTypes.Add(index) || old.resourceAmounts[i] < 0) throw new InvalidDataException("invalid legacy resource entry");
                player.resources[index] = old.resourceAmounts[i];
            }
        var result = new CitySaveData { player = player, ai = current.ai, hour = current.hour, deliveredWood = old.deliveredWood };
        // The old format has no AI city, world depletion or delivery state. Keep the current ones.
        foreach (var b in current.buildings) if (b != null && b.owner == "AI") result.buildings.Add(b);
        result.depleted.AddRange(current.depleted);
        foreach (var delivery in current.pendingDeliveries) if (delivery != null && delivery.owner == "AI") result.pendingDeliveries.Add(delivery);
        var occupied = new HashSet<Vector2Int>();
        foreach (var b in result.buildings)
            if (b.occupied != null) foreach (Vector3 cell in b.occupied) occupied.Add(CellKey(cell));
        foreach (var b in old.buildings)
        {
            if (b == null || string.IsNullOrEmpty(b.card) || !Finite(b.position) || !Finite(b.rotationY) || !Finite(b.condition) ||
                b.condition < 0f || b.condition > 1f || !Finite(b.construction) || b.construction < 0f ||
                b.level < 1 || b.residents < 0 || (b.condition <= 0f && b.construction > 0f) || b.cells == null || b.cells.Length == 0)
                throw new InvalidDataException("invalid legacy building");
            var card = FindCard(construction, b.card);
            foreach (var cell in b.cells)
                if (!Finite(cell) || !occupied.Add(CellKey(cell))) throw new InvalidDataException("legacy building cells overlap or are invalid");
            var templateStructure = card.completPrefab.GetComponent<CityStructure>();
            float maxHealth = templateStructure != null ? templateStructure.MaximumHealth : 100f;
            result.buildings.Add(new CityBuildingSave { kind = "building", owner = "PLAYER", card = b.card, position = b.position,
                rotation = Quaternion.Euler(0f, b.rotationY, 0f), scale = card.completPrefab.transform.localScale, occupied = (Vector3[])b.cells.Clone(),
                level = b.level, health = b.condition * maxHealth, destroyed = b.condition <= 0f, residents = b.residents,
                operation = b.construction > 0f ? 1 : 0, operationDuration = b.construction, operationElapsed = 0f });
        }
        if (old.stations != null)
            for (int i = 0; i < old.stations.Length; i++)
            {
                float condition = old.stationConditions != null ? old.stationConditions[i] : 1f;
                if (!Finite(old.stations[i]) || !Finite(condition) || condition < 0f || condition > 1f) throw new InvalidDataException("invalid legacy station");
                result.buildings.Add(new CityBuildingSave { kind = "station", owner = "PLAYER", card = "", position = old.stations[i],
                    rotation = Quaternion.identity, scale = new Vector3(4f, 3f, 4f), occupied = Array.Empty<Vector3>(), level = 1,
                    health = condition * 100f, destroyed = condition <= 0f });
            }
        // Preserve the original flags. Only map milestones that have clear counterparts.
        result.scenario.legacyMissions = old.missions != null ? (bool[])old.missions.Clone() : null;
        if (old.missions != null && old.missions.Length >= 5)
        {
            if (old.missions[0]) result.scenario.step = 2;
            if (old.missions[0] && old.missions[2]) result.scenario.step = 3;
            if (old.missions[0] && old.missions[2] && old.missions[3]) result.scenario.step = 5;
            result.scenario.containedFire = old.missions[4] || old.missions[3];
        }
        result.fire.timer = 30f;
        result.disaster.timer = 110f;
        return result;
    }
    private static Vector2Int CellKey(Vector3 cell) => new Vector2Int(Mathf.RoundToInt(cell.x * 100f), Mathf.RoundToInt(cell.z * 100f));
}
