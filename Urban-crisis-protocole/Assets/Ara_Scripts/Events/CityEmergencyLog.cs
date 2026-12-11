using System.Collections.Generic;
using UnityEngine;
using System;

// Session-only incident history. Counts residents exposed at the start, not casualties.
public static class CityEmergencyLog
{
    public sealed class Report
    {
        public string Name;
        public string Id;
        public int ResidentsExposed, ResidentsProtected, MaxInjured, Group;
        public float ResponseCost, RecoveryCost, Losses, Reward, Duration;
        internal float StartedAt;
        public readonly HashSet<CityStructure> DamagedBuildings = new HashSet<CityStructure>();
        public readonly HashSet<CityStructure> DestroyedBuildings = new HashSet<CityStructure>();
        public bool Prepared;
    }
    private static readonly Dictionary<string, Report> active = new Dictionary<string, Report>();
    private static readonly List<Report> history = new List<Report>();
    public static IReadOnlyList<Report> History => history;
    public static IReadOnlyDictionary<string, Report> Active => active;
    public static event Action<Report> ReportFinished;
    public static float MedicalExpenses { get; private set; }
    private static int nextGroup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { active.Clear(); history.Clear(); MedicalExpenses = 0f; nextGroup = 0; }

    public static void Begin(string id, string name, Vector3 position, float radius)
    {
        if (active.ContainsKey(id)) return;
        int group = 0;
        foreach (var ongoing in active.Values) { group = ongoing.Group; break; }
        if (group == 0) group = ++nextGroup;
        var report = new Report { Id = id, Name = name, StartedAt = Time.time, Group = group, MaxInjured = CityPedestrian.InjuredCount };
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
    public static void RecordMedicalExpense(float amount) { if (amount > 0f) MedicalExpenses += amount; }
    public static void ObserveInjuries()
    {
        if (active.Count == 0) return;
        int count = CityPedestrian.InjuredCount;
        foreach (var report in active.Values) report.MaxInjured = Mathf.Max(report.MaxInjured, count);
    }
    public static void Lost(string id, float amount) { if (amount > 0f && active.TryGetValue(id, out var report)) report.Losses += amount; }
    // Recovery actions occur after End; attribute them to the latest incident of that type.
    public static void RecoverySpent(string id, float amount)
    {
        if (amount <= 0f) return;
        if (active.TryGetValue(id, out var report)) { report.RecoveryCost += amount; return; }
        foreach (var previous in history)
            if (previous.Id == id || (string.IsNullOrEmpty(previous.Id) &&
                ((id == "fire" && previous.Name == "Fire") || (id == "disaster" && (previous.Name == "Tornado" || previous.Name == "Earthquake" || previous.Name == "Thunderstorm")))))
            { previous.RecoveryCost += amount; return; }
    }
    public static void RepairBuilding(CityStructure building, float amount)
    {
        if (building == null || amount <= 0f) return;
        foreach (var report in active.Values)
            if (report.DamagedBuildings.Contains(building)) { report.RecoveryCost += amount; return; }
        foreach (var report in history)
            if (report.DamagedBuildings.Contains(building)) { report.RecoveryCost += amount; return; }
    }
    public static void Damaged(string id, CityStructure building)
    {
        if (building == null || !active.TryGetValue(id, out var report)) return;
        report.DamagedBuildings.Add(building);
        if (building.IsDestroyed) report.DestroyedBuildings.Add(building);
    }
    public static void Cancel(string id) => active.Remove(id);
    private static CityReportSave WriteReport(string id, Report report, Func<CityStructure, int> indexOf, bool ongoing)
    {
        var saved = new CityReportSave { id = id, name = report.Name, exposed = report.ResidentsExposed, protectedResidents = report.ResidentsProtected,
            responseCost = report.ResponseCost, recoveryCost = report.RecoveryCost, losses = report.Losses, reward = report.Reward, prepared = report.Prepared,
            duration = ongoing ? Mathf.Max(0f, Time.time - report.StartedAt) : report.Duration, maxInjured = report.MaxInjured, group = report.Group };
        foreach (var building in report.DamagedBuildings) { int index = indexOf(building); if (index >= 0) saved.damaged.Add(index); }
        foreach (var building in report.DestroyedBuildings) { int index = indexOf(building); if (index >= 0) saved.destroyedBuildings.Add(index); }
        return saved;
    }
    public static void Capture(CitySaveData data, Func<CityStructure, int> indexOf)
    {
        data.medicalExpenses = MedicalExpenses;
        foreach (var entry in active) data.activeReports.Add(WriteReport(entry.Key, entry.Value, indexOf, true));
        foreach (var report in history) data.reports.Add(WriteReport(report.Id, report, indexOf, false));
    }
    private static Report ReadReport(CityReportSave saved, IList<CityStructure> structures)
    {
        var report = new Report { Id = saved.id, Name = saved.name, ResidentsExposed = saved.exposed, ResidentsProtected = saved.protectedResidents,
            ResponseCost = saved.responseCost, RecoveryCost = saved.recoveryCost, Losses = saved.losses, Reward = saved.reward, Prepared = saved.prepared,
            Duration = saved.duration, StartedAt = Time.time - saved.duration, MaxInjured = saved.maxInjured, Group = saved.group };
        foreach (int i in saved.damaged) if (i >= 0 && i < structures.Count && structures[i] != null) report.DamagedBuildings.Add(structures[i]);
        if (saved.destroyedBuildings != null)
            foreach (int i in saved.destroyedBuildings) if (i >= 0 && i < structures.Count && structures[i] != null) report.DestroyedBuildings.Add(structures[i]);
        return report;
    }
    public static void Restore(CitySaveData data, IList<CityStructure> structures)
    {
        active.Clear(); history.Clear(); MedicalExpenses = data.medicalExpenses; nextGroup = 0;
        foreach (var report in data.activeReports) if (!string.IsNullOrEmpty(report.id)) active[report.id] = ReadReport(report, structures);
        foreach (var report in data.reports) history.Add(ReadReport(report, structures));
        foreach (var report in active.Values) nextGroup = Mathf.Max(nextGroup, report.Group);
        foreach (var report in history) nextGroup = Mathf.Max(nextGroup, report.Group);
    }
    public static void End(string id, bool responseSucceeded)
    {
        if (!active.TryGetValue(id, out var report)) return;
        report.Duration = Mathf.Max(0f, Time.time - report.StartedAt);
        active.Remove(id);
        if (report.Prepared && responseSucceeded && PlayerInfo.Instance != null)
        {
            report.Reward = 50f;
            PlayerInfo.Instance.AddMoney(report.Reward);
        }
        history.Insert(0, report);
        if (history.Count > 30) history.RemoveAt(history.Count - 1);
        ReportFinished?.Invoke(report);
    }
}
