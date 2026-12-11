using System.Collections.Generic;
using UnityEngine;

// Demo systems use the existing city economy and the real construction surface.
public class CityLifeDemo : MonoBehaviour
{
    public static CityLifeDemo Instance { get; private set; }
    public const int StationWoodCost = 5;
    public const int StationMoneyCost = 150;
    private readonly List<CityStructure> stations = new List<CityStructure>();
    private readonly List<DemoResident> residents = new List<DemoResident>();
    private float refresh;
    private int deliveredWood;
    public int DeliveredWood => deliveredWood;
    public void RestoreDeliveredWood(int amount) => deliveredWood = Mathf.Max(0, amount);
    public bool FireContained { get; private set; }
    private string notice = "";
    private float noticeUntil;
    public string Notice
    {
        get => Time.unscaledTime <= noticeUntil ? notice : "";
        private set { notice = value; noticeUntil = Time.unscaledTime + 8f; }
    }
    public int StationCount => stations.FindAll(s => s != null && !s.IsDestroyed && !s.IsUnderConstruction && !s.IsRepairing).Count;
    public int VisibleResidents => residents.Count;
    public string Objective => CityScenario.Instance != null ? CityScenario.Instance.Objective : "Build a house to begin.";

    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }
    public void RecordContainedFire() { FireContained = true; }
    public void RecordDelivery(ResourceType type, int amount) { if (type == ResourceType.Wood) deliveredWood += amount; }
    public CityStructure FindStation()
    {
        return stations.Find(s => s != null && !s.IsDestroyed && !s.IsUnderConstruction && !s.IsRepairing);
    }
    public bool IsStation(CityStructure structure) => structure != null && stations.Contains(structure);
    public CityStructure RestoreFacility(CityBuildingSave saved, CityData city)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bool station = saved.kind == "station", shelter = saved.kind == "shelter";
        obj.name = station ? "Fire station" : shelter ? "Emergency shelter" : "Backup generator";
        obj.transform.SetPositionAndRotation(saved.position, saved.rotation); obj.transform.localScale = saved.scale;
        if (station) CityBuildingDresser.Dress(obj, CityBuildingDresser.Kind.FireStation);
        var structure = obj.AddComponent<CityStructure>();
        structure.Configure("Emergency services", station ? new Color(.7f, .15f, .12f) : shelter ? new Color(.12f, .4f, .65f) : new Color(.85f, .65f, .12f));
        if (station) stations.Add(structure); else obj.AddComponent<CityPreparednessFacility>().Configure(shelter);
        obj.AddComponent<CitySaveIdentity>().Configure(null, saved.kind, city, null);
        structure.RestoreSave(saved, city);
        return structure;
    }
    public bool HasCoverage(Vector3 position, float radius = 60f) => stations.Exists(s => s != null &&
        !s.IsDestroyed && !s.IsUnderConstruction && !s.IsRepairing && (s.transform.position - position).sqrMagnitude <= radius * radius);
    public const float StationCoverageRadius = 60f;

    public bool BuildPreparednessFacility(bool shelter)
    {
        CityData city = PlayerInfo.Instance;
        const int wood = 5, cost = 200;
        if (city.GetWood < wood || city.GetMoney < cost)
        { Notice = "This facility needs 5 wood and $200."; return false; }
        var surface = FindAnyObjectByType<CityBuildSurface>();
        if (surface == null) { Notice = "The construction area is unavailable."; return false; }
        Vector3 center = surface.Bounds.center;
        House home = FindAnyObjectByType<House>();
        if (home != null) center = home.transform.position;
        Vector3 site = default;
        bool found = false;
        for (int ring = 1; ring <= 12 && !found; ring++)
            for (int z = -ring; z <= ring && !found; z++)
                for (int x = -ring; x <= ring && !found; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                    Vector3 candidate = center + new Vector3(x * 5f, 0f, z * 5f);
                    if (surface.Validate(new[] { candidate }, 4f, out float height, out _))
                    { site = new Vector3(candidate.x, height, candidate.z); found = true; }
                }
        if (!found) { Notice = "No open site for this facility."; return false; }
        if (!city.TrySpend(cost)) return false;
        city.AddWood(-wood);
        GameObject building = GameObject.CreatePrimitive(PrimitiveType.Cube);
        building.name = shelter ? "Emergency shelter" : "Backup generator";
        building.transform.position = site + Vector3.up * 1.5f;
        building.transform.localScale = new Vector3(4f, 3f, 4f);
        var structure = building.AddComponent<CityStructure>();
        structure.Configure("Emergency services", shelter ? new Color(.12f, .4f, .65f) : new Color(.85f, .65f, .12f));
        structure.BeginConstruction(city, 5f);
        building.AddComponent<CityPreparednessFacility>().Configure(shelter);
        building.AddComponent<CitySaveIdentity>().Configure(null, shelter ? "shelter" : "generator", city, null);
        Notice = (shelter ? "Shelter" : "Backup generator") + " under construction (5 seconds).";
        return true;
    }

    public bool BuildStation()
    {
        if (!TryFindStationSite(out Vector3 site)) { Notice = "No open site for a fire station."; return false; }
        return BuildStationAt(site);
    }

    public bool TryFindStationSite(out Vector3 site)
    {
        site = default;
        var surface = FindAnyObjectByType<CityBuildSurface>();
        if (surface == null) return false;
        // Use the same ground and obstacle checks as the regular building placement.
        Vector3 center = surface.Bounds.center;
        House home = FindAnyObjectByType<House>();
        if (home != null) center = home.transform.position;
        bool found = false;
        for (int ring = 1; ring <= 12 && !found; ring++)
            for (int z = -ring; z <= ring && !found; z++)
                for (int x = -ring; x <= ring && !found; x++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                    Vector3 candidate = center + new Vector3(x * 5f, 0, z * 5f);
                    if (surface.Validate(new[] { candidate }, 4f, out float height, out _))
                    { site = new Vector3(candidate.x, height, candidate.z); found = true; }
                }
        return found;
    }

    public bool BuildStationAt(Vector3 site)
    {
        CityData city = PlayerInfo.Instance;
        if (city.GetWood < StationWoodCost || city.GetMoney < StationMoneyCost)
        { Notice = "A fire station needs 5 wood and $150."; return false; }
        var surface = FindAnyObjectByType<CityBuildSurface>();
        if (surface == null || !surface.Validate(new[] { site }, 4f, out float height, out _))
        { Notice = "The station site is blocked; choose another site."; return false; }
        site.y = height;
        if (!city.TrySpend(StationMoneyCost)) return false;
        city.AddWood(-StationWoodCost);
        GameObject building = GameObject.CreatePrimitive(PrimitiveType.Cube);
        building.name = "Fire station";
        building.transform.position = site + Vector3.up * 1.5f;
        building.transform.localScale = new Vector3(4f, 3f, 4f);
        CityBuildingDresser.Dress(building, CityBuildingDresser.Kind.FireStation);
        var structure = building.AddComponent<CityStructure>();
        structure.Configure("Emergency services", new Color(.7f, .15f, .12f));
        structure.BeginConstruction(city, 5f);
        building.AddComponent<CitySaveIdentity>().Configure(null, "station", city, null);
        stations.Add(structure);
        Notice = "Fire station under construction (5 seconds).";
        return true;
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f) return;
        foreach (var station in stations)
        {
            if (station == null || station.IsDestroyed) continue;
            Vector3 scale = station.transform.localScale;
            float height = station.IsUnderConstruction ? Mathf.Lerp(.3f, 3f, station.OperationProgress) : 3f;
            Vector3 position = station.transform.position;
            position.y += (height - scale.y) * .5f;
            station.transform.position = position;
            station.transform.localScale = new Vector3(4f, height, 4f);
        }
        refresh -= Time.deltaTime;
        if (refresh > 0f) return;
        refresh = 1f;
        CityData city = PlayerInfo.Instance;
        SyncResidents(city);
        int count = 0;
        foreach (var building in CityStructure.All)
        {
            if (building == null || building.GetComponent<IBuilding>() == null || count++ >= 60) continue;
            if (building.GetComponent<CityBuildingActivity>() == null) building.gameObject.AddComponent<CityBuildingActivity>();
        }
    }

    private void SyncResidents(CityData city)
    {
        residents.RemoveAll(r => r == null);
        int desired = Mathf.Min(12, Mathf.Max(0, city.GetPopulation));
        while (residents.Count > desired)
        { int last = residents.Count - 1; if (residents[last] != null) Destroy(residents[last].gameObject); residents.RemoveAt(last); }
        var homes = FindObjectsByType<House>(FindObjectsSortMode.None);
        foreach (House home in homes)
        {
            if (residents.Count >= desired) break;
            if (home == null || !city.ContainsBuilding(home) || home.Residents <= 0) continue;
            var condition = home.GetComponent<CityStructure>();
            if (condition != null && (condition.IsDestroyed || condition.IsUnderConstruction)) continue;
            int count = residents.FindAll(r => r != null && r.Home == home).Count;
            int limit = Mathf.Min(home.Residents, 3);
            while (count++ < limit && residents.Count < desired)
            {
                var person = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                person.name = "Resident " + (residents.Count + 1);
                person.transform.localScale = new Vector3(.9f, 1.2f, .9f);
                var resident = person.AddComponent<DemoResident>();
                resident.Initialize(home, person.name);
                residents.Add(resident);
            }
        }
        for (int i = residents.Count - 1; i >= 0; i--)
        {
            DemoResident person = residents[i];
            if (person.Home != null && person.Home.Residents > 0 &&
                residents.FindAll(r => r != null && r.Home == person.Home).Count <= person.Home.Residents) continue;
            Destroy(person.gameObject); residents.RemoveAt(i);
        }
        AssignWorkers();
        AssignBusinessWorkers();
    }

    private void AssignWorkers()
    {
        var workstations = FindObjectsByType<HutStation>(FindObjectsSortMode.None);
        var used = new HashSet<HutStation>();
        foreach (var person in residents)
        {
            var station = person.Workstation;
            if (station != null && station.UsesVisibleWorkers && station.IsActive() && station.AssignedWorkers > 0 && used.Add(station)) continue;
            person.SetWorkstation(null);
        }
        foreach (var person in residents)
        {
            if (person.Workstation != null || person.HasCargo) continue;
            foreach (var station in workstations)
            {
                if (station == null || !station.UsesVisibleWorkers || !station.IsActive() || station.AssignedWorkers < 1 || !used.Add(station)) continue;
                person.SetWorkstation(station);
                break;
            }
        }
    }

    private void AssignBusinessWorkers()
    {
        var workplaces = FindObjectsByType<Business>(FindObjectsSortMode.None);
        var occupied = new HashSet<Business>();
        foreach (var person in residents)
        {
            var workplace = person.BusinessJob;
            if (person.Workstation == null && workplace != null && PlayerInfo.Instance.ContainsBuilding(workplace) && workplace.CanEmployVisibleWorker && occupied.Add(workplace)) continue;
            person.SetBusinessJob(null);
        }
        foreach (var person in residents)
        {
            if (person.Workstation != null || person.BusinessJob != null || person.HasCargo) continue;
            foreach (var workplace in workplaces)
            {
                if (workplace == null || !PlayerInfo.Instance.ContainsBuilding(workplace) || !workplace.CanEmployVisibleWorker || !occupied.Add(workplace)) continue;
                person.SetBusinessJob(workplace); break;
            }
        }
    }
}

