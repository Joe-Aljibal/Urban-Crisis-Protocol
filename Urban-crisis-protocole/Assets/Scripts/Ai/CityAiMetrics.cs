using UnityEngine;

// Measurable state of the AI city. The same numbers drive the learning reward and the evaluation reports,
// so the agent is judged on what its city achieves (residents, services, jobs, finances), not on how much it built.
public struct CityAiMetrics
{
    public float Money, Income, Expenses;
    public int Population, Capacity, Working;
    public int Power, PowerUsed, Water, WaterUsed;
    public int Houses, ServicedHouses, Businesses, StaffedBusinesses, SolarPanels, WaterSilos, UnderConstruction, Buildings, Damaged, Destroyed, Disabled;

    public float Net => Income - Expenses;
    public float ServiceRatio => Houses > 0 ? (float)ServicedHouses / Houses : 0f;
    public float EmploymentRatio => Population > 0 ? Mathf.Clamp01((float)Working / Population) : 0f;
    public float StaffedRatio => Businesses > 0 ? (float)StaffedBusinesses / Businesses : 0f;

    // Reward weights. One staffed and powered gas station (+75/s) is worth as much as 25 housed residents.
    public const float ResidentsPerPoint = 25f;
    public const float NetIncomePerPoint = 75f;
    public const float MaxEconomyPoints = 4f;

    // Potential of the city: the agent is rewarded for every increase between two decisions.
    public float Score
    {
        get
        {
            float housing = Population / ResidentsPerPoint;
            float services = .5f * ServiceRatio;
            float jobs = .5f * EmploymentRatio;
            float economy = Mathf.Clamp(Net / NetIncomePerPoint, -2f, MaxEconomyPoints);
            float debt = Money < 0f ? Mathf.Clamp(-Money / 1000f, 0f, 2f) : 0f;
            return housing + services + jobs + economy - debt;
        }
    }

    public static CityAiMetrics Capture(AiController controller)
    {
        var m = new CityAiMetrics();
        if (controller == null) return m;
        CityData city = controller.City;
        city.RecalculateBuildings();
        m.Money = city.GetMoney; m.Income = city.IncomePerSecond; m.Expenses = city.ExpensesPerSecond;
        m.Population = city.GetPopulation; m.Capacity = city.HousingCapacity; m.Working = city.GetWorkingPopulation;
        m.Power = city.GetElectricity; m.PowerUsed = city.GetElectricityUsed;
        m.Water = city.GetWater; m.WaterUsed = city.GetWaterUsed;
        foreach (var identity in Object.FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
        {
            if (identity == null || identity.Owner != city || identity.Kind != "building") continue;
            m.Buildings++;
            var structure = identity.GetComponent<CityStructure>();
            if (structure != null && structure.IsUnderConstruction) m.UnderConstruction++;
            if (structure != null && structure.IsDestroyed) m.Destroyed++;
            else if (structure != null && structure.IsDamaged) m.Damaged++;
            if (identity.GetComponent<IBuilding>() is Behaviour behaviour && !behaviour.enabled) m.Disabled++;
            if (identity.TryGetComponent(out House house)) { m.Houses++; if (house.IsActive()) m.ServicedHouses++; }
            else if (identity.TryGetComponent(out Business business)) { m.Businesses++; if (business.IsActive()) m.StaffedBusinesses++; }
            else if (identity.TryGetComponent(out Electricity _)) m.SolarPanels++;
            else if (identity.TryGetComponent(out Water _)) m.WaterSilos++;
        }
        return m;
    }

    public override string ToString() =>
        $"pop {Population}/{Capacity}, workers {Working}, houses {ServicedHouses}/{Houses} served, businesses {StaffedBusinesses}/{Businesses} staffed, " +
        $"solar {SolarPanels}, water {WaterSilos}, power {PowerUsed}/{Power}, water {WaterUsed}/{Water}, money {Money:F0}, net {Net:F2}/s, score {Score:F2}" +
        (Damaged + Destroyed + Disabled > 0 ? $", damaged {Damaged}, destroyed {Destroyed}, disabled {Disabled}" : "");
}
