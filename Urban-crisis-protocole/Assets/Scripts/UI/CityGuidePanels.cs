using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// The CEGEP workers/guide panels adapted to the current city simulation and save system.
public class CityGuidePanels : MonoBehaviour
{
    private VisualElement root, workers, guide, report, toast;
    private VisualElement badgeLayer;
    private readonly Dictionary<CityStructure, (VisualElement badge, Label text, VisualElement fill)> badges = new();
    private Label workersSummary, woodSummary, workplaceList, selectedDetails, reportDetails, tooltip;
    private readonly List<(Label label, string message, float until)> notifications = new();
    private Button loadLegacyManual, loadLegacyAuto;
    private ScrollView residentList;
    private Label emptyResidents;
    private readonly Dictionary<DemoResident, Button> residentButtons = new();
    private DemoResident selected;
    private float refreshAt;
    private float badgesAt;
    private string lastSaveStatus;
    public bool WorkersOpen => workers != null && workers.style.display == DisplayStyle.Flex;
    public bool GuideOpen => guide != null && guide.style.display == DisplayStyle.Flex;

    private void OnEnable() { BuildingManager.ConstructionStarted += ConstructionStarted; CityStructure.ConstructionCompleted += ConstructionFinished; CityEmergencyLog.ReportFinished += CrisisFinished; }
    private void OnDisable() { BuildingManager.ConstructionStarted -= ConstructionStarted; CityStructure.ConstructionCompleted -= ConstructionFinished; CityEmergencyLog.ReportFinished -= CrisisFinished; }

