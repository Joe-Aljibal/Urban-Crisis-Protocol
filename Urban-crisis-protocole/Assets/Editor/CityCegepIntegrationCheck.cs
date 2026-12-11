using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

[InitializeOnLoad]
public static class CityCegepIntegrationCheck
{
    private const string Running = "CityCegepIntegrationCheck.Running";
    private static double started;
    static CityCegepIntegrationCheck() => EditorApplication.update += Tick;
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
        if (EditorApplication.timeSinceStartup - started < 5) return;
        try
        {
            var ui = UnityEngine.Object.FindAnyObjectByType<JackCityUI>();
            var panels = UnityEngine.Object.FindAnyObjectByType<CityGuidePanels>();
            var root = (VisualElement)typeof(JackCityUI).GetField("root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
            Check(root.Q<Button>("WorkersButton") != null && root.Q<Button>("GuideButton") != null && panels != null, "Workers and guide must be attached to the HUD.");
            typeof(CityGuidePanels).GetMethod("SetWorkers", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panels, new object[] { true });
            Check(panels.WorkersOpen && root.Q<Label>("CityToast") == null, "Workers panel must open.");
            typeof(CityGuidePanels).GetMethod("SetGuide", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panels, new object[] { true });
            Check(panels.GuideOpen && !panels.WorkersOpen, "Guide must open and close the workers panel.");
            var clock = UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
            Check(clock != null && Mathf.Abs(clock.DaytimeDuration - 900f) < .1f && Mathf.Abs(clock.NightDuration - 10f) < .1f, "Day/night durations must preserve the CEGEP settings.");
            CityEmergencyLog.Begin("cegep-test", "Test incident", Vector3.zero, -1f);
            CityEmergencyLog.Begin("cegep-test-two", "Second incident", Vector3.zero, -1f);
            Check(CityEmergencyLog.Active["cegep-test"].Group == CityEmergencyLog.Active["cegep-test-two"].Group, "Simultaneous incidents must share a group.");
            CityEmergencyLog.Spent("cegep-test", 20f);
            CityEmergencyLog.Lost("cegep-test", 7f);
            CityEmergencyLog.RecordMedicalExpense(100f);
            CityEmergencyLog.End("cegep-test-two", false);
            CityEmergencyLog.End("cegep-test", false);
            CityEmergencyLog.RecoverySpent("cegep-test", 30f);
            Check(CityEmergencyLog.History[0].RecoveryCost == 30f && CityEmergencyLog.History[0].Losses == 7f, "Crisis recovery and loss must be recorded separately.");
            var reportSave = new CitySaveData();
            CityEmergencyLog.Capture(reportSave, _ => -1);
            CityEmergencyLog.Restore(reportSave, new System.Collections.Generic.List<CityStructure>());
            Check(CityEmergencyLog.History[0].RecoveryCost == 30f && CityEmergencyLog.History[0].Losses == 7f && CityEmergencyLog.MedicalExpenses == 100f, "Crisis costs must survive save/restore.");
            var report = root.Q<VisualElement>("CrisisReportPanel");
            Check(report != null && report.style.display == DisplayStyle.Flex && report.Q<Label>().text.Contains("Bilan"), "Completed crisis report must appear.");
            Check(root.Q<ScrollView>("CityGuideTabs").contentContainer.childCount >= 8, "Guide must expose its topic tabs.");
            var manager = UnityEngine.Object.FindAnyObjectByType<BuildingManager>();
            var construction = UnityEngine.Object.FindAnyObjectByType<CityConstruction>();
            BuildingCard hut = Array.Find(construction.Cards, c => c != null && c.name == "WoodHut");
            Check(hut != null, "Wood hut card missing.");
            construction.SelectCard(hut);
            Check(manager.PlaceSelectedInBuildArea(), "Wood hut placement failed: " + manager.Status);
            var station = UnityEngine.Object.FindAnyObjectByType<HutStation>();
            Check(station != null && CityBuildingDresser.IsDressed(station.gameObject), "Wood station detailed model missing.");
            var structure = station.GetComponent<CityStructure>();
            Check(structure != null && structure.IsUnderConstruction, "Wood station must be under construction.");
            structure.AdvanceOperation(10f);
            Check(root.Q<VisualElement>("CityToast").style.display == DisplayStyle.Flex, "Construction completion should be announced.");
            structure.DestroyObject();
            foreach (var renderer in station.GetComponentsInChildren<Renderer>()) Check(!renderer.enabled, "Destroyed building model remained visible.");
            structure.Repair();
            Check(!structure.IsDestroyed, "Building repair failed.");
            SessionState.SetBool(Running, false);
            Debug.Log("CITY_CEGEP_INTEGRATION_CHECK_PASSED");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { SessionState.SetBool(Running, false); Debug.LogException(e); EditorApplication.Exit(1); }
    }
}
