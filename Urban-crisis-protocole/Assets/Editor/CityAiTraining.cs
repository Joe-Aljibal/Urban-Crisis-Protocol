using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

// Command-line tools for the AI city: build a training player, and evaluate a policy over several games.
//   Build:    Unity -batchmode -projectPath . -executeMethod CityAiTraining.BuildTrainingPlayer -quit
//   Evaluate: Unity -batchmode -projectPath . -executeMethod CityAiTraining.Evaluate -aiEvalMode heuristic|model
//             [-aiEvalModel Assets/ML-Agents/Models/CityAI.onnx] [-aiEvalEpisodes 5] [-aiEvalOutput results/x.json]
[InitializeOnLoad]
public static class CityAiTraining
{
    public const string Scene = "Assets/Scenes/IntegratedCity.unity";
    public const string TrainingPlayer = "Builds/CityAITraining/UrbanCrisisAI.exe";
    private const string Key = "CityAiTraining.";

    public static void BuildTrainingPlayer()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { Scene },
            locationPathName = TrainingPlayer,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log("CITY_AI_BUILD " + report.summary.result + " " + report.summary.totalSize + " bytes, " + report.summary.totalErrors + " errors");
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    // Copies a trained .onnx into Assets (results/ stays untouched) and assigns it to CityConstruction.aiModel
    // in the integrated scene, so the AI city uses it in a normal game.
    //   Unity -batchmode -projectPath . -executeMethod CityAiTraining.InstallModel -aiModel results/city-ai-02/CityAI.onnx -quit
    public static void InstallModel()
    {
        string source = Arg("-aiModel", "");
        if (!File.Exists(source)) throw new FileNotFoundException("Trained model not found", source);
        string target = "Assets/ML-Agents/Models/" + Arg("-aiModelName", "CityAI") + ".onnx";
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        File.Copy(source, target, true);
        AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
        var model = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(target);
        if (model == null) throw new Exception("Imported model could not be loaded: " + target);
        var scene = EditorSceneManager.OpenScene(Scene);
        var construction = UnityEngine.Object.FindAnyObjectByType<CityConstruction>();
        if (construction == null) throw new Exception("CityConstruction not found in " + Scene);
        var serialized = new SerializedObject(construction);
        serialized.FindProperty("aiModel").objectReferenceValue = model;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Scene could not be saved.");
        AssetDatabase.SaveAssets();
        Debug.Log("CITY_AI_MODEL_INSTALLED " + target + " from " + source);
    }

    // Editor as the training environment (start mlagents-learn first, without --env). Quits when the trainer disconnects.
    public static void TrainInEditor()
    {
        SessionState.SetBool(Key + "Training", true);
        SessionState.SetBool(Key + "Connected", false);
        EditorSceneManager.OpenScene(Scene);
        EditorApplication.EnterPlaymode();
    }

