using System.Collections.Generic;
using System.Collections;
using UnityEngine;

// Natural disasters run independently of the existing fire and blackout events.
public class CityDisasterEvent : MonoBehaviour
{
    private enum Phase { Waiting, Warning, Active, Recovery }
    public enum Disaster { Earthquake, Tornado, Thunderstorm }

    [SerializeField] private float initialDelay = 110f;
    [SerializeField] private float warningTime = 2f;
    [SerializeField] private float activeTime = 25f;
    [SerializeField] private float cooldown = 180f;
    [SerializeField] private float dangerRadius = 15f;
    [SerializeField] private float repairCost = 150f;
    [SerializeField] private GameObject tornadoPrefab;
    private Vector3 tornadoStart;
    private Vector3 tornadoEnd;
    private Vector3 tornadoScale;
    public int LightningStrikeCount { get; private set; }
    private readonly List<CityStructure> damaged = new List<CityStructure>();
    private Phase phase;
    private Disaster disaster;
    private float timer;
    private float damageTimer;
    private Vector3 location;
    private Vector3 direction;
    private GameObject effect;
    private bool mitigated;
    public bool CanRespond => (phase == Phase.Warning || phase == Phase.Active) && !mitigated;
    public float ExposureMultiplier => mitigated ? 0.25f : 1f;
    private TownCameraController townCamera;

    public static CityDisasterEvent Instance { get; private set; }
    public bool HasIncident => phase != Phase.Waiting;
    public bool NeedsRepair => phase == Phase.Recovery;
    public float RepairCost => repairCost;
    public string Status { get; private set; } = "No natural disaster.";
    public Vector3 Location => location;
    public string IncidentName => disaster.ToString();
    public bool IsStorm => (phase == Phase.Warning || phase == Phase.Active) && (disaster == Disaster.Tornado || disaster == Disaster.Thunderstorm);
    public string Severity => phase == Phase.Warning ? "Warning" : phase == Phase.Active ? "High" : "Recovery";
    public float Progress => phase == Phase.Warning ? 1f - Mathf.Clamp01(timer / Mathf.Max(.1f, warningTime)) : phase == Phase.Active ? 1f - Mathf.Clamp01(timer / Mathf.Max(.1f, activeTime)) : 1f;
    public int AffectedCount => damaged.Count;
    public CityDisasterSave Capture(System.Func<CityStructure, int> indexOf)
    {
        var saved = new CityDisasterSave { phase = (int)phase, type = (int)disaster, timer = timer, damageTimer = damageTimer,
            mitigated = mitigated, location = location, direction = direction, tornadoStart = tornadoStart, tornadoEnd = tornadoEnd,
            lightningCount = LightningStrikeCount, status = Status };
        foreach (var building in damaged) { int index = indexOf(building); if (index >= 0) saved.damaged.Add(index); }
        return saved;
    }
    public void Restore(CityDisasterSave saved, IList<CityStructure> structures)
    {
        disaster = (Disaster)saved.type; direction = saved.direction;
        location = disaster == Disaster.Tornado && saved.phase == (int)Phase.Active ? saved.tornadoStart + direction * 25f : saved.location;
        mitigated = saved.mitigated;
        phase = (Phase)saved.phase;
        if (phase == Phase.Active)
        {
            BeginDisaster(true);
            location = saved.location; tornadoStart = saved.tornadoStart; tornadoEnd = saved.tornadoEnd;
            if (effect != null) effect.transform.position = location;
        }
        damaged.Clear();
        foreach (int index in saved.damaged) if (index >= 0 && index < structures.Count && structures[index] != null) damaged.Add(structures[index]);
        phase = (Phase)saved.phase; timer = saved.timer; damageTimer = saved.damageTimer; LightningStrikeCount = saved.lightningCount;
        Status = saved.status ?? "";
        if (phase == Phase.Warning || phase == Phase.Active) CityEmergencyLog.Begin("disaster", disaster.ToString(), location, dangerRadius);
        if (phase == Phase.Active && disaster == Disaster.Thunderstorm && LightningStrikeCount < 3) StartCoroutine(LightningStrikes(LightningStrikeCount));
    }

    private void Awake()
    {
        Instance = this;
        timer = initialDelay;
    }

