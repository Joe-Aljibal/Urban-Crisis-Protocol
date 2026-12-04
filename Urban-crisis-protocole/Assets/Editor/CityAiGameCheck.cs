using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Normal game (no trainer, no evaluation episodes, real-time clock) with the model assigned in the scene.
// Checks that the trained policy drives the AI city, that it pays from the AI budget and builds on AI territory,
// and that a save/load round trip keeps AI buildings and money attached to the AI city.
// Saves go to a workspace-only directory, never to the real save slots.
//   Unity -batchmode -projectPath . -executeMethod CityAiGameCheck.Run [-aiGameDecisions 20] [-aiGameRequireModel true]
[InitializeOnLoad]
public static class CityAiGameCheck
{
    private const string Key = "CityAiGameCheck.";
    private static double started, loadStarted;
    private static int step;
    private static float savedAiMoney, savedPlayerMoney;
    private static List<string> savedAiBuildings;

    static CityAiGameCheck() { EditorApplication.update += Tick; }

    public static void Run()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-aiGameDecisions");
        SessionState.SetInt(Key + "Decisions", i >= 0 ? int.Parse(args[i + 1]) : 20);
        int r = Array.IndexOf(args, "-aiGameRequireModel");
        SessionState.SetBool(Key + "RequireModel", r < 0 || args[r + 1] != "false");
        SessionState.SetBool(Key + "Running", true);
        EditorSceneManager.OpenScene(CityAiTraining.Scene);
        EditorApplication.EnterPlaymode();
    }

    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }

    private static List<string> AiBuildings(CityData ai) => UnityEngine.Object.FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None)
        .Where(x => x != null && x.Owner == ai && x.Kind == "building")
        .Select(x => x.Card.name + "@" + Mathf.RoundToInt(x.transform.position.x) + "," + Mathf.RoundToInt(x.transform.position.z))
        .OrderBy(x => x).ToList();

    private static void Tick()
    {
        if (!SessionState.GetBool(Key + "Running", false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        try
        {
            Check(EditorApplication.timeSinceStartup - started < 900, "Game check timed out at step " + step);
            var agent = UnityEngine.Object.FindAnyObjectByType<AIAgent>();
            CityData ai = Cities.cities["AI"];
            if (step == 0)
            {
                if (agent == null || agent.Controller == null || !agent.Controller.Ready) return;
                CitySaveManager.StorageDirectoryOverride = Path.GetFullPath(Path.Combine(".utmp", "ai-game-check-" + Guid.NewGuid().ToString("N")));
                var behavior = agent.GetComponent<BehaviorParameters>();
                Check(!AIAgent.TrainerConnected && !AIAgent.ManagesEpisodes, "Normal game must run without a trainer and without training episodes.");
                bool requireModel = SessionState.GetBool(Key + "RequireModel", true);
                Check(!requireModel || behavior.Model != null, "No model is assigned to the AI city.");
                Check(behavior.BehaviorType == BehaviorType.Default, "Behavior type must stay Default.");
                Check(requireModel ? !behavior.IsInHeuristicMode() : true, "The AI city fell back to the starting strategy although a model is assigned.");
                Check(Mathf.Approximately(Time.timeScale, 1f), "Normal game must run at 1x, got " + Time.timeScale);
                Debug.Log("CITY_AI_GAME policy: " + (behavior.IsInHeuristicMode() ? "starting strategy (heuristic)" : "trained model " + behavior.Model.name));
                step = 1;
                return;
            }
            if (step == 1)
            {
                int wanted = SessionState.GetInt(Key + "Decisions", 20);
                if (agent.DecisionCount < wanted) return;
                var m = CityAiMetrics.Capture(agent.Controller);
                Debug.Log($"CITY_AI_GAME after {agent.DecisionCount} decisions ({EditorApplication.timeSinceStartup - started:F0}s real): actions [{string.Join(",", agent.ActionCounts)}], failed {agent.FailedActions}, {m}");
                Check(m.Buildings > 0, "The AI city built nothing: " + agent.Controller.Status);
                Bounds t = agent.Controller.Territory;
                foreach (var identity in UnityEngine.Object.FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
                {
                    if (identity.Owner != ai) continue;
                    foreach (Vector3 cell in identity.Occupied)
                        Check(cell.x >= t.min.x - .01f && cell.x <= t.max.x + .01f && cell.z >= t.min.z - .01f && cell.z <= t.max.z + .01f, "AI building outside AI territory: " + cell);
                    var building = identity.GetComponent<IBuilding>();
                    Check(ai.ContainsBuilding(building) && !PlayerInfo.Instance.ContainsBuilding(building), "AI building registered to the wrong city: " + identity.name);
                }
                // A direct AI purchase must be paid by the AI city only.
                float player = PlayerInfo.Instance.GetMoney, before = ai.GetMoney;
                ai.AddMoney(1000f);
                Check(agent.Controller.TryBuild(BuildingTypes.WaterSilo), "Forced AI purchase failed: " + agent.Controller.Status);
                Check(Mathf.Approximately(PlayerInfo.Instance.GetMoney, player), "An AI purchase charged the player.");
                Check(Mathf.Approximately(ai.GetMoney, before + 1000f - 25f), "An AI purchase was not charged to the AI city.");
                step = 2;
                return;
            }
            if (step == 2)
            {
                var saves = CitySaveManager.Instance;
                Check(saves != null, "Save manager missing.");
                savedAiBuildings = AiBuildings(ai);
                savedAiMoney = ai.GetMoney; savedPlayerMoney = PlayerInfo.Instance.GetMoney;
                if (!saves.Save(false)) { Check(EditorApplication.timeSinceStartup - started < 800, "Save failed: " + saves.Status); return; } // e.g. waits for a fire to finish
                string json = File.ReadAllText(Path.Combine(CitySaveManager.StorageDirectoryOverride, "urban-crisis-save.json"));
                var data = JsonUtility.FromJson<CitySaveData>(json);
                int aiInSave = data.buildings.Count(b => b.owner == "AI" && b.kind == "building");
                Check(aiInSave == savedAiBuildings.Count, $"Save holds {aiInSave} AI buildings, scene has {savedAiBuildings.Count}.");
                Check(Mathf.Approximately(data.ai.money, savedAiMoney) && Mathf.Approximately(data.player.money, savedPlayerMoney), "Saved budgets do not match.");
                // Change the live state, then load: the saved AI city must come back exactly.
                ai.AddMoney(4321f);
                Check(saves.Load(false), "Load refused: " + saves.Status);
                loadStarted = EditorApplication.timeSinceStartup;
                step = 3;
                return;
            }
            if (step == 3)
            {
                var saves = CitySaveManager.Instance;
                if (saves == null || saves.Loading) { Check(EditorApplication.timeSinceStartup - loadStarted < 60, "Load timed out."); return; }
                Check(saves.Status == "City loaded.", "Load failed: " + saves.Status);
                var restored = AiBuildings(ai);
                Check(restored.SequenceEqual(savedAiBuildings), "AI buildings differ after load:\n" + string.Join(";", savedAiBuildings) + "\n" + string.Join(";", restored));
                Check(Mathf.Abs(ai.GetMoney - savedAiMoney) < .01f, $"AI money after load {ai.GetMoney} != {savedAiMoney}");
                Check(Mathf.Abs(PlayerInfo.Instance.GetMoney - savedPlayerMoney) < .01f, "Player money changed by the load.");
                foreach (var identity in UnityEngine.Object.FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
                    if (identity.Owner == ai) Check(ai.ContainsBuilding(identity.GetComponent<IBuilding>()) && !PlayerInfo.Instance.ContainsBuilding(identity.GetComponent<IBuilding>()), "Restored AI building attached to the wrong city.");
                Debug.Log($"CITY_AI_GAME save/load OK: {restored.Count} AI buildings, AI money {ai.GetMoney:F0}, player money {PlayerInfo.Instance.GetMoney:F0}");
                step = 4;
                loadStarted = EditorApplication.timeSinceStartup;
                return;
            }
            if (step == 4)
            {
                // The reloaded AI keeps playing with the same policy.
                if (agent == null || agent.DecisionCount < 3) { Check(EditorApplication.timeSinceStartup - loadStarted < 120, "AI did not resume after load."); return; }
                var behavior = agent.GetComponent<BehaviorParameters>();
                Check(!SessionState.GetBool(Key + "RequireModel", true) || !behavior.IsInHeuristicMode(), "Policy lost after load.");
                SessionState.SetBool(Key + "Running", false);
                Debug.Log("CITY_AI_GAME_CHECK_PASSED");
                EditorApplication.Exit(0);
            }
        }
        catch (Exception ex)
        {
            SessionState.SetBool(Key + "Running", false);
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }
}