    public void Build(VisualElement visual)
    {
        root = visual;
        residentButtons.Clear();
        lastSaveStatus = CitySaveManager.Instance?.Status;
        badges.Clear();
        badgeLayer = new VisualElement { name = "ConstructionBadges", pickingMode = PickingMode.Ignore };
        badgeLayer.AddToClassList("city-badge-layer"); root.Add(badgeLayer); badgeLayer.SendToBack();
        workers = Panel("WorkersPanel", "Habitants et travailleurs", () => SetWorkers(false));
        var workerScroll = new ScrollView(ScrollViewMode.Vertical);
        workersSummary = Copy(""); woodSummary = Copy(""); workplaceList = Copy(""); selectedDetails = Copy("Sélectionne un habitant dans la liste.");
        workerScroll.Add(Heading("EFFECTIFS")); workerScroll.Add(workersSummary);
        workerScroll.Add(Copy("Les personnages visibles ne représentent qu’une partie de la population (12 au maximum)."));
        workerScroll.Add(Heading("CHAÎNE DU BOIS")); workerScroll.Add(woodSummary);
        workerScroll.Add(Heading("POSTES À POURVOIR")); workerScroll.Add(workplaceList);
        workerScroll.Add(Heading("HABITANT SÉLECTIONNÉ")); workerScroll.Add(selectedDetails);
        workerScroll.Add(Heading("HABITANTS VISIBLES"));
        residentList = new ScrollView(ScrollViewMode.Vertical); residentList.style.minHeight = 100;
        emptyResidents = Copy("Aucun habitant visible pour le moment."); residentList.Add(emptyResidents);
        workerScroll.Add(residentList); workers.Add(workerScroll); root.Add(workers);

        guide = Panel("CityGuide", "Guide de la ville", () => SetGuide(false));
        var guideScroll = new ScrollView(ScrollViewMode.Vertical);
        var guideHeadings = new List<(string label, Label heading)>();
        void GuideSection(string label, string title)
        {
            var heading = Heading(title); guideHeadings.Add((label, heading)); guideScroll.Add(heading);
        }
        GuideSection("Commandes", "COMMANDES");
        guideScroll.Add(Copy("E : construction · R : pivoter le bâtiment · clic : placer · clic droit : annuler\nF : urgences · O : vues de carte · V ou 1/2 : changer de ville\nEspace : accélérer · Échap : pause · H : guide\nCtrl+S ou F5 : sauvegarder · F9 : charger · Maj+F9 : charger l’autosauvegarde"));
        GuideSection("Interface", "INTERFACE DE LA VILLE");
        guideScroll.Add(Copy("En haut : argent, population, électricité, eau et recherche. À gauche : objectifs, urgences et cartes. À droite : détails, réparations et améliorations du bâtiment sélectionné."));
        GuideSection("Construction", "CONSTRUIRE ET DÉVELOPPER");
        guideScroll.Add(Copy("Choisis une catégorie en bas, puis un bâtiment. Vérifie son prix et sa position avant de le placer. Les logements accueillent des habitants ; l’eau, l’électricité et les emplois améliorent la vie du quartier."));
        GuideSection("Habitants", "HABITANTS ET RESSOURCES");
        guideScroll.Add(Copy("Le bouton 👷 présente les effectifs, les postes disponibles et les habitants visibles. Une station de bois emploie un habitant qui récolte et rapporte sa charge au dépôt."));
        GuideSection("Urgences", "CRISES ET INTERVENTIONS");
        guideScroll.Add(Copy("F ouvre le centre d’urgence, avec une fiche et les actions disponibles pour chaque incident."));
        guideScroll.Add(Copy("Une caserne coûte 150 $ et 5 bois. Confirme son emplacement proposé pour couvrir les maisons alentour. Un abri ou un générateur coûte 200 $ et 5 bois. Les interventions ont leurs propres coûts et conditions, indiqués dans le centre d’urgence."));
        guideScroll.Add(Copy("Après un incident, le bilan détaille l’exposition estimée, les bâtiments endommagés, les frais suivis et les récompenses. Les réparations individuelles sont attribuées lorsqu’un bilan contient le bâtiment ; l’aide médicale est comptabilisée pour la ville."));
        GuideSection("Objectifs", "OBJECTIFS");
        guideScroll.Add(Copy("Construis une maison, raccorde l’eau et l’électricité, construis une caserne, maîtrise un incendie puis répare les dommages. Une fois l’introduction terminée, poursuis la partie libre ou relève les défis de tempête et de séisme."));
        GuideSection("Sauvegarde", "SAUVEGARDE");
        guideScroll.Add(Copy("Save (Ctrl+S) et Load (F9) utilisent l’emplacement manuel. Autosave recharge un emplacement distinct, écrit toutes les deux minutes réelles pendant une partie non mise en pause. Le chargement remplace la ville actuelle."));
        guideScroll.Add(Copy("Anciennes sauvegardes CEGEP : elles restent intactes. Le chargement remplace la ville humaine, conserve la ville IA courante et adapte les objectifs à la nouvelle introduction."));
        loadLegacyManual = new Button(() => CitySaveManager.Instance?.LoadLegacy(false)) { text = "Charger l’ancienne sauvegarde manuelle" };
        loadLegacyAuto = new Button(() => CitySaveManager.Instance?.LoadLegacy(true)) { text = "Charger l’ancienne autosauvegarde" };
        loadLegacyManual.AddToClassList("hud-action"); loadLegacyAuto.AddToClassList("hud-action");
        guideScroll.Add(loadLegacyManual); guideScroll.Add(loadLegacyAuto);
        GuideSection("Cartes", "VUES DE CARTE");
        guideScroll.Add(Copy("Fire : couverture incendie des maisons · Power : alimentation des bâtiments · Water : eau des maisons · Condition : état des bâtiments · Risk : dangers actifs et absence de couverture incendie. La vue Risk n’est pas une prévision de catastrophe. Utilise O ou les boutons de gauche ; Off revient à la vue normale."));
        var tabs = new ScrollView(ScrollViewMode.Horizontal) { name = "CityGuideTabs", verticalScrollerVisibility = ScrollerVisibility.Hidden };
        tabs.style.minHeight = 35f; tabs.style.maxHeight = 40f;
        foreach (var entry in guideHeadings)
        {
            var target = entry.heading;
            var tab = new Button(() => guideScroll.ScrollTo(target)) { text = entry.label, tooltip = "Aller à " + entry.label };
            tab.AddToClassList("hud-action"); tabs.Add(tab);
        }
        guide.Add(tabs); guide.Add(guideScroll); root.Add(guide);

        report = Panel("CrisisReportPanel", "Bilan des crises", () => SetReport(false));
        var reportScroll = new ScrollView(ScrollViewMode.Vertical);
        reportDetails = Copy(""); reportScroll.Add(reportDetails); report.Add(reportScroll); root.Add(report);

        toast = new VisualElement { name = "CityToast", pickingMode = PickingMode.Ignore };
        toast.AddToClassList("city-toast"); toast.style.display = DisplayStyle.None;
        notifications.Clear(); root.Add(toast);
        tooltip = new Label { name = "UiTooltip", pickingMode = PickingMode.Ignore };
        tooltip.AddToClassList("city-tooltip"); tooltip.style.display = DisplayStyle.None; root.Add(tooltip);
        root.RegisterCallback<PointerOverEvent>(ShowTooltip, TrickleDown.TrickleDown);
        root.RegisterCallback<PointerMoveEvent>(MoveTooltip, TrickleDown.TrickleDown);
        root.RegisterCallback<PointerLeaveEvent>(_ => tooltip.style.display = DisplayStyle.None);
        var workerButton = root.Q<Button>("WorkersButton");
        if (workerButton != null) workerButton.clicked += () => SetWorkers(!WorkersOpen);
        var guideButton = root.Q<Button>("GuideButton");
        if (guideButton != null) guideButton.clicked += () => SetGuide(!GuideOpen);
        var reportButton = root.Q<Button>("CrisisReportButton");
        if (reportButton != null) reportButton.clicked += () => SetReport(report.style.display != DisplayStyle.Flex);
    }

