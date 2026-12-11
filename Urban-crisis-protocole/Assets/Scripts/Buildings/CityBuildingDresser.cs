using System.Collections.Generic;
using UnityEngine;

// Replaces placeholder boxes (wood station, quarry, military base, fire station) with
// detailed buildings made of primitives. The original renderer is hidden, its collider kept.
// Call Dress before CityStructure.Configure so damage/destruction includes the new parts.
public static class CityBuildingDresser
{
    public enum Kind { None, WoodStation, StoneStation, MilitaryBase, FireStation }
    public const string HolderName = "Modèle détaillé";

    private static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
    private static Material template;
    private static Font font;

    // Palette
    static readonly Color Dirt = new Color(.42f, .34f, .24f), Gravel = new Color(.52f, .5f, .47f), Concrete = new Color(.64f, .63f, .6f);
    static readonly Color Wood = new Color(.58f, .38f, .2f), WoodDark = new Color(.34f, .21f, .11f), WoodLight = new Color(.82f, .64f, .4f);
    static readonly Color Bark = new Color(.38f, .24f, .13f), LogEnd = new Color(.86f, .7f, .46f), RoofRed = new Color(.5f, .17f, .13f);
    static readonly Color RoofGrey = new Color(.42f, .45f, .5f), Glass = new Color(.52f, .74f, .9f), Frame = new Color(.92f, .9f, .86f);
    static readonly Color Steel = new Color(.68f, .7f, .74f), Dark = new Color(.14f, .14f, .16f), Yellow = new Color(.95f, .72f, .1f);
    static readonly Color Stone = new Color(.6f, .6f, .62f), StoneLight = new Color(.78f, .76f, .72f), StoneDark = new Color(.45f, .45f, .47f);
    static readonly Color Masonry = new Color(.72f, .66f, .56f), Olive = new Color(.34f, .4f, .22f), Camo = new Color(.25f, .3f, .17f);
    static readonly Color Sand = new Color(.74f, .66f, .46f), Brick = new Color(.62f, .18f, .13f), FireRed = new Color(.82f, .1f, .08f);

    public static Kind KindOf(GameObject source)
    {
        if (source == null) return Kind.None;
        var hut = source.GetComponent<HutStation>();
        if (hut != null) return hut.GetRessource().ToLowerInvariant().Contains("stone") || hut.GetRessource().ToLowerInvariant().Contains("pierre") ? Kind.StoneStation : Kind.WoodStation;
        if (source.GetComponent<MilitaryBase>() != null) return Kind.MilitaryBase;
        return Kind.None;
    }

    public static bool IsDressed(GameObject target) => target != null && target.transform.Find(HolderName) != null;

    // typeSource: the gameplay prefab (the preview may lack the gameplay components).
    public static Transform Dress(GameObject target, GameObject typeSource = null, bool preview = false)
    {
        Kind kind = KindOf(typeSource != null ? typeSource : target);
        return Dress(target, kind, preview);
    }

    public static Transform Dress(GameObject target, Kind kind, bool preview = false)
    {
        if (target == null || kind == Kind.None || IsDressed(target)) return null;
        var root = target.transform;
        // Hide the placeholder geometry (keep colliders and any patrolling soldier).
        foreach (var r in target.GetComponentsInChildren<Renderer>(true))
        {
            if (kind == Kind.MilitaryBase && r.GetComponentInParent<Solider>() != null) continue;
            r.enabled = false;
        }
        var holder = new GameObject(HolderName).transform;
        holder.SetParent(root, false);
        Vector3 s = root.localScale;
        holder.localScale = new Vector3(1f / Mathf.Max(.0001f, s.x), 1f / Mathf.Max(.0001f, s.y), 1f / Mathf.Max(.0001f, s.z));
        holder.localRotation = Quaternion.identity;
        // Pivot on the ground for placed buildings; the fire station pivot sits 1.5 m up.
        float groundOffset = kind == Kind.FireStation ? -1.5f : preview ? 0f : GroundY(target) - root.position.y;
        holder.localPosition = new Vector3(0f, groundOffset / Mathf.Max(.0001f, s.y), 0f);
        switch (kind)
        {
            case Kind.WoodStation: WoodStation(holder, preview); break;
            case Kind.StoneStation: StoneStation(holder, preview); break;
            case Kind.MilitaryBase: MilitaryBase(holder, preview); break;
            case Kind.FireStation: FireStation(holder, preview); break;
        }
        target.GetComponent<CityStructure>()?.RebindRenderers();
        return holder;
    }

