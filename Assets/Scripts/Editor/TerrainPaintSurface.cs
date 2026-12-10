using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class TerrainPaintSurface
{
    private const string Suffix = "_PaintSurface";
    private const string ScatterSuffix = "_Scatter";
    private const int SampleStep = 2;

    [MenuItem("Tools/Terrain/Create Paint Surface")]
    private static void Create()
    {
        foreach (Terrain terrain in Selection.GetFiltered<Terrain>(SelectionMode.Editable))
        {
            GameObject surface = new GameObject(terrain.name + Suffix);
            surface.transform.SetParent(terrain.transform.parent, false);
            surface.transform.SetPositionAndRotation(terrain.transform.position, terrain.transform.rotation);
            surface.AddComponent<MeshFilter>().sharedMesh = BuildMesh(terrain.terrainData, terrain.name + Suffix);

            MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline.defaultMaterial
                : AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            Undo.RegisterCreatedObjectUndo(surface, "Create Paint Surface");
            Selection.activeGameObject = surface;
        }
    }

    [MenuItem("Tools/Terrain/Create Paint Surface", true)]
    private static bool CanCreate() => Selection.GetFiltered<Terrain>(SelectionMode.Editable).Length > 0;

    [MenuItem("Tools/Terrain/Remove Paint Surface")]
    private static void Remove()
    {
        foreach (GameObject surface in Selection.gameObjects)
        {
            if (!surface.name.EndsWith(Suffix)) continue;

            if (surface.transform.childCount > 0)
            {
                string groupName = surface.name.Substring(0, surface.name.Length - Suffix.Length) + ScatterSuffix;
                GameObject group = new GameObject(groupName);
                group.transform.SetParent(surface.transform.parent, false);
                group.transform.SetPositionAndRotation(surface.transform.position, surface.transform.rotation);
                Undo.RegisterCreatedObjectUndo(group, "Remove Paint Surface");

                while (surface.transform.childCount > 0)
                    Undo.SetTransformParent(surface.transform.GetChild(0), group.transform, "Remove Paint Surface");
            }

            Undo.DestroyObjectImmediate(surface);
        }
    }

    [MenuItem("Tools/Terrain/Remove Paint Surface", true)]
    private static bool CanRemove()
    {
        foreach (GameObject go in Selection.gameObjects)
            if (go.name.EndsWith(Suffix)) return true;
        return false;
    }

    private static Mesh BuildMesh(TerrainData data, string name)
    {
        int resolution = data.heightmapResolution;
        int count = (resolution - 1) / SampleStep + 1;
        int last = (count - 1) * SampleStep;
        Vector3 size = data.size;

        float[,] heights = data.GetHeights(0, 0, resolution, resolution);
        int holesResolution = data.holesResolution;
        bool[,] solid = data.GetHoles(0, 0, holesResolution, holesResolution);

        var vertices = new Vector3[count * count];
        var uvs = new Vector2[vertices.Length];
        for (int z = 0; z < count; z++)
        for (int x = 0; x < count; x++)
        {
            int hx = x * SampleStep, hz = z * SampleStep;
            float u = hx / (float)(resolution - 1), v = hz / (float)(resolution - 1);
            vertices[z * count + x] = new Vector3(u * size.x, heights[hz, hx] * size.y, v * size.z);
            uvs[z * count + x] = new Vector2(u, v);
        }

        var triangles = new System.Collections.Generic.List<int>((count - 1) * (count - 1) * 6);
        for (int z = 0; z < count - 1; z++)
        for (int x = 0; x < count - 1; x++)
        {
            int holeX = Mathf.Min(x * SampleStep, holesResolution - 1);
            int holeZ = Mathf.Min(z * SampleStep, holesResolution - 1);
            if (!solid[holeZ, holeX]) continue;

            int i = z * count + x;
            triangles.Add(i); triangles.Add(i + count); triangles.Add(i + 1);
            triangles.Add(i + 1); triangles.Add(i + count); triangles.Add(i + count + 1);
        }

        var mesh = new Mesh { name = name };
        if (vertices.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (last != resolution - 1)
            Debug.LogWarning($"{name}: heightmap size {resolution} is not a multiple of {SampleStep} + 1; the far edge is trimmed.");
        return mesh;
    }
}
