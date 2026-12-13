using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates procedural sprites (jagged asteroids, ship triangle, thruster flame)
/// as runtime textures, so the game needs no imported art assets.
/// </summary>
public static class AsteroidShape
{
    static Texture2D NewTransparentTexture(int res)
    {
        var t = new Texture2D(res, res, TextureFormat.RGBA32, false);
        Color[] blank = new Color[res * res];
        t.SetPixels(blank);
        t.Apply();
        t.filterMode = FilterMode.Bilinear;
        return t;
    }

    /// <summary>
    /// Creates a custom sprite of an irregular polygon (unit circle jittered by
    /// random radii) drawn as a thick outline, for a unique asteroid per instance.
    /// </summary>
    public static Sprite CreateIrregularCircleSprite(int vertices, float jitter, float radius, float strokeWidth, Color color)
    {
        var points = new List<Vector2>();
        float angleStep = 360f / vertices;

        for (int i = 0; i < vertices; i++)
        {
            float angle = i * angleStep * Mathf.Deg2Rad;
            float r = radius + Random.Range(-jitter, jitter);
            points.Add(new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r));
        }
        points.Add(points[0]); // close the loop

        int res = Mathf.CeilToInt(radius * 2f + 4f);
        var t = NewTransparentTexture(res);

        Color[] pixels = t.GetPixels();
        float half = res / 2f;
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector2 a = ToPixel(points[i], half);
            Vector2 b = ToPixel(points[i + 1], half);
            DrawSegment(pixels, res, a, b, strokeWidth, color);
        }
        t.SetPixels(pixels);
        t.Apply();

        return Sprite.Create(t, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
    }

    /// <summary>
    /// Creates a triangular ship sprite pointing along +X (nose right), drawn
    /// as an outline. Match the ship's forward direction with transform.rotation.
    /// </summary>
    public static Sprite CreateTriangleShipSprite(int res, float strokeWidth, Color color)
    {
        var t = NewTransparentTexture(res);

        float half = res / 2f;
        Vector2 nose = new Vector2(res - 2, half);
        Vector2 rearA = new Vector2(2, res - 2);
        Vector2 rearB = new Vector2(2, 2);

        var points = new List<Vector2> { nose, rearA, rearB, nose };
        Color[] pixels = t.GetPixels();
        for (int i = 0; i < points.Count - 1; i++)
        {
            DrawSegment(pixels, res, points[i], points[i + 1], strokeWidth, color);
        }
        t.SetPixels(pixels);
        t.Apply();

        return Sprite.Create(t, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
    }

    /// <summary>
    /// Creates a thruster flame sprite: an outline triangle pointing along -X
    /// (backward), shown as a child of the ship when thrusting.
    /// </summary>
    public static Sprite CreateThrustFlameSprite(int res, float strokeWidth, Color color)
    {
        var t = NewTransparentTexture(res);

        float half = res / 2f;
        Vector2 tip = new Vector2(2, half);
        Vector2 top = new Vector2(res - 2, res - 3);
        Vector2 bot = new Vector2(res - 2, 3);

        var points = new List<Vector2> { tip, top, bot, tip };
        Color[] pixels = t.GetPixels();
        for (int i = 0; i < points.Count - 1; i++)
        {
            DrawSegment(pixels, res, points[i], points[i + 1], strokeWidth, color);
        }
        t.SetPixels(pixels);
        t.Apply();

        return Sprite.Create(t, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
    }

    static Vector2 ToPixel(Vector2 p, float half)
    {
        return new Vector2(p.x + half, p.y + half);
    }

    static void DrawSegment(Color[] pixels, int res, Vector2 a, Vector2 b, float width, Color color)
    {
        float dist = Vector2.Distance(a, b);
        if (dist < 0.0001f) dist = 0.0001f;
        int steps = Mathf.Max(2, Mathf.CeilToInt(dist * 2f));
        float halfW = width * 0.5f;
        Vector2 dir = (b - a) / dist;
        Vector2 normal = new Vector2(-dir.y, dir.x);

        for (int s = 0; s <= steps; s++)
        {
            Vector2 center = Vector2.Lerp(a, b, s / (float)steps);
            for (float w = -halfW; w <= halfW; w += 0.5f)
            {
                Vector2 p = center + normal * w;
                int px = Mathf.RoundToInt(p.x);
                int py = Mathf.RoundToInt(p.y);
                if (px < 0 || px >= res || py < 0 || py >= res) continue;
                pixels[py * res + px] = color;
            }
        }
    }
}
