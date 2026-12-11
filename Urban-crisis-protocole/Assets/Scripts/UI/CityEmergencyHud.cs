using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Uses the same UI Toolkit styles as the rest of the integrated-city HUD.
public static class CityEmergencyHud
{
    private static Vector2 scrollPosition;
    private static Label Text(string text, string style = "hud-copy")
    {
        var label = new Label(text); label.AddToClassList(style); return label;
    }
    private static Button Button(string text, Action action, bool enabled = true)
    {
        var button = new Button(action) { text = text, tooltip = enabled ? "" : "Unavailable: check funds and incident status." }; button.AddToClassList("hud-action"); button.SetEnabled(enabled); return button;
    }
    private static VisualElement Card(ScrollView scroll, string title, string details, string status, string detailName = null)
    {
        var card = new VisualElement(); card.AddToClassList("emergency-card");
        card.Add(Text(title, "emergency-card-title")); var detail = Text(details); detail.name = detailName; card.Add(detail); card.Add(Text(status)); scroll.Add(card); return card;
    }
    private static void Response(VisualElement card, string label, Action action, string reason)
    {
        card.Add(Button(label, action, string.IsNullOrEmpty(reason)));
        if (!string.IsNullOrEmpty(reason)) card.Add(Text("! " + reason));
    }
    private static string At(Vector3 p) => $"{p.x:F0}, {p.z:F0}";
    private static void Focus(Vector3 p) => UnityEngine.Object.FindAnyObjectByType<TownCameraController>()?.FocusOnGround(p);
    public static void Refresh(VisualElement root)
    {
        var fire = CityFireEvent.Instance; var outage = UnityEngine.Object.FindAnyObjectByType<CityPowerOutage>();
        var disaster = CityDisasterEvent.Instance; var raid = CityLegacyEvents.Instance;
        bool station = CityLifeDemo.Instance != null && CityLifeDemo.Instance.FindStation() != null;
        string signature = string.Join("|", fire != null && fire.HasAlert, fire?.Severity, fire?.Status, fire?.CanRespond, fire?.AffectedCount,
            outage != null && outage.IsActive, outage?.Status, outage?.AffectedCount, disaster != null && disaster.HasIncident,
            disaster?.Severity, disaster?.Status, disaster?.CanRespond, disaster?.AffectedCount, raid != null && raid.RaidRunning, raid?.Status,
            PlayerInfo.Instance.GetMoney >= 50, PlayerInfo.Instance.GetMoney >= 100, PlayerInfo.Instance.GetMoney >= 150,
            fire != null && PlayerInfo.Instance.GetMoney >= fire.ResponseCost, fire != null && PlayerInfo.Instance.GetMoney >= fire.RepairCost,
            outage != null && PlayerInfo.Instance.GetMoney >= outage.RepairCost, disaster != null && PlayerInfo.Instance.GetMoney >= disaster.RepairCost,
            station, fire != null && CityLifeDemo.Instance != null && CityLifeDemo.Instance.HasCoverage(fire.Location),
            CityStructure.All.Exists(b => b != null && b.District == "Emergency services" && b.Condition > .5f),
            Time.timeScale <= 0f, CityPedestrian.InjuredCount, CityEmergencyLog.History.Count,
            CityStructure.All.Exists(b => b != null && b.IsDestroyed));
        if (!(root.userData is string prior) || prior != signature)
        { root.userData = signature; Rebuild(root); }
        if (fire != null && fire.HasAlert) SetDetail(root, "FireDetails", $"Location {At(fire.Location)} · {fire.AffectedCount} buildings · phase {fire.Progress * 100f:F0}%");
        if (outage != null && outage.IsActive) SetDetail(root, "OutageDetails", $"City-wide · {outage.AffectedCount} buildings · phase {outage.Progress * 100f:F0}%");
        if (disaster != null && disaster.HasIncident) SetDetail(root, "DisasterDetails", $"Location {At(disaster.Location)} · {disaster.AffectedCount} buildings · phase {disaster.Progress * 100f:F0}%");
    }
    private static void SetDetail(VisualElement root, string name, string text) { var label = root.Q<Label>(name); if (label != null) label.text = text; }
    public static void Rebuild(VisualElement root)
    {
        var previous = root.Q<ScrollView>("EmergencyScroll");
        if (previous != null) scrollPosition = previous.scrollOffset;
        Vector2 restoreScroll = scrollPosition;
        string focusedText = null;
        if (root.panel != null && root.panel.focusController.focusedElement is Button focused)
            for (VisualElement item = focused; item != null; item = item.parent)
                if (item == root) { focusedText = focused.text; break; }
        root.Clear();
        root.Add(Text("EMERGENCY CENTER", "hud-heading"));
        root.Add(Button("Close (F)", CityFireEvent.ClosePanel));
        var scroll = new ScrollView { name = "EmergencyScroll" }; scroll.AddToClassList("emergency-scroll"); root.Add(scroll);
        int count = 0;
        var fire = CityFireEvent.Instance;
        if (fire != null && fire.HasAlert)
        {
            count++;
            var card = Card(scroll, "FIRE · " + fire.Severity, $"Location {At(fire.Location)} · {fire.AffectedCount} buildings · phase {fire.Progress * 100f:F0}%", fire.Status, "FireDetails");
            bool covered = CityLifeDemo.Instance != null && CityLifeDemo.Instance.HasCoverage(fire.Location);
            card.Add(Text(covered ? "Fire station coverage: active" : "Fire station coverage: none"));
            card.Add(Button("Focus on fire", () => Focus(fire.Location)));
            if (fire.NeedsRepair) Response(card, $"Restore area (${fire.RepairCost:F0})", () => fire.RepairFireDamage(), PlayerInfo.Instance.GetMoney < fire.RepairCost ? $"Need ${fire.RepairCost:F0}." : null);
            else
            {
                var reasons = new List<string>();
                if (Time.timeScale <= 0f) reasons.Add("Resume the simulation first.");
                if (!fire.CanRespond) reasons.Add("A fire response is already underway or unavailable.");
                if (CityLifeDemo.Instance != null && CityLifeDemo.Instance.FindStation() == null) reasons.Add("Need a completed, operational fire station.");
                if (PlayerInfo.Instance.GetMoney < fire.ResponseCost) reasons.Add($"Need ${fire.ResponseCost:F0}.");
                Response(card, $"Dispatch firefighters (${fire.ResponseCost:F0})", () => fire.DispatchFireResponse(), reasons.Count == 0 ? null : string.Join(" ", reasons));
            }
        }
        var outage = UnityEngine.Object.FindAnyObjectByType<CityPowerOutage>();
        if (outage != null && outage.IsActive)
        {
            count++;
            var card = Card(scroll, "BLACKOUT · HIGH", $"City-wide · {outage.AffectedCount} buildings · phase {outage.Progress * 100f:F0}%", outage.Status, "OutageDetails");
            Response(card, $"Dispatch repair (${outage.RepairCost:F0})", () => outage.DispatchRepair(), PlayerInfo.Instance.GetMoney < outage.RepairCost ? $"Need ${outage.RepairCost:F0}." : null);
        }
        var disaster = CityDisasterEvent.Instance;
        if (disaster != null && disaster.HasIncident)
        {
            count++;
            var card = Card(scroll, disaster.IncidentName.ToUpperInvariant() + " · " + disaster.Severity, $"Location {At(disaster.Location)} · {disaster.AffectedCount} buildings · phase {disaster.Progress * 100f:F0}%", disaster.Status, "DisasterDetails");
            card.Add(Button("Focus on disaster", disaster.Focus));
            if (disaster.NeedsRepair) Response(card, $"Repair damage (${disaster.RepairCost:F0})", () => disaster.Repair(), PlayerInfo.Instance.GetMoney < disaster.RepairCost ? $"Need ${disaster.RepairCost:F0}." : null);
            else Response(card, "Prepare response ($100)", () => disaster.DispatchResponse(), !disaster.CanRespond ? "Response already prepared or unavailable." : PlayerInfo.Instance.GetMoney < 100 ? "Need $100." : null);
        }
        var raid = CityLegacyEvents.Instance;
        if (raid != null && raid.RaidRunning)
        {
            count++;
            var card = Card(scroll, "RAID · HIGH", $"Location {At(raid.RaidLocation)} · {raid.RaidTargetCount} targets", raid.Status);
            card.Add(Button("Focus on raid", () => Focus(raid.RaidLocation)));
            Response(card, "Dispatch security ($100)", () => raid.DispatchSecurity(), PlayerInfo.Instance.GetMoney < 100 ? "Need $100." : null);
        }
        if (count == 0) scroll.Add(Text("No active emergencies."));
        if (CityPedestrian.InjuredCount > 0)
        {
            bool hasStation = CityStructure.All.Exists(b => b != null && b.District == "Emergency services" && b.Condition > .5f);
            string reason = !hasStation ? "Need an emergency station above 50% condition." : PlayerInfo.Instance.GetMoney < 100 ? "Need $100." : null;
            var card = Card(scroll, "MEDICAL AID", CityPedestrian.InjuredCount + " injured", "Treat injured pedestrians.");
            Response(card, "Dispatch medical aid ($100)", () => CityPedestrian.DispatchMedicalAid(), reason);
        }
        if (fire != null && CityStructure.All.Exists(b => b != null && b.IsDestroyed))
            Response(scroll, "Rebuild destroyed buildings ($150)", () => fire.RebuildDestroyedBuildings(), PlayerInfo.Instance.GetMoney < 150 ? "Need $150." : null);
        scroll.Add(Text("INCIDENT HISTORY · THIS SESSION", "hud-heading"));
        if (CityEmergencyLog.History.Count == 0) scroll.Add(Text("No completed incidents yet."));
        foreach (var report in CityEmergencyLog.History)
            scroll.Add(Text($"{report.Name}: {report.ResidentsExposed} residents in affected homes at start; {report.ResidentsProtected} in shelter/backup coverage; {report.DamagedBuildings.Count} buildings damaged ({report.DestroyedBuildings.Count} destroyed); response ${report.ResponseCost:F0}; recovery ${report.RecoveryCost:F0}; losses ${report.Losses:F0}; reward ${report.Reward:F0}."));
        scroll.schedule.Execute(() =>
        {
            scroll.scrollOffset = restoreScroll;
            if (!string.IsNullOrEmpty(focusedText))
                foreach (var candidate in root.Query<Button>().ToList()) if (candidate.text == focusedText && candidate.enabledInHierarchy) { candidate.Focus(); break; }
        });
    }
}