    // Buildings already in the scene when it loads (starting stations, AI city).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void DressScene()
    {
        foreach (var hut in Object.FindObjectsByType<HutStation>(FindObjectsSortMode.None)) Dress(hut.gameObject);
        foreach (var military in Object.FindObjectsByType<MilitaryBase>(FindObjectsSortMode.None)) Dress(military.gameObject);
    }

    // Terrain height under the building, ignoring its own colliders.
    private static float GroundY(GameObject target)
    {
        Vector3 p = target.transform.position;
        float best = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(p + Vector3.up * 40f, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(target.transform) || hit.point.y > p.y + .3f) continue;
            if (hit.point.y > best) best = hit.point.y;
        }
        return float.IsNegativeInfinity(best) || p.y - best > 6f ? p.y : best;
    }

    // ------------------------------------------------------------------ wood station (sawmill)
    private static void WoodStation(Transform h, bool preview)
    {
        P(h, PrimitiveType.Cube, new Vector3(0, .06f, 0), new Vector3(24f, .12f, 8f), Dirt);
        // Log cabin (office and bunks)
        Vector3 cabin = new Vector3(-7.5f, 0f, .6f);
        P(h, PrimitiveType.Cube, cabin + new Vector3(0, 1.72f, 0), new Vector3(7f, 3.2f, 5.4f), Wood);
        for (int i = 0; i < 6; i++)
            P(h, PrimitiveType.Cylinder, cabin + new Vector3(0, .45f + i * .5f, -2.72f), new Vector3(.24f, 3.55f, .24f), i % 2 == 0 ? WoodDark : Bark, new Vector3(0, 0, 90));
        for (int x = -1; x <= 1; x += 2)
            P(h, PrimitiveType.Cylinder, cabin + new Vector3(x * 3.5f, 1.72f, -2.7f), new Vector3(.36f, 1.65f, .36f), WoodDark);
        GableRoof(h, cabin + new Vector3(0, 3.32f, 0), 7f, 5.4f, 1.9f, Wood, RoofRed);
        Door(h, cabin + new Vector3(-1.9f, 0f, -2.74f), 1.1f, 2.1f, WoodDark);
        Window(h, cabin + new Vector3(.3f, 1.9f, -2.74f), 1.1f, .9f);
        Window(h, cabin + new Vector3(2.2f, 1.9f, -2.74f), 1.1f, .9f);
        P(h, PrimitiveType.Cube, cabin + new Vector3(2.4f, 4.6f, 1.2f), new Vector3(.7f, 1.8f, .7f), StoneDark);
        // Porch
        P(h, PrimitiveType.Cube, cabin + new Vector3(-1.9f, .2f, -3.3f), new Vector3(2.4f, .16f, 1.1f), WoodLight);
        // Open sawing hall
        Vector3 hall = new Vector3(1.8f, 0f, 0f);
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z += 2)
                P(h, PrimitiveType.Cylinder, hall + new Vector3(x * 3.6f, 2f, z * 2.8f), new Vector3(.3f, 2f, .3f), WoodDark);
        P(h, PrimitiveType.Cube, hall + new Vector3(0, 4.15f, 0), new Vector3(8.6f, .18f, 6.6f), RoofGrey, new Vector3(7f, 0, 0));
        P(h, PrimitiveType.Cube, hall + new Vector3(0, .5f, 0), new Vector3(5.4f, .8f, 1.3f), WoodDark);
        P(h, PrimitiveType.Cylinder, hall + new Vector3(-.6f, 1.25f, 0), new Vector3(1.5f, .03f, 1.5f), Steel, new Vector3(90, 0, 0));
        P(h, PrimitiveType.Cube, hall + new Vector3(-.6f, .95f, .75f), new Vector3(1.1f, .5f, .3f), Yellow);
        P(h, PrimitiveType.Cylinder, hall + new Vector3(1.4f, 1.25f, 0), new Vector3(.7f, 2f, .7f), Bark, new Vector3(0, 0, 90));
        P(h, PrimitiveType.Cylinder, hall + new Vector3(3.41f, 1.25f, 0), new Vector3(.66f, .02f, .66f), LogEnd, new Vector3(0, 0, 90));
        // Sawn planks
        for (int i = 0; i < 5; i++)
            P(h, PrimitiveType.Cube, new Vector3(5.6f, .2f + i * .14f, -2.9f), new Vector3(3.2f, .12f, .9f), i % 2 == 0 ? WoodLight : Wood);
        // Log pile (pyramid), logs along z
        for (int row = 0; row < 4; row++)
        {
            int count = 5 - row;
            for (int i = 0; i < count; i++)
            {
                float x = 8.6f + (i - (count - 1) * .5f) * .78f;
                float y = .5f + row * .66f;
                P(h, PrimitiveType.Cylinder, new Vector3(x, y, .4f), new Vector3(.76f, 2.4f, .76f), Bark, new Vector3(90, 0, 0));
                P(h, PrimitiveType.Cylinder, new Vector3(x, y, -2.02f), new Vector3(.7f, .02f, .7f), LogEnd, new Vector3(90, 0, 0));
            }
        }
        // Chopping block with an axe
        P(h, PrimitiveType.Cylinder, new Vector3(11f, .45f, -2.9f), new Vector3(.8f, .35f, .8f), LogEnd);
        P(h, PrimitiveType.Cube, new Vector3(11f, 1.1f, -2.9f), new Vector3(.08f, 1f, .08f), WoodLight, new Vector3(0, 0, 25));
        P(h, PrimitiveType.Cube, new Vector3(11.18f, .86f, -2.9f), new Vector3(.32f, .2f, .05f), Steel, new Vector3(0, 0, 25));
        Fence(h, new Vector3(-12f, 0, 3.85f), new Vector3(12f, 0, 3.85f), WoodDark);
        Sign(h, new Vector3(-2.6f, 0f, -3.6f), "SCIERIE", WoodDark, Color.white, preview);
    }

    // ------------------------------------------------------------------ stone station (quarry)
    private static void StoneStation(Transform h, bool preview)
    {
        P(h, PrimitiveType.Cube, new Vector3(0, .06f, 0), new Vector3(24f, .12f, 8f), Gravel);
        // Rock face
        P(h, PrimitiveType.Sphere, new Vector3(9.4f, .6f, 1.2f), new Vector3(6.2f, 5f, 5.4f), Stone);
        P(h, PrimitiveType.Sphere, new Vector3(11f, .3f, -1.8f), new Vector3(3.6f, 3f, 3.6f), StoneDark);
        P(h, PrimitiveType.Sphere, new Vector3(6.6f, .2f, 2.6f), new Vector3(3.4f, 2.6f, 2.6f), StoneLight);
        P(h, PrimitiveType.Cube, new Vector3(8.2f, 1.3f, -.9f), new Vector3(2.4f, 2.6f, .3f), StoneDark, new Vector3(0, 20, 0));
        // Rubble
        float[] rx = { 4.6f, 5.2f, 5.8f, 4.9f, 5.5f, 6.2f };
        float[] rz = { -2.6f, -2.1f, -2.8f, -3.2f, -3.3f, -2.3f };
        for (int i = 0; i < rx.Length; i++)
            P(h, PrimitiveType.Sphere, new Vector3(rx[i], .25f, rz[i]), new Vector3(.7f + i % 3 * .15f, .5f, .6f), i % 2 == 0 ? Stone : StoneLight);
        // Crusher hopper on legs + conveyor belt
        Vector3 crusher = new Vector3(1.4f, 0f, .6f);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                P(h, PrimitiveType.Cube, crusher + new Vector3(x * .95f, 1.5f, z * .95f), new Vector3(.18f, 3f, .18f), Steel);
        P(h, PrimitiveType.Cube, crusher + new Vector3(0, 3.6f, 0), new Vector3(2.4f, 1.3f, 2.4f), Yellow);
        P(h, PrimitiveType.Cube, crusher + new Vector3(0, 2.75f, 0), new Vector3(1.5f, .5f, 1.5f), Yellow, new Vector3(0, 45, 0));
        P(h, PrimitiveType.Cube, crusher + new Vector3(0, 4.3f, 0), new Vector3(2.5f, .12f, 2.5f), Dark);
        Vector3 from = new Vector3(-3.6f, .5f, .6f), to = crusher + new Vector3(-1.1f, 3.9f, 0f);
        Vector3 mid = (from + to) * .5f; float len = Vector3.Distance(from, to);
        float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
        P(h, PrimitiveType.Cube, mid, new Vector3(len, .14f, .9f), Dark, new Vector3(0, 0, angle));
        P(h, PrimitiveType.Cube, mid + new Vector3(0, .12f, .5f), new Vector3(len, .14f, .08f), Yellow, new Vector3(0, 0, angle));
        P(h, PrimitiveType.Cube, mid + new Vector3(0, .12f, -.5f), new Vector3(len, .14f, .08f), Yellow, new Vector3(0, 0, angle));
        for (int i = 1; i <= 2; i++)
        {
            Vector3 leg = Vector3.Lerp(from, to, i / 3f);
            P(h, PrimitiveType.Cube, new Vector3(leg.x, leg.y * .5f, leg.z), new Vector3(.14f, leg.y, .14f), Steel);
        }
        for (int i = 0; i < 4; i++)
            P(h, PrimitiveType.Sphere, Vector3.Lerp(from, to, .2f + i * .2f) + new Vector3(0, .2f, 0), new Vector3(.35f, .25f, .3f), StoneLight);
        // Cut stone blocks on pallets
        for (int p = 0; p < 2; p++)
        {
            Vector3 pallet = new Vector3(-2.2f + p * 2.4f, 0f, -2.7f);
            P(h, PrimitiveType.Cube, pallet + new Vector3(0, .2f, 0), new Vector3(2f, .16f, 1.6f), WoodLight);
            for (int x = 0; x < 2; x++) for (int z = 0; z < 2; z++) for (int y = 0; y < 2 - p; y++)
                P(h, PrimitiveType.Cube, pallet + new Vector3(-.45f + x * .9f, .7f + y * .84f, -.38f + z * .76f), new Vector3(.82f, .8f, .7f), y == 0 ? StoneLight : Stone);
        }
        // Masonry office
        Vector3 office = new Vector3(-8.6f, 0f, .4f);
        P(h, PrimitiveType.Cube, office + new Vector3(0, 1.6f, 0), new Vector3(6f, 3.2f, 5f), Masonry);
        P(h, PrimitiveType.Cube, office + new Vector3(0, 3.3f, 0), new Vector3(6.6f, .25f, 5.6f), StoneDark);
        P(h, PrimitiveType.Cube, office + new Vector3(0, .25f, 0), new Vector3(6.1f, .5f, 5.1f), StoneDark);
        Door(h, office + new Vector3(-1.6f, 0f, -2.52f), 1.1f, 2.2f, Steel);
        Window(h, office + new Vector3(.4f, 1.9f, -2.52f), 1.2f, 1f);
        Window(h, office + new Vector3(2.1f, 1.9f, -2.52f), 1.2f, 1f);
        // Small excavator
        Vector3 ex = new Vector3(4.6f, 0f, .2f);
        for (int z = -1; z <= 1; z += 2) P(h, PrimitiveType.Cube, ex + new Vector3(0, .3f, z * .6f), new Vector3(2.2f, .5f, .4f), Dark);
        P(h, PrimitiveType.Cube, ex + new Vector3(0, .95f, 0), new Vector3(1.7f, .8f, 1.4f), Yellow);
        P(h, PrimitiveType.Cube, ex + new Vector3(-.4f, 1.65f, .3f), new Vector3(.7f, .7f, .7f), Glass);
        P(h, PrimitiveType.Cube, ex + new Vector3(1.2f, 1.8f, -.2f), new Vector3(1.8f, .22f, .22f), Yellow, new Vector3(0, 0, 35));
        P(h, PrimitiveType.Cube, ex + new Vector3(2.2f, 1.6f, -.2f), new Vector3(.22f, 1.3f, .22f), Yellow, new Vector3(0, 0, -20));
        P(h, PrimitiveType.Cube, ex + new Vector3(2.4f, .9f, -.2f), new Vector3(.6f, .4f, .6f), Dark);
        Sign(h, new Vector3(-3.4f, 0f, -3.6f), "CARRIÈRE", StoneDark, Color.white, preview);
    }

    // ------------------------------------------------------------------ military base
    private static void MilitaryBase(Transform h, bool preview)
    {
        P(h, PrimitiveType.Cube, new Vector3(0, .07f, 0), new Vector3(8f, .14f, 6.1f), Concrete);
        // Quonset barracks (half cylinder) with end walls
        Vector3 barracks = new Vector3(-1.4f, .14f, 1.3f);
        P(h, PrimitiveType.Cylinder, barracks, new Vector3(3.2f, 2.4f, 3.2f), Olive, new Vector3(0, 0, 90));
        P(h, PrimitiveType.Cube, barracks + new Vector3(2.42f, .55f, 0), new Vector3(.06f, 1.1f, .9f), Dark);
        P(h, PrimitiveType.Cube, barracks + new Vector3(2.43f, 1.2f, 0), new Vector3(.06f, .12f, 1.2f), Frame);
        for (int i = -1; i <= 1; i++)
            P(h, PrimitiveType.Cube, barracks + new Vector3(i * 1.4f, 1.0f, -1.42f), new Vector3(.5f, .35f, .3f), Glass, new Vector3(-30, 0, 0));
        // Watchtower
        Vector3 tower = new Vector3(3.1f, .14f, 2.2f);
        for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2)
        {
            P(h, PrimitiveType.Cube, tower + new Vector3(x * .5f, 1.5f, z * .5f), new Vector3(.12f, 3f, .12f), WoodDark);
            P(h, PrimitiveType.Cube, tower + new Vector3(x * .62f, 3.55f, z * .62f), new Vector3(.08f, 1f, .08f), WoodDark);
        }
        P(h, PrimitiveType.Cube, tower + new Vector3(0, 3.05f, 0), new Vector3(1.5f, .12f, 1.5f), Wood);
        P(h, PrimitiveType.Cube, tower + new Vector3(0, 3.35f, -.72f), new Vector3(1.5f, .5f, .06f), Camo);
        P(h, PrimitiveType.Cube, tower + new Vector3(.72f, 3.35f, 0), new Vector3(.06f, .5f, 1.5f), Camo);
        P(h, PrimitiveType.Cube, tower + new Vector3(0, 4.1f, 0), new Vector3(1.7f, .1f, 1.7f), Olive);
        P(h, PrimitiveType.Sphere, tower + new Vector3(.3f, 4.25f, -.3f), new Vector3(.25f, .2f, .25f), Yellow);
        // Tank
        Vector3 tank = new Vector3(1.6f, .14f, -1.5f);
        for (int z = -1; z <= 1; z += 2) P(h, PrimitiveType.Cube, tank + new Vector3(0, .25f, z * .48f), new Vector3(2.4f, .5f, .36f), Dark);
        P(h, PrimitiveType.Cube, tank + new Vector3(0, .72f, 0), new Vector3(2.2f, .5f, 1.25f), Camo);
        P(h, PrimitiveType.Cube, tank + new Vector3(-.2f, 1.18f, 0), new Vector3(1f, .42f, .85f), Olive);
        P(h, PrimitiveType.Cylinder, tank + new Vector3(.95f, 1.2f, 0), new Vector3(.12f, .75f, .12f), Camo, new Vector3(0, 0, 90));
        // Sandbag wall and crates
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < 7; i++)
                P(h, PrimitiveType.Sphere, new Vector3(-3.4f + i * .5f + layer * .25f, .28f + layer * .24f, -2.6f), new Vector3(.55f, .28f, .34f), layer % 2 == 0 ? Sand : new Color(.68f, .6f, .42f));
        for (int i = 0; i < 3; i++)
            P(h, PrimitiveType.Cube, new Vector3(-3.4f + i * .6f, .36f + (i == 1 ? .44f : 0f), -1.4f + (i == 1 ? .0f : .1f)), new Vector3(.55f, .44f, .42f), Olive);
        // Flagpole
        P(h, PrimitiveType.Cylinder, new Vector3(-3.6f, 2.14f, 2.6f), new Vector3(.08f, 2f, .08f), Frame);
        P(h, PrimitiveType.Cube, new Vector3(-3.1f, 3.8f, 2.6f), new Vector3(1f, .6f, .03f), Camo);
        P(h, PrimitiveType.Cube, new Vector3(-3.1f, 3.8f, 2.58f), new Vector3(.3f, .3f, .03f), Yellow, new Vector3(0, 0, 45));
        // Fence on three sides
        Fence(h, new Vector3(-4f, .14f, 3f), new Vector3(4f, .14f, 3f), Steel, 1.1f);
        Fence(h, new Vector3(-4f, .14f, -3f), new Vector3(-4f, .14f, 3f), Steel, 1.1f);
        Fence(h, new Vector3(4f, .14f, -3f), new Vector3(4f, .14f, 3f), Steel, 1.1f);
    }

    // ------------------------------------------------------------------ fire station
    private static void FireStation(Transform h, bool preview)
    {
        P(h, PrimitiveType.Cube, new Vector3(0, .04f, -.4f), new Vector3(4.8f, .08f, 4.6f), Concrete);
        P(h, PrimitiveType.Cube, new Vector3(0, 1.65f, .4f), new Vector3(4.4f, 3.3f, 3.4f), Brick);
        P(h, PrimitiveType.Cube, new Vector3(0, 3.38f, .4f), new Vector3(4.6f, .2f, 3.6f), Frame);
        for (int x = -1; x <= 1; x += 2)
        {
            P(h, PrimitiveType.Cube, new Vector3(x * 1.05f, 1.15f, -1.33f), new Vector3(1.7f, 2.3f, .06f), Frame);
            P(h, PrimitiveType.Cube, new Vector3(x * 1.05f, 1.08f, -1.37f), new Vector3(1.45f, 2.1f, .06f), new Color(.82f, .84f, .86f));
            for (int i = 1; i <= 4; i++)
                P(h, PrimitiveType.Cube, new Vector3(x * 1.05f, i * .42f, -1.41f), new Vector3(1.45f, .04f, .03f), StoneDark);
        }
        // Hose drying tower
        P(h, PrimitiveType.Cube, new Vector3(1.65f, 2.6f, 1.55f), new Vector3(1.1f, 5.2f, 1.1f), Brick);
        P(h, PrimitiveType.Cube, new Vector3(1.65f, 5.25f, 1.55f), new Vector3(1.3f, .15f, 1.3f), Frame);
        P(h, PrimitiveType.Cube, new Vector3(1.65f, 4.4f, .98f), new Vector3(.5f, .6f, .05f), Glass);
        // Sign band and beacon
        P(h, PrimitiveType.Cube, new Vector3(-.5f, 2.75f, -1.34f), new Vector3(3.2f, .55f, .08f), Frame);
        if (!preview) Text(h, new Vector3(-.5f, 2.75f, -1.4f), "POMPIERS", FireRed, .055f);
        P(h, PrimitiveType.Sphere, new Vector3(-1.6f, 3.62f, -.6f), new Vector3(.3f, .25f, .3f), FireRed);
        P(h, PrimitiveType.Cube, new Vector3(-1.75f, 1.0f, 2.13f), new Vector3(.9f, 2f, .06f), WoodDark);
    }

    // ------------------------------------------------------------------ helpers
    private static void GableRoof(Transform h, Vector3 baseCenter, float length, float width, float rise, Color gableColor, Color roofColor)
    {
        // Solid gable volume: a 45° cube under a non-uniformly scaled parent gives a triangular prism.
        var gable = new GameObject("Pignon").transform;
        gable.SetParent(h, false);
        gable.localPosition = baseCenter;
        gable.localScale = new Vector3(length, rise, width * .5f);
        var prism = P(gable, PrimitiveType.Cube, Vector3.zero, new Vector3(1f, 1.4142f, 1.4142f), gableColor, new Vector3(45, 0, 0));
        prism.name = "Volume du toit";
        float half = width * .5f + .35f;
        float slope = Mathf.Sqrt(half * half + rise * rise);
        float angle = Mathf.Atan2(rise, width * .5f) * Mathf.Rad2Deg;
        for (int side = -1; side <= 1; side += 2)
            P(h, PrimitiveType.Cube, baseCenter + new Vector3(0, rise * .5f + .06f, side * width * .25f), new Vector3(length + .6f, .14f, slope), roofColor, new Vector3(side * angle, 0, 0));
        P(h, PrimitiveType.Cube, baseCenter + new Vector3(0, rise + .1f, 0), new Vector3(length + .7f, .16f, .3f), Dark);
    }

    private static void Door(Transform h, Vector3 bottomCenter, float w, float height, Color color)
    {
        P(h, PrimitiveType.Cube, bottomCenter + new Vector3(0, height * .5f + .05f, 0), new Vector3(w + .2f, height + .1f, .06f), Frame);
        P(h, PrimitiveType.Cube, bottomCenter + new Vector3(0, height * .5f, -.03f), new Vector3(w, height, .06f), color);
        P(h, PrimitiveType.Sphere, bottomCenter + new Vector3(w * .35f, height * .5f, -.08f), new Vector3(.1f, .1f, .08f), Yellow);
    }

    private static void Window(Transform h, Vector3 center, float w, float height)
    {
        P(h, PrimitiveType.Cube, center, new Vector3(w + .2f, height + .2f, .06f), Frame);
        P(h, PrimitiveType.Cube, center + new Vector3(0, 0, -.03f), new Vector3(w, height, .06f), Glass, default, .85f);
        P(h, PrimitiveType.Cube, center + new Vector3(0, 0, -.07f), new Vector3(.06f, height, .03f), Frame);
        P(h, PrimitiveType.Cube, center + new Vector3(0, 0, -.07f), new Vector3(w, .06f, .03f), Frame);
    }

    private static void Fence(Transform h, Vector3 from, Vector3 to, Color color, float height = .9f)
    {
        float len = Vector3.Distance(from, to);
        int posts = Mathf.Max(2, Mathf.CeilToInt(len / 2f) + 1);
        for (int i = 0; i < posts; i++)
            P(h, PrimitiveType.Cube, Vector3.Lerp(from, to, i / (posts - 1f)) + new Vector3(0, height * .5f, 0), new Vector3(.12f, height, .12f), color);
        Vector3 dir = to - from;
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        for (int r = 1; r <= 2; r++)
            P(h, PrimitiveType.Cube, (from + to) * .5f + new Vector3(0, height * r / 2.6f, 0), new Vector3(.05f, .07f, len), color, new Vector3(0, yaw, 0));
    }

    private static void Sign(Transform h, Vector3 groundPos, string text, Color board, Color textColor, bool preview)
    {
        for (int x = -1; x <= 1; x += 2)
            P(h, PrimitiveType.Cube, groundPos + new Vector3(x * 1.1f, .9f, 0), new Vector3(.12f, 1.8f, .12f), WoodDark);
        P(h, PrimitiveType.Cube, groundPos + new Vector3(0, 1.65f, 0), new Vector3(2.8f, .8f, .1f), board);
        if (!preview) Text(h, groundPos + new Vector3(0, 1.65f, -.07f), text, textColor, .07f);
    }

    private static void Text(Transform h, Vector3 pos, string text, Color color, float size)
    {
        var go = new GameObject("Enseigne " + text);
        go.transform.SetParent(h, false);
        go.transform.localPosition = pos;
        var mesh = go.AddComponent<TextMesh>();
        Configure(mesh);
        mesh.text = text; mesh.color = color; mesh.characterSize = size; mesh.fontSize = 60;
        mesh.anchor = TextAnchor.MiddleCenter; mesh.alignment = TextAlignment.Center; mesh.fontStyle = FontStyle.Bold;
    }

    // TextMesh needs a font and its material to render when created from code.
    public static void Configure(TextMesh mesh)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) return;
        mesh.font = font;
        var renderer = mesh.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.sharedMaterial = font.material;
    }

    private static GameObject P(Transform parent, PrimitiveType shape, Vector3 pos, Vector3 scale, Color color, Vector3 euler = default, float smoothness = .15f)
    {
        var go = GameObject.CreatePrimitive(shape);
        go.name = shape.ToString();
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = MaterialFor(go.GetComponent<Renderer>().sharedMaterial, color, smoothness);
        return go;
    }

    private static Material MaterialFor(Material primitiveDefault, Color color, float smoothness)
    {
        color.a = smoothness; // key includes smoothness
        if (materials.TryGetValue(color, out var cached) && cached != null) return cached;
        if (template == null) template = primitiveDefault;
        var material = new Material(template) { name = "Bâtiment " + ColorUtility.ToHtmlStringRGB(color) };
        var opaque = new Color(color.r, color.g, color.b, 1f);
        material.SetColor("_BaseColor", opaque);
        material.SetColor("_Color", opaque);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        materials[color] = material;
        return material;
    }
}
