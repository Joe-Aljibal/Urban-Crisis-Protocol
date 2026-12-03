using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UIElements;

public class ResearchTreeUI : MonoBehaviour
{
    PanelRenderer panelRenderer;
    PlayerInfo playerInfo = PlayerInfo.Instance;
    VisualElement root;
    bool isResearchOpen = false;
    Label unlockStatus;
    public event Action ResearchChanged;

    private void Awake()
    {
        panelRenderer = GetComponent<PanelRenderer>();
        panelRenderer.RegisterUIReloadCallback(ResearchPageUI);
    }

    void ResearchPageUI(PanelRenderer renderer, VisualElement rootElement, int version)
    {
        root = rootElement;
        var tree = root.Q("research-tree-root");
        unlockStatus = new Label("Research requires points and sufficient population.");
        unlockStatus.style.position = Position.Absolute;
        unlockStatus.style.bottom = 25; unlockStatus.style.left = 25;
        unlockStatus.style.color = Color.white;
        unlockStatus.style.backgroundColor = new Color(.1f, .12f, .16f, .95f);
        unlockStatus.style.paddingLeft = 8; unlockStatus.style.paddingRight = 8;
        tree.Add(unlockStatus);
        root.Q<Button>("close-button").clicked += () => ToggleResearchPage();

        Bind(playerInfo.housesUnlocked, "house-1", new[] { "house-2", "apartment-1" }, BuildingTypes.SmallHouse, 0);
        Bind(playerInfo.housesUnlocked, "house-2", new[] { "house-3" }, BuildingTypes.MediumHouse, 3);
        Bind(playerInfo.housesUnlocked, "house-3", null, BuildingTypes.LargeHouse, 12);
        Bind(playerInfo.housesUnlocked, "apartment-1", new[] { "apartment-2" }, BuildingTypes.SmallApartment, 3);
        Bind(playerInfo.housesUnlocked, "apartment-2", new[] { "apartment-3" }, BuildingTypes.MediumApartment, 7);
        Bind(playerInfo.housesUnlocked, "apartment-3", null, BuildingTypes.LargeApartment, 12);

        Bind(playerInfo.businessesUnlocked, "gas-station", new[] { "diner" }, BuildingTypes.GasStation, 0);
        Bind(playerInfo.businessesUnlocked, "diner", new[] { "fast-food" }, BuildingTypes.Diner, 3);
        Bind(playerInfo.businessesUnlocked, "fast-food", new[] { "office" }, BuildingTypes.FastFood, 6);
        Bind(playerInfo.businessesUnlocked, "office", new[] { "super-market" }, BuildingTypes.Office, 12);
        Bind(playerInfo.businessesUnlocked, "super-market", null, BuildingTypes.SuperMarket, 24);

        Bind(playerInfo.electricityUnlocked, "solar-panels", new[] { "wind-turbines" }, BuildingTypes.SolarPanels, 0);
        Bind(playerInfo.electricityUnlocked, "wind-turbines", new[] { "coal-power-station" }, BuildingTypes.WindTurbine, 3);
        Bind(playerInfo.electricityUnlocked, "coal-power-station", new[] { "solar-plant" }, BuildingTypes.CoalPowerStation, 8);
        Bind(playerInfo.electricityUnlocked, "solar-plant", new[] { "nuclear-plant" }, BuildingTypes.SolarPlant, 12);
        Bind(playerInfo.electricityUnlocked, "nuclear-plant", null, BuildingTypes.NuclearPlant, 20);

        Bind(playerInfo.waterUnlocked, "water-silo", new[] { "water-reservoir" }, BuildingTypes.WaterSilo, 0);
        Bind(playerInfo.waterUnlocked, "water-reservoir", new[] { "water-treatment-plant" }, BuildingTypes.WaterReservoir, 4);
        Bind(playerInfo.waterUnlocked, "water-treatment-plant", null, BuildingTypes.WaterTreatmentPlant, 15);
    }

    // Unlocking Logic
    void UnlockBuilding(string buttonName, List<BuildingTypes> list, BuildingTypes type, int price, string[] nextButtons)
    {
        if (list.Contains(type))
        {
            Debug.Log("Blocked");
            return;
        }

        if (!CanUnlock(price))
        {
            if (unlockStatus != null) unlockStatus.text = "Requires " + price + " research points and " + RequiredPopulation(price) + " residents.";
            return;
        }
        if (CanUnlock(price))
        {
            Debug.Log($"Points: {playerInfo.GetResearchPoints()} Price: {price}");
            playerInfo.AddResearchPoints(-price);

            VisualElement button = root.Q<Button>(buttonName);
            StartCoroutine(CreateBorder(button));

            list.Add(type);
            if (unlockStatus != null) unlockStatus.text = type + " unlocked.";
            ResearchChanged?.Invoke();

            if (nextButtons != null)
            {
                foreach (var b in nextButtons)
                {
                    root.Q<Button>(b).SetEnabled(true);
                }
            }
            Debug.Log("Added");
        }
    }

    IEnumerator CreateBorder(VisualElement button)
    {
        button.style.borderRightColor = new StyleColor(Color.green);
        yield return new WaitForSeconds(.05f);
        button.style.borderBottomColor = new StyleColor(Color.green);
        yield return new WaitForSeconds(.05f);
        button.style.borderLeftColor = new StyleColor(Color.green);
        yield return new WaitForSeconds(.05f);
        button.style.borderTopColor = new StyleColor(Color.green);
        yield return new WaitForSeconds(.05f);

        Debug.Log("askjd");
    }

