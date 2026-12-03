using UnityEngine;
using System.Collections;
using UnityEngine.InputSystem;
using System.Collections.Generic;

// A small, self-contained crisis for the existing world scene.
public class CityFireEvent : MonoBehaviour
{
    public static CityFireEvent Instance { get; private set; }
    private bool panelOpen;
    public static bool IsMenuOpen => Instance != null && Instance.panelOpen;
    private static Rect PanelRect => new Rect(20f, Mathf.Min(ResourceUIManager.PanelBottom + 8f, Screen.height - 120f), Mathf.Min(440f, Screen.width - 40f), Mathf.Max(110f, Mathf.Min(450f, Screen.height - ResourceUIManager.PanelBottom - 28f)));
    public static Rect TabRect => new Rect(20f, Mathf.Min(ResourceUIManager.PanelBottom + 56f, Screen.height - 48f), 205f, 40f);
    public static float DashboardBottom => IsMenuOpen ? PanelRect.yMax : TabRect.yMax;
    public static void ClosePanel() { if (Instance != null) Instance.panelOpen = false; }
    public static bool IsPointerOverPanel
    {
        get
        {
            if (Instance == null || CityConstruction.IsMenuOpen || Mouse.current == null || (!Instance.panelOpen && FindAnyObjectByType<JackCityUI>() != null)) return false;
            Vector2 mouse = Mouse.current.position.ReadValue();
            return (Instance.panelOpen ? PanelRect : TabRect)
                .Contains(new Vector2(mouse.x, Screen.height - mouse.y));
        }
    }

    private enum Stage { Waiting, Warning, Active, Recovery }
    public bool HasAlert => stage != Stage.Waiting;
    public string Status => message;

    [SerializeField] private float firstEventDelay = 30f;
    [SerializeField] private float cooldown = 90f;
    [SerializeField] private float warningDuration = 8f;
    [SerializeField] private float fireDuration = 30f;
    [SerializeField] private float dangerRadius = 12f;
    [SerializeField] private float responseCost = 100f;
    [SerializeField] private float repairCost = 50f;
    [SerializeField] private float spreadDelay = 10f;
    [SerializeField] private float spreadRadius = 11f;
    [SerializeField] private AudioClip fireSound;

    private Stage stage;
    private float timer;
    private StaticResource target;
    private CityStructure affectedBuilding;
    private readonly List<CityStructure> damagedBuildings = new List<CityStructure>();
    private float damageTimer;
    private bool hasSpread;
    private Vector3 location;
    private GameObject fireVisual;
    private ParticleSystem flameParticles;
    private ParticleSystem smokeParticles;
    private Light fireLight;
    private Material fireMaterial;
    private readonly List<GameObject> fadingFires = new List<GameObject>();
    private GameObject damageVisual;
    private TownCameraController townCamera;
    private CityPowerOutage powerOutage;
    private CityDisasterEvent naturalDisaster;
    private Vector2 panelScroll;
    private bool showEventButtons;
    private GUISkin largeSkin;
    private string message = "No active emergencies.";
    private GameObject responseUnit;
    private GameObject dangerMarker;
    private bool responseEnRoute;

    private void Awake()
    {
        Instance = this;
        timer = firstEventDelay;
    }

    private void Start()
    {
        townCamera = FindFirstObjectByType<TownCameraController>();
        powerOutage = GetComponent<CityPowerOutage>();
        naturalDisaster = GetComponent<CityDisasterEvent>();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) TogglePanel();
        if (stage == Stage.Active)
        {
            UpdateBuildingDamage();
            UpdateFireVisual();
        }
        timer -= Time.deltaTime;
        if (timer > 0f || stage == Stage.Recovery)
            return;

