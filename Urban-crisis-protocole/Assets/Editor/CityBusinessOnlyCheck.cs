using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

// Reproduces the player building businesses without housing or electricity.
[InitializeOnLoad]
public static class CityBusinessOnlyCheck
{
    private const string Running = "CityBusinessOnlyCheck.Running";
    private static int step;
    private static double since;
    private static CityData city;
    private static Business business;
    private static float balance;
    static CityBusinessOnlyCheck() { EditorApplication.update += Tick; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        try
        {
            double elapsed = EditorApplication.timeSinceStartup - since;
            if (step == 0) { since = EditorApplication.timeSinceStartup; step = 1; return; }
            if (step == 1 && elapsed > 4)
            {
                city = PlayerInfo.Instance;
                var manager = UnityEngine.Object.FindAnyObjectByType<BuildingManager>();
                var card = AssetDatabase.LoadAssetAtPath<BuildingCard>("Assets/Scripts/Buildings/BuildingPlacemenntSystem/BuildingCard/Businesses/Gas Station Card.asset");
                Check(manager != null && card != null, "Construction or business card missing.");
                manager.ChangeCurrentBuildingCard(card); Check(manager.PlaceSelectedInBuildArea(), "Cannot place business: " + manager.Status);
                since = EditorApplication.timeSinceStartup; step = 2; return;
            }
            if (step == 2)
            {
                if (elapsed > 20) throw new Exception("Standalone business did not produce its base income.");
                business = UnityEngine.Object.FindAnyObjectByType<Business>();
                if (business == null || city.GetBuildingIncome(business) <= 0f) return;
                Check(city.GetPopulation == 0 && city.GetElectricity == 0, "This test must contain businesses only.");
                Check(Mathf.Abs(city.GetBuildingIncome(business) - business.GetProfit() * CityData.DemoBusinessBaseFraction) < .01f, "Standalone revenue must be 10% of full revenue.");
                Check(city.NetPerSecond > 0f, "Standalone business net income must exceed its upkeep.");
                var ui = UnityEngine.Object.FindAnyObjectByType<JackCityUI>();
                typeof(JackCityUI).GetField("selected", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, business);
                typeof(JackCityUI).GetField("selectedObject", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, business.gameObject);
                typeof(JackCityUI).GetMethod("UpdateSelectedBuilding", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
                var root = (VisualElement)typeof(JackCityUI).GetField("root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
                string status = root.Q<Label>("BuildingStatus").text;
                Check(status.Contains("Activité autonome") && status.Contains("entretien") && status.Contains("net"), "The business panel must explain income and upkeep.");
                balance = city.GetMoney; since = EditorApplication.timeSinceStartup; step = 3; return;
            }
            if (step == 3 && elapsed > 2.2)
            {
                Check(city.GetMoney > balance, "Actual balance must increase with a standalone business.");
                city.SetPowerOutage(true);
                Check(city.GetBuildingIncome(business) == 0f, "A crisis outage must still interrupt business income.");
                city.SetPowerOutage(false);
                Check(city.GetBuildingIncome(business) > 0f, "Revenue must recover after an outage.");
                balance = city.GetMoney; Time.timeScale = 0f; since = EditorApplication.timeSinceStartup; step = 4; return;
            }
            if (step == 4 && elapsed > 1.2)
            {
                Check(Mathf.Approximately(city.GetMoney, balance), "Pause must stop the economy.");
                Time.timeScale = 1f; SessionState.SetBool(Running, false);
                Debug.Log("CITY_BUSINESS_ONLY_CHECK_PASSED"); EditorApplication.Exit(0);
            }
        }
        catch (Exception ex) { Time.timeScale = 1f; SessionState.SetBool(Running, false); Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}
