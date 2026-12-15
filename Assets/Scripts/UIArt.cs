using UnityEngine;

// Tự vẽ sprite bo góc, hình tròn, dải màu (không cần file ảnh)
public static class UIArt
{
    static Sprite rounded, circle, gradient;
    public static Sprite Rounded => rounded != null ? rounded : rounded = Shape(64, 18);
    public static Sprite Circle => circle != null ? circle : circle = Shape(64, 32);

    static Sprite Shape(int size, int r)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(r - x - 0.5f, x + 0.5f - (size - r), 0);
                float dy = Mathf.Max(r - y - 0.5f, y + 0.5f - (size - r), 0);
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f)));
            }
        t.Apply();
        float b = r < size / 2 ? r : 0;
        return Sprite.Create(t, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * b);
    }

    // Trắng ở trên, tối dần xuống dưới; nhân với màu của Image
    public static Sprite Gradient
    {
        get
        {
            if (gradient != null) return gradient;
            var t = new Texture2D(1, 64);
            t.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 64; y++) { float v = 0.35f + 0.65f * y / 63f; t.SetPixel(0, y, new Color(v, v, v)); }
            t.Apply();
            return gradient = Sprite.Create(t, new Rect(0, 0, 1, 64), Vector2.one * 0.5f);
        }
    }
}