    private static void TrainingTick()
    {
        if (!SessionState.GetBool(Key + "Training", false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        if (AIAgent.TrainerConnected) { SessionState.SetBool(Key + "Connected", true); return; }
        bool wasConnected = SessionState.GetBool(Key + "Connected", false);
        if (wasConnected || EditorApplication.timeSinceStartup - started > 240)
        {
            SessionState.SetBool(Key + "Training", false);
            Debug.Log(wasConnected ? "CITY_AI_TRAINING_ENDED" : "CITY_AI_TRAINING_NO_TRAINER");
            if (Application.isBatchMode) EditorApplication.Exit(wasConnected ? 0 : 1);
        }
    }

    private static string Arg(string name, string fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
    }

    public static void Evaluate()
    {
        SessionState.SetString(Key + "Mode", Arg("-aiEvalMode", "heuristic"));
        SessionState.SetString(Key + "Model", Arg("-aiEvalModel", ""));
        SessionState.SetInt(Key + "Episodes", int.Parse(Arg("-aiEvalEpisodes", "5"), CultureInfo.InvariantCulture));
        SessionState.SetFloat(Key + "TimeScale", float.Parse(Arg("-aiEvalTimeScale", "20"), CultureInfo.InvariantCulture));
        SessionState.SetString(Key + "Output", Arg("-aiEvalOutput", "results/city-ai-eval/" + Arg("-aiEvalMode", "heuristic") + ".json"));
        SessionState.SetBool(Key + "Running", true);
        EditorSceneManager.OpenScene(Scene);
        EditorApplication.EnterPlaymode();
    }

    [Serializable]
    private class Snapshot
    {
        public int episode, decision, population, capacity, working, houses, servicedHouses, businesses, staffedBusinesses, solarPanels, waterSilos, underConstruction, buildings, damaged, destroyed, disabled;
        public int power, powerUsed, water, waterUsed, failedActions, wait, house, business, solar, waterSilo, repair;
        public float money, income, expenses, net, serviceRatio, employmentRatio, score, cumulativeReward;
    }
    [Serializable] private class Report { public string mode, model; public int episodes; public float timeScale; public List<Snapshot> snapshots = new(); }

    private static double started;
    private static AIAgent agent;
    private static Report report;
    private static int completed, nextCheckpoint;

    static CityAiTraining() { EditorApplication.update += Tick; EditorApplication.update += TrainingTick; }

    private static Snapshot Capture(int episode, AIAgent source, CityAiMetrics m)
    {
        var c = source.ActionCounts;
        return new Snapshot
        {
            episode = episode, decision = source.DecisionCount, population = m.Population, capacity = m.Capacity, working = m.Working,
            houses = m.Houses, servicedHouses = m.ServicedHouses, businesses = m.Businesses, staffedBusinesses = m.StaffedBusinesses,
            solarPanels = m.SolarPanels, waterSilos = m.WaterSilos, underConstruction = m.UnderConstruction, buildings = m.Buildings, damaged = m.Damaged, destroyed = m.Destroyed, disabled = m.Disabled,
            power = m.Power, powerUsed = m.PowerUsed, water = m.Water, waterUsed = m.WaterUsed, failedActions = source.FailedActions,
            wait = c[0], house = c[1], business = c[2], solar = c[3], waterSilo = c[4], repair = c[5],
            money = m.Money, income = m.Income, expenses = m.Expenses, net = m.Net, serviceRatio = m.ServiceRatio,
            employmentRatio = m.EmploymentRatio, score = m.Score, cumulativeReward = source.GetCumulativeReward()
        };
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(Key + "Running", false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        int episodes = SessionState.GetInt(Key + "Episodes", 5);
        float scale = SessionState.GetFloat(Key + "TimeScale", 20f);
        try
        {
            if (agent == null)
            {
                var found = UnityEngine.Object.FindAnyObjectByType<AIAgent>();
                if (found == null || found.Controller == null || !found.Controller.Ready)
                {
                    if (EditorApplication.timeSinceStartup - started > 180) throw new Exception("AI agent never became ready.");
                    return;
                }
                string mode = SessionState.GetString(Key + "Mode", "heuristic");
                string modelPath = SessionState.GetString(Key + "Model", "");
                var behavior = found.GetComponent<BehaviorParameters>();
                if (mode == "model")
                {
                    var model = AssetDatabase.LoadAssetAtPath<Unity.InferenceEngine.ModelAsset>(modelPath);
                    if (model == null) throw new Exception("Model not found: " + modelPath);
                    found.SetModel(behavior.BehaviorName, model);
                    behavior.BehaviorType = BehaviorType.InferenceOnly;
                }
                else behavior.BehaviorType = BehaviorType.HeuristicOnly;
                if (AIAgent.TrainerConnected) throw new Exception("Evaluation must not run against a trainer.");
                AIAgent.EvaluationEpisodes = true;
                AIAgent.EvaluationTimeScale = scale;
                Time.captureFramerate = 60; // same frame step as ML-Agents training
                Time.timeScale = scale;
                report = new Report { mode = mode, model = modelPath, episodes = episodes, timeScale = scale };
                completed = 0; nextCheckpoint = 25;
                agent = found;
                agent.EpisodeCompleted += (a, m) =>
                {
                    report.snapshots.Add(Capture(completed, a, m));
                    Debug.Log($"CITY_AI_EVAL {report.mode} episode {completed}: reward {a.GetCumulativeReward():F2}, failed {a.FailedActions}, actions [{string.Join(",", a.ActionCounts)}], {m}");
                    completed++; nextCheckpoint = 25;
                };
                agent.EndEpisode(); // start the first evaluated game from an empty AI city
                return;
            }
            if (agent.DecisionCount >= nextCheckpoint && nextCheckpoint < AIAgent.EpisodeDecisions)
            {
                report.snapshots.Add(Capture(completed, agent, CityAiMetrics.Capture(agent.Controller)));
                nextCheckpoint += 25;
            }
            if (completed >= episodes)
            {
                string output = SessionState.GetString(Key + "Output", "results/city-ai-eval/eval.json");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
                File.WriteAllText(output, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                if (CitySaveManager.Instance != null && CitySaveManager.Instance.Status.StartsWith("Autosaved")) throw new Exception("An autosave happened during evaluation.");
                Finish(0, "CITY_AI_EVAL_DONE " + output);
                return;
            }
            double limit = 300 + episodes * (AIAgent.EpisodeDecisions * AIAgent.DecisionInterval + 20) / Mathf.Max(1f, scale) * 4;
            if (EditorApplication.timeSinceStartup - started > limit) throw new Exception($"Evaluation timed out after {completed} episodes.");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            Finish(1, "CITY_AI_EVAL_FAILED");
        }
    }

    private static void Finish(int code, string message)
    {
        SessionState.SetBool(Key + "Running", false);
        Debug.Log(message);
        if (Application.isBatchMode) EditorApplication.Exit(code);
        else EditorApplication.ExitPlaymode();
    }
}
