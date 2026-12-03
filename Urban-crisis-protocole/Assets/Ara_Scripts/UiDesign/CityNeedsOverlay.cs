using System.Collections.Generic;
using UnityEngine;

// World-space outlines leave each building's own materials and damage appearance untouched.
public class CityNeedsOverlay : MonoBehaviour
{
    public enum Layer { Off, Fire, Power, Water, Condition, Risk }
    private readonly Dictionary<CityStructure, LineRenderer> markers = new Dictionary<CityStructure, LineRenderer>();
    private Material material;
    private LineRenderer previewCircle;
    private bool stationPreview;
    private Vector3 previewSite;
    private float refresh;
    public Layer Current { get; private set; }
    public bool StationPreview => stationPreview;
    public int PreviewHomes { get; private set; }
    public int PreviewResidents { get; private set; }

    public void SetLayer(Layer layer) { Current = layer; refresh = 0f; Refresh(); }
    public void PreviewStation(Vector3 site)
    {
        stationPreview = true; previewSite = site; SetLayer(Layer.Fire);
    }
    public void CancelPreview() { stationPreview = false; if (previewCircle != null) previewCircle.gameObject.SetActive(false); refresh = 0f; Refresh(); }
    private void Update()
    {
        refresh -= Time.unscaledDeltaTime;
        if (refresh <= 0f) { refresh = .5f; Refresh(); }
    }
    private LineRenderer NewLine(string name, float width)
    {
        if (material == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;
            material = new Material(shader);
        }
        var obj = new GameObject(name); obj.transform.SetParent(transform, false);
        var line = obj.AddComponent<LineRenderer>();
        line.sharedMaterial = material; line.useWorldSpace = true; line.loop = true;
        line.positionCount = 48; line.startWidth = line.endWidth = width;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
        if (name == "City needs marker")
        {
            var label = new GameObject("Status symbol").AddComponent<TextMesh>(); label.transform.SetParent(obj.transform, false);
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center; label.fontSize = 40; label.characterSize = .06f;
        }
        return line;
    }
    private static void Circle(LineRenderer line, Vector3 center, float radius, Color color)
    {
        if (line == null) return;
        line.startColor = line.endColor = color;
        for (int i = 0; i < line.positionCount; i++)
        {
            float a = 2f * Mathf.PI * i / line.positionCount;
            line.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }
    private static readonly Color Good = new Color(.25f, .95f, .62f, 1f);
    private static readonly Color Caution = new Color(1f, .7f, .18f, 1f);
    private static readonly Color Bad = new Color(1f, .25f, .2f, 1f);
    private static readonly Color Pending = new Color(.65f, .68f, .72f, 1f);
    public string Legend => Current switch
    {
        Layer.Fire => stationPreview ? "OK: in proposed coverage · !: outside · gold ring: station range" : "Homes: OK covered · ! uncovered · ... construction",
        Layer.Power => "Buildings: OK supplied · ! lacking power · ... construction",
        Layer.Water => "Homes: OK supplied · ! lacking water · ... construction",
        Layer.Condition => "Buildings: OK healthy · ! damaged, critical, or destroyed",
        Layer.Risk => "DANGER: active hazard · NO FIRE: uncovered · OK: covered",
        _ => "Choose a view to inspect city needs."
    };
    public void Refresh()
    {
        PreviewHomes = PreviewResidents = 0;
        var live = new HashSet<CityStructure>();
        foreach (CityStructure structure in CityStructure.All)
        {
            if (structure == null) continue;
            House house = structure.GetComponent<House>();
            IBuilding building = structure.GetComponent<IBuilding>();
            bool show = Current != Layer.Off && (Current == Layer.Fire || Current == Layer.Water ? house != null :
                Current == Layer.Power ? building != null && !(building is Electricity) : true);
            if (!show) continue;
            live.Add(structure);
            if (!markers.TryGetValue(structure, out var marker) || marker == null)
            {
                marker = NewLine("City needs marker", .35f);
                if (marker == null) continue;
                markers[structure] = marker;
            }
            bool proposed = house != null && !structure.IsDestroyed && stationPreview &&
                (structure.transform.position - (previewSite + Vector3.up * 1.5f)).sqrMagnitude <= CityLifeDemo.StationCoverageRadius * CityLifeDemo.StationCoverageRadius;
            if (proposed) { PreviewHomes++; PreviewResidents += house.Residents; }
            Color color = Good;
            if (structure.IsUnderConstruction) color = Pending;
            else if (Current == Layer.Fire) color = !structure.IsDestroyed && (stationPreview ? proposed : CityLifeDemo.Instance != null && CityLifeDemo.Instance.HasCoverage(structure.transform.position)) ? Good : Bad;
            else if (Current == Layer.Power) color = !structure.IsDestroyed && (building as Behaviour).isActiveAndEnabled && building.HasEnoughElectricity() ? Good : Bad;
            else if (Current == Layer.Water) color = !structure.IsDestroyed && house.isActiveAndEnabled && house.HasEnoughWater() ? Good : Bad;
            else if (Current == Layer.Condition) color = structure.IsDestroyed || structure.Condition < .4f ? Bad : structure.IsDamaged ? Caution : Good;
            else if (Current == Layer.Risk) color = structure.IsDestroyed || CityHazards.TryGetDanger(structure.transform.position, out _) ? Bad : CityLifeDemo.Instance != null && CityLifeDemo.Instance.HasCoverage(structure.transform.position) ? Good : Caution;
            Renderer renderer = structure.GetComponentInChildren<Renderer>();
            float y = renderer != null && renderer.enabled ? renderer.bounds.max.y + .35f : structure.transform.position.y + 2f;
            float radius = renderer != null ? Mathf.Clamp(Mathf.Max(renderer.bounds.extents.x, renderer.bounds.extents.z) + .8f, 2f, 8f) : 3f;
            Circle(marker, new Vector3(structure.transform.position.x, y, structure.transform.position.z), radius, color);
            var symbol = marker.GetComponentInChildren<TextMesh>();
            if (symbol != null)
            {
                symbol.text = color == Good ? "OK" : color == Pending ? "..." :
                    Current == Layer.Risk ? (color == Bad ? "! DANGER" : "! NO FIRE") :
                    Current == Layer.Condition ? (color == Bad ? "! CRITICAL" : "! REPAIR") :
                    Current == Layer.Fire ? "! NO FIRE" : Current == Layer.Power ? "! NO POWER" : "! NO WATER";
                symbol.color = color; symbol.transform.position = new Vector3(structure.transform.position.x, y + .9f, structure.transform.position.z);
                if (Camera.main != null) symbol.transform.rotation = Quaternion.LookRotation(symbol.transform.position - Camera.main.transform.position);
            }
        }
        var remove = new List<CityStructure>();
        foreach (var entry in markers) if (entry.Key == null || !live.Contains(entry.Key)) { if (entry.Value != null) Destroy(entry.Value.gameObject); remove.Add(entry.Key); }
        foreach (var key in remove) markers.Remove(key);
        if (stationPreview)
        {
            if (previewCircle == null) previewCircle = NewLine("Proposed fire station coverage", .6f);
            if (previewCircle != null) { previewCircle.gameObject.SetActive(true); Circle(previewCircle, previewSite + Vector3.up * .3f, CityLifeDemo.StationCoverageRadius, Caution); }
        }
        else if (previewCircle != null) previewCircle.gameObject.SetActive(false);
    }
    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}
