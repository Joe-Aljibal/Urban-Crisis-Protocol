using System.Collections.Generic;
using UnityEngine;
using System;

// Session-only incident history. Counts residents exposed at the start, not casualties.
public static class CityEmergencyLog
{
    public sealed class Report
    {
        public string Name;
        public int ResidentsExposed, ResidentsProtected;
        public float ResponseCost, Reward;
        public readonly HashSet<CityStructure> DamagedBuildings = new HashSet<CityStructure>();
        public bool Prepared;
    }
    private static readonly Dictionary<string, Report> active = new Dictionary<string, Report>();
    private static readonly List<Report> history = new List<Report>();
    public static IReadOnlyList<Report> History => history;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { active.Clear(); history.Clear(); }

    public static void Begin(string id, string name, Vector3 position, float radius)
    {
        if (active.ContainsKey(id)) return;
        var report = new Report { Name = name };
        foreach (CityStructure building in CityStructure.All)
        {
            if (building == null || building.IsDestroyed) continue;
            Vector3 offset = building.transform.position - position; offset.y = 0f;
            if (radius >= 0f && offset.sqrMagnitude > radius * radius) continue;
            House house = building.GetComponent<House>();
            if (house == null) continue;
            report.ResidentsExposed += house.Residents;
            bool protectedHouse = id == "outage" ? CityPreparednessFacility.HasBackup(house) :
                id == "disaster" && (name == "Tornado" || name == "Thunderstorm") && CityPreparednessFacility.HasShelter(house.transform.position);
            if (protectedHouse) report.ResidentsProtected += house.Residents;
        }
        report.Prepared = id == "fire" ? CityLifeDemo.Instance != null && CityLifeDemo.Instance.HasCoverage(position) : report.ResidentsProtected > 0;
        active.Add(id, report);
    }
    public static void Spent(string id, float amount) { if (active.TryGetValue(id, out var report)) report.ResponseCost += amount; }
    public static void Damaged(string id, CityStructure building) { if (building != null && active.TryGetValue(id, out var report)) report.DamagedBuildings.Add(building); }
    public static void Cancel(string id) => active.Remove(id);
    private static CityReportSave WriteReport(string id, Report report, Func<CityStructure, int> indexOf)
    {
        var saved = new CityReportSave { id = id, name = report.Name, exposed = report.ResidentsExposed, protectedResidents = report.ResidentsProtected,
            responseCost = report.ResponseCost, reward = report.Reward, prepared = report.Prepared };
        foreach (var building in report.DamagedBuildings) { int index = indexOf(building); if (index >= 0) saved.damaged.Add(index); }
        return saved;
    }
    public static void Capture(CitySaveData data, Func<CityStructure, int> indexOf)
    {
        foreach (var entry in active) data.activeReports.Add(WriteReport(entry.Key, entry.Value, indexOf));
        foreach (var report in history) data.reports.Add(WriteReport("", report, indexOf));
    }
    private static Report ReadReport(CityReportSave saved, IList<CityStructure> structures)
    {
        var report = new Report { Name = saved.name, ResidentsExposed = saved.exposed, ResidentsProtected = saved.protectedResidents,
            ResponseCost = saved.responseCost, Reward = saved.reward, Prepared = saved.prepared };
        foreach (int i in saved.damaged) if (i >= 0 && i < structures.Count && structures[i] != null) report.DamagedBuildings.Add(structures[i]);
        return report;
    }
    public static void Restore(CitySaveData data, IList<CityStructure> structures)
    {
        active.Clear(); history.Clear();
        foreach (var report in data.activeReports) if (!string.IsNullOrEmpty(report.id)) active[report.id] = ReadReport(report, structures);
        foreach (var report in data.reports) history.Add(ReadReport(report, structures));
    }
    public static void End(string id, bool responseSucceeded)
    {
        if (!active.TryGetValue(id, out var report)) return;
        active.Remove(id);
        if (report.Prepared && responseSucceeded && PlayerInfo.Instance != null)
        {
            report.Reward = 50f;
            PlayerInfo.Instance.AddMoney(report.Reward);
        }
        history.Insert(0, report);
        if (history.Count > 30) history.RemoveAt(history.Count - 1);
    }
}
