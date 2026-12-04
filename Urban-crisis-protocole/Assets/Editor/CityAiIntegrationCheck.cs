using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Exercises the real integrated scene and its autonomous heuristic.
[InitializeOnLoad]
public static class CityAiIntegrationCheck
{
    private const string Running = "CityAiIntegrationCheck.Running";
    private static double started;
    private static int step;
    static CityAiIntegrationCheck() { EditorApplication.update += Tick; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - started < 16) return;
        try
        {
            var ai = UnityEngine.Object.FindAnyObjectByType<AiController>();
            var agent = UnityEngine.Object.FindAnyObjectByType<AIAgent>();
            Check(ai != null && agent != null && ai.Ready, "AI agent was not initialized.");
            Check(ai.Count(BuildingTypes.SolarPanels) >= 1, "Heuristic did not build: " + ai.Status);
            Check(PlayerInfo.Instance.GetMoney == 2000f, "AI construction charged the player.");
            Check(ai.City.GetMoney < 2000f, "AI construction did not charge the AI.");
            foreach (var identity in UnityEngine.Object.FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
                if (identity.Owner == ai.City)
                    foreach (Vector3 cell in identity.Occupied)
                        Check(cell.x >= 88f && cell.x <= 152f && cell.z >= -32f && cell.z <= 32f, "AI built outside its territory.");
            if (step == 0)
            {
                Check(ai.TryBuild(BuildingTypes.WaterSilo), "AI failed to place water: " + ai.Status);
                Check(ai.TryBuild(BuildingTypes.SmallHouse), "AI failed to place a house: " + ai.Status);
                step = 1;
                return; // Building Start registers its owner on the next frame.
            }
            foreach (var identity in UnityEngine.Object.FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
                if (identity.Owner == ai.City) identity.GetComponent<CityStructure>().AdvanceOperation(10f);
            ai.City.AdvanceSimulation(10f);
            Check(ai.City.GetElectricity > 0 && ai.City.GetWater > 0, "AI buildings did not join the AI simulation.");
            Check(PlayerInfo.Instance.HousingCapacity == 0, "AI house was registered to player city.");
            SessionState.SetBool(Running, false);
            Debug.Log("CITY_AI_INTEGRATION_CHECK_PASSED");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            SessionState.SetBool(Running, false);
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }
}
