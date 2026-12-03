using System.Collections.Generic;
using UnityEngine;

// Connects raids and the bomb to the actual buildings anywhere on the map.
public class CityLegacyEvents : MonoBehaviour
{
    [SerializeField] private Bandit banditPrefab;
    [SerializeField] private GameObject bombPrefab;
    private BanditRaidEvent raid;
    private BombSpawner bomb;
    private Transform eventRoot;
    private Transform targetRoot;
    private Transform raidEntrance;
    private Transform bombDropPoint;
    private readonly List<Transform> activeTargets = new List<Transform>();
    public static CityLegacyEvents Instance { get; private set; }
    public bool IsReady => raid != null && bomb != null;
    public bool RaidRunning => raid != null && raid.IsRunning;
    public string Status => raid != null ? raid.Status : "Preparing legacy events...";
    public Vector3 RaidLocation => activeTargets.Count > 0 && activeTargets[0] != null ? activeTargets[0].position : Vector3.zero;
    public int RaidTargetCount => activeTargets.Count;
    public int RaidBanditCount => raid != null ? raid.BanditCount : -1;
    public CityRaidSave CaptureRaid(System.Func<CityStructure, int> indexOf)
    {
        var saved = new CityRaidSave();
        if (raid == null) return saved;
        raid.Capture(saved);
        if (!saved.active) return saved;
        foreach (var target in raid.Targets)
        {
            var structure = target.building != null ? target.building.GetComponent<CityStructure>() : null;
            saved.targets.Add(new CityRaidTargetSave { building = indexOf(structure),
                position = target.insidePoint != null ? target.insidePoint.position : Vector3.zero,
                entrance = target.approachPoints != null && target.approachPoints.Length > 0 && target.approachPoints[0] != null ? target.approachPoints[0].position : Vector3.zero,
                spawn = target.spawnPoint != null ? target.spawnPoint.position : Vector3.zero });
        }
        return saved;
    }
    public void RestoreRaid(CityRaidSave saved, IList<CityStructure> structures)
    {
        if (!saved.active) return;
        if (raid == null || raid.BanditCount != saved.banditCount) throw new System.InvalidOperationException("Raid configuration changed.");
        var targets = new List<BanditRaidEvent.MoneyBuilding>(); activeTargets.Clear();
        foreach (var item in saved.targets)
        {
            Transform building = item.building >= 0 ? structures[item.building].transform : null;
            Transform inside = Point("Building target", item.position, targetRoot);
            Transform door = Point("Building entrance", item.entrance, targetRoot);
            Transform spawn = Point("Bandit approach", item.spawn, targetRoot);
            targets.Add(new BanditRaidEvent.MoneyBuilding { building = building, approachPoints = new[] { door }, insidePoint = inside, spawnPoint = spawn });
            if (targets.Count <= raid.BanditCount && building != null) activeTargets.Add(building);
        }
        raid.Restore(saved, targets.ToArray());
    }
    public CityBombSave CaptureBomb()
    {
        var falling = FindAnyObjectByType<BombFallController>();
        if (falling == null) return new CityBombSave();
        if (!falling.Falling) throw new System.InvalidOperationException("Wait for the nuclear blast to finish before saving.");
        var body = falling.GetComponent<Rigidbody>();
        return new CityBombSave { active = true, position = falling.transform.position, rotation = falling.transform.rotation, velocity = body != null ? body.linearVelocity : Vector3.zero };
    }
    public void RestoreBomb(CityBombSave saved)
    {
        if (saved.active && (bomb == null || !bomb.RestoreFalling(saved))) throw new System.InvalidOperationException("Could not restore the falling bomb.");
    }

    private void Awake() => Instance = this;

    private void Start()
    {
        if (banditPrefab == null || bombPrefab == null) return;
        eventRoot = new GameObject("City events").transform;
        targetRoot = Point("Raid targets", Vector3.zero);
        raidEntrance = Point("Raid entrance", Vector3.zero);
        raid = eventRoot.gameObject.AddComponent<BanditRaidEvent>();
        raid.Configure(banditPrefab, raidEntrance, new BanditRaidEvent.MoneyBuilding[0]);
        bomb = eventRoot.gameObject.AddComponent<BombSpawner>();
        bombDropPoint = Point("Bomb drop point", Vector3.up * 180f);
        bombDropPoint.rotation = Quaternion.Euler(180f, 0f, 0f);
        bomb.Configure(bombPrefab, bombDropPoint);
    }

    private Transform Point(string name, Vector3 position, Transform parent = null)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(parent != null ? parent : eventRoot, false);
        point.position = position;
        return point;
    }

    public void StartRaid()
    {
        if (raid == null || raid.IsRunning) return;
        var buildings = CityStructure.All.FindAll(building => building != null && !building.IsDestroyed);
        // Randomise before assigning the finite number of bandits so every building can be targeted.
        for (int i = buildings.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            CityStructure item = buildings[i]; buildings[i] = buildings[j]; buildings[j] = item;
        }
        if (buildings.Count == 0) return;
        foreach (Transform point in targetRoot) Destroy(point.gameObject);
        activeTargets.Clear();
        var targets = new List<BanditRaidEvent.MoneyBuilding>();
        foreach (CityStructure building in buildings)
        {
            Vector3 position = building.transform.position;
            Transform inside = Point("Building target", position, targetRoot);
            Transform door = Point("Building entrance", position + Vector3.forward * 4f, targetRoot);
            Transform spawn = Point("Bandit approach", position + new Vector3(-25f, 0f, 6f), targetRoot);
            targets.Add(new BanditRaidEvent.MoneyBuilding { building = building.transform, approachPoints = new[] { door }, insidePoint = inside, spawnPoint = spawn });
            if (targets.Count <= raid.BanditCount) activeTargets.Add(building.transform);
        }
        raid.SetTargets(targets.ToArray());
        raid.StartRaid();
        if (raid.IsRunning) CityEmergencyLog.Begin("raid", "Raid", RaidLocation, 12f);
    }

    private void Update()
    {
        if (!RaidRunning) CityEmergencyLog.End("raid", false);
    }

    public void LaunchBomb()
    {
        if (bomb == null) return;
        CityStructure target = CityStructure.RandomIntact();
        if (target == null) return;
        if (raid != null && raid.IsRunning) raid.StopRaid();
        Vector3 location = target.transform.position;
        bombDropPoint.position = location + Vector3.up * 180f;
        FindAnyObjectByType<TownCameraController>()?.FocusOnGround(location);
        bomb.TrySpawn();
    }

    public bool DispatchSecurity()
    {
        if (!RaidRunning || PlayerInfo.Instance.getMoney < 100f) return false;
        PlayerInfo.Instance.addMoney(-100f);
        CityEmergencyLog.Spent("raid", 100f);
        raid.StopRaid();
        CityEmergencyLog.End("raid", true);
        return true;
    }

    public bool TryGetDanger(Vector3 point, out Vector3 center)
    {
        center = Vector3.zero;
        if (!RaidRunning) return false;
        foreach (Transform target in activeTargets)
        {
            if (target == null) continue;
            Vector3 delta = point - target.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 144f) { center = target.position; return true; }
        }
        return false;
    }

    private void OnDestroy()
    {
        CityEmergencyLog.Cancel("raid");
        if (Instance == this) Instance = null;
        if (eventRoot != null) Destroy(eventRoot.gameObject);
    }
}
