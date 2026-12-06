using UnityEngine;

namespace AdvancedFollowers.Reliquary;

public static partial class Artistry
{
    // PROCEDURAL_OBSIDIAN_VECTOR_ATLAS
    private static Sprite EnsureSolidSprite(ref Sprite? slot)
    {
        if (IsUnityAlive(slot)) return slot!;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, Color.white);
        tex.Apply(false, false);
        ProceduralTextures.Add(tex);
        slot = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        slot.hideFlags = HideFlags.HideAndDontSave;
        return slot;
    }

    private static Sprite EnsureRoundedGlassSprite(ref Sprite? slot, int size, float radius, float rimThickness, bool topSheen)
    {
        if (IsUnityAlive(slot)) return slot!;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float half = size * 0.5f;
        float innerHalf = half - radius - 1.0f;
        for (int y = 0; y < size; y++)
        {
            float v = (float)y / Mathf.Max(1, size - 1);
            for (int x = 0; x < size; x++)
            {
                float qx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - innerHalf, 0f);
                float qy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - innerHalf, 0f);
                float dist = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                float alpha = Mathf.Clamp01(0.80f - dist);
                float rim = dist > -rimThickness && dist <= 0.6f ? 1f : 0f;
                float baseLum = topSheen ? Mathf.Lerp(0.86f, 1.04f, v) : Mathf.Lerp(0.92f, 1.02f, v);
                float lum = Mathf.Clamp01(baseLum + rim * (topSheen && v > 0.7f ? 0.18f : 0.08f));
                tex.SetPixel(x, y, new Color(lum, lum, lum, alpha));
            }
        }

        tex.Apply(false, false);
        ProceduralTextures.Add(tex);
        float b = Mathf.Ceil(radius + 3f);
        slot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        slot.hideFlags = HideFlags.HideAndDontSave;
        return slot;
    }

    private static Sprite EnsureCircleSprite(ref Sprite? slot, int size)
    {
        if (IsUnityAlive(slot)) return slot!;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float c = size * 0.5f, rad = c - 1.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) - rad;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.85f - d)));
            }
        }

        tex.Apply(false, false);
        ProceduralTextures.Add(tex);
        slot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        slot.hideFlags = HideFlags.HideAndDontSave;
        return slot;
    }

    private static Sprite EnsureRadialRingSprite(ref Sprite? slot, int size, float thickness)
    {
        if (IsUnityAlive(slot)) return slot!;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float c = size * 0.5f;
        float outerR = c - 1.5f;
        float innerR = outerR - thickness;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                float aOuter = Mathf.Clamp01(outerR + 0.65f - d);
                float aInner = Mathf.Clamp01(d - (innerR - 0.65f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, aOuter * aInner));
            }
        }

        tex.Apply(false, false);
        ProceduralTextures.Add(tex);
        slot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        slot.hideFlags = HideFlags.HideAndDontSave;
        return slot;
    }

    private static Sprite EnsureSoftGlowSprite(ref Sprite? slot, int size)
    {
        if (IsUnityAlive(slot)) return slot!;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float c = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float norm = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c;
                float a = Mathf.Pow(Mathf.Clamp01(1f - norm), 2.4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        tex.Apply(false, false);
        ProceduralTextures.Add(tex);
        slot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        slot.hideFlags = HideFlags.HideAndDontSave;
        return slot;
    }
}
