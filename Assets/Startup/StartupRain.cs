using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class StartupRain : MaskableGraphic
{
    struct Drop
    {
        internal float X, Y, Speed, Size;
        internal byte Alpha;
        internal bool Near;
    }

    const int FarCount = 71;
    readonly Drop[] drops = new Drop[FarCount + 31];
    readonly System.Random random = new System.Random(2027);

    protected override void Awake()
    {
        base.Awake();
        for (int i = 0; i < drops.Length; i++) Respawn(i, true);
    }

    void Update() => Advance(Mathf.Min(.10f, Time.unscaledDeltaTime));

    internal void Advance(float seconds)
    {
        for (int i = 0; i < drops.Length; i++)
        {
            drops[i].Y -= drops[i].Speed * seconds;
            drops[i].X += drops[i].Speed * seconds * .037f;
            if (drops[i].Y < -.04f) Respawn(i, false);
        }
        SetVerticesDirty();
    }

    void Respawn(int i, bool initial)
    {
        bool near = i >= FarCount;
        drops[i] = new Drop
        {
            X = Range(-.025f, 1.016f),
            Y = initial ? Range(0f, 1.03f) : Range(1.01f, 1.15f),
            Speed = near ? Range(.44f, .69f) : Range(.21f, .42f),
            Size = near ? Range(15f, 30f) : Range(8f, 17f),
            Alpha = (byte)(near ? Range(57f, 102f) : Range(32f, 70f)),
            Near = near,
        };
    }

    float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect area = rectTransform.rect;
        foreach (var drop in drops)
        {
            float x = Mathf.Round(area.xMin + drop.X * area.width);
            float y = Mathf.Round(area.yMin + drop.Y * area.height);
            float width = drop.Near ? 2f : 1f;
            var tint = drop.X < .49f
                ? new Color32(216, 178, 147, drop.Alpha) : new Color32(150, 189, 215, drop.Alpha);
            float trail = Mathf.Round(drop.Size * .58f);
            Quad(mesh, new Vector2(x, y), new Vector2(x + width, y + trail), tint);
            tint.a = (byte)(tint.a / 2);
            Quad(mesh, new Vector2(x - (drop.Near ? 1 : 0), y + trail),
                new Vector2(x + width - (drop.Near ? 1 : 0), y + Mathf.Round(drop.Size)), tint);
        }
    }

    internal static void Quad(VertexHelper mesh, Vector2 min, Vector2 max, Color32 tint)
    {
        int first = mesh.currentVertCount;
        mesh.AddVert(min, tint, Vector2.zero);
        mesh.AddVert(new Vector2(min.x, max.y), tint, Vector2.zero);
        mesh.AddVert(max, tint, Vector2.zero);
        mesh.AddVert(new Vector2(max.x, min.y), tint, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}