public class DemoResident : MonoBehaviour
{
    private enum Routine { Home, ToWork, FindResource, ToResource, Harvest, ToDepot, Leisure, Evacuating }
    public House Home { get; private set; }
    public HutStation Workstation { get; private set; }
    public Business BusinessJob { get; private set; }
    public string CitizenName { get; private set; }
    public string Activity { get; private set; } = "At home";
    public string Role => Workstation != null ? "Collector" : BusinessJob != null ? "Shop worker" : "Resident";
    public bool HasCargo => cargoAmount > 0;
    public CityDeliverySave PendingDelivery => cargoAmount > 0 ? new CityDeliverySave { owner = "PLAYER", type = cargoType, amount = cargoAmount, rewardExtraction = true } : null;
    private Routine routine;
    private StaticResource resource;
    private ResourceType cargoType;
    private int cargoAmount;
    private Vector3 destination;
    private float wait;
    private Renderer body;
    private GameObject cargo;
    private DayNightCycle clock;
    private bool indoors;
    private bool evacuated;
    private bool visitingShop;
    private bool insideShop;
    private GameObject tool;
    private GameObject indicator;
    private TextMesh indicatorText;

    public void Initialize(House home, string citizenName)
    {
        Home = home; CitizenName = citizenName;
        body = GetComponent<Renderer>(); clock = FindAnyObjectByType<DayNightCycle>();
        var color = new MaterialPropertyBlock();
        color.SetColor("_BaseColor", new Color(.15f, .45f, .8f)); color.SetColor("_Color", new Color(.15f, .45f, .8f));
        body.SetPropertyBlock(color);
        transform.position = home.transform.position + Vector3.up * 1.2f;
        transform.position = At(home.transform);
        cargo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cargo.name = "Chargement"; cargo.transform.SetParent(transform, false);
        cargo.transform.localPosition = new Vector3(0f, 1f, .6f);
        cargo.transform.localScale = new Vector3(.8f, .45f, .8f);
        Destroy(cargo.GetComponent<Collider>()); cargo.SetActive(false);
        tool = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tool.name = "Outil de récolte"; tool.transform.SetParent(transform, false);
        tool.transform.localPosition = new Vector3(.65f, .2f, .3f);
        tool.transform.localScale = new Vector3(.12f, .75f, .12f);
        Destroy(tool.GetComponent<Collider>()); tool.SetActive(false);
        indicator = new GameObject("État de l'habitant");
        indicator.transform.SetParent(transform, false);
        indicator.transform.localPosition = new Vector3(0f, 1.7f, 0f);
        indicatorText = indicator.AddComponent<TextMesh>();
        indicatorText.anchor = TextAnchor.MiddleCenter; indicatorText.alignment = TextAlignment.Center;
        indicatorText.fontSize = 48; indicatorText.characterSize = .08f;
        indicator.SetActive(false);
        PlanNext();
    }

