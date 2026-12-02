using System.Collections.Generic;
using UnityEngine;

// All supplies are recomputed together, in placement order, whenever the city changes.
public partial class CityData
{
    private readonly List<IBuilding> buildings = new();
    private readonly HashSet<IBuilding> suspendedBuildings = new();
    private bool powerOutage;
    private float simulationRemainder;
    public float IncomePerSecond { get; private set; }
    public float ExpensesPerSecond { get; private set; }
    public float NetPerSecond => IncomePerSecond - ExpensesPerSecond;

    public float GetBuildingIncome(IBuilding building)
    {
        if (powerOutage || !Available(building)) return 0f;
        var component = building as Behaviour;
        if (component == null || !component.isActiveAndEnabled) return 0f;
        var structure = component.GetComponent<CityStructure>();
        float condition = structure != null ? structure.Condition : 1f;
        if (building is Business business && business.HasEnoughElectricity())
            return business.GetProfit() * (business.WorkerDemand > 0 ? (float)business.GetWorkerPopulation() / business.WorkerDemand : 1f) * condition;
        if (building is GambleBuilding gamble && gamble.HasEnoughElectricity())
            return gamble.GetProfit() * (gamble.WorkerDemand > 0 ? (float)gamble.GetWorkerPopulation() / gamble.WorkerDemand : 1f) * condition;
        return 0f;
    }
    public int HousingCapacity { get; private set; }

    // Called once by the world clock using scaled simulation time.
    public void AdvanceSimulation(float deltaTime)
    {
        if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return;
        simulationRemainder += deltaTime;
        while (simulationRemainder >= 1f)
        {
            simulationRemainder -= 1f;
            SimulateSecond();
        }
    }

    private void SimulateSecond()
    {
        RecalculateBuildings();
        int jobs = 0;
        foreach (var building in buildings)
        {
            if (!Available(building)) continue;
            if (building is Business business) jobs += business.WorkerDemand;
            else if (building is GambleBuilding gamble) jobs += gamble.WorkerDemand;
            else if (building is MilitaryBase military) jobs += military.WorkerDemand;
            else if (building is HutStation hut) jobs += hut.WorkerDemand;
        }
        // A base population can settle before jobs exist, avoiding a housing/jobs deadlock.
        float demand = HousingCapacity > 0 ? Mathf.Clamp01(0.5f + (float)jobs / HousingCapacity) : 0f;
        foreach (var building in buildings)
            if (building is House house) house.AdvanceResidents(1f, demand, Available(house));
        RecalculateBuildings();
        if (NetPerSecond != 0f) AddMoney(NetPerSecond);
    }


