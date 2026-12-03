using System;
using System.Collections.Generic;

public partial class CityData
{
    public CityEconomySave CaptureEconomy()
    {
        var types = (ResourceType[])Enum.GetValues(typeof(ResourceType));
        var saved = new CityEconomySave { money = money, research = researchPoints, satisfaction = Satisfaction,
            simulationRemainder = simulationRemainder, food = food, resources = new int[types.Length], exploited = new int[types.Length],
            houses = new List<BuildingTypes>(housesUnlocked), businesses = new List<BuildingTypes>(businessesUnlocked),
            electricity = new List<BuildingTypes>(electricityUnlocked), water = new List<BuildingTypes>(waterUnlocked), military = new List<BuildingTypes>(militaryUnlocked) };
        for (int i = 0; i < types.Length; i++) { saved.resources[i] = resources[types[i]]; saved.exploited[i] = exploitedResources[types[i]]; }
        return saved;
    }
    public void RestoreEconomy(CityEconomySave saved)
    {
        money = saved.money; researchPoints = saved.research; Satisfaction = saved.satisfaction;
        simulationRemainder = saved.simulationRemainder; food = saved.food;
        var types = (ResourceType[])Enum.GetValues(typeof(ResourceType));
        for (int i = 0; i < types.Length; i++) { resources[types[i]] = saved.resources[i]; exploitedResources[types[i]] = saved.exploited[i]; }
        housesUnlocked.Clear(); housesUnlocked.AddRange(saved.houses);
        businessesUnlocked.Clear(); businessesUnlocked.AddRange(saved.businesses);
        electricityUnlocked.Clear(); electricityUnlocked.AddRange(saved.electricity);
        waterUnlocked.Clear(); waterUnlocked.AddRange(saved.water);
        militaryUnlocked.Clear(); militaryUnlocked.AddRange(saved.military);
        RecalculateBuildings();
    }
}