    void Bind(List<BuildingTypes> list, string buttonName, string[] nextButtons, BuildingTypes type, int price)
    {
        Button btn = root.Q<Button>(buttonName);
        btn.tooltip = "Research: " + price + " points; residents required: " + RequiredPopulation(price) + ".";
        btn.clicked += () => UnlockBuilding(buttonName, list, type, price, nextButtons);

        if (list.Contains(type))
        {
            btn.style.borderRightColor = Color.green;
            btn.style.borderBottomColor = Color.green;
            btn.style.borderLeftColor = Color.green;
            btn.style.borderTopColor = Color.green;
            btn.SetEnabled(true);

            if (nextButtons != null) foreach (var b in nextButtons)
            {
                root.Q<Button>(b).SetEnabled(true);
            }
        }
    }

    public static int RequiredPopulation(int price) => price <= 0 ? 0 : price;
    bool CanUnlock(int price) => playerInfo.GetResearchPoints() >= price &&
        (CityLifeDemo.Instance == null || playerInfo.GetPopulation >= RequiredPopulation(price));

    // Restoring research changes the existing lists after this panel has bound its buttons.
    public void RefreshFromSave()
    {
        if (root == null) return;
        void Node(string name, bool unlocked, bool prerequisite)
        {
            var button = root.Q<Button>(name); if (button == null) return;
            button.SetEnabled(unlocked || prerequisite);
            StyleColor border = unlocked ? new StyleColor(Color.green) : new StyleColor(StyleKeyword.Null);
            button.style.borderLeftColor = border; button.style.borderRightColor = border;
            button.style.borderTopColor = border; button.style.borderBottomColor = border;
        }
        var h = playerInfo.housesUnlocked; var b = playerInfo.businessesUnlocked;
        var e = playerInfo.electricityUnlocked; var w = playerInfo.waterUnlocked;
        Node("house-1", h.Contains(BuildingTypes.SmallHouse), true);
        Node("house-2", h.Contains(BuildingTypes.MediumHouse), h.Contains(BuildingTypes.SmallHouse));
        Node("house-3", h.Contains(BuildingTypes.LargeHouse), h.Contains(BuildingTypes.MediumHouse));
        Node("apartment-1", h.Contains(BuildingTypes.SmallApartment), h.Contains(BuildingTypes.SmallHouse));
        Node("apartment-2", h.Contains(BuildingTypes.MediumApartment), h.Contains(BuildingTypes.SmallApartment));
        Node("apartment-3", h.Contains(BuildingTypes.LargeApartment), h.Contains(BuildingTypes.MediumApartment));
        Node("gas-station", b.Contains(BuildingTypes.GasStation), true);
        Node("diner", b.Contains(BuildingTypes.Diner), b.Contains(BuildingTypes.GasStation));
        Node("fast-food", b.Contains(BuildingTypes.FastFood), b.Contains(BuildingTypes.Diner));
        Node("office", b.Contains(BuildingTypes.Office), b.Contains(BuildingTypes.FastFood));
        Node("super-market", b.Contains(BuildingTypes.SuperMarket), b.Contains(BuildingTypes.Office));
        Node("solar-panels", e.Contains(BuildingTypes.SolarPanels), true);
        Node("wind-turbines", e.Contains(BuildingTypes.WindTurbine), e.Contains(BuildingTypes.SolarPanels));
        Node("coal-power-station", e.Contains(BuildingTypes.CoalPowerStation), e.Contains(BuildingTypes.WindTurbine));
        Node("solar-plant", e.Contains(BuildingTypes.SolarPlant), e.Contains(BuildingTypes.CoalPowerStation));
        Node("nuclear-plant", e.Contains(BuildingTypes.NuclearPlant), e.Contains(BuildingTypes.SolarPlant));
        Node("water-silo", w.Contains(BuildingTypes.WaterSilo), true);
        Node("water-reservoir", w.Contains(BuildingTypes.WaterReservoir), w.Contains(BuildingTypes.WaterSilo));
        Node("water-treatment-plant", w.Contains(BuildingTypes.WaterTreatmentPlant), w.Contains(BuildingTypes.WaterReservoir));
        ResearchChanged?.Invoke();
    }



    public void ToggleResearchPage()
    {
        VisualElement treePage = root.Q("research-tree-root");

        if (isResearchOpen)
        {
            treePage.style.transitionDuration = new List<TimeValue> { new TimeValue(250, TimeUnit.Millisecond) };
            treePage.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("translate"), new StylePropertyName("scale") };
            treePage.style.translate = new Translate(0, 0);
            treePage.style.scale = new Scale(new Vector2(0, 0));

            isResearchOpen = false;
        }
        else
        {
            treePage.style.transitionDuration = new List<TimeValue> { new TimeValue(250, TimeUnit.Millisecond) };
            treePage.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("translate"), new StylePropertyName("scale") };
            treePage.style.translate = new Translate(1920, 0);
            treePage.style.scale = new Scale(new Vector2(1, 1));

            isResearchOpen = true;
        }
    }
}
