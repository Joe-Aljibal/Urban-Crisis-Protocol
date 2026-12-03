using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

// Exercises the same build order and real-time simulation a player can use.
[InitializeOnLoad]
public static class CityResidentsIncomeCheck
{
    private const string Running = "CityResidentsIncomeCheck.Running";
    private static int step;
    private static double since;
    private static CityData city;
    private static BuildingManager manager;
    private static House house;
    private static Business business;
    private static float money;
    private static int population;
    static CityResidentsIncomeCheck() { EditorApplication.update += Tick; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Place(string path)
    {
        string root = "Assets/Scripts/Buildings/BuildingPlacemenntSystem/BuildingCard/";
        var card = AssetDatabase.LoadAssetAtPath<BuildingCard>(root + path);
        Check(card != null, "Missing card " + path);
        manager.ChangeCurrentBuildingCard(card);
        Check(manager.PlaceSelectedInBuildArea(), "Placement failed: " + path + " — " + manager.Status);
        Physics.SyncTransforms();
    }
    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        try
        {
            double elapsed = EditorApplication.timeSinceStartup - since;
            if (step == 0) { since = EditorApplication.timeSinceStartup; step = 1; return; }
            if (step == 1 && elapsed > 4)
            {
                city = PlayerInfo.Instance; manager = UnityEngine.Object.FindAnyObjectByType<BuildingManager>();
                Check(manager != null && CityLifeDemo.Instance != null, "Playable city is not initialized.");
                Place("Houses/Small House.asset");
                since = EditorApplication.timeSinceStartup; step = 2; return;
            }
            if (step == 2)
            {
                if (elapsed > 20) throw new Exception("An unconnected house did not attract and display residents.");
                house = UnityEngine.Object.FindAnyObjectByType<House>();
                var person = UnityEngine.Object.FindAnyObjectByType<DemoResident>();
                if (house == null || house.Residents < 1 || person == null) return;
                Check(city.GetPopulation > 0 && CityLifeDemo.Instance.VisibleResidents > 0, "Population and visible people must agree.");
                Check(person.GetComponent<Renderer>() != null && person.GetComponent<Renderer>().enabled, "A daytime citizen must have a visible body.");
                foreach (var part in house.GetComponentsInChildren<Renderer>())
                    Check(!part.bounds.Contains(person.transform.position), "Citizens must spawn outside house geometry.");
                Place("Businesses/Gas Station Card.asset");
                since = EditorApplication.timeSinceStartup; step = 3; return;
            }
            if (step == 3 && elapsed > 7)
            {
                business = UnityEngine.Object.FindAnyObjectByType<Business>();
                Check(business != null && Mathf.Abs(city.GetBuildingIncome(business) - business.GetProfit() * CityData.DemoBusinessBaseFraction) < .01f,
                    "An unpowered business must earn only its small autonomous income.");
                Place("Utilities/Electricity/Solar Panel Card.asset");
                since = EditorApplication.timeSinceStartup; step = 4; return;
            }
            if (step == 4)
            {
                if (elapsed > 20) throw new Exception("A partially powered business did not start earning income.");
                if (business == null || business.GetElectricityReceived() <= 0) return;
                Check(business.GetElectricityReceived() > 0 && business.GetElectricityReceived() < business.PowerDemand, "This scenario must have partial power.");
                float productivity = ((float)business.GetElectricityReceived() / business.PowerDemand) * ((float)business.GetWorkerPopulation() / business.WorkerDemand);
                float expected = business.GetProfit() * (CityData.DemoBusinessBaseFraction + (1f - CityData.DemoBusinessBaseFraction) * productivity);
                Check(Mathf.Abs(city.GetBuildingIncome(business) - expected) < .01f, "Partial income must match power and staffing.");
                var ui = UnityEngine.Object.FindAnyObjectByType<JackCityUI>();
                var root = (VisualElement)typeof(JackCityUI).GetField("root", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ui);
                Check(root.Q<Label>("PopulationValue").text == city.GetPopulation.ToString(), "Population display must include employed residents.");
                money = city.GetMoney; since = EditorApplication.timeSinceStartup; step = 5; return;
            }
            if (step == 5 && elapsed > 2.2)
            {
                Check(city.GetMoney > money, "Partial business income must increase the actual balance.");
                Place("Utilities/Water/Water Silo Card.asset");
                Place("Utilities/Electricity/Solar Panel Card.asset");
                since = EditorApplication.timeSinceStartup; step = 6; return;
            }
            if (step == 6)
            {
                if (elapsed > 22) throw new Exception("A fully supplied business did not reach its configured income.");
                if (!business.IsActive() || Mathf.Abs(city.GetBuildingIncome(business) - business.GetProfit()) > .01f) return;
                money = city.GetMoney; since = EditorApplication.timeSinceStartup; step = 7; return;
            }
            if (step == 7 && elapsed > 2.2)
            {
                Check(city.GetMoney > money + 100, "Fully supplied business revenue must be credited over time.");
                money = city.GetMoney; population = city.GetPopulation; Time.timeScale = 0f;
                since = EditorApplication.timeSinceStartup; step = 8; return;
            }
            if (step == 8 && elapsed > 1.2)
            {
                Check(Mathf.Approximately(city.GetMoney, money) && city.GetPopulation == population, "Pause must freeze income and population.");
                Time.timeScale = 1f; SessionState.SetBool(Running, false);
                Debug.Log("CITY_RESIDENTS_INCOME_CHECK_PASSED"); EditorApplication.Exit(0);
            }
        }
        catch (Exception ex) { Time.timeScale = 1f; SessionState.SetBool(Running, false); Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}
