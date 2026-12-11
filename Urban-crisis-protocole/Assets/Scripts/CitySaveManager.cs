using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Versioned, separate manual and automatic saves. Writes are atomic on the save volume.
public class CitySaveManager : MonoBehaviour
{
    public static CitySaveManager Instance { get; private set; }
    public string Status { get; private set; } = "";
    public bool Loading { get; private set; }
    public static string StorageDirectoryOverride { get; set; }
    private float nextAutosave;
    private const float AutosaveInterval = 120f;
    public static CitySaveManager Ensure()
    {
        if (Instance != null) return Instance;
        var obj = new GameObject("City save manager"); DontDestroyOnLoad(obj);
        return obj.AddComponent<CitySaveManager>();
    }
    private void Awake() { if (Instance != null && Instance != this) { Destroy(gameObject); return; } Instance = this; nextAutosave = Time.unscaledTime + AutosaveInterval; }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    private static string SaveDirectory => string.IsNullOrEmpty(StorageDirectoryOverride) ? Application.persistentDataPath : StorageDirectoryOverride;
    private static string PathFor(bool automatic) => Path.Combine(SaveDirectory, automatic ? "urban-crisis-autosave.json" : "urban-crisis-save.json");
    private static string LegacyPathFor(bool automatic) => Path.Combine(SaveDirectory, automatic ? "urban_crisis_autosave.json" : "urban_crisis_manual.json");
    public bool HasLegacySave(bool automatic) => File.Exists(LegacyPathFor(automatic));
    public bool HasSave(bool automatic) => File.Exists(PathFor(automatic)) || HasLegacySave(automatic);
    private void Update()
    {
        if (Loading || AIAgent.ControlsSimulation || SceneManager.GetActiveScene().name != "IntegratedCity" || Time.timeScale <= 0f || Time.unscaledTime < nextAutosave) return;
        nextAutosave = Time.unscaledTime + (Save(true) ? AutosaveInterval : 10f);
    }
    public bool Save(bool automatic)
    {
        if (Loading) return false;
        string temporary = null;
        try
        {
            CitySaveData data = Capture();
            string path = PathFor(automatic);
            temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Directory.CreateDirectory(SaveDirectory);
            File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
            // A scanner can briefly hold the target on Windows. Never delete the old slot as a fallback.
            for (int attempt = 0; ; attempt++)
            {
                try { if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path); break; }
                catch (IOException) when (attempt < 4) { System.Threading.Thread.Sleep(40 * (attempt + 1)); }
            }
            Status = automatic ? "Autosaved." : "Game saved.";
            return true;
        }
        catch (Exception ex) { Status = "Save unavailable: " + ex.Message; return false; }
        finally { if (temporary != null && File.Exists(temporary)) { try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }
    }
    public CitySaveData Capture()
    {
        var construction = FindAnyObjectByType<CityConstruction>();
        var life = CityLifeDemo.Instance; var scenario = CityScenario.Instance; var fire = CityFireEvent.Instance;
        var disaster = CityDisasterEvent.Instance; var outage = FindAnyObjectByType<CityPowerOutage>();
        var clock = FindAnyObjectByType<DayNightCycle>();
        if (construction == null || life == null || scenario == null || fire == null || disaster == null || outage == null || clock == null)
            throw new InvalidOperationException("the integrated city is not ready.");
        if (CityLegacyEvents.Instance == null || !CityLegacyEvents.Instance.IsReady) throw new InvalidOperationException("emergency services are still starting.");
        if (!fire.CanSnapshot) throw new InvalidOperationException("wait for this fire to reach recovery.");
        var identities = FindObjectsByType<CitySaveIdentity>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var indices = new Dictionary<CityStructure, int>();
        var data = new CitySaveData { player = PlayerInfo.Instance.CaptureEconomy(), ai = Cities.cities["AI"].CaptureEconomy(), hour = clock.GetCurrentHour(), deliveredWood = life.DeliveredWood };
        foreach (var identity in identities)
        {
            if (identity == null) continue;
            var structure = identity.GetComponent<CityStructure>();
            if (structure == null) throw new InvalidOperationException("a placed building has no condition state.");
            if (identity.Kind == "building" && identity.Card == null) throw new InvalidOperationException("a building has no catalog identity.");
            if (identity.Owner != PlayerInfo.Instance && identity.Owner != Cities.cities["AI"]) throw new InvalidOperationException("a building has an unknown owner.");
            var saved = new CityBuildingSave { kind = identity.Kind, card = identity.Card != null ? identity.Card.name : "", owner = identity.Owner == PlayerInfo.Instance ? "PLAYER" : "AI",
                position = identity.transform.position, rotation = identity.transform.rotation, scale = identity.transform.localScale, occupied = identity.Occupied };
            structure.WriteSave(saved); indices.Add(structure, data.buildings.Count); data.buildings.Add(saved);
        }
        foreach (var structure in CityStructure.All)
            if (structure != null && !indices.ContainsKey(structure)) throw new InvalidOperationException("a city structure has no save identity.");
        int Index(CityStructure structure) => structure != null && indices.TryGetValue(structure, out int i) ? i : -1;
        foreach (var resource in FindObjectsByType<StaticResource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (resource != null && !resource.IsActiveResource) data.depleted.Add(new CityResourceSave { position = resource.transform.position, type = resource.ResourceType });
        foreach (var resident in FindObjectsByType<DemoResident>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (resident != null && resident.PendingDelivery != null) data.pendingDeliveries.Add(resident.PendingDelivery);
        foreach (var collector in FindObjectsByType<SimpleResourceCollector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (collector != null && collector.PendingDelivery != null) data.pendingDeliveries.Add(collector.PendingDelivery);
        foreach (var pending in FindObjectsByType<CityPendingDelivery>(FindObjectsInactive.Include, FindObjectsSortMode.None)) pending.Capture(data.pendingDeliveries);
        data.scenario = scenario.Capture(Index); data.fire = fire.Capture(Index); data.disaster = disaster.Capture(Index); data.outage = outage.Capture();
        data.raid = CityLegacyEvents.Instance.CaptureRaid(Index); data.bomb = CityLegacyEvents.Instance.CaptureBomb();
        CityEmergencyLog.Capture(data, Index);
        Validate(data, construction);
        ValidateResources(data);
        return data;
    }
    private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
    private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
    private static bool Finite(Quaternion q) => Finite(q.x) && Finite(q.y) && Finite(q.z) && Finite(q.w);
    private static void ValidateEconomy(CityEconomySave e)
    {
        int count = Enum.GetValues(typeof(ResourceType)).Length;
        if (e == null || !Finite(e.money) || !Finite(e.research) || !Finite(e.satisfaction) || !Finite(e.simulationRemainder) ||
            e.resources == null || e.resources.Length != count || e.exploited == null || e.exploited.Length != count ||
            e.houses == null || e.businesses == null || e.electricity == null || e.water == null || e.military == null)
            throw new InvalidDataException("invalid city economy.");
        foreach (var list in new[] { e.houses, e.businesses, e.electricity, e.water, e.military })
            foreach (var type in list) if (!Enum.IsDefined(typeof(BuildingTypes), type)) throw new InvalidDataException("invalid research unlock.");
    }
    private static void ValidateIndices(List<int> indices, int count)
    {
        if (indices == null) throw new InvalidDataException("missing building references.");
        foreach (int index in indices) if (index < 0 || index >= count) throw new InvalidDataException("invalid building reference.");
    }
    private static BuildingCard FindCard(CityConstruction construction, string name)
    {
        BuildingCard found = null;
        foreach (var card in construction.Cards)
            if (card != null && card.name == name)
            {
                if (found != null && found != card) throw new InvalidDataException("ambiguous building type: " + name);
                found = card;
            }
        return found;
    }
    private static void Validate(CitySaveData data, CityConstruction construction)
    {
        if (data == null || data.version != 1 || data.buildings == null || data.buildings.Count > 10000 || data.depleted == null || data.pendingDeliveries == null ||
            data.scenario == null || data.fire == null || data.disaster == null || data.outage == null || data.raid == null || data.bomb == null || data.activeReports == null || data.reports == null || data.deliveredWood < 0 || !Finite(data.medicalExpenses) || data.medicalExpenses < 0f || !Finite(data.hour))
            throw new InvalidDataException("unsupported or incomplete save file.");
        ValidateEconomy(data.player); ValidateEconomy(data.ai);
        foreach (var b in data.buildings)
        {
            if (b == null || (b.owner != "PLAYER" && b.owner != "AI") || (b.kind != "building" && b.kind != "station" && b.kind != "shelter" && b.kind != "generator") ||
                !Finite(b.position) || !Finite(b.scale) || !Finite(b.rotation) || !Finite(b.health) || !Finite(b.operationElapsed) || !Finite(b.operationDuration) ||
                !Finite(b.repairRate) || !Finite(b.residents) || b.operation < 0 || b.operation > 2 || (b.operation != 0 && (b.operationDuration <= 0f || b.operationElapsed < 0f || b.operationElapsed > b.operationDuration)) || b.level < 1)
                throw new InvalidDataException("invalid building state.");
            if (b.kind == "building")
            {
                var card = FindCard(construction, b.card);
                if (card == null || card.completPrefab == null || card.completPrefab.GetComponent<IBuilding>() == null || b.occupied == null)
                    throw new InvalidDataException("missing building type: " + b.card);
                foreach (var point in b.occupied) if (!Finite(point)) throw new InvalidDataException("invalid occupied position.");
            }
        }
        if (data.scenario.step < 0 || data.scenario.step > 5 || data.fire.stage < 0 || data.fire.stage > 3 || data.disaster.phase < 0 || data.disaster.phase > 3 || data.disaster.type < 0 || data.disaster.type > 2 ||
            !Finite(data.fire.timer) || !Finite(data.fire.damageTimer) || !Finite(data.fire.location) || !Finite(data.fire.responsePosition) ||
            !Finite(data.disaster.timer) || !Finite(data.disaster.damageTimer) || !Finite(data.disaster.location) || !Finite(data.disaster.direction) ||
            !Finite(data.disaster.tornadoStart) || !Finite(data.disaster.tornadoEnd) || !Finite(data.outage.timer) ||
            (data.fire.hasResource && (!Finite(data.fire.resourcePosition) || !Enum.IsDefined(typeof(ResourceType), data.fire.resourceType))))
            throw new InvalidDataException("invalid emergency or scenario state.");
        int count = data.buildings.Count;
        if (data.fire.affected < -1 || data.fire.affected >= count || data.fire.responseStation < -1 || data.fire.responseStation >= count ||
            (data.fire.responseEnRoute && data.fire.responseStation < 0)) throw new InvalidDataException("invalid fire target.");
        if (data.fire.responseEnRoute && data.buildings[data.fire.responseStation].kind != "station") throw new InvalidDataException("invalid response station.");
        if (data.disaster.lightningCount < 0 || data.disaster.lightningCount > 3) throw new InvalidDataException("invalid lightning progress.");
        ValidateIndices(data.fire.damaged, count); ValidateIndices(data.disaster.damaged, count); ValidateIndices(data.scenario.fireDamage, count);
        if (data.raid.targets == null || data.raid.bandits == null || !Finite(data.raid.spawnTimer) || !Finite(data.raid.totalStolen) || (data.raid.active &&
            (CityLegacyEvents.Instance == null || data.raid.banditCount != CityLegacyEvents.Instance.RaidBanditCount || data.raid.targets.Count == 0 ||
             data.raid.spawned < 0 || data.raid.spawned > data.raid.banditCount || data.raid.remaining != data.raid.bandits.Count + data.raid.banditCount - data.raid.spawned)))
            throw new InvalidDataException("invalid raid state.");
        foreach (var target in data.raid.targets) if (target == null || target.building < -1 || target.building >= count || !Finite(target.position) || !Finite(target.entrance) || !Finite(target.spawn)) throw new InvalidDataException("invalid raid target.");
        foreach (var bandit in data.raid.bandits)
            if (bandit == null || bandit.targetIndex < 0 || bandit.targetIndex >= data.raid.targets.Count || bandit.phase < 0 || bandit.phase > 4 || bandit.waypoint < -1 || bandit.waypoint > 1 || (bandit.phase == 0 && bandit.waypoint < 0) || !Finite(bandit.wait) || !Finite(bandit.position) || !Finite(bandit.escape) || !Finite(bandit.rotation)) throw new InvalidDataException("invalid raid participant.");
        if (data.bomb.active && (!Finite(data.bomb.position) || !Finite(data.bomb.rotation) || !Finite(data.bomb.velocity))) throw new InvalidDataException("invalid bomb state.");
        foreach (var report in data.activeReports) { ValidateReport(report); ValidateIndices(report.damaged, count); if (report.destroyedBuildings != null) ValidateIndices(report.destroyedBuildings, count); }
        foreach (var report in data.reports) { ValidateReport(report); ValidateIndices(report.damaged, count); if (report.destroyedBuildings != null) ValidateIndices(report.destroyedBuildings, count); }
        foreach (var delivery in data.pendingDeliveries)
            if (delivery == null || (delivery.owner != "PLAYER" && delivery.owner != "AI") || delivery.amount <= 0 || !Enum.IsDefined(typeof(ResourceType), delivery.type))
                throw new InvalidDataException("invalid delivery.");
        foreach (var resource in data.depleted)
            if (resource == null || !Finite(resource.position) || !Enum.IsDefined(typeof(ResourceType), resource.type)) throw new InvalidDataException("invalid depleted resource.");
    }
    public bool Load(bool automatic)
    {
        if (Loading) return false;
        try
        {
            string path = PathFor(automatic);
            if (!File.Exists(path))
            {
                if (HasLegacySave(automatic)) return LoadLegacy(automatic);
                Status = automatic ? "No autosave found." : "No manual save found."; return false;
            }
            if (new FileInfo(path).Length > 50 * 1024 * 1024) throw new InvalidDataException("save file is too large.");
            var data = JsonUtility.FromJson<CitySaveData>(File.ReadAllText(path));
            var construction = FindAnyObjectByType<CityConstruction>();
            if (construction == null) throw new InvalidOperationException("open the integrated city first.");
            Validate(data, construction);
            ValidateResources(data);
            if (!Application.CanStreamedLevelBeLoaded("IntegratedCity")) throw new InvalidOperationException("the integrated scene is unavailable.");
            CitySaveData backup = Capture();
            StartCoroutine(LoadRoutine(data, backup, false)); return true;
        }
        catch (Exception ex) { Status = "Load refused: " + ex.Message; return false; }
    }
    public bool LoadLegacy(bool automatic)
    {
        if (Loading) return false;
        try
        {
            string path = LegacyPathFor(automatic);
            if (!File.Exists(path)) { Status = automatic ? "No legacy autosave found." : "No legacy manual save found."; return false; }
            if (new FileInfo(path).Length > 50 * 1024 * 1024) throw new InvalidDataException("legacy save file is too large.");
            var construction = FindAnyObjectByType<CityConstruction>();
            if (construction == null) throw new InvalidOperationException("open the integrated city first.");
            CitySaveData backup = Capture();
            if (backup.fire.stage != 0 || backup.disaster.phase != 0 || backup.outage.active || backup.raid.active || backup.bomb.active)
                throw new InvalidOperationException("wait for current emergencies to end before importing a legacy save.");
            var data = CityLegacySaveImporter.Convert(File.ReadAllText(path), construction, backup);
            Validate(data, construction);
            ValidateResources(data);
            if (!Application.CanStreamedLevelBeLoaded("IntegratedCity")) throw new InvalidOperationException("the integrated scene is unavailable.");
            StartCoroutine(LoadRoutine(data, backup, false, true)); return true;
        }
        catch (Exception ex) { Status = "Legacy load refused: " + ex.Message; return false; }
    }
    private static string ResourceKey(Vector3 p, ResourceType type) => (int)type + ":" + Mathf.RoundToInt(p.x * 1000f) + ":" + Mathf.RoundToInt(p.y * 1000f) + ":" + Mathf.RoundToInt(p.z * 1000f);
    private static void ValidateReport(CityReportSave report)
    {
        if (report == null || !Finite(report.responseCost) || !Finite(report.recoveryCost) || !Finite(report.losses) || !Finite(report.reward) || !Finite(report.duration) ||
            report.responseCost < 0f || report.recoveryCost < 0f || report.losses < 0f || report.reward < 0f || report.duration < 0f || report.maxInjured < 0 || report.group < 0)
            throw new InvalidDataException("invalid incident report.");
    }
    private static Dictionary<string, StaticResource> IndexResources()
    {
        var result = new Dictionary<string, StaticResource>();
        foreach (var resource in FindObjectsByType<StaticResource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (resource != null)
            {
                string key = ResourceKey(resource.transform.position, resource.ResourceType);
                if (result.ContainsKey(key)) result[key] = null; else result.Add(key, resource);
            }
        return result;
    }
    private static StaticResource FindResource(Dictionary<string, StaticResource> index, Vector3 position, ResourceType type) => index.TryGetValue(ResourceKey(position, type), out var resource) ? resource : null;
    private static void ValidateResources(CitySaveData data)
    {
        var resources = IndexResources();
        foreach (var resource in data.depleted)
            if (resource == null || FindResource(resources, resource.position, resource.type) == null) throw new InvalidDataException("a saved resource no longer exists in this map or is ambiguous.");
        if (data.fire.hasResource && FindResource(resources, data.fire.resourcePosition, data.fire.resourceType) == null)
            throw new InvalidDataException("the saved fire resource no longer exists in this map or is ambiguous.");
    }
    private IEnumerator LoadRoutine(CitySaveData data, CitySaveData backup, bool rollback, bool legacy = false)
    {
        Loading = true; Status = "Loading city..."; Time.timeScale = 0f;
        Cities.ResetForNewGame();
        var operation = SceneManager.LoadSceneAsync("IntegratedCity");
        while (!operation.isDone) yield return null;
        yield return null;
        yield return null;
        var structures = new List<CityStructure>();
        string failure = null;
        try
        {
            var construction = FindAnyObjectByType<CityConstruction>();
            Validate(data, construction);
            foreach (var b in data.buildings)
            {
                CityData owner = Cities.cities[b.owner];
                CityStructure structure;
                if (b.kind != "building") structure = CityLifeDemo.Instance.RestoreFacility(b, owner);
                else
                {
                    var card = FindCard(construction, b.card);
                    var obj = Instantiate(card.completPrefab, b.position, b.rotation); obj.transform.localScale = b.scale;
                    var building = obj.GetComponent<IBuilding>(); building.SetCityData(owner);
                    CityBuildingDresser.Dress(obj);
                    structure = obj.GetComponent<CityStructure>(); if (structure == null) structure = obj.AddComponent<CityStructure>();
                    structure.Configure("Construction", Color.white);
                    obj.AddComponent<CitySaveIdentity>().Configure(card, b.kind, owner, b.occupied);
                    structure.RestoreSave(b, owner); owner.StoreNewBuilding(obj, new List<Vector3>(b.occupied)); owner.RegisterBuilding(building);
                    if (obj.GetComponentInChildren<Collider>() == null)
                    {
                        Renderer renderer = obj.GetComponentInChildren<Renderer>();
                        if (renderer != null) { var collider = obj.AddComponent<BoxCollider>(); collider.center = obj.transform.InverseTransformPoint(renderer.bounds.center); Vector3 scale = obj.transform.lossyScale; collider.size = new Vector3(renderer.bounds.size.x / Mathf.Max(.001f, Mathf.Abs(scale.x)), renderer.bounds.size.y / Mathf.Max(.001f, Mathf.Abs(scale.y)), renderer.bounds.size.z / Mathf.Max(.001f, Mathf.Abs(scale.z))); if (b.destroyed) collider.enabled = false; }
                    }
                }
                structures.Add(structure);
            }
            var resources = IndexResources();
            foreach (var resource in data.depleted)
            {
                var match = FindResource(resources, resource.position, resource.type);
                if (match == null) throw new InvalidDataException("a saved resource is missing from the reloaded map.");
                match.Disable();
            }
            PlayerInfo.Instance.RestoreEconomy(data.player); Cities.cities["AI"].RestoreEconomy(data.ai);
            CityLifeDemo.Instance.RestoreDeliveredWood(data.deliveredWood);
            FindAnyObjectByType<ResearchTreeUI>()?.RefreshFromSave();
            FindAnyObjectByType<DayNightCycle>().RestoreHour(data.hour);
            CityScenario.Instance.Restore(data.scenario, structures);
            var fireTarget = data.fire.hasResource ? FindResource(resources, data.fire.resourcePosition, data.fire.resourceType) : null;
            if (data.fire.hasResource && fireTarget == null) throw new InvalidDataException("the saved fire resource is missing.");
            CityFireEvent.Instance.Restore(data.fire, structures, fireTarget);
            CityDisasterEvent.Instance.Restore(data.disaster, structures);
            FindAnyObjectByType<CityPowerOutage>().Restore(data.outage);
            CityLegacyEvents.Instance.RestoreRaid(data.raid, structures);
            CityLegacyEvents.Instance.RestoreBomb(data.bomb);
            CityEmergencyLog.Restore(data, structures);
            if (data.pendingDeliveries.Count > 0) new GameObject("Restored pending deliveries").AddComponent<CityPendingDelivery>().AddRange(data.pendingDeliveries);
            Status = legacy ? "Legacy city loaded; original save kept." : "City loaded.";
        }
        catch (Exception ex) { failure = ex.Message; Status = "Load failed: " + failure; Debug.LogException(ex); }
        if (failure != null && backup != null && !rollback)
        {
            yield return LoadRoutine(backup, null, true);
            Status = Status == "City loaded." ? "Load failed; the previous city was restored. " + failure : "Load and recovery failed: " + failure + ". " + Status;
            yield break;
        }
        nextAutosave = Time.unscaledTime + AutosaveInterval; Loading = false; Time.timeScale = 1f;
    }
}
