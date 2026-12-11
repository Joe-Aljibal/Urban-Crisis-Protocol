using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Exercises real legacy import/reload without touching the player's save directory.
[InitializeOnLoad]
public static class CityLegacySaveCheck
{
    [Serializable] private sealed class OldBuilding
    {
        public string card; public Vector3 position; public float rotationY; public Vector3[] cells;
        public int level, residents; public float condition, construction;
    }
    [Serializable] private sealed class OldSave
    {
        public int version = 1; public string savedAt = "2026-12-01"; public float money = 1337, research = 42;
        public int[] resourceTypes = { 0, 1, 2 }, resourceAmounts = { 7, 3, 1 };
        public int[] houses = { 0 }, businesses = { 6 }, electricity = { 11 }, water = { 16 }, military = { 19 };
        public OldBuilding[] buildings; public Vector3[] stations; public float[] stationConditions;
        public bool[] missions = { true, true, true, true, true }; public int deliveredWood = 9;
    }
    private const string Running = "CityLegacySaveCheck.Running";
    private static int step;
    private static double started;
    private static string folder, oldJson, modernJson;
    private static int aiCount;
    private static float aiMoney;
    static CityLegacySaveCheck() => EditorApplication.update += Tick;
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        if (step == 0 && EditorApplication.timeSinceStartup - started < 5) return;
        try
        {
            if (EditorApplication.timeSinceStartup - started > 120) throw new Exception("Legacy save test timed out.");
            var saves = CitySaveManager.Instance;
            if (step == 0)
            {
                folder = Path.GetFullPath(Path.Combine(".utmp", "legacy-save-" + Guid.NewGuid().ToString("N")));
                Directory.CreateDirectory(folder); CitySaveManager.StorageDirectoryOverride = folder;
                var construction = UnityEngine.Object.FindAnyObjectByType<CityConstruction>();
                var manager = UnityEngine.Object.FindAnyObjectByType<BuildingManager>();
                var card = construction.Cards.First(c => c != null && c.completPrefab != null && c.completPrefab.GetComponent<House>() is House house && house.GetBuildingSO().GetBuildingType() == BuildingTypes.SmallHouse);
                construction.SelectCard(card); Check(manager.PlaceSelectedInBuildArea(), "Could not place legacy fixture house: " + manager.Status);
                var ai = UnityEngine.Object.FindAnyObjectByType<AiController>();
                Check(ai != null && ai.TryBuild(BuildingTypes.SolarPanels), "Could not place AI fixture.");
                var identity = UnityEngine.Object.FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None).First(x => x.Owner == PlayerInfo.Instance && x.Kind == "building");
                var source = identity.GetComponent<CityStructure>(); source.AdvanceOperation(5f);
                var old = new OldSave { buildings = new[] { new OldBuilding { card = identity.Card.name, position = identity.transform.position,
                    rotationY = identity.transform.eulerAngles.y, cells = identity.Occupied, level = 1, residents = 2, condition = .7f, construction = 0f } },
                    stations = new[] { identity.transform.position + new Vector3(20f, 1.5f, 20f) }, stationConditions = new[] { .5f } };
                oldJson = JsonUtility.ToJson(old, true);
                File.WriteAllText(Path.Combine(folder, "urban_crisis_manual.json"), oldJson);
                aiCount = ai.Count(BuildingTypes.SolarPanels); aiMoney = ai.City.GetMoney;
                Check(saves.Save(false), "Current save must be created: " + saves.Status);
                modernJson = File.ReadAllText(Path.Combine(folder, "urban-crisis-save.json"));
                Check(saves.LoadLegacy(false), "Legacy load refused: " + saves.Status);
                step = 1; return;
            }
            if (step == 1)
            {
                if (saves == null || saves.Loading) return;
                Check(saves.Status == "Legacy city loaded; original save kept.", "Legacy load failed: " + saves.Status);
                var ai = UnityEngine.Object.FindAnyObjectByType<AiController>();
                Check(ai != null && ai.Count(BuildingTypes.SolarPanels) == aiCount && Mathf.Abs(ai.City.GetMoney - aiMoney) < 2f, "Legacy import must preserve the AI city.");
                Check(Mathf.Abs(PlayerInfo.Instance.GetMoney - 1337f) < 2f && PlayerInfo.Instance.GetWood == 7 && PlayerInfo.Instance.GetStone == 3, "Legacy economy not restored.");
                var house = UnityEngine.Object.FindObjectsByType<House>(FindObjectsSortMode.None).First(h => PlayerInfo.Instance.ContainsBuilding(h));
                Check(Mathf.Abs(house.GetComponent<CityStructure>().Condition - .7f) < .01f && house.Residents == 2, "Legacy house state not restored.");
                Check(CityLifeDemo.Instance.StationCount == 1 && CityLifeDemo.Instance.DeliveredWood == 9, "Legacy station or deliveries missing.");
                Check(CityScenario.Instance.Complete && CityScenario.Instance.Capture(_ => -1).legacyMissions.Length == 5, "Legacy objectives not preserved.");
                Check(File.ReadAllText(Path.Combine(folder, "urban_crisis_manual.json")) == oldJson && File.ReadAllText(Path.Combine(folder, "urban-crisis-save.json")) == modernJson, "Import must not overwrite either save.");
                float money = PlayerInfo.Instance.GetMoney;
                File.WriteAllText(Path.Combine(folder, "urban_crisis_manual.json"), "{\"version\":1,\"buildings\":null}");
                Check(!saves.LoadLegacy(false) && !saves.Loading && Mathf.Abs(PlayerInfo.Instance.GetMoney - money) < .01f, "Invalid legacy save must be refused before changing the city.");
                CitySaveManager.StorageDirectoryOverride = null;
                SessionState.SetBool(Running, false); Debug.Log("CITY_LEGACY_SAVE_CHECK_PASSED"); EditorApplication.Exit(0);
            }
        }
        catch (Exception ex)
        {
            CitySaveManager.StorageDirectoryOverride = null; SessionState.SetBool(Running, false);
            Debug.LogException(ex); EditorApplication.Exit(1);
        }
    }
}
