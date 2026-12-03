using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

[InitializeOnLoad]
public static class CityScenarioCheck
{
    private const string Running = "CityScenarioCheck.Running";
    private static double started;
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static CityScenarioCheck() { EditorApplication.update += Update; }
    public static void Run() { EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity"); SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode(); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - started < 5) return;
        try
        {
            Time.timeScale = 0f;
            var city = PlayerInfo.Instance; city.AddMoney(10000); city.AddWood(10);
            var tutorial = CityScenario.Instance; Check(tutorial != null && tutorial.Step == 0, "Introduction must start with housing.");
            var construction = UnityEngine.Object.FindAnyObjectByType<CityConstruction>();
            var manager = UnityEngine.Object.FindAnyObjectByType<BuildingManager>();
            var card = construction.Cards.First(c => c != null && c.completPrefab != null && c.completPrefab.GetComponent<House>() != null);
            construction.SelectCard(card); Check(manager.PlaceSelectedInBuildArea(), "A house must be placeable.");
            var house = UnityEngine.Object.FindAnyObjectByType<House>();
            var structure = house.GetComponent<CityStructure>(); city.RegisterBuilding(house);
            tutorial.Evaluate(); Check(tutorial.Step == 0, "An unfinished house must not complete the first step.");
            structure.AdvanceOperation(5f); int wood = city.GetWood;
            tutorial.Evaluate(); Check(tutorial.Step == 1 && city.GetWood == wood + 5, "Housing must award exactly five wood.");
            tutorial.Evaluate(); Check(tutorial.Step == 1 && city.GetWood == wood + 5, "The housing reward must not repeat.");
            city.AddElectricity(100); city.AddWater(100); house.ApplySupply(100, 100, true, true);
            float money = city.GetMoney; tutorial.Evaluate();
            Check(tutorial.Step == 2 && city.GetMoney == money + 150f, "Supplied utilities must award $150.");
            var fire = CityFireEvent.Instance; fire.StartFireEvent();
            Time.timeScale = 1f;
            var panel = new VisualElement(); CityEmergencyHud.Refresh(panel);
            Check(panel.Query<Label>().ToList().Any(label => label.text.Contains("Need a completed, operational fire station")), "An unavailable fire response must explain its station requirement beside the action.");
            var focusButton = panel.Query<Button>().ToList().First(button => button.text == "Focus on fire");
            typeof(CityFireEvent).GetField("timer", Flags).SetValue(fire, 5f);
            CityEmergencyHud.Refresh(panel);
            Check(ReferenceEquals(focusButton, panel.Query<Button>().ToList().First(button => button.text == "Focus on fire")), "Routine progress updates must preserve keyboard focus targets.");
            Time.timeScale = 0f;
            Check(CityLifeDemo.Instance.BuildStation(), "A fire station must be placeable.");
            var station = CityStructure.All.Find(s => s != null && CityLifeDemo.Instance.IsStation(s));
            tutorial.Evaluate(); Check(tutorial.Step == 2, "An unfinished station must not complete the station step.");
            station.AdvanceOperation(5f); money = city.GetMoney; tutorial.Evaluate();
            Check(tutorial.Step == 3 && city.GetMoney == money + 100f, "A finished station must award $100.");
            typeof(CityFireEvent).GetField("affectedBuilding", Flags).SetValue(fire, structure);
            typeof(CityFireEvent).GetField("location", Flags).SetValue(fire, structure.transform.position);
            typeof(CityFireEvent).GetMethod("StartFire", Flags).Invoke(fire, null);
            structure.Damage(10f);
            typeof(CityFireEvent).GetMethod("FinishFire", Flags).Invoke(fire, new object[] { true });
            money = city.GetMoney; tutorial.Evaluate(); Check(tutorial.Step == 4 && city.GetMoney == money + 100f, "Containing a fire must advance the scenario and award $100.");
            tutorial.Evaluate(); Check(tutorial.Step == 4, "The scenario must wait for fire damage to be repaired.");
            structure.Repair(); money = city.GetMoney; tutorial.Evaluate();
            Check(tutorial.Complete && city.GetMoney == money + 100f, "Repair must complete the introduction and award $100.");
            typeof(CityFireEvent).GetMethod("Update", Flags).Invoke(fire, null);
            Check(!fire.HasAlert, "Repairing every affected building must clear the recovery alert.");
            tutorial.Evaluate(); Check(city.GetMoney == money + 100f, "Completion reward must not repeat.");
            Check(tutorial.StartChallenge(CityDisasterEvent.Disaster.Earthquake), "A completed introduction must unlock a challenge.");
            var disaster = CityDisasterEvent.Instance; disaster.Tick(11f); disaster.Tick(26f);
            if (disaster.NeedsRepair) Check(disaster.Repair(), "Challenge recovery must be actionable.");
            money = city.GetMoney; tutorial.Evaluate();
            Check(!tutorial.ChallengeActive && city.GetMoney == money + 200f, "Resolving the challenge must award $200 once.");
            tutorial.Evaluate(); Check(city.GetMoney == money + 200f, "Challenge reward must not repeat.");
            SessionState.SetBool(Running, false); Debug.Log("CITY_SCENARIO_CHECK_PASSED"); EditorApplication.Exit(0);
        }
        catch (Exception error) { SessionState.SetBool(Running, false); Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
