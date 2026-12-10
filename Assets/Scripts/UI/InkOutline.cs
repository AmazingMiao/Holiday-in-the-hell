using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("UI/Effects/Ink Outline")]
public class InkOutline : BaseMeshEffect
{
    [SerializeField] private Color color = new Color(0.08f, 0.012f, 0.016f, 1f);
    [SerializeField] private float distance = 3f;
    [SerializeField] private bool diagonals = true;
    [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0f);
    [SerializeField] private float shadowDrop = 0f;

    private static readonly List<UIVertex> source = new List<UIVertex>();
    private static readonly List<UIVertex> result = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive()) return;
        source.Clear();
        result.Clear();
        vh.GetUIVertexStream(source);
        float d = Mathf.Max(0.5f, distance);
        if (shadowDrop > 0f && shadowColor.a > 0f)
            for (int x = -1; x <= 1; x++)
                Append(new Vector2(x * d, -d - shadowDrop), shadowColor);
        for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0) continue;
                bool diagonal = x != 0 && y != 0;
                if (diagonal && !diagonals) continue;
                float k = diagonal ? 0.7071f : 1f;
                Append(new Vector2(x * d * k, y * d * k), color);
            }
        result.AddRange(source);
        vh.Clear();
        vh.AddUIVertexTriangleStream(result);
    }

    private static void Append(Vector2 offset, Color tint)
    {
        Color32 c = tint;
        for (int i = 0; i < source.Count; i++)
        {
            UIVertex v = source[i];
            v.position += (Vector3)offset;
            Color32 a = c;
            a.a = (byte)(c.a * v.color.a / 255);
            v.color = a;
            result.Add(v);
        }
    }
}
