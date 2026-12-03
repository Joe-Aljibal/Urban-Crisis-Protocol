using System.Collections.Generic;
using UnityEngine;

// All supplies are recomputed together, in placement order, whenever the city changes.
public partial class CityData
{
    public const float DemoBusinessBaseFraction = .1f;
    public struct NeighborhoodNeeds
    {
        public int Residents, Capacity, Jobs, SuppliedWater, SuppliedPower, Houses;
        public bool Danger, EmergencyCoverage;
        public float Score => Houses == 0 ? 0f : Mathf.Clamp01((1f + (float)SuppliedWater / Houses +
            (float)SuppliedPower / Houses + (Residents == 0 ? 1f : Mathf.Clamp01((float)Jobs / Residents)) +
            (Danger ? 0f : EmergencyCoverage ? 1f : .6f)) / 5f);
    }
    private readonly List<IBuilding> buildings = new();
    private readonly HashSet<IBuilding> suspendedBuildings = new();
    private bool powerOutage;
    private bool HasEmergencyPower(IBuilding building) => powerOutage && CityPreparednessFacility.HasBackup(building as Component);
    private bool DemoEconomy => CityLifeDemo.Instance != null && ReferenceEquals(this, PlayerInfo.Instance);
    private float simulationRemainder;
    public float IncomePerSecond { get; private set; }
    public float ExpensesPerSecond { get; private set; }
    public float NetPerSecond => IncomePerSecond - ExpensesPerSecond;

    public float GetBuildingIncome(IBuilding building)
    {
        if ((powerOutage && !HasEmergencyPower(building)) || !Available(building)) return 0f;
        var component = building as Behaviour;
        if (component == null || !component.isActiveAndEnabled) return 0f;
        var structure = component.GetComponent<CityStructure>();
        float condition = structure != null ? structure.Condition : 1f;
        float upgrade = structure != null && structure.Level > 1 ? 1.5f : 1f;
        if (building is Business business)
        {
            float powerFactor = business.PowerDemand <= 0 ? 1f : Mathf.Clamp01((float)business.GetElectricityReceived() / business.PowerDemand);
            if (!DemoEconomy && !business.HasEnoughElectricity()) return 0f;
            float workerFactor = business.WorkerDemand > 0 ? Mathf.Clamp01((float)business.GetWorkerPopulation() / business.WorkerDemand) : 1f;
            float productivity = powerFactor * workerFactor;
            if (DemoEconomy) productivity = DemoBusinessBaseFraction + (1f - DemoBusinessBaseFraction) * productivity;
            return business.GetProfit() * productivity * condition * upgrade;
        }
        if (building is GambleBuilding gamble && gamble.HasEnoughElectricity())
            return gamble.GetProfit() * (gamble.WorkerDemand > 0 ? (float)gamble.GetWorkerPopulation() / gamble.WorkerDemand : 1f) * condition;
        return 0f;
    }
    public float GetBuildingUpkeep(IBuilding building)
    {
        if (!Available(building)) return 0f;
        if (building is MilitaryBase military) return military.IsActive() ? military.Upkeep : 0f;
        if (building is Business || building is GambleBuilding || building is Electricity || building is Water || building is HutStation)
            return Mathf.Max(0, building.GetPrice()) * .0005f;
        return 0f;
    }
    public int HousingCapacity { get; private set; }
    public float Satisfaction { get; private set; } = 1f;
    public bool ContainsBuilding(IBuilding building) => buildings.Contains(building);
    public bool IsSafe => !(CityFireEvent.Instance != null && CityFireEvent.Instance.HasAlert) &&
        !(CityDisasterEvent.Instance != null && CityDisasterEvent.Instance.HasIncident) &&
        !(CityLegacyEvents.Instance != null && CityLegacyEvents.Instance.RaidRunning);

