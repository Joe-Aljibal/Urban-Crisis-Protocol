using System.Collections.Generic;
using UnityEngine;

// Shared damage model for structures anywhere on the map.
public class CityStructure : MonoBehaviour, IDestructible
{
    public static readonly List<CityStructure> All = new List<CityStructure>();
    public static event System.Action<CityStructure> ConstructionCompleted;

    public static CityStructure RandomIntact()
    {
        CityStructure selected = null;
        int count = 0;
        foreach (CityStructure building in All)
        {
            if (building == null || building.IsDestroyed) continue;
            if (Random.Range(0, ++count) == 0) selected = building;
        }
        return selected;
    }

    [SerializeField] private float maximumHealth = 100f;
    public float MaximumHealth => maximumHealth;
    [SerializeField] private float health;
    public float Health => health;
    public bool IsDamaged => Health < maximumHealth;
    public float Condition => maximumHealth > 0f ? Health / maximumHealth : 0f;
    [SerializeField] private string district;
    public string District => district;

    [SerializeField] private Renderer buildingRenderer;
    [SerializeField] private Renderer[] buildingRenderers;
    [SerializeField] private bool[] rendererEnabled;
    [SerializeField] private Behaviour[] buildingBehaviours;
    [SerializeField] private bool[] behaviourEnabled;
    private MaterialPropertyBlock properties;
    private enum Operation { None, Construction, Repair }
    private Operation operation;
    private float operationElapsed;
    private float operationDuration;
    private float repairRate;
    private CityData owner;
    private bool timedConstruction;
    public bool HasTimedConstruction => timedConstruction;
    public CityData Owner => owner;
    public bool IsUnderConstruction => operation == Operation.Construction;
    public bool IsRepairing => operation == Operation.Repair;
    public float OperationProgress => operation == Operation.None ? 1f : Mathf.Clamp01(operationElapsed / operationDuration);
    public int Level { get; private set; } = 1;
    public void WriteSave(CityBuildingSave saved)
    {
        saved.health = health; saved.level = Level; saved.destroyed = destroyed;
        saved.operation = (int)operation; saved.operationElapsed = operationElapsed;
        saved.operationDuration = operationDuration; saved.repairRate = repairRate;
        var home = GetComponent<House>(); saved.residents = home != null ? home.SavedResidents : 0f;
    }
    public void RestoreSave(CityBuildingSave saved, CityData city)
    {
        owner = city; timedConstruction = true; Level = Mathf.Max(1, saved.level);
        health = Mathf.Clamp(saved.health, 0f, maximumHealth);
        operation = (Operation)saved.operation; operationElapsed = saved.operationElapsed;
        operationDuration = saved.operationDuration; repairRate = saved.repairRate;
        GetComponent<House>()?.RestoreResidents(saved.residents);
        var building = GetComponent<IBuilding>();
        if (operation == Operation.Construction && building != null) city.SetBuildingAvailable(building, false);
        if (saved.destroyed) DestroyObject(); else UpdateAppearance();
    }
    public bool CanUpgrade => Level == 1 && !IsDestroyed && !IsDamaged && operation == Operation.None &&
        (GetComponent<House>() != null || GetComponent<Business>() != null || GetComponent<HutStation>() != null);
    public bool TryUpgrade(CityData city)
    {
        if (!CanUpgrade || city == null || (owner != null && owner != city) || city.GetPopulation < 5 ||
            city.GetResearchPoints() < 5f || city.GetMoney < 100f || city.GetWood < 3) return false;
        if (!city.TrySpend(100f)) return false;
        city.AddWood(-3);
        city.AddResearchPoints(-5f);
        Level = 2;
        city.RecalculateBuildings();
        return true;
    }

    public void BeginConstruction(CityData city, float duration)
    {
        owner = city;
        if (duration <= 0f) return;
        timedConstruction = true;
        operation = Operation.Construction;
        operationElapsed = 0f;
        operationDuration = duration;
        IBuilding building = GetComponent<IBuilding>();
        if (building != null) owner?.SetBuildingAvailable(building, false);
    }

    public bool BeginRepair(float duration)
    {
        if (operation != Operation.None || !IsDamaged) return false;
        if (duration <= 0f) { Repair(); return true; }
        operation = Operation.Repair;
        operationElapsed = 0f;
        operationDuration = duration;
        repairRate = (maximumHealth - health) / duration;
        return true;
    }

    private void Update() => AdvanceOperation(Time.deltaTime);

