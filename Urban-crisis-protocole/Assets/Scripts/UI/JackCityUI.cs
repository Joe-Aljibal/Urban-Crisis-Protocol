using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Connects Jack's panel to the integrated city's existing systems.
public class JackCityUI : MonoBehaviour
{
    private PanelRenderer panel;
    private VisualElement root;
    private CityConstruction construction;
    private ResearchTreeUI research;
    private IBuilding selected;
    private GameObject selectedObject;
    private CityStructure selectedFacility;
    private Label placementStatus;
    private Label financeStatus;
    private Button alertButton;
    private VisualElement placementPanel;
    private VisualElement emergencyPanel;
    private Label overlayLegend;
    private CityNeedsOverlay overlay;
    private CitySelectionHighlight selectionHighlight;
    private CityNeedsOverlay.Layer previousOverlay;
    private Vector3 stationSite;
    private bool stationPreview;
    private bool resourcesOpen;
    private float nextEmergencyRefresh;
    private string stationMessage = "";
    private static JackCityUI instance;
    private Label missionStatus;
    private Label citizenStatus;
    private Label neighborhoodStatus;
    private DemoResident selectedCitizen;
    private CityGuidePanels guidePanels;
    private CityPowerOutage outage;
    private Button placeButton;
    private Button repairButton;
    private Button upgradeButton;
    private Label repairReason;
    private Label upgradeReason;
    private Label hoverTooltip;
    private Label progressText;
    private VisualElement progressTrack;
    private VisualElement progressFill;
    private float nextHoverCheck;
    [SerializeField, Min(0.1f)] private float repairDuration = 6f;
    private bool showCards;
    private bool saveShortcutHeld, f5Held, f9Held;
    private int section = -1;

    private void Awake()
    {
        instance = this;
        panel = GetComponent<PanelRenderer>();
        research = GetComponent<ResearchTreeUI>();
        panel.RegisterUIReloadCallback(Setup);
        research.ResearchChanged += RefreshOpenSection;
    }

