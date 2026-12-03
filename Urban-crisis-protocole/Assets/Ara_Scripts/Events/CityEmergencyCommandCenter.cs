using UnityEngine;

// Drawn inside the existing F / Manage panel so both entry points share one UI.
public static class CityEmergencyCommandCenter
{
    private static Vector2 scroll;
    private static bool showControls;
    private static string notice = "";
    private static void Focus(Vector3 location) => Object.FindAnyObjectByType<TownCameraController>()?.FocusOnGround(location);
    private static void Card(string name, string severity, string location, int buildings, float progress, string status)
    {
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label(name + "  |  " + severity);
        GUILayout.Label("Location: " + location + "  |  Buildings affected: " + buildings);
        GUILayout.Label(progress < 0f ? "Progress: unknown" : "Phase progress: " + Mathf.RoundToInt(progress * 100f) + "%");
        GUILayout.Label(status);
    }
    private static string Coordinates(Vector3 p) => p.x.ToString("F0") + ", " + p.z.ToString("F0");
    private static void Action(string text, bool available, System.Func<bool> action)
    {
        bool previous = GUI.enabled; GUI.enabled = available;
        if (GUILayout.Button(text)) notice = action() ? "Response accepted." : "Response unavailable: check funds, station, and simulation state.";
        GUI.enabled = previous;
    }
    public static void Draw(CityFireEvent fire, Rect bounds)
    {
        GUILayout.BeginArea(bounds, GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);
        GUILayout.BeginHorizontal(); GUILayout.Label("EMERGENCY COMMAND CENTER");
        if (GUILayout.Button("Close (F)", GUILayout.Width(110))) CityFireEvent.ClosePanel();
        GUILayout.EndHorizontal();
        if (!string.IsNullOrEmpty(notice)) GUILayout.Label(notice);
        int count = 0;
        if (fire != null && fire.HasAlert)
        {
            count++; Card("FIRE", fire.Severity, Coordinates(fire.Location), fire.AffectedCount, fire.Progress, fire.Status);
            if (GUILayout.Button("Focus on fire")) Focus(fire.Location);
            bool covered = CityLifeDemo.Instance != null && CityLifeDemo.Instance.HasCoverage(fire.Location);
            GUILayout.Label("Station coverage: " + (covered ? "Yes. Fire damage halved" : "No"));
            if (fire.NeedsRepair) Action("Restore area ($" + fire.RepairCost + ")", true, fire.RepairFireDamage);
            else Action("Dispatch firefighters ($" + fire.ResponseCost + ")", fire.CanRespond, fire.DispatchFireResponse);
            GUILayout.EndVertical();
        }
        var outage = Object.FindAnyObjectByType<CityPowerOutage>();
        if (outage != null && outage.IsActive)
        {
            count++; Card("BLACKOUT", "High", "City-wide", outage.AffectedCount, outage.Progress, outage.Status);
            GUILayout.Label("Generators protect nearby buildings within 45 units.");
            Action("Dispatch power repair ($" + outage.RepairCost + ")", true, outage.DispatchRepair);
            GUILayout.EndVertical();
        }
        var disaster = CityDisasterEvent.Instance;
        if (disaster != null && disaster.HasIncident)
        {
            count++; Card(disaster.IncidentName.ToUpperInvariant(), disaster.Severity, Coordinates(disaster.Location), disaster.AffectedCount, disaster.Progress, disaster.Status);
            if (GUILayout.Button("Focus on disaster")) disaster.Focus();
            if (disaster.NeedsRepair) Action("Repair damage ($" + disaster.RepairCost + ")", true, disaster.Repair);
            else Action("Prepare response ($100)", disaster.CanRespond, disaster.DispatchResponse);
            GUILayout.EndVertical();
        }
        var raid = CityLegacyEvents.Instance;
        if (raid != null && raid.RaidRunning)
        {
            count++; Card("RAID", "High", Coordinates(raid.RaidLocation), raid.RaidTargetCount, -1f, raid.Status);
            if (GUILayout.Button("Focus on raid")) Focus(raid.RaidLocation);
            Action("Dispatch security ($100)", true, raid.DispatchSecurity);
            GUILayout.EndVertical();
        }
        if (count == 0) GUILayout.Label("No active emergencies.");
        if (CityPedestrian.InjuredCount > 0) Action("Medical aid: " + CityPedestrian.InjuredCount + " injured ($100)", true, CityPedestrian.DispatchMedicalAid);
        if (CityStructure.All.Exists(building => building != null && building.IsDestroyed))
            Action("Rebuild destroyed buildings ($150)", true, fire.RebuildDestroyedBuildings);
        GUILayout.Space(8);
        GUILayout.Label("INCIDENT HISTORY (this session)");
        if (CityEmergencyLog.History.Count == 0) GUILayout.Label("No completed incidents yet.");
        foreach (var report in CityEmergencyLog.History)
            GUILayout.Label(report.Name + ": " + report.ResidentsExposed + " residents in affected homes at start, " + report.ResidentsProtected + " within shelter/backup coverage; " + report.DamagedBuildings.Count + " buildings damaged; response $" + report.ResponseCost.ToString("F0") + "; reward $" + report.Reward.ToString("F0"));
        if (GUILayout.Button(showControls ? "Hide event controls" : "Start an event")) showControls = !showControls;
        if (showControls)
        {
            if (GUILayout.Button("Fire")) fire.StartFireEvent();
            if (GUILayout.Button("Blackout")) outage?.TriggerOutage();
            if (GUILayout.Button("Raid")) raid?.StartRaid();
            if (disaster != null)
                foreach (CityDisasterEvent.Disaster type in System.Enum.GetValues(typeof(CityDisasterEvent.Disaster)))
                    if (GUILayout.Button(type.ToString())) disaster.TryStartAtRandomBuilding(type);
            if (GUILayout.Button("Nuclear event")) raid?.LaunchBomb();
        }
        GUILayout.EndScrollView(); GUILayout.EndArea();
    }
}