    public void AdvanceOperation(float deltaTime)
    {
        if (operation == Operation.None || deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
        float elapsed = Mathf.Min(deltaTime, operationDuration - operationElapsed);
        operationElapsed += elapsed;
        if (operation == Operation.Repair && !destroyed)
        {
            health = Mathf.Min(maximumHealth, health + repairRate * elapsed);
            UpdateAppearance();
        }
        if (operationElapsed < operationDuration) return;
        Operation completed = operation;
        operation = Operation.None;
        if (completed == Operation.Construction)
        {
            IBuilding building = GetComponent<IBuilding>();
            if (building != null)
            {
                if (owner != null)
                {
                    if (building.GetBuildingSO() is HousesSO house) owner.AddResearchPoints(house.GetResearchOutput());
                    else if (building.GetBuildingSO() is BusinessesSO business) owner.AddResearchPoints(business.GetResearchOutput());
                    owner.SetBuildingAvailable(building, true);
                }
            }
        }
        if (completed == Operation.Construction) ConstructionCompleted?.Invoke(this);
        else if (destroyed) Repair();
        else foreach (CityData city in Cities.cities.Values) city.RecalculateBuildings();
    }
    [SerializeField] private Color originalColor;

    public void Configure(string district, Color color)
    {
        this.district = district;
        originalColor = color;
        buildingRenderers = GetComponentsInChildren<Renderer>(true);
        rendererEnabled = new bool[buildingRenderers.Length];
        for (int i = 0; i < buildingRenderers.Length; i++) rendererEnabled[i] = buildingRenderers[i].enabled;
        buildingRenderer = buildingRenderers.Length > 0 ? buildingRenderers[0] : null;
        buildingBehaviours = GetComponents<MonoBehaviour>();
        behaviourEnabled = new bool[buildingBehaviours.Length];
        for (int i = 0; i < buildingBehaviours.Length; i++) behaviourEnabled[i] = buildingBehaviours[i].enabled;
        properties = new MaterialPropertyBlock();
        health = maximumHealth;
        UpdateAppearance();
    }

    // Include the detailed CEGEP building geometry in destruction and repair.
    public void RebindRenderers()
    {
        if (destroyed) return;
        buildingRenderers = GetComponentsInChildren<Renderer>(true);
        rendererEnabled = new bool[buildingRenderers.Length];
        for (int i = 0; i < buildingRenderers.Length; i++) rendererEnabled[i] = buildingRenderers[i].enabled;
        if (buildingRenderer == null && buildingRenderers.Length > 0) buildingRenderer = buildingRenderers[0];
    }

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    public void Damage(float amount)
    {
        if (destroyed) return;
        health = Mathf.Max(0f, health - Mathf.Max(0f, amount));
        if (health <= 0f) DestroyObject();
        else UpdateAppearance();
    }

    public void Repair()
    {
        if (operation == Operation.Repair) operation = Operation.None;
        health = maximumHealth;
        if (destroyed)
        {
            destroyed = false;
            if (buildingRenderers != null)
                for (int i = 0; i < buildingRenderers.Length; i++)
                    if (buildingRenderers[i] != null) buildingRenderers[i].enabled = rendererEnabled[i];
            if (buildingBehaviours != null)
                for (int i = 0; i < buildingBehaviours.Length; i++)
                    if (buildingBehaviours[i] != null && buildingBehaviours[i] != this)
                    {
                        var outage = FindAnyObjectByType<CityPowerOutage>();
                        if (outage == null || !outage.IsActive || !(buildingBehaviours[i] is IBuilding) || CityPreparednessFacility.HasBackup(buildingBehaviours[i]))
                            buildingBehaviours[i].enabled = behaviourEnabled[i];
                        else outage.IncludeBuilding(gameObject, behaviourEnabled[i]);
                    }
            foreach (Collider part in GetComponentsInChildren<Collider>()) part.enabled = true;
        }
        UpdateAppearance();
        foreach (CityData city in Cities.cities.Values) city.RecalculateBuildings();
    }

    [SerializeField] private bool destroyed;
    public bool IsDestroyed => destroyed;
    public void DestroyObject()
    {
        if (destroyed) return;
        if (operation == Operation.Construction)
        {
            operation = Operation.None;
            IBuilding building = GetComponent<IBuilding>();
            if (building != null) owner?.SetBuildingAvailable(building, true);
        }
        else if (operation == Operation.Repair) operation = Operation.None;
        destroyed = true;
        BlastDebris.Spawn(buildingRenderer);
        health = 0f;
        if (buildingRenderers != null)
            foreach (Renderer part in buildingRenderers) if (part != null) part.enabled = false;
        if (buildingBehaviours != null)
            foreach (Behaviour behaviour in buildingBehaviours)
                if (behaviour != null && behaviour != this) behaviour.enabled = false;
        foreach (Collider part in GetComponentsInChildren<Collider>()) part.enabled = false;
        foreach (CityData city in Cities.cities.Values) city.RecalculateBuildings();
    }

    private void UpdateAppearance()
    {
        if (buildingRenderer == null) return;
        Color color = Color.Lerp(new Color(0.16f, 0.13f, 0.12f), originalColor, Condition);
        if (properties == null) properties = new MaterialPropertyBlock();
        buildingRenderer.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        buildingRenderer.SetPropertyBlock(properties);
    }
}
