using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

// Uses a workspace-only directory so the player's real saves are never touched.
[InitializeOnLoad]
public static class CitySaveRoundTripCheck
{
    private const string Running = "CitySaveRoundTripCheck.Running";
    private static double started;
    private static int step;
    private static float expectedMoney, expectedHealth, expectedResidents;
    private static int expectedWood;
    private static int expectedCoal;
    private static Vector3 expectedBombPosition;
    private static Vector3 depletedPosition;
    private static ResourceType depletedType;
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static CitySaveRoundTripCheck() { EditorApplication.update += Update; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        if (step == 0 && EditorApplication.timeSinceStartup - started < 5) return;
        try
        {
            if (step == 0)
            {
                CitySaveManager.StorageDirectoryOverride = Path.GetFullPath(Path.Combine(".utmp", "save-roundtrip-" + Guid.NewGuid().ToString("N")));
                var saves = CitySaveManager.Instance; Check(saves != null, "Save manager must be available in the integrated city.");
                var construction = UnityEngine.Object.FindAnyObjectByType<CityConstruction>();
                var manager = UnityEngine.Object.FindAnyObjectByType<BuildingManager>();
                var card = construction.Cards.First(c => c != null && c.completPrefab != null && c.completPrefab.GetComponent<House>() != null);
                PlayerInfo.Instance.AddMoney(1000000); PlayerInfo.Instance.AddWood(20); PlayerInfo.Instance.AddResearchPoints(17);
                construction.SelectCard(card); Check(manager.PlaceSelectedInBuildArea(), "Test house must be placeable.");
                var house = UnityEngine.Object.FindAnyObjectByType<House>();
                var structure = house.GetComponent<CityStructure>(); structure.AdvanceOperation(5f); house.RestoreResidents(2.25f);
                typeof(CityStructure).GetProperty("Level").GetSetMethod(true).Invoke(structure, new object[] { 2 });
                structure.Damage(30f); Check(structure.BeginRepair(6f), "Test repair must start."); structure.AdvanceOperation(2f);
                expectedResidents = house.SavedResidents;
                var businessCard = construction.Cards.Where(c => c != null && c.completPrefab != null && c.completPrefab.GetComponent<Business>() != null && c.completPrefab.GetComponent<Business>().GetBuildingSO() != null)
                    .OrderBy(c => c.completPrefab.GetComponent<Business>().GetPrice()).First();
                construction.SelectCard(businessCard); Check(manager.PlaceSelectedInBuildArea(), "A test business must be placeable: " + manager.Status);
                var businessStructure = UnityEngine.Object.FindAnyObjectByType<Business>().GetComponent<CityStructure>(); businessStructure.AdvanceOperation(2f);
                Check(CityLifeDemo.Instance.BuildStation(), "A test fire station must be placeable.");
                var station = CityStructure.All.Find(s => s != null && CityLifeDemo.Instance.IsStation(s)); station.AdvanceOperation(5f);
                PlayerInfo.Instance.housesUnlocked.Add(BuildingTypes.LargeHouse);
                typeof(CityScenario).GetField("step", Flags).SetValue(CityScenario.Instance, 3);
                var resource = UnityEngine.Object.FindObjectsByType<StaticResource>(FindObjectsSortMode.None).First(r => r != null && r.IsActiveResource);
                depletedPosition = resource.transform.position; depletedType = resource.ResourceType; resource.Disable();
                expectedCoal = PlayerInfo.Instance.getCoal;
                new GameObject("Test pending delivery").AddComponent<CityPendingDelivery>().AddRange(new[] {
                    new CityDeliverySave { owner = "PLAYER", type = ResourceType.Coal, amount = 3, rewardExtraction = false } });
                CityFireEvent.Instance.StartFireEvent();
                typeof(CityFireEvent).GetMethod("StartFire", Flags).Invoke(CityFireEvent.Instance, null);
                Check(CityFireEvent.Instance.DispatchFireResponse(), "Fire response must be in transit.");
                Check(CityDisasterEvent.Instance.TryStart(CityDisasterEvent.Disaster.Earthquake, structure.transform.position + Vector3.right * 100f), "Test disaster must start.");
                CityDisasterEvent.Instance.Tick(11f); CityDisasterEvent.Instance.Tick(3f);
                UnityEngine.Object.FindAnyObjectByType<CityPowerOutage>().TriggerOutage();
                CityLegacyEvents.Instance.StartRaid();
                Check(CityLegacyEvents.Instance.RaidRunning, "Test raid must start.");
                Time.timeScale = 0f;
                expectedHealth = structure.Health; expectedMoney = PlayerInfo.Instance.GetMoney; expectedWood = PlayerInfo.Instance.GetWood;
                Check(saves.Save(false), "Manual save failed: " + saves.Status);
                Check(saves.Save(true), "Autosave failed: " + saves.Status);
                File.WriteAllText(Path.Combine(CitySaveManager.StorageDirectoryOverride, "urban-crisis-autosave.json"), "invalid json");
                Check(!saves.Load(true) && Mathf.Approximately(PlayerInfo.Instance.GetMoney, expectedMoney), "A corrupt save must be rejected before changing the city.");
                PlayerInfo.Instance.AddMoney(321); PlayerInfo.Instance.AddWood(7); structure.Damage(9);
                Check(saves.Load(false), "Manual load must start: " + saves.Status);
                step = 1; started = EditorApplication.timeSinceStartup; return;
            }
            var saveManager = CitySaveManager.Instance;
            if (saveManager == null || saveManager.Loading) { if (EditorApplication.timeSinceStartup - started > 30) throw new Exception("Load timed out."); return; }
            if (step == 2)
            {
                var bomb = UnityEngine.Object.FindAnyObjectByType<BombFallController>();
                if (bomb == null || !bomb.Falling) { if (EditorApplication.timeSinceStartup - started > 15) throw new Exception("Falling bomb did not initialize."); return; }
                Time.timeScale = 0f; expectedBombPosition = bomb.transform.position;
                string manualPath = Path.Combine(CitySaveManager.StorageDirectoryOverride, "urban-crisis-save.json");
                string previousSave = File.ReadAllText(manualPath);
                typeof(BombFallController).GetField("isFalling", Flags).SetValue(bomb, false);
                Check(!saveManager.Save(false) && File.ReadAllText(manualPath) == previousSave, "A save refused during the blast must preserve the previous file.");
                typeof(BombFallController).GetField("isFalling", Flags).SetValue(bomb, true);
                Check(saveManager.Save(false), "Saving a falling bomb failed: " + saveManager.Status);
                Check(saveManager.Load(false), "Loading a falling bomb must start: " + saveManager.Status);
                step = 3; started = EditorApplication.timeSinceStartup; return;
            }
            Check(saveManager.Status == "City loaded.", "Load failed: " + saveManager.Status);
            if (step == 3)
            {
                var bomb = UnityEngine.Object.FindAnyObjectByType<BombFallController>();
                Check(bomb != null && Vector3.Distance(bomb.transform.position, expectedBombPosition) < 2f, "A falling bomb must resume near its saved position.");
                step = 4; started = EditorApplication.timeSinceStartup; return;
            }
            if (step == 4)
            {
                if (EditorApplication.timeSinceStartup - started < 2f) return;
                Check(PlayerInfo.Instance.getCoal == expectedCoal + 3, "An in-transit delivery must be credited exactly once after loading.");
                SessionState.SetBool(Running, false); CitySaveManager.StorageDirectoryOverride = null;
                Debug.Log("CITY_SAVE_ROUNDTRIP_CHECK_PASSED"); EditorApplication.Exit(0); return;
            }
            var restored = UnityEngine.Object.FindAnyObjectByType<House>();
            var restoredStructure = restored != null ? restored.GetComponent<CityStructure>() : null;
            Check(restoredStructure != null && restoredStructure.IsRepairing && Mathf.Abs(restoredStructure.Health - expectedHealth) < 2f,
                "Building damage and repair progress must round-trip (expected " + expectedHealth + ", got " + (restoredStructure != null ? restoredStructure.Health : -1) + ").");
            Check(restoredStructure.Level == 2, "Building upgrades must round-trip.");
            var restoredBusiness = UnityEngine.Object.FindAnyObjectByType<Business>();
            Check(restoredBusiness != null && restoredBusiness.GetComponent<CityStructure>().IsUnderConstruction &&
                Mathf.Abs(restoredBusiness.GetComponent<CityStructure>().OperationProgress - .4f) < .15f, "Construction progress must round-trip.");
            Check(PlayerInfo.Instance.GetAllPositionStored().Count > 0, "Restored buildings must reserve their placement cells.");
            Check(Mathf.Abs(restored.SavedResidents - expectedResidents) < .2f, "Household residents must round-trip.");
            Check(Mathf.Abs(PlayerInfo.Instance.GetMoney - expectedMoney) < 1f && PlayerInfo.Instance.GetWood == expectedWood, "Money and wood must round-trip.");
            Check(PlayerInfo.Instance.housesUnlocked.Contains(BuildingTypes.LargeHouse) && PlayerInfo.Instance.GetResearchPoints() >= 37f, "Research and unlocks must round-trip.");
            var restoredResource = UnityEngine.Object.FindObjectsByType<StaticResource>(FindObjectsSortMode.None).FirstOrDefault(r => r != null && r.ResourceType == depletedType && (r.transform.position - depletedPosition).sqrMagnitude < .0001f);
            Check(restoredResource != null && !restoredResource.IsActiveResource, "Depleted world resources must remain depleted after loading.");
            var hud = UnityEngine.Object.FindAnyObjectByType<JackCityUI>();
            var root = (VisualElement)typeof(JackCityUI).GetField("root", Flags).GetValue(hud);
            Check(root.Q<Button>("house-3").enabledSelf, "The research tree must show restored unlocks.");
            Check(CityScenario.Instance.Step == 3, "The guided scenario must round-trip.");
            Check(CityFireEvent.Instance.Severity == "High" && CityFireEvent.Instance.ResponseInTransit && CityDisasterEvent.Instance.Severity == "High" && UnityEngine.Object.FindAnyObjectByType<CityPowerOutage>().IsActive, "Active emergencies and an en-route fire response must round-trip.");
            Check(CityLegacyEvents.Instance.RaidRunning, "An ongoing raid must round-trip.");
            Check(saveManager.HasSave(false) && saveManager.HasSave(true), "Manual and automatic slots must be separate.");
            Check(CityLegacyEvents.Instance.DispatchSecurity(), "The restored raid must remain actionable.");
            CityLegacyEvents.Instance.LaunchBomb(); step = 2; started = EditorApplication.timeSinceStartup;
        }
        catch (Exception error) { SessionState.SetBool(Running, false); CitySaveManager.StorageDirectoryOverride = null; Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