    private static Label Copy(string text) { var label = new Label(text); label.AddToClassList("hud-copy"); label.style.whiteSpace = WhiteSpace.Normal; return label; }
    private static Label Heading(string text) { var label = new Label(text); label.AddToClassList("hud-heading"); return label; }
    private static VisualElement Panel(string name, string title, System.Action close)
    {
        var panel = new VisualElement { name = name }; panel.AddToClassList("city-guide-panel"); panel.AddToClassList("hud-block");
        panel.style.display = DisplayStyle.None;
        var header = new VisualElement(); header.AddToClassList("city-guide-header");
        var heading = Heading(title); heading.style.flexGrow = 1; header.Add(heading);
        var button = new Button(close) { text = "×", tooltip = "Fermer" }; button.AddToClassList("hud-action"); header.Add(button);
        panel.Add(header); return panel;
    }
    private void SetWorkers(bool open)
    {
        if (workers == null) return;
        workers.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        if (open) { SetGuide(false); SetReport(false); workers.BringToFront(); RefreshWorkers(); }
    }
    public void SelectResident(DemoResident resident)
    {
        selected = resident;
        if (WorkersOpen) RefreshWorkers();
    }
    private void SetGuide(bool open)
    {
        if (guide == null) return;
        guide.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        if (open) { if (workers != null) workers.style.display = DisplayStyle.None; SetReport(false); guide.BringToFront(); }
    }
    private void SetReport(bool open)
    {
        if (report == null) return;
        report.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        if (!open) return;
        if (workers != null) workers.style.display = DisplayStyle.None;
        if (guide != null) guide.style.display = DisplayStyle.None;
        var text = new StringBuilder();
        if (CityEmergencyLog.Active.Count == 0 && CityEmergencyLog.History.Count == 0) text.AppendLine("Aucune crise enregistrée pendant cette session.");
        foreach (var item in CityEmergencyLog.Active.Values) AppendReport(text, item, true);
        foreach (var item in CityEmergencyLog.History)
            AppendReport(text, item, false);
        text.AppendLine($"\nFrais médicaux de la ville (session) : ${CityEmergencyLog.MedicalExpenses:F0}.");
        text.AppendLine("L’exposition est une estimation, pas un nombre de blessés. Les blessés indiquent le maximum de piétons visibles blessés dans toute la ville. Les crises du même groupe se sont chevauchées.");
        reportDetails.text = text.ToString(); report.BringToFront();
    }
    private static void AppendReport(StringBuilder text, CityEmergencyLog.Report item, bool ongoing)
    {
        float duration = ongoing ? Mathf.Max(0f, Time.time - item.StartedAt) : item.Duration;
        int seconds = Mathf.FloorToInt(duration);
        text.AppendLine((ongoing ? "En cours : " : "Terminée : ") + item.Name + (item.Group > 0 ? " · groupe " + item.Group : ""));
        text.AppendLine($"  Durée : {seconds / 60} min {seconds % 60:00} s · Exposés : {item.ResidentsExposed} · couverts : {item.ResidentsProtected} · blessés visibles max. : {item.MaxInjured}");
        text.AppendLine($"  Bâtiments endommagés : {item.DamagedBuildings.Count}, dont {item.DestroyedBuildings.Count} détruits");
        text.AppendLine($"  Intervention : ${item.ResponseCost:F0} · Réparation : ${item.RecoveryCost:F0} · Pertes : ${item.Losses:F0} · Récompense : ${item.Reward:F0}");
    }
    private void Update()
    {
        if (root == null) return;
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) SetGuide(!GuideOpen);
        if (GuideOpen && CitySaveManager.Instance != null)
        {
            loadLegacyManual?.SetEnabled(CitySaveManager.Instance.HasLegacySave(false));
            loadLegacyAuto?.SetEnabled(CitySaveManager.Instance.HasLegacySave(true));
        }
        string saveStatus = CitySaveManager.Instance?.Status;
        if (!string.IsNullOrEmpty(saveStatus) && saveStatus != lastSaveStatus)
        {
            lastSaveStatus = saveStatus;
            bool warning = saveStatus.StartsWith("No ") || saveStatus.Contains("refused") || saveStatus.Contains("unavailable") || saveStatus.Contains("failed");
            ShowToast(saveStatus, warning);
        }
        if (toast != null)
        {
            for (int i = notifications.Count - 1; i >= 0; i--)
                if (Time.unscaledTime >= notifications[i].until) { notifications[i].label.RemoveFromHierarchy(); notifications.RemoveAt(i); }
            if (notifications.Count == 0) toast.style.display = DisplayStyle.None;
        }
        if (Time.unscaledTime >= refreshAt)
        {
            refreshAt = Time.unscaledTime + .5f;
            if (WorkersOpen) RefreshWorkers();
            if (report != null && report.style.display == DisplayStyle.Flex) SetReport(true);
        }
        if (Time.unscaledTime >= badgesAt) { badgesAt = Time.unscaledTime + .2f; RefreshBadges(); }
    }
    private void RefreshWorkers()
    {
        CityData city = PlayerInfo.Instance;
        int vacancies = 0;
        int workplaces = 0;
        var shortages = new StringBuilder();
        foreach (var identity in FindObjectsByType<CitySaveIdentity>(FindObjectsSortMode.None))
        {
            if (identity == null || identity.Owner != city) continue;
            var building = identity.GetComponent<IBuilding>();
            var state = identity.GetComponent<CityStructure>();
            if (building == null || state == null || state.IsDestroyed || state.IsUnderConstruction) continue;
            int needed = Mathf.Max(0, building.GetWorkersNeeded());
            if (needed == 0) continue;
            vacancies += needed; workplaces++;
            string name = building.GetBuildingSO().FrenchName() ?? identity.name.Replace("(Clone)", "").Trim();
            if (workplaces <= 8) shortages.AppendLine($"• {name} : {needed} poste(s) non pourvu(s)" +
                (!building.HasEnoughElectricity() ? " · alimentation insuffisante" : city.GetAvailablePopulation == 0 ? " · aucun habitant disponible" : ""));
        }
        if (workplaces > 8) shortages.AppendLine($"… et {workplaces - 8} autre(s) bâtiment(s).");
        workplaceList.text = workplaces == 0 ? "Aucun poste non pourvu." : shortages.ToString().TrimEnd();
        workersSummary.text = $"Population : {city.GetPopulation}\nEmployés : {city.GetWorkingPopulation}\nDisponibles : {city.GetAvailablePopulation}\nPostes non pourvus : {vacancies}";
        var residents = FindObjectsByType<DemoResident>(FindObjectsSortMode.None);
        int assigned = 0, travel = 0, harvest = 0, delivery = 0;
        foreach (var person in residents)
        {
            if (person == null || person.Workstation == null) continue;
            assigned++;
            if (person.Activity == "Going to a resource" || person.Activity == "Looking for resources") travel++;
            else if (person.Activity == "Harvesting") harvest++;
            else if (person.HasCargo || person.Activity == "Resource delivered") delivery++;
        }
        woodSummary.text = $"Récolteurs visibles : {assigned}\nVers les ressources : {travel} · Récolte : {harvest} · Livraison : {delivery}\nBois livré : {(CityLifeDemo.Instance != null ? CityLifeDemo.Instance.DeliveredWood : 0)} · Stock : {city.GetWood}";
        selectedDetails.text = selected != null ? $"{selected.CitizenName} · {CityNames.ResidentText(selected.Role)}\nLogement : {(selected.Home != null ? selected.Home.name.Replace("(Clone)", "").Trim() : "inconnu")}\nActivité : {CityNames.ResidentText(selected.Activity)}" : "Sélectionne un habitant dans la liste.";
        var live = new HashSet<DemoResident>(residents);
        var stale = new List<DemoResident>();
        foreach (var item in residentButtons) if (item.Key == null || !live.Contains(item.Key)) stale.Add(item.Key);
        foreach (var person in stale) { residentButtons[person].RemoveFromHierarchy(); residentButtons.Remove(person); }
        emptyResidents.style.display = residents.Length == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        foreach (var person in residents)
        {
            if (person == null) continue;
            if (!residentButtons.TryGetValue(person, out var button))
            {
                DemoResident captured = person;
                button = new Button(() => { selected = captured; if (captured != null) FindAnyObjectByType<TownCameraController>()?.FocusOnGround(captured.transform.position); RefreshWorkers(); });
                button.AddToClassList("hud-action"); residentList.Add(button); residentButtons.Add(person, button);
            }
            button.text = person.CitizenName + " · " + CityNames.ResidentText(person.Role) + " · " + CityNames.ResidentText(person.Activity);
        }
    }
    private void ConstructionStarted(CityStructure structure, int cost)
    {
        if (structure == null || structure.Owner != PlayerInfo.Instance || toast == null) return;
        string name = structure.GetComponent<IBuilding>()?.GetBuildingSO().FrenchName() ?? "Bâtiment";
        ShowToast(name + " : chantier lancé · -$" + cost);
    }
    private void ConstructionFinished(CityStructure structure)
    {
        if (structure == null || structure.Owner != PlayerInfo.Instance || toast == null) return;
        var building = structure.GetComponent<IBuilding>();
        string name = building?.GetBuildingSO().FrenchName() ?? (structure.District == "Emergency services" ? "Installation d’urgence" : structure.District);
        ShowToast(name + " : construction terminée.");
    }
    private void RefreshBadges()
    {
        if (badgeLayer == null || root.panel == null) return;
        var seen = new HashSet<CityStructure>();
        var camera = Camera.main;
        if (camera != null)
        foreach (var structure in CityStructure.All)
        {
            if (structure == null || structure.Owner != PlayerInfo.Instance || structure.IsDestroyed ||
                !(structure.IsUnderConstruction || structure.IsRepairing)) continue;
            Bounds bounds = new Bounds(structure.transform.position, Vector3.one);
            bool found = false;
            foreach (var renderer in structure.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
                if (!found) { bounds = renderer.bounds; found = true; } else bounds.Encapsulate(renderer.bounds);
            }
            Vector3 top = new Vector3(bounds.center.x, bounds.max.y + 1.2f, bounds.center.z);
            Vector3 viewport = camera.WorldToViewportPoint(top);
            if (viewport.z <= 0 || viewport.x < 0 || viewport.x > 1 || viewport.y < 0 || viewport.y > 1) continue;
            seen.Add(structure);
            if (!badges.TryGetValue(structure, out var entry))
            {
                var badge = new VisualElement { pickingMode = PickingMode.Ignore }; badge.AddToClassList("city-build-badge");
                var text = new Label { pickingMode = PickingMode.Ignore }; text.AddToClassList("city-build-badge-text");
                var track = new VisualElement { pickingMode = PickingMode.Ignore }; track.AddToClassList("city-build-badge-track");
                var fill = new VisualElement { pickingMode = PickingMode.Ignore }; fill.AddToClassList("city-build-badge-fill");
                track.Add(fill); badge.Add(text); badge.Add(track); badgeLayer.Add(badge);
                entry = (badge, text, fill); badges.Add(structure, entry);
            }
            var building = structure.GetComponent<IBuilding>();
            string name = building?.GetBuildingSO().FrenchName() ?? (structure.District == "Emergency services" ? "Installation d’urgence" : structure.District);
            entry.text.text = (structure.IsUnderConstruction ? "Construction " : "Réparation ") + name + " · " + Mathf.RoundToInt(structure.OperationProgress * 100f) + "%";
            entry.fill.style.width = Length.Percent(structure.OperationProgress * 100f);
            Vector2 position = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, top, camera);
            entry.badge.style.left = position.x; entry.badge.style.top = position.y;
        }
        var stale = new List<CityStructure>();
        foreach (var item in badges) if (!seen.Contains(item.Key)) stale.Add(item.Key);
        foreach (var key in stale) { badges[key].badge.RemoveFromHierarchy(); badges.Remove(key); }
    }
    private void CrisisFinished(CityEmergencyLog.Report completed)
    {
        if (report == null) return;
        ShowToast("Crise terminée : bilan disponible.");
        SetReport(true);
    }
    private void ShowToast(string message, bool warning = false)
    {
        if (toast == null) return;
        for (int i = 0; i < notifications.Count; i++)
            if (notifications[i].message == message)
            { var existing = notifications[i]; existing.until = Time.unscaledTime + 4f; notifications[i] = existing; return; }
        var label = Copy(message); label.pickingMode = PickingMode.Ignore; label.AddToClassList("city-toast-item");
        if (warning) label.AddToClassList("city-toast-warning");
        toast.Insert(0, label); notifications.Insert(0, (label, message, Time.unscaledTime + 4f));
        while (notifications.Count > 4) { int last = notifications.Count - 1; notifications[last].label.RemoveFromHierarchy(); notifications.RemoveAt(last); }
        toast.style.display = DisplayStyle.Flex; toast.BringToFront();
    }
    private void ShowTooltip(PointerOverEvent evt)
    {
        var element = evt.target as VisualElement;
        while (element != null && element != root && string.IsNullOrEmpty(element.tooltip)) element = element.parent;
        if (element == null || element == root || string.IsNullOrEmpty(element.tooltip)) { tooltip.style.display = DisplayStyle.None; return; }
        tooltip.text = element.tooltip; tooltip.style.display = DisplayStyle.Flex; tooltip.BringToFront();
    }
    private void MoveTooltip(PointerMoveEvent evt)
    {
        if (tooltip == null || tooltip.style.display != DisplayStyle.Flex) return;
        float width = Mathf.Max(0f, root.resolvedStyle.width - 230f);
        float height = Mathf.Max(0f, root.resolvedStyle.height - 80f);
        tooltip.style.left = Mathf.Clamp(evt.position.x + 14f, 0f, width);
        tooltip.style.top = Mathf.Clamp(evt.position.y + 18f, 0f, height);
    }
}