        switch (stage)
        {
            case Stage.Waiting:
                StartWarning();
                break;
            case Stage.Warning:
                StartFire();
                break;
            case Stage.Active:
                FinishFire(false);
                break;
        }
    }

    public void StartFireEvent()
    {
        if (stage == Stage.Waiting) StartWarning();
    }

    private void StartWarning()
    {
        affectedBuilding = null;
        damagedBuildings.Clear();
        List<CityStructure> availableBuildings = CityStructure.All.FindAll(building => building != null && !building.IsDestroyed);
        if (availableBuildings.Count > 0)
        {
            affectedBuilding = availableBuildings[Random.Range(0, availableBuildings.Count)];
            if (affectedBuilding != null)
            {
                location = affectedBuilding.transform.position;
                stage = Stage.Warning;
                timer = warningDuration;
                message = "Fire warning in " + affectedBuilding.District + ". Dispatch a response.";
                return;
            }
        }
        Transform[] trees = ResourceManager.GetResourceTransforms(ResourceType.Wood);
        int start = trees.Length > 0 ? Random.Range(0, trees.Length) : 0;
        target = null;
        for (int i = 0; i < trees.Length; i++)
        {
            Transform tree = trees[(start + i) % trees.Length];
            if (tree == null) continue;
            StaticResource candidate = tree.GetComponent<StaticResource>();
            if (candidate != null && candidate.IsActiveResource && candidate.IsAvailable)
            {
                target = candidate;
                break;
            }
        }

        if (target == null)
        {
            timer = cooldown;
            message = "No available trees for a fire. Retrying later.";
            return;
        }

        location = target.transform.position;
        stage = Stage.Warning;
        timer = warningDuration;
        message = "Fire warning: dispatch a response before it spreads.";
    }

    private void StartFire()
    {
        if ((affectedBuilding == null || affectedBuilding.IsDestroyed) && (target == null || !target.IsActiveResource))
        {
            ResetEvent("The fire risk passed.");
            return;
        }

        stage = Stage.Active;
        timer = fireDuration;
        damageTimer = 0f;
        hasSpread = false;
        if (affectedBuilding != null) damagedBuildings.Add(affectedBuilding);
        message = "Fire active: nearby collectors are evacuating.";
        CreateDangerMarker();
        EnsureFireMaterial();
        fireVisual = new GameObject("Fire effect");
        Vector3 firePosition = location;
        Renderer targetRenderer = affectedBuilding != null ? affectedBuilding.GetComponentInChildren<Renderer>() : target != null ? target.GetComponentInChildren<Renderer>() : null;
        if (targetRenderer != null) firePosition.y = Mathf.Max(location.y, targetRenderer.bounds.max.y - 0.5f);
        fireVisual.transform.position = firePosition;
        fireVisual.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem particles = fireVisual.AddComponent<ParticleSystem>();
        flameParticles = particles;
        if (fireMaterial != null) particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMaterial;
        var main = particles.main;
        main.startLifetime = 2f;
        main.startSpeed = 3f;
        main.startSize = 3f;
        main.startColor = new Color(1f, 0.35f, 0.04f, 0.8f);
        main.maxParticles = 90;
        var emission = particles.emission;
        emission.rateOverTime = 40f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 1.5f;
        var flameColor = particles.colorOverLifetime;
        flameColor.enabled = true;
        var flameGradient = new Gradient();
        flameGradient.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.25f), 0f), new GradientColorKey(new Color(0.65f, 0.08f, 0.01f), 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        flameColor.color = flameGradient;
        particles.Play();
        var smokeObject = new GameObject("Smoke");
        smokeObject.transform.SetParent(fireVisual.transform, false);
        smokeParticles = smokeObject.AddComponent<ParticleSystem>();
        if (fireMaterial != null) smokeParticles.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMaterial;
        var smoke = smokeParticles.main;
        smoke.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
        smoke.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2f);
        smoke.startSize = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        smoke.startColor = new Color(0.22f, 0.21f, 0.2f, 0.5f);
        smoke.maxParticles = 50;
        var smokeShape = smokeParticles.shape;
        smokeShape.shapeType = ParticleSystemShapeType.Cone;
        smokeShape.angle = 20f;
        var smokeEmission = smokeParticles.emission;
        smokeEmission.rateOverTime = 8f;
        var smokeColor = smokeParticles.colorOverLifetime;
        smokeColor.enabled = true;
        var smokeGradient = new Gradient();
        smokeGradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.gray, 1f) },
            new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0f, 1f) });
        smokeColor.color = smokeGradient;
        smokeParticles.Play();
        var emberObject = new GameObject("Embers");
        emberObject.transform.SetParent(fireVisual.transform, false);
        var embers = emberObject.AddComponent<ParticleSystem>();
        if (fireMaterial != null) embers.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMaterial;
        var emberMain = embers.main;
        emberMain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        emberMain.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        emberMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        emberMain.startColor = new Color(1f, 0.55f, 0.08f, 1f);
        emberMain.maxParticles = 32;
        var emberShape = embers.shape;
        emberShape.shapeType = ParticleSystemShapeType.Cone;
        emberShape.angle = 25f;
        var emberEmission = embers.emission;
        emberEmission.rateOverTime = 8f;
        embers.Play();
        var lightObject = new GameObject("Fire light");
        lightObject.transform.SetParent(fireVisual.transform, false);
        fireLight = lightObject.AddComponent<Light>();
        fireLight.type = LightType.Point;
        fireLight.color = new Color(1f, 0.32f, 0.06f);
        fireLight.range = 12f;
        fireLight.shadows = LightShadows.None;
        if (fireSound != null)
        {
            var audio = fireVisual.AddComponent<AudioSource>();
            audio.clip = fireSound; audio.loop = true; audio.spatialBlend = 1f;
            audio.minDistance = 8f; audio.maxDistance = 120f; audio.volume = 0.7f; audio.Play();
        }
        UpdateFireVisual();
    }

    private void EnsureFireMaterial()
    {
        if (fireMaterial != null) return;
        fireMaterial = Resources.Load<Material>("FireParticle");
        if (fireMaterial == null) Debug.LogError("Fire particle material is missing.");
    }

    private void UpdateFireVisual()
    {
        float progress = 1f - Mathf.Clamp01(timer / Mathf.Max(0.1f, fireDuration));
        float intensity = Mathf.SmoothStep(0.15f, 1f, Mathf.Clamp01(progress * 3f));
        if (flameParticles != null) { var emission = flameParticles.emission; emission.rateOverTime = 40f * intensity; }
        if (smokeParticles != null) { var emission = smokeParticles.emission; emission.rateOverTime = 8f * intensity; }
        if (fireLight != null) fireLight.intensity = intensity * (1.5f + 0.25f * Mathf.Sin(Time.time * 9f));
    }

    private IEnumerator FadeFire(GameObject visual)
    {
        if (visual == null) yield break;
        foreach (var particles in visual.GetComponentsInChildren<ParticleSystem>())
            particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        var light = visual.GetComponentInChildren<Light>();
        var audio = visual.GetComponent<AudioSource>();
        float startIntensity = light != null ? light.intensity : 0f;
        float startVolume = audio != null ? audio.volume : 0f;
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            if (light != null) light.intensity = Mathf.Lerp(startIntensity, 0f, t / 2f);
            if (audio != null) audio.volume = Mathf.Lerp(startVolume, 0f, t / 2f);
            yield return null;
        }
        if (visual != null) Destroy(visual);
        fadingFires.Remove(visual);
    }

    private void UpdateBuildingDamage()
    {
        if (!hasSpread && timer <= fireDuration - spreadDelay)
        {
            hasSpread = true;
            foreach (CityStructure building in CityStructure.All)
            {
                if (building != null && !building.IsDestroyed && !damagedBuildings.Contains(building) &&
                    (building.transform.position - location).sqrMagnitude <= spreadRadius * spreadRadius)
                    damagedBuildings.Add(building);
            }
            if (damagedBuildings.Count > 1)
                message = "Fire is spreading to nearby buildings!";
        }
        damageTimer += Time.deltaTime;
        if (damageTimer < 1f) return;
        float elapsed = damageTimer;
        damageTimer = 0f;
        foreach (CityStructure building in damagedBuildings)
            if (building != null) building.Damage(2.5f * elapsed);
    }

    private void FinishFire(bool contained)
    {
        if (dangerMarker != null) Destroy(dangerMarker);
        if (contained && CityLifeDemo.Instance != null) CityLifeDemo.Instance.RecordContainedFire();
        if (fireVisual != null) { fadingFires.Add(fireVisual); StartCoroutine(FadeFire(fireVisual)); fireVisual = null; }
        flameParticles = null; smokeParticles = null; fireLight = null;
        bool damagedAny = damagedBuildings.Exists(building => building != null && building.IsDamaged);
        if (!contained && target != null && target.IsActiveResource)
        {
            target.Disable();
            damageVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            damageVisual.name = "Burned tree";
            damageVisual.transform.position = location + Vector3.up * 0.5f;
            damageVisual.transform.localScale = new Vector3(0.7f, 0.5f, 0.7f);
            Destroy(damageVisual.GetComponent<Collider>());
            damageVisual.GetComponent<Renderer>().material.color = new Color(0.18f, 0.12f, 0.1f);
            damagedAny = true;
        }
        if (damagedAny)
        {
            stage = Stage.Recovery;
            message = contained ? "Incendie maîtrisé. La zone nécessite des réparations." : "Le feu s'est éteint. La zone nécessite des réparations.";
        }
        else ResetEvent(contained ? "Incendie maîtrisé. La zone est sûre." : "Le feu s'est éteint. La zone est sûre.");
    }

    private void ResetEvent(string result)
    {
        stage = Stage.Waiting;
        timer = cooldown;
        target = null;
        affectedBuilding = null;
        damagedBuildings.Clear();
        message = result;
    }

    public bool RepairFireDamage()
    {
        if (stage != Stage.Recovery || PlayerInfo.Instance.getMoney < repairCost) return false;
        foreach (CityStructure building in damagedBuildings)
            if (building != null && building.IsDamaged) building.BeginRepair(6f);
        if (target != null) target.Restore();
        if (damageVisual != null) Destroy(damageVisual);
        PlayerInfo.Instance.addMoney(-repairCost);
        ResetEvent("The damaged area has been restored.");
        return true;
    }

    public bool RebuildDestroyedBuildings()
    {
        if (!CityStructure.All.Exists(building => building != null && building.IsDestroyed) || PlayerInfo.Instance.getMoney < 150f)
            return false;
        foreach (CityStructure building in CityStructure.All)
            if (building != null && building.IsDestroyed) building.Repair();
        PlayerInfo.Instance.addMoney(-150f);
        message = "Destroyed buildings rebuilt.";
        return true;
    }

    public bool TryGetDanger(Vector3 position, out Vector3 dangerCenter)
    {
        dangerCenter = location;
        return stage == Stage.Active && (position - location).sqrMagnitude < dangerRadius * dangerRadius;
    }

    private void CreateDangerMarker()
    {
        if (dangerMarker != null) Destroy(dangerMarker);
        dangerMarker = new GameObject("Fire danger zone");
        var line = dangerMarker.AddComponent<LineRenderer>();
        line.useWorldSpace = true; line.loop = true; line.positionCount = 64;
        line.startWidth = line.endWidth = .3f;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) line.material = new Material(shader);
        line.startColor = line.endColor = new Color(1f, .15f, .05f, .9f);
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / line.positionCount;
            line.SetPosition(i, new Vector3(location.x + Mathf.Cos(angle) * dangerRadius, location.y + .2f, location.z + Mathf.Sin(angle) * dangerRadius));
        }
    }

    public bool DispatchFireResponse()
    {
        if (Time.timeScale <= 0f) { message = "Reprenez la simulation pour envoyer une équipe."; return false; }
        if (stage != Stage.Warning && stage != Stage.Active) return false;
        if (responseEnRoute) { message = "L'équipe de pompiers est déjà en intervention ou en retour."; return false; }
        CityLifeDemo demo = CityLifeDemo.Instance;
        if (demo == null)
        {
            if (!PlayerInfo.Instance.TrySpend(responseCost)) { message = "Not enough money to dispatch a response."; return false; }
            FinishFire(true);
            return true;
        }
        CityStructure station = demo != null ? demo.FindStation() : null;
        if (station == null) { message = "Aucune caserne disponible : construisez ou réparez une caserne."; return false; }
        if (!PlayerInfo.Instance.TrySpend(responseCost)) { message = "Fonds insuffisants pour envoyer les pompiers."; return false; }
        StartCoroutine(Respond(station));
        return true;
    }

    private IEnumerator Respond(CityStructure station)
    {
        responseEnRoute = true;
        responseUnit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        responseUnit.name = "Équipe de pompiers";
        Destroy(responseUnit.GetComponent<Collider>());
        responseUnit.transform.localScale = new Vector3(1.6f, 1.2f, 2.5f);
        responseUnit.transform.position = station.transform.position + Vector3.right * 3f;
        responseUnit.GetComponent<Renderer>().material.color = Color.red;
        var emergencyUnit = responseUnit.AddComponent<CityEmergencyUnit>();
        emergencyUnit.Configure(CityEmergencyService.Fire, 12f);
        message = "Pompiers en route.";
        while (responseUnit != null && station != null && !station.IsDestroyed && (stage == Stage.Warning || stage == Stage.Active))
        {
            Vector3 destination = new Vector3(location.x, responseUnit.transform.position.y, location.z);
            if (emergencyUnit.MoveTo(destination, 3f)) break;
            yield return null;
        }
        if (station != null && !station.IsDestroyed && (stage == Stage.Warning || stage == Stage.Active))
        {
            message = "Les pompiers maîtrisent le feu.";
            while (stage == Stage.Warning && station != null && !station.IsDestroyed) yield return null;
            var firefighters = new List<GameObject>();
            for (int i = 0; i < 2; i++)
            {
                var firefighter = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                firefighter.name = "Pompier";
                firefighter.transform.position = responseUnit.transform.position + new Vector3(i == 0 ? -1.5f : 1.5f, 0f, 0f);
                firefighter.transform.localScale = new Vector3(.6f, .8f, .6f);
                firefighter.GetComponent<Renderer>().material.color = new Color(.95f, .75f, .1f);
                Destroy(firefighter.GetComponent<Collider>());
                firefighters.Add(firefighter);
            }
            var hoseObject = new GameObject("Jet d'eau");
            var hose = hoseObject.AddComponent<LineRenderer>();
            hose.positionCount = 2; hose.startWidth = .18f; hose.endWidth = .35f;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) hose.material = new Material(shader);
            hose.startColor = hose.endColor = new Color(.35f, .75f, 1f);
            hose.SetPosition(0, firefighters[0].transform.position + Vector3.up);
            hose.SetPosition(1, location + Vector3.up * 2f);
            yield return new WaitForSeconds(3f);
            if (station != null && !station.IsDestroyed && (stage == Stage.Warning || stage == Stage.Active)) FinishFire(true);
            Destroy(hoseObject);
            foreach (var firefighter in firefighters) if (firefighter != null) Destroy(firefighter);
        }
        else if (station == null || station.IsDestroyed) message = "Intervention interrompue : caserne détruite.";
        while (responseUnit != null && station != null && !station.IsDestroyed)
        {
            Vector3 home = station.transform.position + Vector3.right * 3f;
            home.y = responseUnit.transform.position.y;
            if (emergencyUnit.MoveTo(home, 1f)) break;
            yield return null;
        }
        if (responseUnit != null) Destroy(responseUnit);
        responseEnRoute = false;
    }

    public void TogglePanel()
    {
        panelOpen = !panelOpen;
        if (panelOpen && CityConstruction.IsMenuOpen)
            FindAnyObjectByType<CityConstruction>()?.ToggleMenu();
    }

    private void OnGUI()
    {
        if (CityConstruction.IsMenuOpen) return;
        if (!panelOpen)
        {
            if (FindAnyObjectByType<JackCityUI>() == null && GUI.Button(TabRect, "Events (F)")) TogglePanel();
            return;
        }
        GUISkin previousSkin = GUI.skin;
        if (largeSkin == null)
        {
            largeSkin = Instantiate(GUI.skin);
            largeSkin.label.fontSize = 20;
            largeSkin.label.wordWrap = true;
            largeSkin.button.fontSize = 19;
            largeSkin.button.fixedHeight = 42;
            largeSkin.button.wordWrap = true;
        }
        GUI.skin = largeSkin;
        GUILayout.BeginArea(PanelRect, GUI.skin.box);
        panelScroll = GUILayout.BeginScrollView(panelScroll);
        GUILayout.BeginHorizontal();
        GUILayout.Label("CITY EMERGENCIES");
        if (GUILayout.Button("Close (F)", GUILayout.Width(130f))) TogglePanel();
        GUILayout.EndHorizontal();
        GUILayout.Label("Citizens: " + (CityLifeDemo.Instance != null ? CityLifeDemo.Instance.VisibleResidents : CityPedestrian.CitizenCount) + " | Injured: " + CityPedestrian.InjuredCount);
        if (CityPedestrian.InjuredCount > 0 && GUILayout.Button("Dispatch medical aid ($100)"))
            if (!CityPedestrian.DispatchMedicalAid()) message = "Medical aid needs $100 and an operational emergency station.";
        GUILayout.Label(message);
        if (stage != Stage.Waiting)
        {
            GUILayout.Label("Location: " + location.x.ToString("F0") + ", " + location.z.ToString("F0"));
            GUILayout.Label("Severity: " + (stage == Stage.Active ? "High" : stage == Stage.Warning ? "Warning" : "Recovery"));
            if (affectedBuilding != null && !affectedBuilding.IsDestroyed)
            {
                GUILayout.Label("Building condition: " + Mathf.RoundToInt(affectedBuilding.Condition * 100f) + "%");
                if (damagedBuildings.Count > 1) GUILayout.Label("Buildings affected: " + damagedBuildings.Count);
            }
            if (townCamera != null && GUILayout.Button("Focus on location")) townCamera.FocusOnGround(location);
        }
        if ((stage == Stage.Warning || stage == Stage.Active) && GUILayout.Button("Dispatch fire response ($" + responseCost + ")"))
        {
            DispatchFireResponse();
        }
        if (stage == Stage.Recovery && GUILayout.Button("Restore area ($" + repairCost + ")"))
        {
            if (!RepairFireDamage()) message = "Not enough money to restore this area.";
        }
        if (powerOutage != null && powerOutage.IsActive)
        {
            GUILayout.Space(4f);
            GUILayout.Label(powerOutage.Status);
            if (powerOutage.IsActive && GUILayout.Button("Repair power ($" + powerOutage.RepairCost + ")"))
            {
                if (!powerOutage.DispatchRepair()) message = "Not enough money to repair power.";
            }
        }
        if (naturalDisaster != null && naturalDisaster.HasIncident)
        {
            GUILayout.Space(4f);
            GUILayout.Label(naturalDisaster.Status);
            if (naturalDisaster.CanRespond && GUILayout.Button("Prepare emergency response ($100)"))
                if (!naturalDisaster.DispatchResponse()) message = "Not enough money to prepare the area.";
            if (naturalDisaster.HasIncident && GUILayout.Button("Focus on natural disaster")) naturalDisaster.Focus();
            if (naturalDisaster.NeedsRepair && GUILayout.Button("Repair disaster damage ($" + naturalDisaster.RepairCost + ")"))
            {
                if (!naturalDisaster.Repair()) message = "Not enough money to repair disaster damage.";
            }
        }
        CityLegacyEvents legacy = CityLegacyEvents.Instance;
        if (legacy != null && legacy.IsReady && legacy.RaidRunning)
        {
            GUILayout.Label(legacy.Status);
            if (GUILayout.Button("Dispatch security ($100)") && !legacy.DispatchSecurity())
                message = "Not enough money to dispatch security.";
        }

        if (GUILayout.Button(showEventButtons ? "Hide event controls" : "Start an event"))
            showEventButtons = !showEventButtons;

        if (showEventButtons)
        {
            if (stage == Stage.Waiting && GUILayout.Button("Fire")) StartFireEvent();
            if (powerOutage != null && !powerOutage.IsActive && GUILayout.Button("Power outage"))
                powerOutage.TriggerOutage();
            if (legacy != null && legacy.IsReady)
            {
                if (!legacy.RaidRunning && GUILayout.Button("Bandit raid")) legacy.StartRaid();
                if (GUILayout.Button("Nuclear event")) legacy.LaunchBomb();
            }

            CityStructure eventTarget = CityStructure.RandomIntact();
            if (naturalDisaster != null && !naturalDisaster.HasIncident && eventTarget != null)
            {
                foreach (CityDisasterEvent.Disaster type in System.Enum.GetValues(typeof(CityDisasterEvent.Disaster)))
                {
                    string label = type.ToString();
                    if (GUILayout.Button(label) && naturalDisaster.TryStartAtRandomBuilding(type))
                        naturalDisaster.Focus();
                }
            }
        }

        if (CityStructure.All.Exists(building => building != null && building.IsDestroyed))
        {
            if (GUILayout.Button("Rebuild destroyed buildings ($150)"))
            {
                if (!RebuildDestroyedBuildings()) message = "Not enough money to rebuild.";
            }
        }


        GUILayout.EndScrollView();
        GUILayout.EndArea();
        GUI.skin = previousSkin;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (largeSkin != null) Destroy(largeSkin);
        if (fireVisual != null) Destroy(fireVisual);
        foreach (GameObject visual in fadingFires) if (visual != null) Destroy(visual);
        fadingFires.Clear();
        if (damageVisual != null) Destroy(damageVisual);
        if (dangerMarker != null) Destroy(dangerMarker);
        if (responseUnit != null) Destroy(responseUnit);
    }
}