    private void Start() => townCamera = FindFirstObjectByType<TownCameraController>();

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f) return;
        timer -= deltaTime;
        if (phase == Phase.Recovery)
        {
            // Recovery must never block future disasters: it ends once the damaged buildings are repaired
            // (one by one or with the repair button) or when the cooldown runs out.
            damaged.RemoveAll(building => building == null || (!building.IsDamaged && !building.IsRepairing));
            if (damaged.Count == 0 || timer <= 0f)
            {
                Status = damaged.Count == 0 ? "Disaster recovery complete." : "The city moved on; damaged buildings can still be repaired.";
                damaged.Clear();
                phase = Phase.Waiting;
            }
            return;
        }
        if (phase == Phase.Active)
        {
            if (disaster == Disaster.Tornado)
            {
                Vector3 previousLocation = location;
                location = Vector3.MoveTowards(location, tornadoEnd, 8f * deltaTime);
                DestroyResourcesAlongPath(previousLocation, location);
                DamageAlongPath(previousLocation, location);
                if (effect != null)
                {
                    effect.transform.position = location;
                    effect.transform.Rotate(Vector3.up, 150f * deltaTime);
                    float distance = Vector3.Distance(tornadoStart, tornadoEnd);
                    float progress = distance > 0f ? 1f - Vector3.Distance(location, tornadoEnd) / distance : 1f;
                    effect.transform.localScale = tornadoScale * Mathf.Lerp(1f, 1.08f, progress);
                }
                if (Vector3.Distance(location, tornadoEnd) <= 0.1f) timer = 0f;
            }
            if (disaster != Disaster.Tornado)
            {
                damageTimer += deltaTime;
                if (damageTimer >= 1f)
                {
                    DamageNearby(damageTimer);
                    damageTimer = 0f;
                }
            }
        }
        if (timer > 0f) return;
        if (phase == Phase.Waiting) BeginWarning();
        else if (phase == Phase.Warning) BeginDisaster();
        else if (phase == Phase.Active) FinishDisaster();
    }

    private void BeginWarning()
    {
        CityStructure building = CityStructure.RandomIntact();
        if (building == null) { timer = cooldown; return; }
        TryStart((Disaster)Random.Range(0, 3), building.transform.position);
    }

    public bool TryStartAtRandomBuilding(Disaster type)
    {
        CityStructure target = CityStructure.RandomIntact();
        if (target == null) { Status = "No buildings available for a disaster."; return false; }
        return TryStart(type, target.transform.position);
    }

    public bool TryStart(Disaster type, Vector3 center)
    {
        // A pending recovery does not block a new disaster; only a running one does.
        if (phase == Phase.Warning || phase == Phase.Active) return false;
        location = center;
        location.y = 0f;
        disaster = type;
        mitigated = false;
        direction = Random.value < 0.5f ? Vector3.right : Vector3.left;
        damaged.Clear();
        phase = Phase.Warning;
        timer = warningTime;
        Status = disaster + " warning. Prepare the affected area.";
        CityEmergencyLog.Begin("disaster", disaster.ToString(), location, dangerRadius);
        return true;
    }

    public bool DispatchResponse()
    {
        if (!CanRespond || PlayerInfo.Instance.getMoney < 100f) return false;
        PlayerInfo.Instance.addMoney(-100f);
        CityEmergencyLog.Spent("disaster", 100f);
        mitigated = true;
        Status = disaster + ": emergency preparations reduce damage and exposure.";
        return true;
    }

    private void BeginDisaster(bool restoring = false)
    {
        phase = Phase.Active;
        timer = activeTime;
        damageTimer = 0f;
        Status = disaster + " active: evacuate the affected area.";
        if (disaster == Disaster.Thunderstorm)
        {
            if (!restoring) GetComponent<CityPowerOutage>()?.TriggerOutage();
            if (!restoring) LightningStrikeCount = 0;
            Status = "Thunderstorm: three lightning strikes. Seek shelter!";
            if (!restoring) StartCoroutine(LightningStrikes());
        }
        if (disaster == Disaster.Tornado)
        {
            // Cross the selected incident location wherever it is on the map.
            tornadoStart = location - direction * 25f;
            tornadoEnd = location + direction * 65f;
            location = tornadoStart;
            if (tornadoPrefab != null) effect = Instantiate(tornadoPrefab, location, Quaternion.identity);
            else
            {
                effect = new GameObject("Tornado effect");
                effect.transform.position = location;
                effect.AddComponent<CityDisasterVisual>().Configure(disaster, dangerRadius);
            }
            tornadoScale = effect.transform.localScale;
        }
        else
        {
            effect = new GameObject(disaster + " effect");
            effect.transform.position = location;
            effect.AddComponent<CityDisasterVisual>().Configure(disaster, dangerRadius);

        }
    }

    private void DamageNearby(float elapsed)
    {
        if (disaster == Disaster.Thunderstorm) return; // Lightning handles its own hits.
        foreach (CityStructure building in CityStructure.All)
        {
            if (building == null || building.IsDestroyed) continue;
            Vector3 offset = building.transform.position - location;
            offset.y = 0f;
            bool inArea = offset.sqrMagnitude <= dangerRadius * dangerRadius;
            if (!inArea) continue;
            if (disaster == Disaster.Tornado)
            {
                if (offset.sqrMagnitude > 25f) continue;
                building.DestroyObject();
            }
            else
                building.Damage((disaster == Disaster.Earthquake ? 8f : 2f) * elapsed * ExposureMultiplier);
            if (!damaged.Contains(building)) damaged.Add(building);
            CityEmergencyLog.Damaged("disaster", building);
        }
    }

    private void DamageAlongPath(Vector3 start, Vector3 end)
    {
        Vector3 segment = end - start;
        segment.y = 0f;
        float lengthSquared = segment.sqrMagnitude;
        foreach (CityStructure building in CityStructure.All)
        {
            if (building == null || building.IsDestroyed) continue;
            Vector3 offset = building.transform.position - start;
            offset.y = 0f;
            float t = lengthSquared > 0f ? Mathf.Clamp01(Vector3.Dot(offset, segment) / lengthSquared) : 0f;
            if ((offset - segment * t).sqrMagnitude > 25f) continue;
            if (mitigated && damaged.Contains(building)) continue;
            if (mitigated) building.Damage(25f); else building.DestroyObject();
            if (!damaged.Contains(building)) damaged.Add(building);
            CityEmergencyLog.Damaged("disaster", building);
        }
    }

    private void DestroyResourcesAlongPath(Vector3 start, Vector3 end)
    {
        // Sweep the travelled path so fast movement cannot skip a tree between frames.
        foreach (Collider hit in Physics.OverlapCapsule(start + Vector3.up * 2f, end + Vector3.up * 2f, 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            StaticResource resource = hit.GetComponentInParent<StaticResource>();
            if (resource != null && resource.IsActiveResource) resource.DestroyObject();
        }
    }

    private IEnumerator LightningStrikes(int start = 0)
    {
        if (start > 0) yield return new WaitForSeconds(2f);
        for (int i = start; i < 3; i++)
        {
            if (phase != Phase.Active || disaster != Disaster.Thunderstorm) yield break;
            LightningStrikeCount++;
            CityStructure target = CityStructure.RandomIntact();
            if (target != null)
            {
                ShowLightning(target.transform.position);
                if (mitigated) target.Damage(25f); else target.DestroyObject();
                if (!damaged.Contains(target)) damaged.Add(target);
                CityEmergencyLog.Damaged("disaster", target);
            }
            yield return new WaitForSeconds(2f);
        }
    }

    private void ShowLightning(Vector3 target)
    {
        GameObject bolt = new GameObject("Lightning strike");
        Light flash = bolt.AddComponent<Light>();
        flash.type = LightType.Point;
        flash.color = new Color(0.75f, 0.85f, 1f);
        flash.range = 28f;
        flash.intensity = 8f;
        flash.shadows = LightShadows.None;
        bolt.transform.position = target + Vector3.up * 8f;
        LineRenderer line = bolt.AddComponent<LineRenderer>();
        line.positionCount = 7;
        line.startWidth = 0.8f;
        line.endWidth = 0.3f;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material boltMaterial = new Material(shader);
        boltMaterial.color = new Color(0.8f, 0.9f, 1f);
        line.material = boltMaterial;
        for (int i = 0; i < line.positionCount; i++)
        {
            float fraction = i / 6f;
            float sideways = i == 0 || i == 6 ? 0f : (i % 2 == 0 ? 2f : -2f);
            line.SetPosition(i, target + new Vector3(sideways, (1f - fraction) * 40f, 0));
        }
        Destroy(bolt, 0.5f);
        Destroy(boltMaterial, 0.6f);
    }

    private void FinishDisaster()
    {
        CityEmergencyLog.End("disaster", mitigated);
        if (effect != null) Destroy(effect);
        if (damaged.Count == 0)
        {
            phase = Phase.Waiting;
            timer = cooldown;
            Status = disaster + " ended without building damage.";
            return;
        }
        phase = Phase.Recovery;
        timer = cooldown;
        Status = disaster + " ended. " + damaged.Count + " buildings need repairs.";
    }

    public bool TryGetDanger(Vector3 point, out Vector3 center)
    {
        center = location;
        Vector3 offset = point - location;
        offset.y = 0f;
        return phase == Phase.Active && offset.sqrMagnitude < dangerRadius * dangerRadius;
    }

    public bool IsRoadBlocked(Vector3 point)
    {
        if (phase != Phase.Recovery || disaster != Disaster.Earthquake) return false;
        Vector3 offset = point - location;
        offset.y = 0;
        return offset.sqrMagnitude < dangerRadius * dangerRadius;
    }

    public void Focus()
    {
        if (townCamera != null) townCamera.FocusOnGround(location);
    }

    public bool Repair()
    {
        if (phase != Phase.Recovery || PlayerInfo.Instance.getMoney < repairCost) return false;
        PlayerInfo.Instance.addMoney(-repairCost);
        CityEmergencyLog.RecoverySpent("disaster", repairCost);
        foreach (CityStructure building in damaged)
            if (building != null) building.Repair();
        damaged.Clear();
        phase = Phase.Waiting;
        timer = cooldown;
        Status = "Disaster recovery complete.";
        return true;
    }

    private void OnDestroy()
    {
        CityEmergencyLog.Cancel("disaster");
        if (Instance == this) Instance = null;
        if (effect != null) Destroy(effect);
    }
}
