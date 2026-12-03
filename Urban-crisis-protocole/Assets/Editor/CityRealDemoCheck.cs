using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

[InitializeOnLoad]
public static class CityRealDemoCheck
{
    private const string Running = "CityRealDemoCheck.Running";
    private static int step;
    private static double since;
    private static CityData city;
    private static CityFireEvent fire;
    static CityRealDemoCheck() { EditorApplication.update += Tick; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Place(BuildingManager manager, string path)
    {
        var card = AssetDatabase.LoadAssetAtPath<BuildingCard>(path);
        Check(card != null, "Building card missing: " + path);
        manager.ChangeCurrentBuildingCard(card);
        Check(manager.PlaceSelectedInBuildArea(), "Placement failed for " + path + ": " + manager.Status);
        Physics.SyncTransforms();
    }
    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        try
        {
            if (step == 0)
            {
                since = EditorApplication.timeSinceStartup; step = 1; return;
            }
            if (step == 1 && EditorApplication.timeSinceStartup - since > 5)
            {
                city = PlayerInfo.Instance;
                Check(UnityEngine.Object.FindAnyObjectByType<JackCityUI>() != null && CityLifeDemo.Instance != null, "Integrated scene must create its city UI and life system.");
                var manager = UnityEngine.Object.FindAnyObjectByType<BuildingManager>();
                Check(manager != null, "Construction manager missing.");
                string root = "Assets/Scripts/Buildings/BuildingPlacemenntSystem/BuildingCard/";
                Place(manager, root + "Utilities/Electricity/Solar Panel Card.asset");
                Place(manager, root + "Utilities/Water/Water Silo Card.asset");
                Place(manager, root + "Houses/Small House.asset");
                Place(manager, root + "WoodHut.asset");
                foreach (var structure in CityStructure.All) if (structure != null && structure.IsUnderConstruction) structure.AdvanceOperation(10f);
                since = EditorApplication.timeSinceStartup; step = 2; return;
            }
            if (step == 2 && EditorApplication.timeSinceStartup - since > 2)
            {
                city.AdvanceSimulation(15f);
                var house = UnityEngine.Object.FindAnyObjectByType<House>();
                var hut = UnityEngine.Object.FindAnyObjectByType<HutStation>();
                Check(house != null && house.Residents > 0 && hut != null && hut.IsActive(), "A real house must receive services and staff the station.");
                var ui = UnityEngine.Object.FindAnyObjectByType<JackCityUI>();
                typeof(JackCityUI).GetField("selected", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, house);
                typeof(JackCityUI).GetField("selectedObject", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, house.gameObject);
                typeof(JackCityUI).GetMethod("ShowBuilding", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
                var root = (VisualElement)typeof(JackCityUI).GetField("root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
                var neighborhood = root.Q<Label>("NeighborhoodNeeds");
                Check(neighborhood != null && neighborhood.text.Contains("Logements") && neighborhood.style.display == DisplayStyle.Flex,
                    "The integrated house panel must show neighborhood needs.");
                typeof(JackCityUI).GetMethod("CloseBuilding", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, null);
                Check(neighborhood.style.display == DisplayStyle.None, "Closing a house must hide neighborhood needs.");
                var research = ui.GetComponent<ResearchTreeUI>();
                var canUnlock = typeof(ResearchTreeUI).GetMethod("CanUnlock", BindingFlags.Instance | BindingFlags.NonPublic);
                Check(research != null && canUnlock != null && (bool)canUnlock.Invoke(research, new object[] { 1 }) &&
                    !(bool)canUnlock.Invoke(research, new object[] { 10 }), "Research must require both points and sufficient city population.");
                var clock = UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
                if (clock != null && !clock.SpeedToggled) clock.ToggleSpeed();
                since = EditorApplication.timeSinceStartup; step = 3; return;
            }
            if (step == 3)
            {
                if (EditorApplication.timeSinceStartup - since > 90) throw new Exception("No wood was delivered in the integrated scene.");
                int delivered = (int)typeof(CityLifeDemo).GetField("deliveredWood", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(CityLifeDemo.Instance);
                if (delivered <= 0 || city.GetWood < CityLifeDemo.StationWoodCost) return;
                Check(CityLifeDemo.Instance.BuildStation(), "Fire station placement failed: " + CityLifeDemo.Instance.Notice);
                var station = CityStructure.All.Find(s => s != null && s.District == "Emergency services");
                Check(station != null, "Fire station was not created.");
                station.AdvanceOperation(5f);
                fire = CityFireEvent.Instance; Check(fire != null, "Fire system missing.");
                fire.StartFireEvent();
                typeof(CityFireEvent).GetMethod("StartFire", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fire, null);
                Check(fire.DispatchFireResponse(), "Fire response failed: " + fire.Status);
                since = EditorApplication.timeSinceStartup; step = 4; return;
            }
            if (step == 4)
            {
                if (EditorApplication.timeSinceStartup - since > 60) throw new Exception("The integrated-scene response did not contain the fire.");
                if (!CityLifeDemo.Instance.FireContained) return;
                var damaged = (System.Collections.Generic.List<CityStructure>)typeof(CityFireEvent).GetField("damagedBuildings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fire);
                Check(damaged.Exists(s => s != null && s.IsDamaged), "Integrated fire must damage a building.");
                Check(fire.RepairFireDamage(), "Integrated fire damage must be repairable.");
                Check(damaged.Exists(s => s != null && s.IsRepairing) || !fire.HasAlert, "Repair must be started.");
                SessionState.SetBool(Running, false); Debug.Log("CITY_REAL_DEMO_CHECK_PASSED"); EditorApplication.Exit(0);
            }
        }
        catch (Exception ex) { SessionState.SetBool(Running, false); Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}
