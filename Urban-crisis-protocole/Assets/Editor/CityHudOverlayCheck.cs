using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

// Unity -batchmode -executeMethod CityHudOverlayCheck.Run
[InitializeOnLoad]
public static class CityHudOverlayCheck
{
    private const string Running = "CityHudOverlayCheck.Running";
    private static double started;
    private static int step;
    private static JackCityUI hud;
    private static VisualElement root;
    private static CityNeedsOverlay overlay;
    private static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static CityHudOverlayCheck() { EditorApplication.update += Update; }
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/IntegratedCity.unity");
        SessionState.SetBool(Running, true); EditorApplication.EnterPlaymode();
    }
    private static void Check(bool value, string reason) { if (!value) throw new Exception(reason); }
    private static void Call(string method) => typeof(JackCityUI).GetMethod(method, Private).Invoke(hud, null);
    private static void CheckResourceBar()
    {
        var controller = UnityEngine.Object.FindAnyObjectByType<HudController>();
        Check(controller != null, "Resource counters must exist.");
        var counters = new[] { "waterCount", "electricityCount", "residentCount", "moneyCount" }
            .Select(name => (TMP_Text)typeof(HudController).GetField(name, Private).GetValue(controller)).ToArray();
        var bar = (RectTransform)counters[0].transform.parent.parent;
        Vector2 originalSize = bar.sizeDelta;
        foreach (float width in new[] { 650f, 1280f, 1920f })
        {
            bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            typeof(HudController).GetMethod("LayoutCounters", Private).Invoke(controller, null);
            Check(Mathf.Abs(bar.rect.width - width) < 0.1f, "The test must use the requested bar width.");
            float previousRight = bar.rect.xMin;
            foreach (var counter in counters)
            {
                var icon = (RectTransform)counter.transform.parent;
                var iconCorners = new Vector3[4]; var textCorners = new Vector3[4];
                icon.GetWorldCorners(iconCorners); counter.rectTransform.GetWorldCorners(textCorners);
                float iconLeft = bar.InverseTransformPoint(iconCorners[0]).x;
                float iconRight = bar.InverseTransformPoint(iconCorners[2]).x;
                float textLeft = bar.InverseTransformPoint(textCorners[0]).x;
                float textRight = bar.InverseTransformPoint(textCorners[2]).x;
                float iconWidth = Vector3.Distance(iconCorners[0], iconCorners[3]);
                float iconHeight = Vector3.Distance(iconCorners[0], iconCorners[1]);
                Check(iconRight > iconLeft && textRight > textLeft && iconLeft >= previousRight - 0.1f &&
                    textLeft >= iconRight - 0.1f && textRight <= bar.rect.xMax + 0.1f,
                    "Resource icons and values must remain separated and inside the bar at width " + width);
                Check(iconHeight > 0f && Mathf.Abs(iconWidth / iconHeight - 1f) < 0.01f,
                    "Resource icons must keep their proportions.");
                Check(counter.enableAutoSizing && counter.overflowMode == TextOverflowModes.Ellipsis,
                    "Long resource values must fit without overlapping another counter.");
                previousRight = textRight;
            }
        }
        bar.sizeDelta = originalSize;
        typeof(HudController).GetMethod("LayoutCounters", Private).Invoke(controller, null);
    }
    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying) return;
        if (started == 0) started = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - started < 5) return;
        try
        {
            if (step == 0)
            {
                CheckResourceBar();
                hud = UnityEngine.Object.FindAnyObjectByType<JackCityUI>();
                Check(hud != null, "Integrated HUD must exist.");
                root = (VisualElement)typeof(JackCityUI).GetField("root", Private).GetValue(hud);
                Check(root != null, "HUD must initialize its visual tree.");
                overlay = hud.GetComponent<CityNeedsOverlay>(); Check(overlay != null, "Needs overlay must initialize.");
                var construction = UnityEngine.Object.FindAnyObjectByType<CityConstruction>();
                var manager = UnityEngine.Object.FindAnyObjectByType<BuildingManager>();
                var card = construction.Cards.First(c => c != null && c.completPrefab != null && c.completPrefab.GetComponent<House>() != null);
                PlayerInfo.Instance.AddMoney(10000); PlayerInfo.Instance.AddWood(20);
                construction.SelectCard(card); Check(manager.PlaceSelectedInBuildArea(), "A test home must be placeable.");
                var house = UnityEngine.Object.FindAnyObjectByType<House>();
                var homeStructure = house.GetComponent<CityStructure>();
                var highlight = hud.GetComponent<CitySelectionHighlight>();
                Check(highlight != null, "Selection indicators must be available.");
                highlight.Select(homeStructure);
                typeof(CitySelectionHighlight).GetMethod("LateUpdate", Private).Invoke(highlight, null);
                var selectionLine = (LineRenderer)typeof(CitySelectionHighlight).GetField("selectionLine", Private).GetValue(highlight);
                Check(selectionLine != null && selectionLine.GetComponentInChildren<TextMesh>().text == "SELECTED", "Selection must have a readable non-color label.");
                homeStructure.AdvanceOperation(5f);
                foreach (CityNeedsOverlay.Layer layer in Enum.GetValues(typeof(CityNeedsOverlay.Layer)))
                {
                    overlay.SetLayer(layer);
                    Check(overlay.Current == layer, "Overlay must switch to " + layer);
                    Check(!string.IsNullOrEmpty(overlay.Legend), "Overlay legend must explain its state.");
                }
                homeStructure.Damage(10f);
                overlay.SetLayer(CityNeedsOverlay.Layer.Condition);
                var markers = (Dictionary<CityStructure, LineRenderer>)typeof(CityNeedsOverlay).GetField("markers", Private).GetValue(overlay);
                Check(markers.ContainsKey(homeStructure) && markers[homeStructure].startColor.r > markers[homeStructure].startColor.g, "The condition view must highlight a damaged building.");
                Check(markers[homeStructure].GetComponentInChildren<TextMesh>().text.Contains("REPAIR"), "Condition warnings must also use text rather than color alone.");
                overlay.SetLayer(CityNeedsOverlay.Layer.Off);
                Check(markers.Count == 0, "Turning overlays off must remove world markers.");
                overlay.SetLayer(CityNeedsOverlay.Layer.Power);
                float money = PlayerInfo.Instance.GetMoney; int wood = PlayerInfo.Instance.GetWood;
                Call("BeginStationPreview");
                Check(overlay.StationPreview && overlay.Current == CityNeedsOverlay.Layer.Fire, "Station preview must display fire coverage.");
                Check(PlayerInfo.Instance.GetMoney == money && PlayerInfo.Instance.GetWood == wood, "Preview must not spend resources.");
                Vector3 site = (Vector3)typeof(JackCityUI).GetField("stationSite", Private).GetValue(hud);
                int expected = CityStructure.All.Count(s => s != null && !s.IsDestroyed && s.GetComponent<House>() != null && (s.transform.position - (site + Vector3.up * 1.5f)).sqrMagnitude <= 3600f);
                Check(overlay.PreviewHomes == expected, "Preview count must match actual station coverage.");
                Call("CancelStation");
                Check(!overlay.StationPreview && overlay.Current == CityNeedsOverlay.Layer.Power && PlayerInfo.Instance.GetMoney == money, "Cancel must restore the previous view without spending.");
                Call("BeginStationPreview");
                var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube); blocker.transform.position = site + Vector3.up;
                Physics.SyncTransforms(); Call("ConfirmStation");
                Check(overlay.StationPreview && PlayerInfo.Instance.GetMoney == money && PlayerInfo.Instance.GetWood == wood, "A newly blocked site must not build or charge.");
                UnityEngine.Object.DestroyImmediate(blocker); Physics.SyncTransforms(); Call("ConfirmStation");
                Check(!overlay.StationPreview && PlayerInfo.Instance.GetMoney == money - 150 && PlayerInfo.Instance.GetWood == wood - 5, "Confirmation must build at the previewed site and charge once.");
                var station = CityStructure.All.Find(s => s != null && s.name == "Fire station" && Vector3.Distance(s.transform.position, site + Vector3.up * 1.5f) < .1f);
                Check(station != null, "Station must use the previewed site.");
                station.AdvanceOperation(5f); station.Damage(25f);
                typeof(JackCityUI).GetField("selectedFacility", Private).SetValue(hud, station);
                Call("UpdateFacility");
                Check(root.Q<Label>("FacilityDetails").text.Contains("Fire station") && root.Q<Button>("FacilityRepair").enabledSelf, "A selected fire station must expose its condition and repair action.");
                float beforeRepair = PlayerInfo.Instance.GetMoney; Call("RepairFacility");
                Check(station.IsRepairing && PlayerInfo.Instance.GetMoney == beforeRepair - 50, "Facility repair must charge once and start a timed repair.");
                Call("CloseBuilding");
                root.Q("BuildingPopUp").style.display = DisplayStyle.Flex;
                root.style.width = 800; root.style.height = 600; step = 1; started = EditorApplication.timeSinceStartup - 4.5; return;
            }
            var top = root.Q("TopHud"); var left = root.Q("LeftHud"); var bottom = root.Q("Container");
            Check(top != null && left != null && bottom != null && root.Q("BuildingPopUp") != null && root.Q("EmergencyPanel") != null, "HUD regions must exist.");
            Check(top.worldBound.height > 0 && bottom.worldBound.height > 0 && top.worldBound.yMax <= bottom.worldBound.yMin, "Top and bottom controls must not overlap.");
            Check(left.worldBound.yMin >= top.worldBound.yMax && left.worldBound.yMax <= bottom.worldBound.yMin, "Left controls must fit between the bars.");
            var popup = root.Q("BuildingPopUp");
            Check(popup.worldBound.xMin >= left.worldBound.xMax && popup.worldBound.yMax <= bottom.worldBound.yMin, "Building details must fit on the right without covering the bottom bar.");
            Check(root.Q<Button>("OverlayFire") != null && root.Q<Button>("OverlayRisk") != null && root.Q<Button>("AlertButton") != null, "Overlay and emergency controls must be accessible.");
            if (step == 1)
            {
                root.style.width = 1280; root.style.height = 720; step = 2;
                started = EditorApplication.timeSinceStartup - 4.5; return;
            }
            var fire = CityFireEvent.Instance;
            var outage = UnityEngine.Object.FindAnyObjectByType<CityPowerOutage>();
            fire.StartFireEvent(); outage.TriggerOutage();
            CityEmergencyHud.Rebuild(root.Q("EmergencyPanel"));
            var labels = root.Q("EmergencyPanel").Query<Label>().ToList();
            Check(labels.Any(label => label.text.StartsWith("FIRE")) && labels.Any(label => label.text.StartsWith("BLACKOUT")), "The emergency panel must show simultaneous incidents in separate cards.");
            SessionState.SetBool(Running, false); Debug.Log("CITY_HUD_OVERLAY_CHECK_PASSED"); EditorApplication.Exit(0);
        }
        catch (Exception error) { SessionState.SetBool(Running, false); Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