    public void SetWorkstation(HutStation station)
    {
        if (Workstation == station) return;
        if (resource != null && cargoAmount == 0 && resource.IsActiveResource) resource.IsAvailable = true;
        if (cargoAmount == 0) resource = null;
        Workstation = station;
        if (station != null) BusinessJob = null;
        if (cargoAmount > 0) { routine = Routine.ToDepot; Activity = "Taking cargo to a depot"; }
        else PlanNext();
    }

    public void SetBusinessJob(Business job)
    {
        if (BusinessJob == job || (job != null && Workstation != null)) return;
        BusinessJob = job;
        if (!HasCargo) PlanNext();
    }

    private Vector3 At(Transform target)
    {
        Vector3 result = target.position + new Vector3(2f, 0f, 0f);
        if (target.GetComponent<IBuilding>() != null)
        {
            Bounds bounds = new Bounds(target.position, Vector3.zero); bool found = false;
            foreach (Renderer part in target.GetComponentsInChildren<Renderer>())
            {
                if (part == null || !part.enabled) continue;
                if (!found) { bounds = part.bounds; found = true; } else bounds.Encapsulate(part.bounds);
            }
            if (found)
            {
                Vector3 direction = Camera.main != null ? Camera.main.transform.position - bounds.center : Vector3.forward;
                direction.y = 0f;
                if (direction.sqrMagnitude < .001f) direction = Vector3.forward;
                direction.Normalize();
                float x = Mathf.Abs(direction.x) > .001f ? (bounds.extents.x + 1f) / Mathf.Abs(direction.x) : float.PositiveInfinity;
                float z = Mathf.Abs(direction.z) > .001f ? (bounds.extents.z + 1f) / Mathf.Abs(direction.z) : float.PositiveInfinity;
                result = bounds.center + direction * Mathf.Min(x, z);
            }
        }
        result.y = transform.position.y;
        return result;
    }
    private bool Night => clock != null && clock.IsNight;
    private bool StationReady => Workstation != null && Workstation.IsActive() && Workstation.AssignedWorkers > 0;

