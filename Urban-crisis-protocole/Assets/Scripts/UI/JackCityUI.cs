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
    private Label placementStatus;
    private Label financeStatus;
    private Label alertStatus;
    private Label missionStatus;
    private Label citizenStatus;
    private Label neighborhoodStatus;
    private DemoResident selectedCitizen;
    private CityPowerOutage outage;
    private Button placeButton;
    private Button repairButton;
    private Button upgradeButton;
    private Label hoverTooltip;
    private Label progressText;
    private VisualElement progressTrack;
    private VisualElement progressFill;
    private float nextHoverCheck;
    [SerializeField, Min(0.1f)] private float repairDuration = 6f;
    private bool showCards;
    private int section = -1;

    private void Awake()
    {
        panel = GetComponent<PanelRenderer>();
        research = GetComponent<ResearchTreeUI>();
        panel.RegisterUIReloadCallback(Setup);
        research.ResearchChanged += RefreshOpenSection;
    }

    private void Start()
    {
        construction = FindAnyObjectByType<CityConstruction>();
        if (CityLifeDemo.Instance == null) gameObject.AddComponent<CityLifeDemo>();
    }
    private void OnDestroy()
    {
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
        placementStatus = new Label();
        placementStatus.style.position = Position.Absolute;
        placementStatus.style.top = 55;
        placementStatus.style.left = new StyleLength(new Length(35, LengthUnit.Percent));
        placementStatus.style.color = Color.white;
        placementStatus.style.backgroundColor = new Color(0.12f, 0.12f, 0.14f, 0.9f);
        placementStatus.style.paddingLeft = 12;
        placementStatus.style.paddingRight = 12;
        placementStatus.style.paddingTop = 6;
        placementStatus.style.paddingBottom = 6;
        placementStatus.style.display = DisplayStyle.None;
        root.Add(placementStatus);
        financeStatus = new Label { tooltip = "Gross income, upkeep, and net income per simulated second" };
        financeStatus.style.position = Position.Absolute;
        financeStatus.style.top = 230;
        financeStatus.style.left = 20;
        financeStatus.style.color = Color.white;
        financeStatus.style.backgroundColor = new Color(0.12f, 0.12f, 0.14f, 0.9f);
        financeStatus.style.paddingLeft = 8;
        financeStatus.style.paddingRight = 8;
        root.Add(financeStatus);
        alertStatus = new Label();
        alertStatus.style.position = Position.Absolute;
        alertStatus.style.top = 256;
        alertStatus.style.left = 20;
        alertStatus.style.color = Color.white;
        alertStatus.style.backgroundColor = new Color(0.55f, 0.18f, 0.08f, 0.94f);
        alertStatus.style.paddingLeft = 8;
        alertStatus.style.paddingRight = 8;
        alertStatus.style.display = DisplayStyle.None;
        root.Add(alertStatus);
        missionStatus = new Label { pickingMode = PickingMode.Ignore };
        missionStatus.style.position = Position.Absolute;
        missionStatus.style.top = 305; missionStatus.style.left = 20;
        missionStatus.style.color = Color.white;
        missionStatus.style.backgroundColor = new Color(.1f, .15f, .2f, .9f);
        missionStatus.style.paddingLeft = 8; missionStatus.style.paddingRight = 8;
        root.Add(missionStatus);
        citizenStatus = new Label { pickingMode = PickingMode.Ignore };
        citizenStatus.style.position = Position.Absolute;
        citizenStatus.style.top = 345; citizenStatus.style.left = 20;
        citizenStatus.style.color = Color.white;
        citizenStatus.style.backgroundColor = new Color(.1f, .15f, .2f, .9f);
        citizenStatus.style.display = DisplayStyle.None;
        root.Add(citizenStatus);
        placeButton = new Button(() => FindAnyObjectByType<BuildingManager>()?.PlaceSelectedInBuildArea()) { text = "Place automatically" };
        placeButton.style.position = Position.Absolute;
        placeButton.style.top = 90;
        placeButton.style.left = new StyleLength(new Length(35, LengthUnit.Percent));
        placeButton.style.display = DisplayStyle.None;
        root.Add(placeButton);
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
        var popup = root.Q("BuildingPopUp");
        var closeBuilding = new Button(CloseBuilding) { text = "×", name = "CloseBuildingButton", tooltip = "Close building details" };
        closeBuilding.style.position = Position.Absolute;
        closeBuilding.style.right = 4;
        closeBuilding.style.top = 4;
        closeBuilding.style.width = 34;
        closeBuilding.style.height = 34;
        closeBuilding.style.fontSize = 20;
        popup.Add(closeBuilding);
        progressText = new Label { name = "OperationProgressText" };
        progressText.style.color = Color.white;
        progressTrack = new VisualElement { name = "OperationProgress" };
        progressTrack.style.height = 12;
        progressTrack.style.backgroundColor = new Color(0.16f, 0.18f, 0.21f);
        progressFill = new VisualElement();
        progressFill.style.height = 12;
        progressFill.style.backgroundColor = new Color(0.22f, 0.78f, 0.48f);
        progressTrack.Add(progressFill);
        popup.Insert(popup.childCount - 2, progressText);
        popup.Insert(popup.childCount - 2, progressTrack);
        repairButton = new Button(RepairSelected) { text = "Repair", tooltip = "Repair this building over time; the cost is shown on the button." };
        repairButton.name = "RepairButton";
        popup.Insert(popup.childCount - 2, repairButton);
        upgradeButton = new Button(UpgradeSelected) { name = "UpgradeButton", text = "Améliorer" };
        popup.Insert(popup.childCount - 2, upgradeButton);
        neighborhoodStatus = new Label { name = "NeighborhoodNeeds", pickingMode = PickingMode.Ignore };
        neighborhoodStatus.style.whiteSpace = WhiteSpace.Normal;
        neighborhoodStatus.style.color = Color.white;
        neighborhoodStatus.style.position = Position.Absolute;
        neighborhoodStatus.style.right = 350;
        neighborhoodStatus.style.top = new Length(20, LengthUnit.Percent);
        neighborhoodStatus.style.width = 280;
        neighborhoodStatus.style.paddingLeft = 10; neighborhoodStatus.style.paddingRight = 10;
        neighborhoodStatus.style.paddingTop = 8; neighborhoodStatus.style.paddingBottom = 8;
        neighborhoodStatus.style.backgroundColor = new Color(.08f, .1f, .13f, .95f);
        neighborhoodStatus.style.display = DisplayStyle.None;
        root.Add(neighborhoodStatus);
        hoverTooltip = new Label { name = "BuildingHoverTooltip", pickingMode = PickingMode.Ignore };
        hoverTooltip.style.position = Position.Absolute;
        hoverTooltip.style.color = Color.white;
        hoverTooltip.style.backgroundColor = new Color(0.08f, 0.1f, 0.13f, 0.96f);
        hoverTooltip.style.paddingLeft = 8;
        hoverTooltip.style.paddingRight = 8;
        hoverTooltip.style.paddingTop = 5;
        hoverTooltip.style.paddingBottom = 5;
        hoverTooltip.style.display = DisplayStyle.None;
        root.Add(hoverTooltip);
        var speedButton = root.Q<Button>("SpeedButton");
        if (speedButton != null) { speedButton.tooltip = "Switch between normal and double simulation speed."; speedButton.clicked += () => FindAnyObjectByType<DayNightCycle>()?.ToggleSpeed(); }
        var population = root.Q<Label>("PopulationValue");
        if (population != null) population.tooltip = "Nombre total d'habitants ; les travailleurs sont inclus.";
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
        if (construction == null) construction = FindAnyObjectByType<CityConstruction>();
        var manager = construction != null ? construction.GetComponentInChildren<BuildingManager>() : null;
        if (manager == null) manager = FindAnyObjectByType<BuildingManager>();
        if (placementStatus != null && manager != null)
        {
            placementStatus.text = manager.Status;
            placementStatus.style.display = manager.HasSelection ? DisplayStyle.Flex : DisplayStyle.None;
            placeButton.style.display = manager.HasSelection ? DisplayStyle.Flex : DisplayStyle.None;
        }
        float dashboardBottom = ResourceUIManager.PanelBottom;
        float uiScale = Screen.height > 0 && root.resolvedStyle.height > 0 ? root.resolvedStyle.height / Screen.height : 1f;
        if (financeStatus != null) financeStatus.style.top = (dashboardBottom + 8f) * uiScale;
        if (alertStatus != null) alertStatus.style.top = (dashboardBottom + 34f) * uiScale;
        Set("MoneyValue", "$" + p.FormattedMoney);
        if (financeStatus != null)
        {
            financeStatus.text = $"Revenus ${p.IncomePerSecond:F2}/s  |  Entretien ${p.ExpensesPerSecond:F2}/s  |  Net ${p.NetPerSecond:F2}/s" +
                (p.NetPerSecond < 0f ? "  — Déficit : entretien supérieur aux revenus" : "");
            financeStatus.style.color = p.NetPerSecond < 0f ? new Color(1f, .55f, .45f) : Color.white;
        }
        if (outage == null) outage = FindAnyObjectByType<CityPowerOutage>();
        var fire = CityFireEvent.Instance;
        string alert = outage != null && outage.IsActive ? outage.Status : fire != null && fire.HasAlert ? fire.Status : null;
        if (alertStatus != null)
        {
            alertStatus.text = alert ?? "";
            alertStatus.style.display = alert == null ? DisplayStyle.None : DisplayStyle.Flex;
        }
        if (missionStatus != null && CityLifeDemo.Instance != null)
            missionStatus.text = CityLifeDemo.Instance.Objective + "\n" + CityLifeDemo.Instance.Notice;
        if (selectedCitizen != null)
            citizenStatus.text = selectedCitizen.CitizenName + " | " + selectedCitizen.Role + "\nMaison : " + (selectedCitizen.Home != null ? selectedCitizen.Home.name : "aucune") + " | " + selectedCitizen.Activity;
        else if (citizenStatus != null) citizenStatus.style.display = DisplayStyle.None;
        Set("PopulationValue", p.GetPopulation.ToString());
        Set("ElectricityValue", p.GetElectricityUsed + " / " + p.GetElectricity);
        Set("WaterValue", p.GetWaterUsed + " / " + p.GetWater);
        Set("ResearchPointsValue", p.GetResearchPoints().ToString("F0"));
        Set("ResearchPoints", p.GetResearchPoints().ToString("F0"));
        var speedButton = root.Q<Button>("SpeedButton");
        if (speedButton != null) speedButton.text = Time.timeScale == 0f ? "Pause" : (Time.timeScale > 1f ? "2x" : "1x");
        UpdateBuildingHover();
        if (selected != null && selectedObject != null) UpdateSelectedBuilding();
        else if (selected != null) { selected = null; root.Q("BuildingPopUp").style.display = DisplayStyle.None; if (neighborhoodStatus != null) neighborhoodStatus.style.display = DisplayStyle.None; }
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame || Camera.main == null) return;
        var pos = Mouse.current.position.ReadValue();
        if (pos.y < 160 || (selectedObject != null && pos.x > Screen.width - 300 && pos.y > Screen.height - 420)) return;
        if (Physics.Raycast(Camera.main.ScreenPointToRay(pos), out RaycastHit hit))
        {
            var citizen = hit.collider.GetComponentInParent<DemoResident>();
            if (citizen != null)
            {
                selectedCitizen = citizen;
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
            if (selected != null) ShowBuilding();
        }
    }

    private void Set(string name, string value) { var label = root.Q<Label>(name); if (label != null) label.text = value; }

    // The action menus share the same panel and toggle behavior as the building categories.
    private ScrollView OpenSection(int value)
    {
        showCards = !showCards || section != value;
        section = value;
        var container = root.Q<ScrollView>("BuildingsContainer");
        container.Clear();
        container.style.translate = new Translate(0, -120);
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
            AddAction(container, "Launch bomb", () => CityLegacyEvents.Instance?.LaunchBomb());
        else
        {
            AddAction(container, "Caserne\n5 bois + $150", () => CityLifeDemo.Instance?.BuildStation());
            AddAction(container, "Fire", () => CityFireEvent.Instance?.StartFireEvent());
            AddAction(container, "Blackout", () => FindAnyObjectByType<CityPowerOutage>()?.TriggerOutage());
            AddAction(container, "Raid", () => CityLegacyEvents.Instance?.StartRaid());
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
        button.style.width = 96;
        button.style.height = 80;
        button.style.fontSize = 16;
        button.style.color = Color.white;
        button.style.unityTextAlign = TextAnchor.MiddleCenter;
        button.style.whiteSpace = WhiteSpace.Normal;
        container.Add(button);
    }

    private static void StartDisaster(CityDisasterEvent.Disaster type)
    {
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
            var button = new Button(() => { construction.SelectCard(card); container.style.display = DisplayStyle.None; showCards = false; }) { text = so.GetIcon() == null ? card.name : "" };
            if (so.GetIcon() != null) button.style.backgroundImage = new StyleBackground(so.GetIcon());
            button.style.width = 80; button.style.height = 80;
            button.tooltip = so.GetBuildingName() + " — $" + building.GetPrice();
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
        info.style.translate = new Translate(0, -460);
        info.style.scale = new Scale(Vector2.one);
        Set("BuildingName", so.GetBuildingName());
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
        Set("PopUpBuildingName", so != null ? so.GetBuildingName() : selectedObject.name);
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
            status = missing.Count > 0 ? "Manque : " + string.Join(", ", missing) : "Inactif (panne ou bâtiment indisponible)";
        }
        float partialIncome = PlayerInfo.Instance.GetBuildingIncome(selected);
        if (!selected.IsActive() && partialIncome > 0f)
        {
            bool basic = selected is Business b && (b.GetWorkerPopulation() == 0 || (b.PowerDemand > 0 && b.GetElectricityReceived() == 0));
            status += basic ? $" | Activité autonome : ${partialIncome:F2}/s" : $" | Revenu partiel : ${partialIncome:F2}/s";
        }
        if (selected is Business)
        {
            float cost = PlayerInfo.Instance.GetBuildingUpkeep(selected);
            status += $"\nBrut ${partialIncome:F2}/s − entretien ${cost:F2}/s = net ${partialIncome - cost:F2}/s";
        }
        if (selected is House residence) status += $" | Résidents {residence.Residents} / {residence.Capacity} | Satisfaction ville {PlayerInfo.Instance.Satisfaction * 100f:F0}%";
        if (neighborhoodStatus != null)
        {
            neighborhoodStatus.style.display = selected is House ? DisplayStyle.Flex : DisplayStyle.None;
            if (selected is House neighborhoodHouse)
            {
                var needs = PlayerInfo.Instance.GetNeighborhoodNeeds(neighborhoodHouse);
                neighborhoodStatus.text = $"QUARTIER (rayon 60) · {needs.Score * 100f:F0}%\n" +
                    $"Logements : {needs.Residents}/{needs.Capacity} · Postes : {needs.Jobs}\n" +
                    $"Eau : {needs.SuppliedWater}/{needs.Houses} maisons · Électricité : {needs.SuppliedPower}/{needs.Houses}\n" +
                    "Sécurité : " + (needs.Danger ? "danger dans la zone" : needs.EmergencyCoverage ? "caserne proche" : "aucune caserne proche");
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
        repairButton.SetEnabled(condition != null && condition.IsDamaged && !inProgress &&
            (condition.Owner == null || condition.Owner == PlayerInfo.Instance) && PlayerInfo.Instance.GetMoney >= repairCost);
        if (upgradeButton != null)
        {
            bool supported = selected is House || selected is Business || selected is HutStation;
            upgradeButton.style.display = supported ? DisplayStyle.Flex : DisplayStyle.None;
            string effect = selected is House ? "capacité ×2" : selected is Business ? "revenus +50 %" : "livraison ×2";
            upgradeButton.text = condition != null && condition.Level > 1 ? "Niveau maximal" : "Améliorer : $100, 3 bois, 5 recherche, 5 habitants — " + effect;
            upgradeButton.SetEnabled(condition != null && condition.CanUpgrade &&
                PlayerInfo.Instance.GetPopulation >= 5 && PlayerInfo.Instance.GetMoney >= 100 &&
                PlayerInfo.Instance.GetWood >= 3 && PlayerInfo.Instance.GetResearchPoints() >= 5);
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
    }

    private void UpdateBuildingHover()
    {
        if (hoverTooltip == null || Mouse.current == null || Camera.main == null) return;
        Vector2 pos = Mouse.current.position.ReadValue();
        if (Time.unscaledTime >= nextHoverCheck)
        {
            nextHoverCheck = Time.unscaledTime + 0.12f;
            hoverTooltip.style.display = DisplayStyle.None;
            if (pos.y < 160f || CityFireEvent.IsPointerOverPanel || CityConstruction.IsPointerOverPanel ||
                IntegratedGameControls.IsPointerOverCasino || ResourceUIManager.IsPointerOverDashboard ||
                (selectedObject != null && pos.x > Screen.width - 340f && pos.y > Screen.height * 0.2f)) return;
            if (Physics.Raycast(Camera.main.ScreenPointToRay(pos), out RaycastHit hit))
            {
                var structure = hit.collider.GetComponentInParent<CityStructure>();
                var building = structure != null ? structure.GetComponent<IBuilding>() : null;
                if (building != null)
                {
                    string name = building.GetBuildingSO() != null ? building.GetBuildingSO().GetBuildingName() : structure.name;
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
        root.Q("BuildingPopUp").style.display = DisplayStyle.None;
        if (neighborhoodStatus != null) neighborhoodStatus.style.display = DisplayStyle.None;
    }

    private void SellSelected()
    {
        if (selected is ISellable sellable) sellable.Sell();
        selected = null; selectedObject = null;
        root.Q("BuildingPopUp").style.display = DisplayStyle.None;
        if (neighborhoodStatus != null) neighborhoodStatus.style.display = DisplayStyle.None;
    }
}
