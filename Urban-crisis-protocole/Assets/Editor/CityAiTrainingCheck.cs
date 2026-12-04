using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.MLAgents;

[InitializeOnLoad]
public static class CityAiTrainingCheck
{
    private const string Running = "CityAiTrainingCheck.Running";
    private static double started;
    static CityAiTrainingCheck() { EditorApplication.update += Tick; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.EnterPlaymode();
    }
    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        try
        {
            var agent = UnityEngine.Object.FindAnyObjectByType<AIAgent>();
            if (agent != null && Academy.Instance.IsCommunicatorOn && agent.DecisionCount >= 8)
            {
                SessionState.SetBool(Running, false);
                Debug.Log("CITY_AI_TRAINING_CONNECTION_PASSED: " + agent.DecisionCount);
                EditorApplication.Exit(0);
            }
            else if (EditorApplication.timeSinceStartup - started > 150)
                throw new Exception("Trainer did not deliver eight decisions.");
        }
        catch (Exception error)
        {
            SessionState.SetBool(Running, false);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }
}