    private void PlanNext()
    {
        if (Home == null) return;
        visitingShop = false; insideShop = false;
        indoors = false; if (body != null) body.enabled = true;
        if (cargoAmount > 0)
        { routine = Routine.ToDepot; Activity = "Taking cargo to the depot"; return; }
        if (Night)
        { routine = Routine.Home; destination = At(Home.transform); Activity = "Going home"; return; }
        if (StationReady)
        { routine = Routine.ToWork; destination = At(Workstation.transform); Activity = "Going to the station"; return; }
        if (BusinessJob != null && BusinessJob.CanEmployVisibleWorker)
        { routine = Routine.ToWork; destination = At(BusinessJob.transform); Activity = "Going to work"; return; }
        routine = Routine.Leisure;
        var shops = FindObjectsByType<Business>(FindObjectsSortMode.None);
        Business shop = null;
        foreach (var candidate in shops)
            if (candidate != null && candidate.IsActive() && !CityHazards.TryGetDanger(candidate.transform.position, out _)) { shop = candidate; break; }
        if (shop != null && Random.value < .5f) { visitingShop = true; destination = At(shop.transform); Activity = "Visiting a shop"; }
        else { destination = At(Home.transform) + new Vector3(Random.Range(-7f, 7f), 0f, Random.Range(-7f, 7f)); Activity = "Walking"; }
    }