    private void Start()
    {
        construction = FindAnyObjectByType<CityConstruction>();
        if (CityLifeDemo.Instance == null) gameObject.AddComponent<CityLifeDemo>();
        if (CityScenario.Instance == null) gameObject.AddComponent<CityScenario>();
        CitySaveManager.Ensure();
    }
    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (panel != null) panel.UnregisterUIReloadCallback(Setup);
        if (research != null) research.ResearchChanged -= RefreshOpenSection;
    }
    private void RefreshOpenSection()
    {
        if (!showCards || section < 0) return;
        showCards = false;
        if (section >= 6) ShowActionSection(section);
        else ShowSection(section);
    }

    private void Setup(PanelRenderer renderer, VisualElement visual, int version)
    {
        root = visual;
        guidePanels = GetComponent<CityGuidePanels>();
        if (guidePanels == null) guidePanels = gameObject.AddComponent<CityGuidePanels>();
        guidePanels.Build(root);
        root.RegisterCallback<GeometryChangedEvent>(evt => root.EnableInClassList("compact-hud", evt.newRect.width < 900f));
        placementPanel = root.Q("PlacementPanel");
        placementStatus = root.Q<Label>("PlacementStatus");
        financeStatus = root.Q<Label>("FinanceStatus");
        alertButton = root.Q<Button>("AlertButton");
        missionStatus = root.Q<Label>("MissionStatus");
        citizenStatus = root.Q<Label>("CitizenStatus");
        overlayLegend = root.Q<Label>("OverlayLegend");
        emergencyPanel = root.Q("EmergencyPanel");
        placeButton = root.Q<Button>("PlaceButton");
        placeButton.clicked += () => FindAnyObjectByType<BuildingManager>()?.PlaceSelectedInBuildArea();
        root.Q<Button>("ConfirmStationButton").clicked += ConfirmStation;
        root.Q<Button>("CancelStationButton").clicked += CancelStation;
        alertButton.clicked += () => { resourcesOpen = false; CityFireEvent.Instance?.TogglePanel(); };
        root.Q<Button>("StormChallenge").clicked += () => CityScenario.Instance?.StartChallenge(CityDisasterEvent.Disaster.Thunderstorm);
        root.Q<Button>("QuakeChallenge").clicked += () => CityScenario.Instance?.StartChallenge(CityDisasterEvent.Disaster.Earthquake);
        root.Q<Button>("SaveGame").clicked += () => CitySaveManager.Instance?.Save(false);
        root.Q<Button>("LoadGame").clicked += () => CitySaveManager.Instance?.Load(false);
        root.Q<Button>("LoadAuto").clicked += () => CitySaveManager.Instance?.Load(true);
        root.Q<Button>("ResourceStatus").clicked += () => { resourcesOpen = !resourcesOpen; CityFireEvent.ClosePanel(); };
        root.Q<Button>("CloseResourcesButton").clicked += () => resourcesOpen = false;
        root.Q<Button>("AdvanceClockButton").clicked += () => FindAnyObjectByType<ResourceUIManager>()?.AdvanceClock();
        root.Q<Button>("FacilityClose").clicked += CloseBuilding;
        root.Q<Button>("FacilityRepair").clicked += RepairFacility;
        overlay = GetComponent<CityNeedsOverlay>();
        if (overlay == null) overlay = gameObject.AddComponent<CityNeedsOverlay>();
        selectionHighlight = GetComponent<CitySelectionHighlight>();
        if (selectionHighlight == null) selectionHighlight = gameObject.AddComponent<CitySelectionHighlight>();
        BindOverlay("OverlayOff", CityNeedsOverlay.Layer.Off);
        BindOverlay("OverlayFire", CityNeedsOverlay.Layer.Fire);
        BindOverlay("OverlayPower", CityNeedsOverlay.Layer.Power);
        BindOverlay("OverlayWater", CityNeedsOverlay.Layer.Water);
        BindOverlay("OverlayCondition", CityNeedsOverlay.Layer.Condition);
        BindOverlay("OverlayRisk", CityNeedsOverlay.Layer.Risk);
        root.Q("BuildingInfo").style.display = DisplayStyle.None;
        root.Q("BuildingPopUp").style.display = DisplayStyle.None;
        root.Q("BuildingsContainer").style.display = DisplayStyle.None;
        string[] buttons = { "HousesSelector", "BusinessesSelector", "ElectricitySelector", "WaterSelector", "MilitarySelector", "ResearchSelector" };
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            var button = root.Q<Button>(buttons[i]);
            button.clicked += () => ShowSection(index);
            button.tooltip = new[] { "Housing", "Businesses", "Electricity", "Water", "Military", "Research" }[i];
        }
        root.Q<Button>("ResearchTreeButton").clicked += () => research.ToggleResearchPage();
        var sellButton = root.Q<Button>("SellButton");
        sellButton.clicked += SellSelected;
        sellButton.tooltip = "Sell the selected building for 80% of its price.";
        var popup = root.Q("BuildingDetailsContent");
        var closeBuilding = new Button(CloseBuilding) { text = "×", name = "CloseBuildingButton", tooltip = "Close building details" };
        closeBuilding.AddToClassList("hud-action"); closeBuilding.AddToClassList("hud-close"); root.Q("BuildingPopUp").Add(closeBuilding);
        progressText = new Label { name = "OperationProgressText" }; progressText.AddToClassList("hud-copy");
        progressTrack = new VisualElement { name = "OperationProgress" }; progressTrack.AddToClassList("hud-progress-track");
        progressFill = new VisualElement(); progressFill.AddToClassList("hud-progress-fill"); progressTrack.Add(progressFill);
        popup.Insert(popup.childCount - 1, progressText);
        popup.Insert(popup.childCount - 1, progressTrack);
        repairButton = new Button(RepairSelected) { name = "RepairButton", text = "Repair", tooltip = "Repair this building over time; the cost is shown on the button." };
        repairButton.AddToClassList("hud-action"); popup.Insert(popup.childCount - 1, repairButton);
        repairReason = new Label(); repairReason.AddToClassList("hud-copy"); popup.Insert(popup.childCount - 1, repairReason);
        upgradeButton = new Button(UpgradeSelected) { name = "UpgradeButton", text = "Upgrade" };
        upgradeButton.AddToClassList("hud-action"); popup.Insert(popup.childCount - 1, upgradeButton);
        upgradeReason = new Label(); upgradeReason.AddToClassList("hud-copy"); popup.Insert(popup.childCount - 1, upgradeReason);
        neighborhoodStatus = new Label { name = "NeighborhoodNeeds", pickingMode = PickingMode.Ignore };
        neighborhoodStatus.AddToClassList("hud-neighborhood"); neighborhoodStatus.style.display = DisplayStyle.None;
        popup.Insert(popup.childCount - 1, neighborhoodStatus);
        hoverTooltip = new Label { name = "BuildingHoverTooltip", pickingMode = PickingMode.Ignore };
        hoverTooltip.AddToClassList("hud-tooltip"); hoverTooltip.style.display = DisplayStyle.None; root.Add(hoverTooltip);
        var speedButton = root.Q<Button>("SpeedButton");
        if (speedButton != null) { speedButton.tooltip = "Switch between normal and double simulation speed."; speedButton.clicked += () => FindAnyObjectByType<DayNightCycle>()?.ToggleSpeed(); }
        var population = root.Q<Label>("PopulationValue");
        if (population != null) population.tooltip = "Total residents, including workers.";
        SetupAction("CasinoButton", "ToolbarIcons/Casino", "Casino", () => ShowActionSection(6));
        SetupAction("EventsButton", "ToolbarIcons/Events", "Events", () => ShowActionSection(7));
        SetupAction("AtomicBombButton", "ToolbarIcons/AtomicBomb", "Atomic bomb", () => ShowActionSection(8));
    }

    private void SetupAction(string buttonName, string imagePath, string fallback, System.Action action)
    {
        Button button = root.Q<Button>(buttonName);
        if (button == null) return;
        Texture2D texture = Resources.Load<Texture2D>(imagePath);
        if (texture != null)
        {
            button.style.backgroundImage = new StyleBackground(texture);
            button.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
        }
        else button.text = fallback;
        button.tooltip = fallback;
        button.clicked += action;
    }

    private void Update()
    {
        if (root == null) return;
        var p = PlayerInfo.Instance;
        if (Keyboard.current != null && CitySaveManager.Instance != null)
        {
            bool saving = (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed) && Keyboard.current.sKey.isPressed;
            if (saving && !saveShortcutHeld) CitySaveManager.Instance.Save(false);
            saveShortcutHeld = saving;
            bool f5 = Keyboard.current.f5Key.isPressed;
            bool f9 = Keyboard.current.f9Key.isPressed;
            if (f5 && !f5Held && !saving) CitySaveManager.Instance.Save(false);
            if (f9 && !f9Held)
                CitySaveManager.Instance.Load(Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            f5Held = f5; f9Held = f9;
            if (Keyboard.current.oKey.wasPressedThisFrame && overlay != null)
            {
                if (stationPreview) CancelStation();
                overlay.SetLayer((CityNeedsOverlay.Layer)(((int)overlay.Current + 1) % 6)); UpdateOverlayButtons();
            }
        }
        else { saveShortcutHeld = false; f5Held = false; f9Held = false; }
        var saves = CitySaveManager.Instance;
        if (saves != null)
        {
            bool manual = saves.HasSave(false), automatic = saves.HasSave(true);
            string availability = !manual && !automatic ? "No saves yet. Autosave runs every 2 minutes." : !manual ? "No manual save yet." : !automatic ? "No autosave yet." : "Manual save and autosave available.";
            Set("SaveStatus", string.IsNullOrEmpty(saves.Status) ? availability : saves.Status + "\n" + availability);
            root.Q<Button>("LoadGame").tooltip = manual ? "Load the manual save." : "No manual save yet.";
            root.Q<Button>("LoadAuto").tooltip = automatic ? "Load the autosave." : "No autosave yet.";
            root.Q<Button>("LoadGame").SetEnabled(!saves.Loading && manual);
            root.Q<Button>("LoadAuto").SetEnabled(!saves.Loading && automatic);
            root.Q<Button>("SaveGame").SetEnabled(!saves.Loading);
        }
        if (construction == null) construction = FindAnyObjectByType<CityConstruction>();
        var manager = construction != null ? construction.GetComponentInChildren<BuildingManager>() : null;
        if (manager == null) manager = FindAnyObjectByType<BuildingManager>();
        bool regularPlacement = manager != null && manager.HasSelection && !stationPreview;
        placementPanel.style.display = regularPlacement || stationPreview ? DisplayStyle.Flex : DisplayStyle.None;
        placeButton.style.display = regularPlacement ? DisplayStyle.Flex : DisplayStyle.None;
        root.Q("ConfirmStationButton").style.display = stationPreview ? DisplayStyle.Flex : DisplayStyle.None;
        root.Q("CancelStationButton").style.display = stationPreview ? DisplayStyle.Flex : DisplayStyle.None;
        if (stationPreview)
        {
            bool enough = p.GetMoney >= CityLifeDemo.StationMoneyCost && p.GetWood >= CityLifeDemo.StationWoodCost;
            root.Q<Button>("ConfirmStationButton").SetEnabled(enough);
            string requirement = p.GetMoney < CityLifeDemo.StationMoneyCost && p.GetWood < CityLifeDemo.StationWoodCost ? "! Need $150 and 5 wood." :
                p.GetMoney < CityLifeDemo.StationMoneyCost ? "! Need $150." : p.GetWood < CityLifeDemo.StationWoodCost ? "! Need 5 wood." : "";
            placementStatus.text = $"Fire station: $150 + 5 wood | range 60 | {overlay.PreviewHomes} homes, {overlay.PreviewResidents} residents in range\n" +
                (!string.IsNullOrEmpty(requirement) ? requirement : string.IsNullOrEmpty(stationMessage) ? "Confirm to build at the highlighted site." : stationMessage);
        }
        else if (regularPlacement)
        {
            var card = manager.CurrentCard;
            var building = card != null && card.completPrefab != null ? card.completPrefab.GetComponent<IBuilding>() : null;
            string name = building?.GetBuildingSO().FrenchName() ?? card?.name ?? "Bâtiment";
            placementStatus.text = $"{name} · ${building?.GetPrice() ?? 0}\n{manager.Status}\nClic : construire · R : pivoter · clic droit : annuler";
        }
        Set("MoneyValue", "$" + p.FormattedMoney);
        financeStatus.text = $"NET ${p.NetPerSecond:F2}/s\nIncome ${p.IncomePerSecond:F2} · Upkeep ${p.ExpensesPerSecond:F2}";
        financeStatus.EnableInClassList("hud-negative", p.NetPerSecond < 0f);
        root.Q<Button>("ResourceStatus").text = $"WOOD {p.GetWood}   STONE {p.GetStone}\nCOAL {p.getCoal}  ·  Details";
        if (outage == null) outage = FindAnyObjectByType<CityPowerOutage>();
        var fire = CityFireEvent.Instance;
        int incidents = (outage != null && outage.IsActive ? 1 : 0) + (fire != null && fire.HasAlert ? 1 : 0) +
            (CityDisasterEvent.Instance != null && CityDisasterEvent.Instance.HasIncident ? 1 : 0) +
            (CityLegacyEvents.Instance != null && CityLegacyEvents.Instance.RaidRunning ? 1 : 0);
        alertButton.text = incidents > 0 ? "! " + incidents + " active incident(s)  ·  Manage (F)" : "Emergency center (F)";
        alertButton.EnableInClassList("hud-alert", incidents > 0);
        if (missionStatus != null && CityScenario.Instance != null)
            missionStatus.text = CityScenario.Instance.Objective + "\n" + (string.IsNullOrEmpty(stationMessage) || stationPreview ? CityScenario.Instance.Notice : stationMessage) +
                (CityLifeDemo.Instance != null && !string.IsNullOrEmpty(CityLifeDemo.Instance.Notice) ? "\n" + CityLifeDemo.Instance.Notice : "");
        var challenges = root.Q("ChallengeControls");
        challenges.style.display = CityScenario.Instance != null && CityScenario.Instance.Complete ? DisplayStyle.Flex : DisplayStyle.None;
        bool canChallenge = CityScenario.Instance != null && CityScenario.Instance.Complete && !CityScenario.Instance.ChallengeActive &&
            CityDisasterEvent.Instance != null && !CityDisasterEvent.Instance.HasIncident;
        root.Q<Button>("StormChallenge").SetEnabled(canChallenge);
        root.Q<Button>("QuakeChallenge").SetEnabled(canChallenge);
        Set("ChallengeReason", CityScenario.Instance != null && CityScenario.Instance.Complete && !canChallenge ? "! Resolve the current disaster or challenge first." : "");
        if (overlayLegend != null && overlay != null) overlayLegend.text = overlay.Legend;
        bool emergencyOpen = CityFireEvent.IsMenuOpen;
        if (emergencyOpen) resourcesOpen = false;
        emergencyPanel.style.display = emergencyOpen ? DisplayStyle.Flex : DisplayStyle.None;
        root.Q("ResourcePanel").style.display = resourcesOpen ? DisplayStyle.Flex : DisplayStyle.None;
        if (resourcesOpen)
        {
            var resources = FindAnyObjectByType<ResourceUIManager>();
            Set("ResourceDetails", resources != null ? resources.IntegratedDetails : "Resource details unavailable.");
        }
        if (emergencyOpen && Time.unscaledTime >= nextEmergencyRefresh)
        {
            nextEmergencyRefresh = Time.unscaledTime + .5f;
            CityEmergencyHud.Refresh(emergencyPanel);
        }
        if (selected != null && selectedObject != null)
            root.Q("BuildingPopUp").style.display = emergencyOpen || resourcesOpen ? DisplayStyle.None : DisplayStyle.Flex;
        var facilityPanel = root.Q("FacilityPanel");
        facilityPanel.style.display = selectedFacility != null && !emergencyOpen && !resourcesOpen ? DisplayStyle.Flex : DisplayStyle.None;
        if (selectedFacility != null) UpdateFacility();
        if (selectedCitizen != null)
        {
            citizenStatus.text = selectedCitizen.CitizenName + " | " + selectedCitizen.Role + "\nHome: " + (selectedCitizen.Home != null ? selectedCitizen.Home.name : "none") + " | " + selectedCitizen.Activity;
            citizenStatus.style.display = emergencyOpen || resourcesOpen ? DisplayStyle.None : DisplayStyle.Flex;
        }
        else if (citizenStatus != null) citizenStatus.style.display = DisplayStyle.None;
        Set("PopulationValue", p.GetPopulation.ToString());
        Set("ElectricityValue", p.GetElectricityUsed + " / " + p.GetElectricity);
        Set("WaterValue", p.GetWaterUsed + " / " + p.GetWater);
        Set("ResearchPointsValue", p.GetResearchPoints().ToString("F0"));
        Set("ResearchPoints", p.GetResearchPoints().ToString("F0"));
        var speedButton = root.Q<Button>("SpeedButton");
        if (speedButton != null) speedButton.text = Time.timeScale == 0f ? "Pause" : (Time.timeScale > 1f ? "2x" : "1x");
        selectionHighlight.Select(selectedObject != null ? selectedObject.GetComponent<CityStructure>() : selectedFacility);
        UpdateBuildingHover();
        if (selected != null && selectedObject != null) UpdateSelectedBuilding();
        else if (selected != null) { selected = null; root.Q("BuildingPopUp").style.display = DisplayStyle.None; if (neighborhoodStatus != null) neighborhoodStatus.style.display = DisplayStyle.None; }
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame || Camera.main == null) return;
        if (GamblingPanelUI.IsOpen || IsPointerOverHud || CityFireEvent.IsPointerOverPanel) return;
        var pos = Mouse.current.position.ReadValue();
        if (Physics.Raycast(Camera.main.ScreenPointToRay(pos), out RaycastHit hit))
        {
            var citizen = hit.collider.GetComponentInParent<DemoResident>();
            if (citizen != null)
            {
                selectedCitizen = citizen;
                guidePanels?.SelectResident(citizen);
                CloseBuilding();
                resourcesOpen = false;
                CityFireEvent.ClosePanel();
                citizenStatus.style.display = DisplayStyle.Flex;
                return;
            }
            selectedCitizen = null;
            citizenStatus.style.display = DisplayStyle.None;
            var building = hit.collider.GetComponentInParent<MonoBehaviour>();
            if (building == null) return;
            var target = hit.collider.GetComponentInParent<CityStructure>();
            if (target == null) return;
            selected = target.GetComponent<IBuilding>();
            selectedObject = selected != null ? target.gameObject : null;
            resourcesOpen = false; CityFireEvent.ClosePanel();
            if (selected != null) { selectedFacility = null; ShowBuilding(); }
            else { root.Q("BuildingPopUp").style.display = DisplayStyle.None; selectedFacility = target; UpdateFacility(); }
        }
    }

    private void Set(string name, string value) { var label = root.Q<Label>(name); if (label != null) label.text = value; }

    // Only elements explicitly marked as HUD surfaces consume world clicks.
    public static bool IsPointerOverHud
    {
        get
        {
            if (instance == null || instance.root == null || instance.root.panel == null || Mouse.current == null) return false;
            Vector2 mouse = Mouse.current.position.ReadValue();
            Vector2 point = RuntimePanelUtils.ScreenToPanel(instance.root.panel, new Vector2(mouse.x, Screen.height - mouse.y));
            for (VisualElement hit = instance.root.panel.Pick(point); hit != null; hit = hit.parent)
                if (hit.ClassListContains("hud-block")) return true;
            return false;
        }
    }
    public static bool IsIntegratedHudActive => instance != null;
    public static void ToggleConstructionHotkey() { if (instance != null && instance.root != null) instance.ShowSection(0); }

    private void BindOverlay(string name, CityNeedsOverlay.Layer layer)
    {
        root.Q<Button>(name).clicked += () =>
        {
            if (stationPreview) CancelStation();
            overlay.SetLayer(layer); UpdateOverlayButtons();
        };
        UpdateOverlayButtons();
    }
    private void UpdateOverlayButtons()
    {
        if (root == null || overlay == null) return;
        string[] names = { "OverlayOff", "OverlayFire", "OverlayPower", "OverlayWater", "OverlayCondition", "OverlayRisk" };
        for (int i = 0; i < names.Length; i++) root.Q<Button>(names[i])?.EnableInClassList("overlay-active", (int)overlay.Current == i);
    }
    private void BeginStationPreview()
    {
        var demo = CityLifeDemo.Instance;
        if (demo == null || !demo.TryFindStationSite(out stationSite))
        { stationMessage = "No valid fire station site is available."; return; }
        FindAnyObjectByType<BuildingManager>()?.ResetDefaultBuilding();
        CloseBuilding(); selectedCitizen = null; resourcesOpen = false; CityFireEvent.ClosePanel();
        previousOverlay = overlay.Current;
        stationPreview = true; stationMessage = "";
        overlay.PreviewStation(stationSite); UpdateOverlayButtons();
        FindAnyObjectByType<TownCameraController>()?.FocusOnGround(stationSite);
    }
    private void CancelStation()
    {
        if (!stationPreview) return;
        stationPreview = false; overlay.CancelPreview(); overlay.SetLayer(previousOverlay); UpdateOverlayButtons();
    }
    private void ConfirmStation()
    {
        if (!stationPreview || CityLifeDemo.Instance == null) return;
        if (CityLifeDemo.Instance.BuildStationAt(stationSite)) { stationMessage = ""; CancelStation(); }
        else stationMessage = CityLifeDemo.Instance.Notice;
    }

    // The action menus share the same panel and toggle behavior as the building categories.
    private ScrollView OpenSection(int value)
    {
        showCards = !showCards || section != value;
        section = value;
        var container = root.Q<ScrollView>("BuildingsContainer");
        container.Clear();
        container.style.display = showCards ? DisplayStyle.Flex : DisplayStyle.None;
        return container;
    }

    private void ShowActionSection(int value)
    {
        if (CityFireEvent.IsMenuOpen) CityFireEvent.ClosePanel();
        var container = OpenSection(value);
        if (!showCards) return;
        if (value == 6)
            AddAction(container, "Open casino", () => FindAnyObjectByType<IntegratedGameControls>()?.OpenCasino());
        else if (value == 8)
            AddAction(container, "Launch bomb", () => { if (HasCrisisTarget()) CityLegacyEvents.Instance?.LaunchBomb(); });
        else
        {
            AddAction(container, "Fire station\n5 wood + $150", BeginStationPreview);
            AddAction(container, "Shelter\n5 wood + $200", () => CityLifeDemo.Instance?.BuildPreparednessFacility(true));
            AddAction(container, "Backup power\n5 wood + $200", () => CityLifeDemo.Instance?.BuildPreparednessFacility(false));
            AddAction(container, "Fire", () => CityFireEvent.Instance?.StartFireEvent());
            AddAction(container, "Blackout", () => FindAnyObjectByType<CityPowerOutage>()?.TriggerOutage());
            AddAction(container, "Raid", () => { if (HasCrisisTarget()) CityLegacyEvents.Instance?.StartRaid(); });
            AddAction(container, "Tornado", () => StartDisaster(CityDisasterEvent.Disaster.Tornado));
            AddAction(container, "Earthquake", () => StartDisaster(CityDisasterEvent.Disaster.Earthquake));
            AddAction(container, "Storm", () => StartDisaster(CityDisasterEvent.Disaster.Thunderstorm));
            AddAction(container, "Manage", () => CityFireEvent.Instance?.TogglePanel());
        }
    }

    private void AddAction(ScrollView container, string label, System.Action action)
    {
        var button = new Button(() =>
        {
            action();
            container.style.display = DisplayStyle.None;
            showCards = false;
        }) { text = label, tooltip = label };
        button.AddToClassList("bar-tile");
        button.AddToClassList("hud-build-card");
        container.Add(button);
    }

    private const string NoCrisisTargetMessage = "This crisis needs a building to target: build one first.";

    // Raid, bomb and disasters pick a building; without one they used to fail silently.
    private bool HasCrisisTarget()
    {
        if (CityStructure.RandomIntact() != null)
        {
            if (stationMessage == NoCrisisTargetMessage) stationMessage = "";
            return true;
        }
        stationMessage = NoCrisisTargetMessage;
        return false;
    }

    private void StartDisaster(CityDisasterEvent.Disaster type)
    {
        if (!HasCrisisTarget()) return;
        var disaster = CityDisasterEvent.Instance;
        if (disaster != null && disaster.TryStartAtRandomBuilding(type)) disaster.Focus();
    }

    private void ShowSection(int value)
    {
        if (construction == null) construction = FindAnyObjectByType<CityConstruction>();
        if (construction == null) return;
        var container = OpenSection(value);
        if (!showCards) return;
        foreach (var card in construction.Cards)
        {
            if (card == null || card.completPrefab == null) continue;
            var building = card.completPrefab.GetComponent<IBuilding>();
            if (building == null) continue;
            IBuildingSO so = building.GetBuildingSO();
            if (so == null || Category(so) != section || !IsUnlocked(so)) continue;
            var button = new Button(() => { if (stationPreview) CancelStation(); construction.SelectCard(card); container.style.display = DisplayStyle.None; showCards = false; }) { text = so.GetIcon() == null ? card.name : "" };
            if (so.GetIcon() != null) button.style.backgroundImage = new StyleBackground(so.GetIcon());
            button.AddToClassList("hud-build-card");
            string frenchName = so.FrenchName(), originalName = so.GetBuildingName();
            button.tooltip = frenchName + (frenchName == originalName ? "" : " (" + originalName + ")") + ": $" + building.GetPrice();
            button.RegisterCallback<MouseEnterEvent>(_ => ShowDescription(so));
            button.RegisterCallback<MouseLeaveEvent>(_ => root.Q("BuildingInfo").style.display = DisplayStyle.None);
            container.Add(button);
        }
    }

    private static int Category(IBuildingSO so)
    {
        if (so is HousesSO) return 0;
        if (so is BusinessesSO) return 1;
        if (so is ElectricitySO) return 2;
        if (so is WaterSO || so is HutStationsSO) return 3;
        if (so is MilitaryBaseSO) return 4;
        return 5;
    }
    private static bool IsUnlocked(IBuildingSO so)
    {
        if (so is HutStationsSO) return true;
        var p = PlayerInfo.Instance;
        List<BuildingTypes> list = Category(so) switch { 0 => p.housesUnlocked, 1 => p.businessesUnlocked, 2 => p.electricityUnlocked, 3 => p.waterUnlocked, 4 => p.militaryUnlocked, _ => null };
        return list == null || list.Contains(so.GetBuildingType());
    }
    private void ShowDescription(IBuildingSO so)
    {
        var info = root.Q("BuildingInfo");
        info.style.display = DisplayStyle.Flex;
        Set("BuildingName", so.FrenchName());
        Set("BuildingDescription", so.GetDescription());
        var grid = root.Q("PopUpGrid");
        grid.Clear();
        foreach (var stat in so.GetStats())
        {
            var tile = new VisualElement(); tile.AddToClassList("info-tile");
            var icon = new Label(stat["icon"]); icon.AddToClassList("tile-icon");
            var label = new Label(stat["label"]); label.AddToClassList("tile-label");
            var value = new Label(stat["value"]); value.AddToClassList("tile-value");
            tile.Add(icon); tile.Add(label); tile.Add(value); grid.Add(tile);
        }
    }
    private void ShowBuilding()
    {
        var so = selected.GetBuildingSO();
        root.Q("BuildingPopUp").style.display = DisplayStyle.Flex;
        Set("PopUpBuildingName", so != null ? so.FrenchName() : selectedObject.name);
        Set("RessourceNeeded1Text", selected.GetPrice().ToString());
        Set("RessourceNeeded2Text", selected.GetElectricityNeeded().ToString());
        Set("ProductionText", selected.GetRessource());
        var structure = selectedObject.GetComponent<CityStructure>();
        Set("LevelText", structure != null ? structure.Level.ToString() : "1");
        root.Q<Button>("SellButton").SetEnabled(selected is ISellable);
        UpdateSelectedBuilding();
    }

    private void UpdateSelectedBuilding()
    {
        if (selected == null || selectedObject == null) return;
        var condition = selectedObject.GetComponent<CityStructure>();
        string status;
        if (condition != null && condition.IsUnderConstruction) status = "Under construction";
        else if (condition != null && condition.IsRepairing) status = "Repair in progress";
        else if (selected.IsActive())
        {
            float income = PlayerInfo.Instance.GetBuildingIncome(selected);
            status = income > 0 ? "Operating: +$" + income.ToString("0.##") + " / game second" : "Operating";
        }
        else
        {
            var missing = new List<string>();
            if (selected.GetElectricityNeeded() > 0) missing.Add(selected.GetElectricityNeeded() + " electricity");
            if (selected.GetWorkersNeeded() > 0) missing.Add(selected.GetWorkersNeeded() + " workers");
            if (selected is House house && house.GetWaterNeeded() > 0) missing.Add(house.GetWaterNeeded() + " water");
            status = missing.Count > 0 ? "Needs: " + string.Join(", ", missing) : "Inactive (outage or unavailable building)";
        }
        float partialIncome = PlayerInfo.Instance.GetBuildingIncome(selected);
        if (!selected.IsActive() && partialIncome > 0f)
        {
            bool basic = selected is Business b && (b.GetWorkerPopulation() == 0 || (b.PowerDemand > 0 && b.GetElectricityReceived() == 0));
            status += basic ? $" | Base income: ${partialIncome:F2}/s" : $" | Partial income: ${partialIncome:F2}/s";
        }
        if (selected is Business)
        {
            float cost = PlayerInfo.Instance.GetBuildingUpkeep(selected);
            status += $"\nGross ${partialIncome:F2}/s − upkeep ${cost:F2}/s = net ${partialIncome - cost:F2}/s";
        }
        if (selected is House residence) status += $" | Residents {residence.Residents} / {residence.Capacity} | City satisfaction {PlayerInfo.Instance.Satisfaction * 100f:F0}%";
        if (neighborhoodStatus != null)
        {
            neighborhoodStatus.style.display = selected is House ? DisplayStyle.Flex : DisplayStyle.None;
            if (selected is House neighborhoodHouse)
            {
                var needs = PlayerInfo.Instance.GetNeighborhoodNeeds(neighborhoodHouse);
                neighborhoodStatus.text = $"NEIGHBORHOOD (range 60) · {needs.Score * 100f:F0}%\n" +
                    $"Residents: {needs.Residents}/{needs.Capacity} · Jobs: {needs.Jobs}\n" +
                    $"Water: {needs.SuppliedWater}/{needs.Houses} homes · Power: {needs.SuppliedPower}/{needs.Houses}\n" +
                    "Safety: " + (needs.Danger ? "! active danger" : needs.EmergencyCoverage ? "fire station nearby" : "! no nearby fire station");
            }
        }
        if (condition != null) status += $" | Condition {condition.Condition * 100f:F0}%";
        Set("BuildingStatus", status);
        bool inProgress = condition != null && (condition.IsUnderConstruction || condition.IsRepairing);
        progressText.style.display = inProgress ? DisplayStyle.Flex : DisplayStyle.None;
        progressTrack.style.display = inProgress ? DisplayStyle.Flex : DisplayStyle.None;
        if (inProgress)
        {
            progressText.text = (condition.IsUnderConstruction ? "Construction " : "Repair ") + Mathf.RoundToInt(condition.OperationProgress * 100f) + "%";
            progressFill.style.width = new Length(condition.OperationProgress * 100f, LengthUnit.Percent);
        }
        int repairCost = Mathf.Max(25, Mathf.CeilToInt(selected.GetPrice() * 0.1f));
        repairButton.text = "Repair ($" + repairCost + ")";
        string repairBlock = condition == null ? "This building cannot be repaired." : !condition.IsDamaged ? "No repairs needed." :
            inProgress ? "Wait for the current operation." : condition.Owner != null && condition.Owner != PlayerInfo.Instance ? "This building belongs to another city." :
            PlayerInfo.Instance.GetMoney < repairCost ? $"Need ${repairCost}." : "";
        repairButton.SetEnabled(repairBlock.Length == 0);
        repairReason.text = repairBlock.Length > 0 ? "! " + repairBlock : "";
        repairReason.style.display = repairBlock.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        if (upgradeButton != null)
        {
            bool supported = selected is House || selected is Business || selected is HutStation;
            upgradeButton.style.display = supported ? DisplayStyle.Flex : DisplayStyle.None;
            string effect = selected is House ? "capacity ×2" : selected is Business ? "income +50%" : "delivery ×2";
            upgradeButton.text = condition != null && condition.Level > 1 ? "Maximum level" : "Upgrade: $100, 3 wood, 5 research, 5 residents. " + effect;
            string upgradeBlock = condition == null ? "This building cannot be upgraded." : condition.Level > 1 ? "Maximum level reached." :
                inProgress ? "Wait for the current operation." : condition.IsDamaged ? "Repair the building first." :
                PlayerInfo.Instance.GetPopulation < 5 ? "Need 5 residents." : PlayerInfo.Instance.GetMoney < 100 ? "Need $100." :
                PlayerInfo.Instance.GetWood < 3 ? "Need 3 wood." : PlayerInfo.Instance.GetResearchPoints() < 5 ? "Need 5 research points." : "";
            upgradeButton.SetEnabled(condition != null && condition.CanUpgrade && upgradeBlock.Length == 0);
            upgradeReason.text = upgradeBlock.Length > 0 ? "! " + upgradeBlock : "";
            upgradeReason.style.display = supported && upgradeBlock.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (condition != null) Set("LevelText", condition.Level.ToString());
        }
        int supplied = selected.GetElectricityReceived();
        Set("RessourceNeeded2Text", supplied + " / " + (supplied + selected.GetElectricityNeeded()));
        if (selected is Business || selected is GambleBuilding) Set("ProductionText", "+$" + partialIncome.ToString("F2") + "/s");
    }
    private void UpgradeSelected()
    {
        if (selectedObject != null) selectedObject.GetComponent<CityStructure>()?.TryUpgrade(PlayerInfo.Instance);
    }
    private void RepairSelected()
    {
        if (selected == null || selectedObject == null) return;
        var structure = selectedObject.GetComponent<CityStructure>();
        if (structure == null || !structure.IsDamaged || structure.IsUnderConstruction || structure.IsRepairing ||
            (structure.Owner != null && structure.Owner != PlayerInfo.Instance)) return;
        int cost = Mathf.Max(25, Mathf.CeilToInt(selected.GetPrice() * 0.1f));
        if (!PlayerInfo.Instance.TrySpend(cost)) return;
        if (!structure.BeginRepair(repairDuration)) PlayerInfo.Instance.AddMoney(cost);
        else CityEmergencyLog.RepairBuilding(structure, cost);
    }

    private void UpdateBuildingHover()
    {
        if (hoverTooltip == null || Mouse.current == null || Camera.main == null) return;
        Vector2 pos = Mouse.current.position.ReadValue();
        if (Time.unscaledTime >= nextHoverCheck)
        {
            nextHoverCheck = Time.unscaledTime + 0.12f;
            hoverTooltip.style.display = DisplayStyle.None;
            selectionHighlight.Hover(null);
            if (GamblingPanelUI.IsOpen || IsPointerOverHud || CityFireEvent.IsPointerOverPanel || CityConstruction.IsPointerOverPanel ||
                IntegratedGameControls.IsPointerOverCasino || ResourceUIManager.IsPointerOverDashboard) return;
            if (Physics.Raycast(Camera.main.ScreenPointToRay(pos), out RaycastHit hit))
            {
                var structure = hit.collider.GetComponentInParent<CityStructure>();
                selectionHighlight.Hover(structure);
                var building = structure != null ? structure.GetComponent<IBuilding>() : null;
                if (building != null)
                {
                    string name = building.GetBuildingSO() != null ? building.GetBuildingSO().FrenchName() : structure.name;
                    string state = structure.IsUnderConstruction ? "Construction " + Mathf.RoundToInt(structure.OperationProgress * 100f) + "%" :
                        structure.IsRepairing ? "Repair " + Mathf.RoundToInt(structure.OperationProgress * 100f) + "%" :
                        building.IsActive() ? "Operating" : "Inactive";
                    if (!building.IsActive() && !structure.IsUnderConstruction && !structure.IsRepairing)
                    {
                        var missing = new List<string>();
                        if (building.GetElectricityNeeded() > 0) missing.Add(building.GetElectricityNeeded() + " electricity");
                        if (building.GetWorkersNeeded() > 0) missing.Add(building.GetWorkersNeeded() + " workers");
                        if (building is House residence && residence.GetWaterNeeded() > 0) missing.Add(residence.GetWaterNeeded() + " water");
                        if (missing.Count > 0) state += ": needs " + string.Join(", ", missing);
                    }
                    hoverTooltip.text = name + "\n" + state + " · Condition " + Mathf.RoundToInt(structure.Condition * 100f) + "%\nClick for details";
                    hoverTooltip.style.display = DisplayStyle.Flex;
                }
            }
        }
        if (hoverTooltip.style.display == DisplayStyle.Flex && Screen.width > 0 && Screen.height > 0)
        {
            float width = root.resolvedStyle.width > 0f ? root.resolvedStyle.width : Screen.width;
            float height = root.resolvedStyle.height > 0f ? root.resolvedStyle.height : Screen.height;
            hoverTooltip.style.left = Mathf.Clamp((pos.x + 16f) / Screen.width * width, 0f, Mathf.Max(0f, width - 220f));
            hoverTooltip.style.top = Mathf.Clamp((Screen.height - pos.y + 16f) / Screen.height * height, 0f, Mathf.Max(0f, height - 80f));
        }
    }

    private void CloseBuilding()
    {
        selected = null;
        selectedObject = null;
        selectedFacility = null;
        root.Q("BuildingPopUp").style.display = DisplayStyle.None;
        root.Q("FacilityPanel").style.display = DisplayStyle.None;
        if (neighborhoodStatus != null) neighborhoodStatus.style.display = DisplayStyle.None;
    }

    private void UpdateFacility()
    {
        if (selectedFacility == null) return;
        var facility = selectedFacility.GetComponent<CityPreparednessFacility>();
        string coverage = facility != null ? (facility.IsShelter ? "Storm shelter" : "Backup power") + " · range 45" :
            CityLifeDemo.Instance != null && CityLifeDemo.Instance.IsStation(selectedFacility) ? "Fire station · range 60" : selectedFacility.District;
        string state = selectedFacility.IsDestroyed ? "Destroyed" : selectedFacility.IsUnderConstruction ? "Construction " + Mathf.RoundToInt(selectedFacility.OperationProgress * 100f) + "%" :
            selectedFacility.IsRepairing ? "Repair " + Mathf.RoundToInt(selectedFacility.OperationProgress * 100f) + "%" : "Available";
        Set("FacilityTitle", facility != null ? (facility.IsShelter ? "Storm shelter" : "Backup generator") :
            CityLifeDemo.Instance != null && CityLifeDemo.Instance.IsStation(selectedFacility) ? "Fire station" : selectedFacility.name);
        Set("FacilityDetails", coverage + "\n" + state + " · condition " + Mathf.RoundToInt(selectedFacility.Condition * 100f) + "%");
        string reason = selectedFacility.IsDestroyed ? "Use the emergency center to rebuild destroyed buildings." :
            !selectedFacility.IsDamaged ? "No repairs needed." : selectedFacility.IsRepairing || selectedFacility.IsUnderConstruction ? "Wait for the current operation." :
            PlayerInfo.Instance.GetMoney < 50f ? "Need $50." : "";
        root.Q<Button>("FacilityRepair").SetEnabled(reason.Length == 0);
        Set("FacilityRepairReason", reason.Length > 0 ? "! " + reason : "");
    }
    private void RepairFacility()
    {
        if (selectedFacility == null || selectedFacility.IsDestroyed || !selectedFacility.IsDamaged || selectedFacility.IsRepairing || selectedFacility.IsUnderConstruction) return;
        if (PlayerInfo.Instance.TrySpend(50f))
        {
            if (!selectedFacility.BeginRepair(6f)) PlayerInfo.Instance.AddMoney(50f);
            else CityEmergencyLog.RepairBuilding(selectedFacility, 50f);
        }
    }

    private void SellSelected()
    {
        if (selected is ISellable sellable) sellable.Sell();
        selected = null; selectedObject = null;
        root.Q("BuildingPopUp").style.display = DisplayStyle.None;
        if (neighborhoodStatus != null) neighborhoodStatus.style.display = DisplayStyle.None;
    }
}
