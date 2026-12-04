using System;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

// Learned part of the AI city: every DecisionInterval seconds the policy chooses WHAT to build (or to wait).
// It can also repair its damaged buildings after a crisis.
// Rule-based parts it relies on: AiController picks the site inside the AI territory and the repair target, CityData runs the economy,
// prices are paid from the AI city's own budget, and unaffordable or locked buildings are masked out.
public class AIAgent : Agent
{
    public const int ObservationSize = 20;
    public const int ActionCount = 6;          // 0 wait, 1 house, 2 business, 3 solar panel, 4 water silo, 5 repair
    public const int RepairAction = 5;
    public const int EpisodeDecisions = 100;   // ~13 minutes of game time per training episode
    public const float DecisionInterval = 8f;
    public const float FailedActionPenalty = .05f;
    private static readonly BuildingTypes[] Buildings = { BuildingTypes.SmallHouse, BuildingTypes.GasStation, BuildingTypes.SolarPanels, BuildingTypes.WaterSilo };

    // Evaluation sessions reuse the episode loop without a Python trainer.
    public static bool EvaluationEpisodes;
    public static float EvaluationTimeScale;
    public static bool TrainerConnected => Academy.IsInitialized && Academy.Instance.IsCommunicatorOn;
    public static bool ManagesEpisodes => TrainerConnected || EvaluationEpisodes;
    // While episodes are managed, the world clock leaves Time.timeScale alone and autosaves are suspended,
    // so throwaway training cities never overwrite a real save.
    public static bool ControlsSimulation => ManagesEpisodes;

    public event Action<AIAgent, CityAiMetrics> EpisodeCompleted;

    private AiController controller;
    private float nextDecision;
    private int decisions;
    private float previousScore;
    private bool lastActionFailed;
    public int DecisionCount => decisions;
    public int FailedActions { get; private set; }
    public int[] ActionCounts { get; } = new int[ActionCount];
    public AiController Controller => controller;
    public void Configure(AiController placement) => controller = placement;

    // Evaluation runs (editor command line -aiEvalMode) never connect to a trainer, even if one is running.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        EvaluationEpisodes = false;
        EvaluationTimeScale = 0f;
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-aiEvalMode") >= 0) CommunicatorFactory.Enabled = false;
    }

    public override void OnEpisodeBegin()
    {
        decisions = 0;
        nextDecision = 12f;
        lastActionFailed = false;
        FailedActions = 0;
        Array.Clear(ActionCounts, 0, ActionCount);
        // Only training/evaluation episodes wipe the AI city; a normal game keeps it.
        if (controller != null && ManagesEpisodes) controller.ResetCity();
        previousScore = 0f;
    }

    private void FixedUpdate()
    {
        if (controller == null || !controller.Ready || (CitySaveManager.Instance != null && CitySaveManager.Instance.Loading)) return;
        nextDecision -= Time.fixedDeltaTime;
        if (nextDecision > 0f) return;
        nextDecision = DecisionInterval;
        // The previous action is rewarded by how much the city improved since, once construction had time to finish.
        CityAiMetrics metrics = CityAiMetrics.Capture(controller);
        float score = metrics.Score;
        AddReward(score - previousScore);
        previousScore = score;
        if (ManagesEpisodes && decisions >= EpisodeDecisions)
        {
            EpisodeCompleted?.Invoke(this, metrics);
            if (TrainerConnected) Debug.Log($"CITY_AI_EPISODE reward={GetCumulativeReward():F2} failed={FailedActions} actions=[{string.Join(",", ActionCounts)}] {metrics}");
            EndEpisode();
            return;
        }
        RequestDecision();
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        CityAiMetrics m = CityAiMetrics.Capture(controller);
        sensor.AddObservation(Mathf.Clamp(m.Money / 2000f, -2f, 10f));
        sensor.AddObservation(Mathf.Clamp(m.Population / 50f, 0f, 10f));
        sensor.AddObservation(Mathf.Clamp(m.Capacity / 50f, 0f, 10f));
        sensor.AddObservation(Mathf.Clamp(m.Working / 50f, 0f, 10f));
        sensor.AddObservation(Mathf.Clamp((m.Power - m.PowerUsed) / 50f, -5f, 10f));
        sensor.AddObservation(Mathf.Clamp(m.Power / 100f, 0f, 10f));
        sensor.AddObservation(Mathf.Clamp((m.Water - m.WaterUsed) / 50f, -5f, 10f));
        sensor.AddObservation(Mathf.Clamp(m.Water / 100f, 0f, 10f));
        sensor.AddObservation(Mathf.Clamp(m.Net / 100f, -5f, 5f));
        sensor.AddObservation(m.Houses / 20f);
        sensor.AddObservation(m.Businesses / 20f);
        sensor.AddObservation(m.SolarPanels / 20f);
        sensor.AddObservation(m.WaterSilos / 20f);
        sensor.AddObservation(m.ServiceRatio);
        sensor.AddObservation(m.StaffedRatio);
        sensor.AddObservation(m.EmploymentRatio);
        sensor.AddObservation(m.UnderConstruction / 5f);
        sensor.AddObservation(lastActionFailed ? 1f : 0f);
        sensor.AddObservation(m.Damaged / 10f);
        sensor.AddObservation(m.Destroyed / 10f);
    }

    // Unaffordable or locked buildings cannot be chosen: the AI spends only its own city's money.
    public override void WriteDiscreteActionMask(IDiscreteActionMask actionMask)
    {
        if (controller == null) return;
        for (int i = 0; i < Buildings.Length; i++)
            actionMask.SetActionEnabled(0, i + 1, controller.IsUnlocked(Buildings[i]) && controller.CanAfford(Buildings[i]));
        actionMask.SetActionEnabled(0, RepairAction, controller.CanRepair());
    }

    public override void OnActionReceived(ActionBuffers actions)
    {
        int action = Mathf.Clamp(actions.DiscreteActions[0], 0, ActionCount - 1);
        decisions++;
        ActionCounts[action]++;
        bool placed = action == 0 || (action == RepairAction ? controller.TryRepair() : controller.TryBuild(Buildings[action - 1]));
        lastActionFailed = !placed;
        if (!placed) { FailedActions++; AddReward(-FailedActionPenalty); }
    }

    // Starting strategy (rule-based). Used when no model is assigned and no trainer is connected.
    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var city = controller.City;
        int houses = controller.Count(BuildingTypes.SmallHouse);
        int power = controller.Count(BuildingTypes.SolarPanels);
        int water = controller.Count(BuildingTypes.WaterSilo);
        int shops = controller.Count(BuildingTypes.GasStation);
        int action = 0;
        if (power < 2) action = 3;
        else if (water < 1) action = 4;
        else if (houses < 1) action = 1;
        else if (shops < 1) action = 2;
        else if (city.GetPopulation > 0 && city.GetMoney > 1200f && houses < 5 && city.GetAvailableElectricity >= 6 && city.GetAvailableWater >= 5) action = 1;
        var discrete = actionsOut.DiscreteActions;
        discrete[0] = action;
    }
}