    private void ReleaseReservation()
    {
        if (resource != null && cargoAmount == 0 && resource.IsActiveResource) resource.IsAvailable = true;
        if (cargoAmount == 0) resource = null;
    }

    private void Update()
    {
        if (Home == null) { Destroy(gameObject); return; }
        if (Time.deltaTime <= 0f) return;
        var homeCondition = Home.GetComponent<CityStructure>();
        bool danger = CityHazards.TryGetDanger(transform.position, out Vector3 center);
        if (danger || (homeCondition != null && homeCondition.IsDestroyed))
        {
            ReleaseReservation(); indoors = false; body.enabled = true; evacuated = true;
            var disaster = CityDisasterEvent.Instance;
            var shelter = disaster != null && disaster.IsStorm && disaster.TryGetDanger(transform.position, out _)
                ? CityPreparednessFacility.Find(transform.position, true) : null;
            if (shelter != null)
            {
                Vector3 refuge = shelter.transform.position; refuge.y = transform.position.y;
                transform.position = Vector3.MoveTowards(transform.position, refuge, 4f * Time.deltaTime);
                routine = Routine.Evacuating;
                Activity = (transform.position - refuge).sqrMagnitude < 2f ? "Sheltering" : "Going to shelter";
                return;
            }
            routine = Routine.Evacuating; Activity = "Evacuating";
            Vector3 away = transform.position - (danger ? center : Home.transform.position); away.y = 0f;
            if (away.sqrMagnitude < .01f) away = Vector3.forward;
            transform.position += away.normalized * (4f * Time.deltaTime);
            wait = Random.Range(3f, 8f); return;
        }
        if (wait > 0f) { wait -= Time.deltaTime; return; }
        if (evacuated) { evacuated = false; PlanNext(); }
        if (insideShop) { insideShop = false; body.enabled = true; PlanNext(); }
        if (indoors)
        {
            if (Night) return;
            indoors = false; body.enabled = true; PlanNext();
        }
        if (cargoAmount == 0 && Night && routine != Routine.Home)
        { ReleaseReservation(); PlanNext(); }
        if (cargoAmount == 0 && !Night && routine == Routine.Home) PlanNext();
        if (routine == Routine.FindResource)
        {
            if (!StationReady) { PlanNext(); return; }
            resource = Workstation.ReserveResource();
            if (resource == null) { Activity = "Looking for resources"; wait = 3f; return; }
            routine = Routine.ToResource; destination = At(resource.transform); Activity = "Going to a resource";
        }
        if (routine == Routine.Harvest)
        {
            if (!StationReady || resource == null || !resource.IsActiveResource)
            { ReleaseReservation(); PlanNext(); return; }
            cargoType = resource.ResourceType; cargoAmount = Workstation.DeliveryAmount;
            if (cargoAmount <= 0) { ReleaseReservation(); PlanNext(); return; }
            resource.Disable();
            cargo.GetComponent<Renderer>().material.color = cargoType == ResourceType.Wood ? new Color(.5f, .27f, .1f) : Color.gray;
            cargo.SetActive(true); routine = Routine.ToDepot; Activity = "Taking cargo to the depot";
        }
        if (routine == Routine.ToResource && (resource == null || !resource.IsActiveResource || !StationReady))
        { ReleaseReservation(); PlanNext(); return; }
        if (routine == Routine.ToDepot)
        {
            if (Workstation != null && !StationReady) { Activity = "Depot unavailable: sheltering"; wait = 2f; return; }
            destination = Workstation != null ? At(Workstation.transform) : At(Home.transform);
        }
        Vector3 next = Vector3.MoveTowards(transform.position, destination, 4f * Time.deltaTime);
        if (CityHazards.TryGetDanger(next, out _) || CityHazards.TryGetDanger(destination, out _))
        { Activity = "Sheltering"; wait = 2f; return; }
        Vector3 direction = next - transform.position;
        if (direction.sqrMagnitude > .0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 8f * Time.deltaTime);
        transform.position = next;
        if ((transform.position - destination).sqrMagnitude > .1f) return;
        switch (routine)
        {
            case Routine.Home:
                indoors = true; body.enabled = false; Activity = "At home"; break;
            case Routine.ToWork:
                if (Workstation != null) { routine = Routine.FindResource; Activity = "At work"; wait = 1f; }
                else if (BusinessJob != null && BusinessJob.CanEmployVisibleWorker)
                { routine = Routine.Leisure; visitingShop = true; insideShop = true; body.enabled = false; Activity = "Working at a shop"; wait = Random.Range(4f, 8f); }
                else PlanNext();
                break;
            case Routine.ToResource:
                routine = Routine.Harvest; Activity = "Harvesting"; wait = 2f; break;
            case Routine.ToDepot:
                bool delivered = Workstation != null ? Workstation.Deliver(cargoType, cargoAmount) : DeliverAtHome();
                if (!delivered) { wait = 2f; break; }
                cargoAmount = 0; resource = null; cargo.SetActive(false); Activity = "Resource delivered";
                wait = 1f; PlanNext(); break;
            case Routine.Leisure:
                wait = Random.Range(3f, 7f);
                if (visitingShop) { insideShop = true; body.enabled = false; Activity = "Inside a shop"; }
                else { PlanNext(); Activity = "Walking"; }
                break;
        }
    }
    private bool DeliverAtHome()
    {
        if (cargoAmount <= 0) return false;
        PlayerInfo.Instance.collectResource(cargoType, cargoAmount);
        if (CityLifeDemo.Instance != null) CityLifeDemo.Instance.RecordDelivery(cargoType, cargoAmount);
        return true;
    }
    private void LateUpdate()
    {
        if (body == null || tool == null || indicator == null || Home == null) return;
        bool harvesting = body.enabled && routine == Routine.Harvest;
        tool.SetActive(harvesting);
        if (harvesting) tool.transform.localRotation = Quaternion.Euler(0f, 0f, 50f * Mathf.Sin(Time.time * 8f));
        string symbol = ""; Color color = Color.white;
        if (Activity == "Evacuating" || Activity == "Sheltering") { symbol = "!"; color = Color.red; }
        else if (!Home.HasEnoughWater()) { symbol = "H2O"; color = Color.cyan; }
        else if (!Home.HasEnoughElectricity()) { symbol = "E"; color = Color.yellow; }
        else if (harvesting || Activity == "At work" || Activity == "Working at a shop") { symbol = "W"; color = Color.green; }
        indicator.SetActive(body.enabled && symbol.Length > 0);
        if (!indicator.activeSelf) return;
        indicatorText.text = symbol; indicatorText.color = color;
        if (Camera.main != null) indicator.transform.rotation = Quaternion.LookRotation(indicator.transform.position - Camera.main.transform.position);
    }
    private void OnDestroy()
    {
        // A despawned representative must not permanently consume an undelivered resource.
        if (resource != null && cargoAmount > 0 && !resource.IsActiveResource) resource.Restore();
        else ReleaseReservation();
    }
}