    public NeighborhoodNeeds GetNeighborhoodNeeds(House home, float radius = 60f)
    {
        var result = new NeighborhoodNeeds();
        if (home == null) return result;
        Vector3 origin = home.transform.position;
        result.Danger = CityHazards.TryGetDanger(origin, out _);
        result.EmergencyCoverage = CityLifeDemo.Instance != null && CityLifeDemo.Instance.HasCoverage(origin);
        foreach (var item in buildings)
        {
            var component = item as Component;
            if (component == null || !Available(item) || (component.transform.position - origin).sqrMagnitude > radius * radius) continue;
            if (item is House house)
            {
                result.Houses++; result.Residents += house.Residents; result.Capacity += house.Capacity;
                if (house.HasEnoughWater()) result.SuppliedWater++;
                if ((!powerOutage || HasEmergencyPower(item)) && house.HasEnoughElectricity()) result.SuppliedPower++;
            }
            else if ((!powerOutage || HasEmergencyPower(item)) && item is Business business && (business.HasEnoughElectricity() || (DemoEconomy && business.GetElectricityReceived() > 0))) result.Jobs += business.WorkerDemand;
            else if ((!powerOutage || HasEmergencyPower(item)) && item is GambleBuilding gamble && gamble.HasEnoughElectricity()) result.Jobs += gamble.WorkerDemand;
            else if ((!powerOutage || HasEmergencyPower(item)) && item is MilitaryBase military && military.HasEnoughElectricity()) result.Jobs += military.WorkerDemand;
            else if ((!powerOutage || HasEmergencyPower(item)) && item is HutStation station && station.HasEnoughElectricity()) result.Jobs += station.WorkerDemand;
        }
        return result;
    }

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
        if (CityLifeDemo.Instance != null && ReferenceEquals(this, PlayerInfo.Instance))
        {
            int houses = 0, supplied = 0;
            foreach (var building in buildings)
                if (building is House house && Available(house))
                {
                    houses++;
                    if (house.HasEnoughWater()) supplied++;
                    if (house.HasEnoughElectricity()) supplied++;
                }
            float services = houses > 0 ? (float)supplied / (houses * 2) : 0f;
            float employment = population > 0 ? Mathf.Clamp01((float)workingPopulation / population) : 0f;
            float safety = IsSafe ? 1f : 0f;
            float target = .5f * services + .25f * employment + .25f * safety;
            Satisfaction = Mathf.MoveTowards(Satisfaction, target, .02f);
            demand *= Mathf.Lerp(.5f, 1f, Satisfaction);
        }
        foreach (var building in buildings)
            if (building is House house)
            {
                float localDemand = CityLifeDemo.Instance != null && ReferenceEquals(this, PlayerInfo.Instance)
                    ? demand * Mathf.Lerp(.8f, 1f, GetNeighborhoodNeeds(house).Score) : demand;
                house.AdvanceResidents(1f, localDemand, Available(house));
            }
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
        Satisfaction = 1f;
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
                bool backup = Available(b) && HasEmergencyPower(b);
                int supplied = backup ? w.PowerDemand : Available(b) && !powerOutage ? Allocate(ref power, w.PowerDemand) : 0;
                if (backup) electricityTotal += supplied;
                w.ApplySupply(supplied, Available(b) && (!powerOutage || backup));
                if (w.IsActive()) waterTotal += w.GetWaterOutput();
            }
        var powers = new Dictionary<IBuilding, int>();
        foreach (var b in buildings)
        {
            if (b is Water || b is Electricity) continue;
            int demand = b is House h ? h.PowerDemand : b is Business business ? business.PowerDemand : b is GambleBuilding g ? g.PowerDemand : b is MilitaryBase m ? m.PowerDemand : b is HutStation hut ? hut.PowerDemand : 0;
            bool backup = Available(b) && HasEmergencyPower(b);
            powers[b] = backup ? demand : Available(b) && !powerOutage ? Allocate(ref power, demand) : 0;
            if (backup) electricityTotal += demand;
        }
        electricityUsed = electricityTotal - power;
        int water = waterTotal;
        int workers = 0;
        foreach (var b in buildings)
            if (b is House h)
            {
                bool available = Available(b) && (!powerOutage || HasEmergencyPower(b));
                int supplied = available ? Allocate(ref water, h.WaterDemand) : 0;
                h.ApplySupply(powers[b], supplied, Available(b), available);
                if (Available(h))
                {
                    HousingCapacity += h.Capacity;
                    population += h.Residents;
                    if (h.IsActive() || DemoEconomy) workers += h.Residents;
                }
            }
        waterUsed = waterTotal - water;
        employablePopulation = workers;
        foreach (var b in buildings)
        {
            bool available = Available(b) && (!powerOutage || HasEmergencyPower(b));
            if (b is Business business)
            {
                bool supplied = powers[b] >= business.PowerDemand || (DemoEconomy && powers[b] > 0);
                int assigned = available && supplied ? Allocate(ref workers, business.WorkerDemand) : 0;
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
            ExpensesPerSecond += GetBuildingUpkeep(b);
        }
        IncomePerSecond = (float)System.Math.Round(IncomePerSecond, 2, System.MidpointRounding.AwayFromZero);
        ExpensesPerSecond = (float)System.Math.Round(ExpensesPerSecond, 2, System.MidpointRounding.AwayFromZero);
    }
}
