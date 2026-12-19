using UnityEngine;

/// <summary>Simple UI and particle textures drawn in code, so the prototype needs no art files.</summary>
public static class ProceduralSprites
{
    private static Sprite star;
    private static Sprite roundedRect;
    private static Texture2D softCircle;

    /// <summary>Five-pointed star with anti-aliased edges, white so it can be tinted.</summary>
    public static Sprite Star
    {
        get
        {
            if (star != null) return star;
            const int size = 128;
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            var points = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float radius = i % 2 == 0 ? 0.48f : 0.2f;
                float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
                points[i] = new Vector2(0.5f + radius * Mathf.Cos(angle), 0.5f + radius * Mathf.Sin(angle));
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 4x supersampling for smooth edges.
                    int hits = 0;
                    for (int s = 0; s < 4; s++)
                    {
                        var p = new Vector2((x + 0.25f + 0.5f * (s % 2)) / size, (y + 0.25f + 0.5f * (s / 2)) / size);
                        if (InsidePolygon(p, points)) hits++;
                    }
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 4));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            star = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return star;
        }
    }

    /// <summary>White rounded rectangle with 9-slice borders, for panels.</summary>
    public static Sprite RoundedRect
    {
        get
        {
            if (roundedRect != null) return roundedRect;
            const int size = 64;
            const float radius = 20f;
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            roundedRect = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return roundedRect;
        }
    }

    private static Sprite circle;

    /// <summary>White solid circle with a smooth edge, for slider handles.</summary>
    public static Sprite Circle
    {
        get
        {
            if (circle != null) return circle;
            const int size = 64;
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f;
                    float dy = y + 0.5f - size * 0.5f;
                    float alpha = Mathf.Clamp01(size * 0.5f - 1f - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            circle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return circle;
        }
    }

    /// <summary>Soft round puff for dust particles.</summary>
    public static Texture2D SoftCircle
    {
        get
        {
            if (softCircle != null) return softCircle;
            const int size = 64;
            softCircle = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dy = (y + 0.5f) / size - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float alpha = Mathf.Clamp01(1f - d);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * alpha * 255));
                }
            }
            softCircle.SetPixels32(pixels);
            softCircle.Apply(false, true);
            return softCircle;
        }
    }

    private static Texture2D skyGradient, sunburst, confettiPiece;

    /// <summary>The title's sky: deep blue at the top to pale at the bottom (stretch it over the screen).</summary>
    public static Texture2D SkyGradient
    {
        get
        {
            if (skyGradient != null) return skyGradient;
            const int height = 256;
            skyGradient = new Texture2D(2, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var top = new Color(0.2f, 0.58f, 0.93f);
            var bottom = new Color(0.78f, 0.92f, 1f);
            var pixels = new Color32[2 * height];
            for (int y = 0; y < height; y++)
            {
                Color32 c = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, y / (height - 1f)));
                pixels[y * 2] = pixels[y * 2 + 1] = c;
            }
            skyGradient.SetPixels32(pixels);
            skyGradient.Apply(false, true);
            return skyGradient;
        }
    }

    /// <summary>Soft white rays from the middle, fading out toward the edge, to turn slowly behind a logo.</summary>
    public static Texture2D Sunburst
    {
        get
        {
            if (sunburst != null) return sunburst;
            const int size = 512;
            const int rays = 14;
            sunburst = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dy = (y + 0.5f) / size - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float a = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) * rays;
                    float stripe = Mathf.Clamp01((Mathf.Abs(a - Mathf.Floor(a) - 0.5f) - 0.22f) * 12f); // soft-edged rays
                    float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(stripe * fade * 255));
                }
            }
            sunburst.SetPixels32(pixels);
            sunburst.Apply(false, true);
            return sunburst;
        }
    }

    /// <summary>A small white rectangle with soft edges: one piece of confetti (tinted per particle).</summary>
    public static Texture2D ConfettiPiece
    {
        get
        {
            if (confettiPiece != null) return confettiPiece;
            const int size = 32;
            confettiPiece = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float ex = Mathf.Clamp01(14f - Mathf.Abs(x + 0.5f - size * 0.5f)); // 28 px wide
                    float ey = Mathf.Clamp01(8f - Mathf.Abs(y + 0.5f - size * 0.5f));  // 16 px tall
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(ex * ey * 255));
                }
            }
            confettiPiece.SetPixels32(pixels);
            confettiPiece.Apply(false, true);
            return confettiPiece;
        }
    }

    private static Texture2D NewTexture(int size)
    {
        return new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
        };
    }

    private static bool InsidePolygon(Vector2 p, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            if ((polygon[i].y > p.y) != (polygon[j].y > p.y) &&
                p.x < (polygon[j].x - polygon[i].x) * (p.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
            {
                inside = !inside;
            }
        }
        return inside;
    }
}
