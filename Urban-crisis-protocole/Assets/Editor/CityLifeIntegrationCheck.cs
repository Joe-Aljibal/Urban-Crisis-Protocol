using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run with Unity -batchmode -executeMethod CityLifeIntegrationCheck.Run.
[InitializeOnLoad]
public static class CityLifeIntegrationCheck
{
    private const string Running = "CityLifeIntegrationCheck.Running";
    private static int step;
    private static double since;
    private static CityData city;
    private static House home;
    private static HutStation hut;
    private static Business business;
    private static StaticResource tree;
    private static DemoResident resident;
    private static Vector3 pausedPosition;
    private static int woodBefore;
    private static CityFireEvent fire;
    private static bool evacuationSeen;
    static CityLifeIntegrationCheck() { EditorApplication.update += Tick; }
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool condition, string description)
    { if (!condition) throw new Exception(description); }
    private static void Set(object obj, string name, object value)
    { obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(obj, value); }
    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        try
        {
            if (step == 0)
            {
                Cities.ResetForNewGame(); city = PlayerInfo.Instance;
                new GameObject("Audio listener").AddComponent<AudioListener>();
                new GameObject("City demo").AddComponent<CityLifeDemo>();
                var houseData = ScriptableObject.CreateInstance<HousesSO>(); Set(houseData, "population", 10);
                var houseObject = new GameObject("Test home");
                home = houseObject.AddComponent<House>(); Set(home, "houseSO", houseData);
                houseObject.AddComponent<CityStructure>().Configure("Housing", Color.white);
                var hutData = ScriptableObject.CreateInstance<HutStationsSO>(); hutData.resource = "wood"; hutData.population = 1; hutData.resourceAmount = 1;
                var hutObject = new GameObject("Test sawmill"); hutObject.transform.position = new Vector3(6, 0, 0);
                hut = hutObject.AddComponent<HutStation>(); Set(hut, "woodHutStationSO", hutData);
                hutObject.AddComponent<CityStructure>().Configure("Work", Color.white);
                var businessData = ScriptableObject.CreateInstance<BusinessesSO>(); Set(businessData, "workersNeeded", 1);
                var businessObject = new GameObject("Test business"); businessObject.transform.position = new Vector3(-6, 0, 0);
                business = businessObject.AddComponent<Business>(); Set(business, "businessSO", businessData);
                businessObject.AddComponent<CityStructure>().Configure("Commerce", Color.white);
                var treeObject = GameObject.CreatePrimitive(PrimitiveType.Cube); treeObject.name = "Test tree"; treeObject.transform.position = new Vector3(10, 0, 0);
                tree = treeObject.AddComponent<StaticResource>(); tree.Configure(ResourceType.Wood);
                step = 1; since = EditorApplication.timeSinceStartup; return;
            }
            if (step == 1 && EditorApplication.timeSinceStartup - since > 1)
            {
                city.AdvanceSimulation(10f);
                Check(city.GetPopulation >= 5 && hut.IsActive() && hut.AssignedWorkers == 1, "Housing and allocated employment must activate the sawmill.");
                var needs = city.GetNeighborhoodNeeds(home);
                Check(needs.Houses == 1 && needs.Jobs == 2 && needs.SuppliedWater == 1 && needs.SuppliedPower == 1 && !needs.EmergencyCoverage,
                    "Neighborhood needs must use local homes, jobs and actual supplies.");
                woodBefore = city.GetWood; since = EditorApplication.timeSinceStartup; step = 2; return;
            }
            if (step == 2 && EditorApplication.timeSinceStartup - since > 2)
            {
                resident = Array.Find(UnityEngine.Object.FindObjectsByType<DemoResident>(FindObjectsSortMode.None), r => r.Workstation == hut);
                Check(resident != null && resident.Workstation == hut, "A housed resident must be assigned to the sawmill.");
                Check(Array.Exists(UnityEngine.Object.FindObjectsByType<DemoResident>(FindObjectsSortMode.None), r => r.BusinessJob == business), "An allocated business job must be represented by a resident.");
                Check(resident.GetComponentInChildren<TextMesh>(true) != null, "Residents must have a visible status indicator.");
                Check(hut.GetComponent<CityBuildingActivity>() != null, "Operating buildings must have state-driven activity visuals.");
                Check(tree.IsActiveResource && city.GetWood <= woodBefore + 2, "Sawmill production must not credit stock before delivery.");
                pausedPosition = resident.transform.position; Time.timeScale = 0f; since = EditorApplication.timeSinceStartup; step = 3; return;
            }
            if (step == 3 && EditorApplication.timeSinceStartup - since > 1)
            {
                Check(resident != null && Vector3.Distance(pausedPosition, resident.transform.position) < .01f, "Residents must stop while paused.");
                Time.timeScale = 1f; since = EditorApplication.timeSinceStartup; step = 4; return;
            }
            if (step == 4)
            {
                if (EditorApplication.timeSinceStartup - since > 30) throw new Exception("Visible worker did not complete a delivery.");
                if (tree.IsActiveResource || city.GetWood <= woodBefore + 2) return;
                var activity = hut.GetComponent<CityBuildingActivity>();
                var activityRoot = GameObject.Find("Activités : Test sawmill");
                Check(activityRoot != null && activityRoot.transform.Find("Bois stocké") != null && activityRoot.transform.Find("Scie") != null,
                    "The sawmill must display its wood and machinery.");
                var scaffold = activityRoot.transform.Find("Échafaudage");
                var hutStructure = hut.GetComponent<CityStructure>();
                hutStructure.BeginConstruction(city, 2f);
                var visualUpdate = typeof(CityBuildingActivity).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                visualUpdate.Invoke(activity, null);
                Check(scaffold != null && scaffold.gameObject.activeSelf, "Construction visuals must follow actual building construction.");
                hutStructure.AdvanceOperation(2f); visualUpdate.Invoke(activity, null);
                Check(!scaffold.gameObject.activeSelf, "Scaffolding must disappear after construction finishes.");
                city.AddWood(3);
                int capacity = home.Capacity; float money = city.GetMoney, research = city.GetResearchPoints();
                Check(home.GetComponent<CityStructure>().TryUpgrade(city), "Eligible house upgrade must succeed.");
                Check(home.Capacity == capacity * 2 && city.GetMoney == money - 100f && city.GetResearchPoints() == research - 5f, "Upgrade must apply its effect and charge once.");
                Check(!home.GetComponent<CityStructure>().TryUpgrade(city), "The same upgrade must not be purchased twice.");
                fire = new GameObject("Fire test").AddComponent<CityFireEvent>(); fire.StartFireEvent();
                money = city.GetMoney;
                Check(!fire.DispatchFireResponse() && city.GetMoney == money, "A response without a fire station must fail without charge.");
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.name = "Ground_Grass_Base";
                ground.transform.position = new Vector3(0, -.5f, 0); ground.transform.localScale = new Vector3(100, 1, 100);
                Physics.SyncTransforms();
                var surface = new GameObject("Construction surface").AddComponent<CityBuildSurface>();
                Check(surface.Initialize(), "The test construction surface must initialize.");
                var demo = CityLifeDemo.Instance;
                city.AddWood(10); money = city.GetMoney; int wood = city.GetWood;
                bool built = demo.BuildStation();
                Check(built && city.GetMoney == money - CityLifeDemo.StationMoneyCost && city.GetWood == wood - CityLifeDemo.StationWoodCost, "Station construction must charge its costs exactly once: " + demo.Notice);
                CityStructure station = CityStructure.All.Find(s => s != null && s.District == "Emergency services");
                Check(station != null && station.IsUnderConstruction && demo.FindStation() == null, "An unfinished station must not dispatch.");
                station.AdvanceOperation(5f);
                Check(demo.FindStation() == station, "A completed station must become available.");
                Check(city.GetNeighborhoodNeeds(home).EmergencyCoverage, "A nearby completed station must improve local safety coverage.");
                typeof(CityFireEvent).GetMethod("StartFire", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(fire, null);
                Vector3 incident = (Vector3)typeof(CityFireEvent).GetField("location", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fire);
                resident.transform.position = incident + new Vector3(1f, .8f, 0f);
                Check(fire.DispatchFireResponse(), "An available station must dispatch its team.");
                since = EditorApplication.timeSinceStartup; step = 5; return;
            }
            if (step == 5)
            {
                if (EditorApplication.timeSinceStartup - since > 30) throw new Exception("Fire response did not contain the incident.");
                if (resident != null && resident.Activity == "Évacuation") evacuationSeen = true;
                if (!CityLifeDemo.Instance.FireContained) return;
                Check(evacuationSeen, "A resident in the danger area must evacuate.");
                var damaged = (System.Collections.Generic.List<CityStructure>)typeof(CityFireEvent).GetField("damagedBuildings", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fire);
                Check(damaged.Exists(s => s != null && s.IsDamaged), "A burning building must suffer damage before containment.");
                var building = damaged.Find(s => s != null && s.IsDamaged);
                Check(fire.RepairFireDamage() && building.IsRepairing, "Fire damage must start a timed repair.");
                building.AdvanceOperation(6f);
                Check(!building.IsDamaged, "Completed repairs must restore the affected building.");
                SessionState.SetBool(Running, false); Debug.Log("CITY_LIFE_INTEGRATION_CHECK_PASSED"); EditorApplication.Exit(0);
            }
        }
        catch (Exception ex)
        { Time.timeScale = 1f; SessionState.SetBool(Running, false); Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}
