using System.Collections.Generic;
using UnityEngine;

public class House : MonoBehaviour, IBuilding, ISellable, IBuildingUiData
{
    [SerializeField] public HousesSO houseSO;
    CityData city = Cities.cities["PLAYER"];
    bool registered;
    void Start()
    {
        registered = true;
        city.RegisterBuilding(this);
        var condition = GetComponent<CityStructure>();
        if (condition == null || !condition.HasTimedConstruction) city.AddResearchPoints(houseSO.GetResearchOutput());
    }
    void OnDestroy() { if (registered) { registered = false; city.UnregisterBuilding(this); city.RemoveBuilding(gameObject); } }
    public void SetCityData(CityData data) { city = data ?? Cities.cities["PLAYER"]; }
    public bool CanPlace() => city.GetMoney >= GetPrice();
    public void Sell() => DeleteButton();
    public void DeleteButton() { if (!registered) return; registered = false; city.UnregisterBuilding(this); city.RemoveBuilding(gameObject); city.AddMoney(GetPrice() * .8f); Destroy(gameObject); }
    public void Activate() => city.SetBuildingAvailable(this, true);
    public void Deactivate(int electricityLost, int workersLost) => city.SetBuildingAvailable(this, false);
    public void ReceiveElectricity(int value) => city.RecalculateBuildings();
    public void ReceiveWorkers(int value) => city.RecalculateBuildings();
    int power, water; bool active;
    private float residents;
    public int Capacity => Mathf.Max(0, houseSO.GetPopulation() * (GetComponent<CityStructure>()?.Level ?? 1));
    public int Residents => Mathf.Clamp(Mathf.FloorToInt(residents + 0.0001f), 0, Capacity);
    public float SavedResidents => residents;
    public void RestoreResidents(float value) { residents = Mathf.Clamp(value, 0f, Capacity); }
    public void AdvanceResidents(float seconds, float demandFactor, bool intact)
    {
        float condition = 1f;
        var structure = GetComponent<CityStructure>();
        if (structure != null) condition = structure.Condition;
        float target;
        if (CityLifeDemo.Instance != null && ReferenceEquals(city, PlayerInfo.Instance))
        {
            // Residents can settle before utilities exist; poor services still reduce demand.
            float services = (HasEnoughElectricity() ? 1f : .8f) * (HasEnoughWater() ? 1f : .8f);
            float minimumResidents = Mathf.Min(Capacity, 2) * condition;
            target = intact && Capacity > 0 ? Mathf.Max(minimumResidents, Capacity * demandFactor * condition * services) : 0f;
        }
        else target = intact && active ? Capacity * demandFactor * condition : 0f;
        residents = Mathf.MoveTowards(residents, target, Mathf.Max(1f, Capacity / 10f) * seconds);
    }
    public int PowerDemand => houseSO.GetElectricityNeeded();
    public int WaterDemand => houseSO.GetWaterNeeded();
    public void ApplySupply(int p, int w, bool intact, bool available) { power = p; water = w; active = intact && available && HasEnoughElectricity() && HasEnoughWater(); }
    public void ProvideWorkers() => city.RecalculateBuildings();
    public void ReceiveWater(int amount) => city.RecalculateBuildings();
    public void SetActive() => city.SetBuildingAvailable(this, true);
    public void Deactivate() => city.SetBuildingAvailable(this, false);
    public int GetPopulation() => houseSO.GetPopulation();
    public int GetPrice() => houseSO.GetPrice();
    public IBuildingSO GetBuildingSO() => houseSO;
    public string GetRessource() => houseSO.GetRessource();
    public string GetBuildingType() => "House";
    public bool IsActive() => active;
    public int GetElectricityNeeded() => Mathf.Max(0, PowerDemand - power);
    public int GetElectricityReceived() => power;
    public bool HasEnoughElectricity() => power >= PowerDemand;
    public int GetWaterNeeded() => Mathf.Max(0, WaterDemand - water);
    public bool HasEnoughWater() => water >= WaterDemand;
    public int GetWorkersNeeded() => 0;
    public bool HasEnoughWorkers() => active;
    public List<UiDataModel> GetUiDataList() => new() { new UiDataModel(UiDataType.NAME, GetBuildingSO().GetBuildingName()), new UiDataModel(UiDataType.PRICE, GetPrice().ToString()) };

}
