using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// A separate timer allows an outage and a fire to happen at the same time.
public class CityPowerOutage : MonoBehaviour
{
    [SerializeField] private DayNightCycle dayNightCycle;
    [SerializeField] private float firstOutageDelay = 75f;
    [SerializeField] private float outageDuration = 10f;
    [SerializeField] private float cooldown = 150f;
    [SerializeField] private float repairCost = 100f;
    private float timer;
    private Coroutine flicker;
    private float protectionRefresh;
    private readonly Dictionary<Behaviour, bool> interruptedBuildings = new Dictionary<Behaviour, bool>();
    public bool IsActive { get; private set; }
    public string Status { get; private set; } = "Power operating normally.";
    public float RepairCost => repairCost;
    public float Progress => IsActive ? 1f - Mathf.Clamp01(timer / Mathf.Max(.1f, outageDuration)) : 1f;
    public int AffectedCount => interruptedBuildings.Count;
    public CityOutageSave Capture() => new CityOutageSave { active = IsActive, timer = timer };
    public void Restore(CityOutageSave saved)
    {
        if (saved.active) TriggerOutage();
        timer = saved.timer;
    }

    private void Start() => timer = firstOutageDelay;

    private void Update()
    {
        if (IsActive)
        {
            protectionRefresh -= Time.deltaTime;
            if (protectionRefresh <= 0f) { protectionRefresh = 1f; RefreshProtection(); }
        }
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        if (IsActive) RestorePower();
        else TriggerOutage();
    }

    public void TriggerOutage()
    {
            if (IsActive) return;
            IsActive = true;
            CityEmergencyLog.Begin("outage", "Blackout", Vector3.zero, -1f);
            foreach (CityData city in Cities.cities.Values) city.SetPowerOutage(true);
            timer = outageDuration;
            Status = "Blackout: neighborhood streetlights have lost power.";
            if (dayNightCycle != null) flicker = StartCoroutine(FlickerLights());
            foreach (CityStructure building in CityStructure.All)
                if (building != null && !building.IsDestroyed) IncludeBuilding(building.gameObject);
    }

    // Match the original event: lights flicker three times before the outage.
    private IEnumerator FlickerLights()
    {
        for (int i = 0; i < 3; i++)
        {
            dayNightCycle.SetCityPower(false);
            yield return new WaitForSeconds(0.15f);
            dayNightCycle.SetCityPower(true);
            yield return new WaitForSeconds(0.15f);
        }
        dayNightCycle.SetCityPower(false);
        flicker = null;
    }

    public void IncludeBuilding(GameObject building, bool? restoreEnabled = null)
    {
        if (!IsActive || building == null) return;
        foreach (MonoBehaviour component in building.GetComponents<MonoBehaviour>())
        {
            if (!(component is IBuilding) || interruptedBuildings.ContainsKey(component) || CityPreparednessFacility.HasBackup(component)) continue;
            interruptedBuildings.Add(component, restoreEnabled ?? component.enabled);
            component.enabled = false;
        }
    }

    private void RefreshProtection()
    {
        var protectedBuildings = new List<Behaviour>();
        foreach (var entry in interruptedBuildings)
            if (entry.Key != null && CityPreparednessFacility.HasBackup(entry.Key))
            {
                var condition = entry.Key.GetComponent<CityStructure>();
                if (condition == null || !condition.IsDestroyed) entry.Key.enabled = entry.Value;
                protectedBuildings.Add(entry.Key);
            }
        foreach (var component in protectedBuildings) interruptedBuildings.Remove(component);
        foreach (CityStructure building in CityStructure.All)
            if (building != null && !building.IsDestroyed) IncludeBuilding(building.gameObject);
    }

    public bool DispatchRepair()
    {
        if (!IsActive || PlayerInfo.Instance.getMoney < repairCost) return false;
        PlayerInfo.Instance.addMoney(-repairCost);
        CityEmergencyLog.Spent("outage", repairCost);
        RestorePower();
        return true;
    }

    private void RestorePower(bool completed = true)
    {
        if (completed) CityEmergencyLog.End("outage", true); else CityEmergencyLog.Cancel("outage");
        if (flicker != null)
        {
            StopCoroutine(flicker);
            flicker = null;
        }
        IsActive = false;
        foreach (CityData city in Cities.cities.Values) city.SetPowerOutage(false);
        timer = cooldown;
        Status = "Power restored. Streetlights turn on at night.";
        foreach (var entry in interruptedBuildings)
        {
            if (entry.Key == null) continue;
            CityStructure condition = entry.Key.GetComponent<CityStructure>();
            if (condition == null || !condition.IsDestroyed) entry.Key.enabled = entry.Value;
        }
        interruptedBuildings.Clear();
        if (dayNightCycle != null) dayNightCycle.SetCityPower(true);
    }

    private void OnDestroy()
    {
        if (IsActive) RestorePower(false);
    }
}
