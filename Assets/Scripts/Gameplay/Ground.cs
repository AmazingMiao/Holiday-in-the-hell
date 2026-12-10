using UnityEngine;

public static class Ground
{
    private static Terrain terrain;

    public static float Height(Vector3 position)
    {
        if (terrain == null) terrain = Terrain.activeTerrain;
        if (terrain == null) return 0f;
        return terrain.SampleHeight(position) + terrain.transform.position.y;
    }

    public static Vector3 Snap(Vector3 position, float offset = 0f)
    {
        position.y = Height(position) + offset;
        return position;
    }
}