// Visuals share the real building state and do not simulate production.
public class CityBuildingActivity : MonoBehaviour
{
    private CityStructure structure;
    private IBuilding building;
    private GameObject visualRoot, scaffold, woodStack, machine, shopSign, progressBar;
    private Renderer shopRenderer;
    private MaterialPropertyBlock shopProperties;
    private bool? shopWasOperating;
    private Light houseLight;
    private DayNightCycle clock;
    private Renderer[] buildingRenderers;
    private float width, depth, height;

    private static GameObject Piece(Transform parent, string name, PrimitiveType shape, Vector3 pos, Vector3 size, Color color)
    {
        GameObject obj = GameObject.CreatePrimitive(shape); obj.name = name;
        obj.transform.SetParent(parent, false); obj.transform.localPosition = pos; obj.transform.localScale = size;
        Destroy(obj.GetComponent<Collider>());
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_BaseColor", color); properties.SetColor("_Color", color);
        obj.GetComponent<Renderer>().SetPropertyBlock(properties);
        return obj;
    }
    private void Start()
    {
        structure = GetComponent<CityStructure>(); building = GetComponent<IBuilding>();
        clock = FindAnyObjectByType<DayNightCycle>(); buildingRenderers = GetComponentsInChildren<Renderer>();
        Bounds bounds = BuildingBounds();
        width = Mathf.Clamp(bounds.size.x, 2f, 10f); depth = Mathf.Clamp(bounds.size.z, 2f, 10f); height = Mathf.Clamp(bounds.size.y, 2f, 10f);
        visualRoot = new GameObject("Activités : " + name);
        scaffold = new GameObject("Échafaudage"); scaffold.transform.SetParent(visualRoot.transform, false);
        Color frame = new Color(.95f, .65f, .12f);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Piece(scaffold.transform, "Montant", PrimitiveType.Cube, new Vector3(x * width * .55f, height * .5f, z * depth * .55f), new Vector3(.16f, height, .16f), frame);
        for (int z = -1; z <= 1; z += 2)
            Piece(scaffold.transform, "Traverse", PrimitiveType.Cube, new Vector3(0f, height * .8f, z * depth * .55f), new Vector3(width * 1.2f, .15f, .15f), frame);
        progressBar = Piece(scaffold.transform, "Progression", PrimitiveType.Cube, new Vector3(-width * .5f, .35f, -depth * .65f), new Vector3(.15f, .18f, .18f), Color.green);
        if (building is HutStation)
        {
            woodStack = new GameObject("Bois stocké"); woodStack.transform.SetParent(visualRoot.transform, false);
            for (int i = 0; i < 3; i++)
            {
                var log = Piece(woodStack.transform, "Bûche", PrimitiveType.Cylinder, new Vector3(width * .6f + .4f, .25f + i * .27f, -depth * .25f), new Vector3(.22f, .7f, .22f), new Color(.45f, .23f, .08f));
                log.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            machine = Piece(visualRoot.transform, "Scie", PrimitiveType.Cylinder, new Vector3(width * .6f + .5f, 1.2f, depth * .25f), new Vector3(.65f, .07f, .65f), Color.gray);
            machine.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        else if (building is Electricity)
        {
            machine = Piece(visualRoot.transform, "Générateur en marche", PrimitiveType.Cube, new Vector3(0, height + .35f, 0), new Vector3(1.4f, .2f, .3f), Color.yellow);
        }
        else if (building is Business)
        {
            shopSign = Piece(visualRoot.transform, "Enseigne du commerce", PrimitiveType.Cube, new Vector3(0, height * .7f, -depth * .55f), new Vector3(1.5f, .5f, .1f), Color.green);
            shopRenderer = shopSign.GetComponent<Renderer>();
            shopProperties = new MaterialPropertyBlock();
        }
        if (building is House)
        {
            var lamp = new GameObject("Éclairage de maison"); lamp.transform.SetParent(visualRoot.transform, false);
            lamp.transform.localPosition = new Vector3(0f, height * .7f, 0f);
            houseLight = lamp.AddComponent<Light>(); houseLight.type = LightType.Point; houseLight.range = 7f;
            houseLight.intensity = 1.5f; houseLight.color = new Color(1f, .7f, .3f); houseLight.shadows = LightShadows.None;
        }
    }
    private Bounds BuildingBounds()
    {
        Bounds bounds = new Bounds(transform.position, Vector3.one); bool found = false;
        foreach (var part in buildingRenderers)
        {
            if (part == null || !part.enabled) continue;
            if (!found) { bounds = part.bounds; found = true; } else bounds.Encapsulate(part.bounds);
        }
        return bounds;
    }
    private void Update()
    {
        if (structure == null || visualRoot == null || building == null) return;
        bool visible = !structure.IsDestroyed;
        visualRoot.SetActive(visible); if (!visible) return;
        Bounds bounds = BuildingBounds(); visualRoot.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        bool constructing = structure.IsUnderConstruction || structure.IsRepairing;
        bool operational = building.IsActive() && !constructing;
        scaffold.SetActive(constructing);
        float progress = Mathf.Max(.01f, structure.OperationProgress);
        progressBar.transform.localScale = new Vector3(width * progress, .18f, .18f);
        progressBar.transform.localPosition = new Vector3(-width * .5f + width * progress * .5f, .35f, -depth * .65f);
        if (woodStack != null) woodStack.SetActive(!constructing);
        if (machine != null)
        {
            machine.SetActive(!constructing);
            if (operational) machine.transform.Rotate(Vector3.up, 130f * Time.deltaTime, Space.Self);
        }
        if (shopRenderer != null && shopWasOperating != operational)
        {
            Color color = operational ? new Color(.15f, .75f, .3f) : new Color(.4f, .4f, .4f);
            shopProperties.SetColor("_BaseColor", color); shopProperties.SetColor("_Color", color); shopRenderer.SetPropertyBlock(shopProperties);
            shopWasOperating = operational;
        }
        if (houseLight != null) houseLight.enabled = !constructing && building.HasEnoughElectricity() && clock != null && clock.IsNight;
    }
    private void OnDestroy() { if (visualRoot != null) Destroy(visualRoot); }
}

public enum CityEmergencyService { Fire, Medical, Police, Technical }

// Shared movement primitive for future responders; incident policy stays in each event.
public class CityEmergencyUnit : MonoBehaviour
{
    public CityEmergencyService Service { get; private set; }
    private float speed;
    public void Configure(CityEmergencyService service, float movementSpeed)
    { Service = service; speed = Mathf.Max(0f, movementSpeed); }
    public bool MoveTo(Vector3 destination, float stoppingDistance)
    {
        destination.y = transform.position.y;
        Vector3 direction = destination - transform.position;
        if (direction.sqrMagnitude <= stoppingDistance * stoppingDistance) return true;
        transform.rotation = Quaternion.LookRotation(direction);
        transform.position = Vector3.MoveTowards(transform.position, destination, speed * Time.deltaTime);
        return false;
    }
}
