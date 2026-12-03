using UnityEngine;

// Separate world outlines avoid changing building materials or interfering with needs overlays.
public class CitySelectionHighlight : MonoBehaviour
{
    private CityStructure selected, hovered;
    private LineRenderer selectionLine, hoverLine;
    private Material material;
    public void Select(CityStructure value) { selected = value; }
    public void Hover(CityStructure value) { hovered = value; }
    private LineRenderer MakeLine(string name, Color color)
    {
        if (material == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;
            material = new Material(shader);
        }
        var obj = new GameObject(name); obj.transform.SetParent(transform, false);
        var line = obj.AddComponent<LineRenderer>(); line.sharedMaterial = material; line.useWorldSpace = true; line.loop = true;
        line.positionCount = 48; line.startWidth = line.endWidth = .35f; line.startColor = line.endColor = color;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
        var label = new GameObject("Selection label").AddComponent<TextMesh>(); label.transform.SetParent(obj.transform, false);
        label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center; label.fontSize = 38; label.characterSize = .06f; label.color = color;
        label.text = name == "Selected building" ? "SELECTED" : "HOVER";
        return line;
    }
    private static void Draw(LineRenderer line, CityStructure structure)
    {
        if (line == null) return;
        bool visible = structure != null && !structure.IsDestroyed;
        line.gameObject.SetActive(visible); if (!visible) return;
        var renderer = structure.GetComponentInChildren<Renderer>();
        float y = renderer != null && renderer.enabled ? renderer.bounds.max.y + .8f : structure.transform.position.y + 2f;
        float radius = renderer != null ? Mathf.Clamp(Mathf.Max(renderer.bounds.extents.x, renderer.bounds.extents.z) + 1.5f, 2.7f, 9f) : 3f;
        Vector3 center = new Vector3(structure.transform.position.x, y, structure.transform.position.z);
        for (int i = 0; i < line.positionCount; i++)
        { float a = 2f * Mathf.PI * i / line.positionCount; line.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius)); }
        var label = line.GetComponentInChildren<TextMesh>();
        if (label != null)
        {
            label.transform.position = center + Vector3.up * 1.2f;
            if (Camera.main != null) label.transform.rotation = Quaternion.LookRotation(label.transform.position - Camera.main.transform.position);
        }
    }
    private void LateUpdate()
    {
        if (selected != null && selectionLine == null) selectionLine = MakeLine("Selected building", new Color(1f, .85f, .2f));
        if (hovered != null && hoverLine == null) hoverLine = MakeLine("Hovered building", new Color(.35f, .85f, 1f));
        Draw(selectionLine, selected); Draw(hoverLine, hovered == selected ? null : hovered);
    }
    private void OnDestroy() { if (material != null) Destroy(material); }
}