    public void RegisterBuilding(IBuilding building)
    {
        if (!buildings.Contains(building)) buildings.Add(building);
        RecalculateBuildings();
    }
    public void UnregisterBuilding(IBuilding building)
    {
        buildings.Remove(building);
        suspendedBuildings.Remove(building);
        RecalculateBuildings();
    }
    public void SetBuildingAvailable(IBuilding building, bool available)
    {
        if (available) suspendedBuildings.Remove(building); else suspendedBuildings.Add(building);
        RecalculateBuildings();
    }
    public void SetPowerOutage(bool value) { powerOutage = value; RecalculateBuildings(); }
    public void ResetForNewGame()
    {
        buildings.Clear(); suspendedBuildings.Clear(); buildingsPositions.Clear();
        electricityDependants.Clear(); electricityProviders.Clear(); workerProviders.Clear();
        workerDependants.Clear(); waterProviders.Clear(); waterDependants.Clear();
        population = workingPopulation = electricityTotal = electricityUsed = waterTotal = waterUsed = food = 0;
        money = 2000; researchPoints = 20; powerOutage = false;
        simulationRemainder = IncomePerSecond = ExpensesPerSecond = 0f; HousingCapacity = employablePopulation = 0;
        InitializeResources();
        housesUnlocked.Clear(); housesUnlocked.Add(BuildingTypes.SmallHouse);
        businessesUnlocked.Clear(); businessesUnlocked.Add(BuildingTypes.GasStation);
        electricityUnlocked.Clear(); electricityUnlocked.Add(BuildingTypes.SolarPanels);
        waterUnlocked.Clear(); waterUnlocked.Add(BuildingTypes.WaterSilo);
        militaryUnlocked.Clear(); militaryUnlocked.Add(BuildingTypes.Tent);
    }
    private bool Available(IBuilding building)
    {
        var component = building as Component;
        if (component == null || suspendedBuildings.Contains(building)) return false;
        var condition = component.GetComponent<CityStructure>();
        return condition == null || !condition.IsDestroyed;
    }
    private static int Allocate(ref int available, int needed)
    {
        int amount = Mathf.Min(available, Mathf.Max(0, needed));
        available -= amount;
        return amount;
    }
    public void RecalculateBuildings()
    {
        buildings.RemoveAll(b => (b as Component) == null);
        population = workingPopulation = electricityTotal = electricityUsed = waterTotal = waterUsed = 0;
        HousingCapacity = 0; IncomePerSecond = ExpensesPerSecond = 0f;
        foreach (var b in buildings)
        {
            if (!Available(b)) continue;
            if (b is Electricity e && !powerOutage) electricityTotal += e.Output;
        }
        int power = electricityTotal;
        // Water infrastructure gets power first so houses can receive water.
        foreach (var b in buildings)
            if (b is Water w)
            {
                int supplied = Available(b) && !powerOutage ? Allocate(ref power, w.PowerDemand) : 0;
                w.ApplySupply(supplied, Available(b) && !powerOutage);
                if (w.IsActive()) waterTotal += w.GetWaterOutput();
            }
        var powers = new Dictionary<IBuilding, int>();
        foreach (var b in buildings)
        {
            if (b is Water || b is Electricity) continue;
            int demand = b is House h ? h.PowerDemand : b is Business business ? business.PowerDemand : b is GambleBuilding g ? g.PowerDemand : b is MilitaryBase m ? m.PowerDemand : b is HutStation hut ? hut.PowerDemand : 0;
            powers[b] = Available(b) && !powerOutage ? Allocate(ref power, demand) : 0;
        }
        electricityUsed = electricityTotal - power;
        int water = waterTotal;
        int workers = 0;
        foreach (var b in buildings)
            if (b is House h)
            {
                bool available = Available(b) && !powerOutage;
                int supplied = available ? Allocate(ref water, h.WaterDemand) : 0;
                h.ApplySupply(powers[b], supplied, Available(b), available);
                if (Available(h))
                {
                    HousingCapacity += h.Capacity;
                    population += h.Residents;
                    if (h.IsActive()) workers += h.Residents;
                }
            }
        waterUsed = waterTotal - water;
        employablePopulation = workers;
        foreach (var b in buildings)
        {
            bool available = Available(b) && !powerOutage;
            if (b is Business business)
            {
                int assigned = available && powers[b] >= business.PowerDemand ? Allocate(ref workers, business.WorkerDemand) : 0;
                business.ApplySupply(powers[b], assigned, available); workingPopulation += assigned;
            }
            else if (b is GambleBuilding gamble)
            {
                int assigned = available && powers[b] >= gamble.PowerDemand ? Allocate(ref workers, gamble.WorkerDemand) : 0;
                gamble.ApplySupply(powers[b], assigned, available); workingPopulation += assigned;
            }
            else if (b is MilitaryBase military)
            {
                int assigned = available && powers[b] >= military.PowerDemand ? Allocate(ref workers, military.WorkerDemand) : 0;
                military.ApplySupply(powers[b], assigned, available); workingPopulation += assigned;
            }
            else if (b is HutStation hut)
            {
                int assigned = available && powers[b] >= hut.PowerDemand ? Allocate(ref workers, hut.WorkerDemand) : 0;
                hut.ApplySupply(powers[b], assigned, available); workingPopulation += assigned;
            }
            else if (b is Electricity e) e.ApplySupply(available);
        }
        foreach (var b in buildings)
        {
            if (!Available(b)) continue;
            IncomePerSecond += GetBuildingIncome(b);
            // Infrastructure and businesses still need upkeep during an outage.
            if (b is MilitaryBase military)
                ExpensesPerSecond += military.IsActive() ? military.Upkeep : 0f;
            else if (b is Business || b is GambleBuilding || b is Electricity || b is Water || b is HutStation)
                ExpensesPerSecond += Mathf.Max(0, b.GetPrice()) * 0.0005f;
        }
        IncomePerSecond = (float)System.Math.Round(IncomePerSecond, 2, System.MidpointRounding.AwayFromZero);
        ExpensesPerSecond = (float)System.Math.Round(ExpensesPerSecond, 2, System.MidpointRounding.AwayFromZero);
    }
}
