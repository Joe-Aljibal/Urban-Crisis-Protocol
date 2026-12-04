using UnityEngine;
using UnityEngine.InputSystem;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;

// Uses the original building cards and placement manager in NewWorldDesign.
public class CityConstruction : MonoBehaviour
{
    [SerializeField] private BuildingCard[] cards;
    [SerializeField] private Material validMaterial;
    [SerializeField] private Material invalidMaterial;
    [SerializeField] private Unity.InferenceEngine.ModelAsset aiModel;
    private BuildingManager manager;
    private GameObject constructionRoot;
    public Vector3 BuildAreaPosition => constructionRoot != null ? constructionRoot.transform.position : new Vector3(-120f, 0f, -55f);
    private GameObject preview;
    private static CityConstruction instance;
    private bool menuOpen;
    private int selectedIndex;
    private Vector2 cardScroll;
    private static Rect Panel => new Rect(20f, Mathf.Min(ResourceUIManager.PanelBottom + 8f, Screen.height - 120f), Mathf.Min(320f, Screen.width - 40f), Mathf.Max(110f, Mathf.Min(200f, Screen.height - ResourceUIManager.PanelBottom - 28f)));
    public static bool IsMenuOpen => instance != null && instance.menuOpen;
    private static Rect Tab => new Rect(20f, Mathf.Min(ResourceUIManager.PanelBottom + 8f, Screen.height - 95f), 205f, 40f);
    public static bool IsPointerOverPanel => !JackCityUI.IsIntegratedHudActive && instance != null && !CityFireEvent.IsMenuOpen && Mouse.current != null &&
        (instance.menuOpen ? Panel : Tab).Contains(new Vector2(Mouse.current.position.ReadValue().x, Screen.height - Mouse.current.position.ReadValue().y));

    public BuildingCard[] Cards => cards;
    public void SelectCard(BuildingCard card)
    {
        if (manager == null || card == null) return;
        manager.ChangeCurrentBuildingCard(card);
    }

    private void Start()
    {
        instance = this;
        constructionRoot = new GameObject("Construction grid");
        Grid grid = constructionRoot.AddComponent<Grid>();
        grid.cellSize = new Vector3(0.5f, 0.5f, 0.5f);
        grid.cellSwizzle = GridLayout.CellSwizzle.XZY;
        var surface = constructionRoot.AddComponent<CityBuildSurface>();
        if (!surface.Initialize()) Debug.LogError("No buildable map surface found.");
        preview = new GameObject("Construction grid preview");
        manager = constructionRoot.AddComponent<BuildingManager>();
        manager.Configure(constructionRoot, preview, validMaterial, invalidMaterial);
        CreateCityAgent(grid, surface);
    }

    private void CreateCityAgent(Grid grid, CityBuildSurface surface)
    {
        Vector3 center = FindAnyObjectByType<TownCameraController>()?.AiTownPosition ?? new Vector3(120f, 0f, 0f);
        Bounds map = surface.Bounds;
        float minX = Mathf.Max(map.min.x, center.x - 32f), maxX = Mathf.Min(map.max.x, center.x + 32f);
        float minZ = Mathf.Max(map.min.z, center.z - 32f), maxZ = Mathf.Min(map.max.z, center.z + 32f);
        if (maxX <= minX || maxZ <= minZ) { Debug.LogWarning("AI territory is outside the buildable map."); return; }
        Bounds territory = new Bounds(new Vector3((minX + maxX) / 2f, center.y, (minZ + maxZ) / 2f), new Vector3(maxX - minX, 10f, maxZ - minZ));
        var agentObject = new GameObject("AI city agent");
        agentObject.SetActive(false);
        agentObject.transform.SetParent(constructionRoot.transform, false);
        var controller = agentObject.AddComponent<AiController>();
        controller.Configure(manager, grid, territory, cards);
        var behavior = agentObject.AddComponent<BehaviorParameters>();
        behavior.BehaviorName = "CityAI";
        behavior.BrainParameters.VectorObservationSize = AIAgent.ObservationSize;
        behavior.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(AIAgent.ActionCount);
        behavior.Model = aiModel;
        var agent = agentObject.AddComponent<AIAgent>();
        agent.Configure(controller);
        agentObject.SetActive(true);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || manager == null) return;
        if (JackCityUI.IsIntegratedHudActive)
        {
            if (keyboard.eKey.wasPressedThisFrame) JackCityUI.ToggleConstructionHotkey();
            if (keyboard.rKey.wasPressedThisFrame && manager.HasSelection) manager.RotatePreview();
            return;
        }
        if (keyboard.eKey.wasPressedThisFrame) ToggleMenu();
        if (!menuOpen) return;
        if (keyboard.qKey.wasPressedThisFrame) SelectNextBuilding();
        if (keyboard.rKey.wasPressedThisFrame) manager.RotatePreview();
    }

    public void ToggleMenu()
    {
        menuOpen = !menuOpen;
        if (menuOpen) CityFireEvent.ClosePanel();
        else if (manager != null) manager.ResetDefaultBuilding();
    }

    public void SelectNextBuilding()
    {
        if (manager == null || cards == null || cards.Length == 0) return;
        for (int i = 0; i < cards.Length; i++)
        {
            selectedIndex = (selectedIndex + 1) % cards.Length;
            BuildingCard card = cards[selectedIndex];
            if (card == null || card.completPrefab == null || card.completPrefab.GetComponent<IBuilding>()?.GetBuildingSO() == null) continue;
            manager.ChangeCurrentBuildingCard(card);
            break;
        }
    }

    private void OnGUI()
    {
        if (manager == null || CityFireEvent.IsMenuOpen || FindAnyObjectByType<JackCityUI>() != null) return;
        if (!menuOpen)
        {
            if (GUI.Button(Tab, "Construction (E)")) ToggleMenu();
            return;
        }
        GUIStyle title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        GUIStyle button = new GUIStyle(GUI.skin.button) { fontSize = 18 };
        GUILayout.BeginArea(Panel, GUI.skin.box);
        GUILayout.Label("CONSTRUCTION (E: close, Q: select, R: rotate)", title);
        GUILayout.Label(manager.Status);
        cardScroll = GUILayout.BeginScrollView(cardScroll, GUILayout.Height(100));
        foreach (BuildingCard card in cards)
        {
            if (card == null || card.completPrefab == null || card.completPrefab.GetComponent<IBuilding>()?.GetBuildingSO() == null) continue;
            string label = card.name == "GazStation" ? "Business" : card.name;
            if (GUILayout.Button(label, button, GUILayout.Height(28)))
            {
                manager.ChangeCurrentBuildingCard(card);
            }
        }
        GUILayout.EndScrollView();
        if (manager.HasSelection && GUILayout.Button("Place building", button, GUILayout.Height(34)))
            manager.PlaceSelectedInBuildArea();

        GUILayout.EndArea();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (constructionRoot != null) Destroy(constructionRoot);
        if (preview != null) Destroy(preview);
    }
}
