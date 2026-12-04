using UnityEngine;

// Scans a bounded region in world space, including grids with the XZY swizzle.
public class FindPositionWithScan : IFindPosition
{
    private readonly Grid grid;
    private readonly Bounds bounds;
    private readonly float spacing;
    private readonly int columns, rows;
    private int cursor;
    public int CellCount => columns * rows;

    public FindPositionWithScan(GameObject ground)
        : this(ground.GetComponent<Grid>(), GetBounds(ground), 0f) { }

    public FindPositionWithScan(Grid grid, Bounds bounds, float spacing)
    {
        this.grid = grid;
        this.bounds = bounds;
        this.spacing = Mathf.Max(grid.cellSize.x, spacing);
        columns = Mathf.Max(1, Mathf.FloorToInt(bounds.size.x / this.spacing));
        rows = Mathf.Max(1, Mathf.FloorToInt(bounds.size.z / this.spacing));
    }

    private static Bounds GetBounds(GameObject ground)
    {
        var surface = ground.GetComponent<CityBuildSurface>();
        if (surface != null) return surface.Bounds;
        var collider = ground.GetComponentInChildren<Collider>();
        if (collider != null) return collider.bounds;
        var renderer = ground.GetComponentInChildren<Renderer>();
        return renderer != null ? renderer.bounds : new Bounds(ground.transform.position, Vector3.one);
    }

    public void Reset() => cursor = 0;
    public Vector3? FindPosition()
    {
        if (cursor >= CellCount) return null;
        int x = cursor % columns, z = cursor / columns;
        cursor++;
        Vector3 point = new Vector3(bounds.min.x + (x + .5f) * spacing, grid.transform.position.y,
            bounds.min.z + (z + .5f) * spacing);
        Vector3 center = grid.GetCellCenterWorld(grid.WorldToCell(point));
        center.y = grid.transform.position.y + .01f;
        return center;
    }
}
