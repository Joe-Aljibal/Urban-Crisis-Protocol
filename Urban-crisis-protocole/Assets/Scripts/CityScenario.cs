using System.Collections.Generic;
using System;
using UnityEngine;

// A short, state-based introduction. Completion flags are latched and each reward is paid once.
public class CityScenario : MonoBehaviour
{
    public static CityScenario Instance { get; private set; }
    [SerializeField] private int step;
    [SerializeField] private bool containedFire;
    [SerializeField] private bool challengeActive;
    [SerializeField] private string challengeName;
    private readonly List<CityStructure> fireDamage = new List<CityStructure>();
    private bool[] legacyMissions;
    public int Step => step;
    public bool Complete => step >= 5;
    public bool ChallengeActive => challengeActive;
    public string Notice { get; private set; } = "";
    public string Objective => challengeActive ? "CHALLENGE: " + challengeName + ": resolve the disaster and repair its damage. Reward: $200" : step switch
    {
        0 => "1/5 Open Housing, place a house, and wait for construction. Reward: 5 wood.",
        1 => "2/5 Build power and water facilities to supply a house. Reward: $150.",
        2 => "3/5 Open Events and build a fire station. Reward: $100.",
        3 => "4/5 Start a fire from Events, then press F to dispatch firefighters. Reward: $100.",
        4 => "5/5 In the emergency center, restore the fire area and wait for repairs. Reward: $100.",
        _ => "Introduction complete. Continue in sandbox or start a challenge."
    };
    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    public void RecordContainedFire(IReadOnlyList<CityStructure> damaged)
    {
        containedFire = true;
        fireDamage.Clear();
        if (damaged != null) foreach (var structure in damaged) if (structure != null && !fireDamage.Contains(structure)) fireDamage.Add(structure);
    }
    public CityScenarioSave Capture(Func<CityStructure, int> indexOf)
    {
        var saved = new CityScenarioSave { step = step, containedFire = containedFire, challengeActive = challengeActive, challengeName = challengeName, notice = Notice,
            legacyMissions = legacyMissions != null ? (bool[])legacyMissions.Clone() : null };
        foreach (var structure in fireDamage) { int index = indexOf(structure); if (index >= 0) saved.fireDamage.Add(index); }
        return saved;
    }
    public void Restore(CityScenarioSave saved, IList<CityStructure> structures)
    {
        step = saved.step; containedFire = saved.containedFire; challengeActive = saved.challengeActive;
        legacyMissions = saved.legacyMissions != null ? (bool[])saved.legacyMissions.Clone() : null;
        challengeName = saved.challengeName; Notice = saved.notice ?? ""; fireDamage.Clear();
        foreach (int index in saved.fireDamage) if (index >= 0 && index < structures.Count && structures[index] != null) fireDamage.Add(structures[index]);
        if (containedFire && CityLifeDemo.Instance != null) CityLifeDemo.Instance.RecordContainedFire();
    }
    private bool HasReadyHome(bool supplied)
    {
        var city = PlayerInfo.Instance;
        foreach (CityStructure structure in CityStructure.All)
        {
            if (structure == null || structure.IsDestroyed || structure.IsUnderConstruction) continue;
            var house = structure.GetComponent<House>();
            if (house == null || !city.ContainsBuilding(house)) continue;
            if (!supplied || (city.GetElectricity > 0 && city.GetWater > 0 && house.HasEnoughElectricity() && house.HasEnoughWater())) return true;
        }
        return false;
    }
    public void Evaluate()
    {
        var city = PlayerInfo.Instance;
        switch (step)
        {
            case 0: if (HasReadyHome(false)) { city.AddWood(5); step++; Notice = "House complete: +5 wood."; } break;
            case 1: if (HasReadyHome(true)) { city.AddMoney(150); step++; Notice = "Utilities connected: +$150."; } break;
            case 2: if (CityLifeDemo.Instance != null && CityLifeDemo.Instance.StationCount > 0) { city.AddMoney(100); step++; Notice = "Fire station ready: +$100."; } break;
            case 3: if (containedFire) { city.AddMoney(100); step++; Notice = "Fire contained: +$100."; } break;
            case 4:
                if (containedFire && !fireDamage.Exists(s => s != null && (s.IsDamaged || s.IsRepairing)))
                { city.AddMoney(100); step++; Notice = "Recovery complete: +$100. Sandbox and challenges unlocked."; }
                break;
        }
        if (challengeActive && CityDisasterEvent.Instance != null && !CityDisasterEvent.Instance.HasIncident &&
            !(FindAnyObjectByType<CityPowerOutage>()?.IsActive ?? false))
        { challengeActive = false; city.AddMoney(200); Notice = challengeName + " challenge complete: +$200."; }
    }
    private void Update() { if (Time.deltaTime > 0f) Evaluate(); }
    public bool StartChallenge(CityDisasterEvent.Disaster kind)
    {
        var disaster = CityDisasterEvent.Instance;
        if (!Complete || challengeActive || disaster == null || disaster.HasIncident) return false;
        if (!disaster.TryStartAtRandomBuilding(kind)) { Notice = "A challenge requires an intact building."; return false; }
        challengeActive = true; challengeName = kind.ToString(); Notice = "Challenge started."; return true;
    }
}
