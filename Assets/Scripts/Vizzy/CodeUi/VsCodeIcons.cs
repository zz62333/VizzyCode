namespace Assets.Scripts.Vizzy.CodeUi
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    internal enum VsCodeIcon
    {
        Files,
        Search,
        SourceControl,
        Run,
        Extensions,
        Book,
        Keyboard,
        Gear,
        ChevronDown,
        ChevronRight,
        Close,
        Dots,
        Check,
        CSharp
    }

    /// <summary>
    /// Small procedural line icons in the spirit of VS Code's Codicons. They are drawn
    /// as white alpha sprites and tinted by the Image components that use them, so no
    /// game-specific icon assets are required.
    /// </summary>
    internal static class VsCodeIcons
    {
        private const int Size = 64;
        private static readonly Dictionary<VsCodeIcon, Sprite> Cache =
            new Dictionary<VsCodeIcon, Sprite>();

        public static Sprite Get(VsCodeIcon icon)
        {
            Sprite sprite;
            if (Cache.TryGetValue(icon, out sprite) && sprite != null)
            {
                return sprite;
            }

            sprite = Build(icon);
            Cache[icon] = sprite;
            return sprite;
        }

        private static Sprite Build(VsCodeIcon icon)
        {
            Painter painter = new Painter(Size);
            switch (icon)
            {
                case VsCodeIcon.Files:
                    DrawFile(painter);
                    break;
                case VsCodeIcon.Search:
                    DrawSearch(painter);
                    break;
                case VsCodeIcon.SourceControl:
                    DrawSourceControl(painter);
                    break;
                case VsCodeIcon.Run:
                    painter.Triangle(22, 12, 22, 52, 52, 32, 2.5f);
                    break;
                case VsCodeIcon.Extensions:
                    DrawExtensions(painter);
                    break;
                case VsCodeIcon.Book:
                    DrawBook(painter);
                    break;
                case VsCodeIcon.Keyboard:
                    painter.RectOutline(5, 14, 59, 50, 4f);
                    for (int x = 12; x <= 48; x += 9)
                    {
                        painter.FillRect(x, 21, x + 5, 26);
                        painter.FillRect(x, 30, x + 5, 35);
                    }
                    painter.Line(21, 41, 43, 41, 4f);
                    break;
                case VsCodeIcon.Gear:
                    DrawGear(painter);
                    break;
                case VsCodeIcon.ChevronDown:
                    painter.Line(12, 22, 32, 42, 6f);
                    painter.Line(32, 42, 52, 22, 6f);
                    break;
                case VsCodeIcon.ChevronRight:
                    painter.Line(22, 12, 42, 32, 6f);
                    painter.Line(42, 32, 22, 52, 6f);
                    break;
                case VsCodeIcon.Close:
                    painter.Line(20, 20, 44, 44, 5f);
                    painter.Line(44, 20, 20, 44, 5f);
                    break;
                case VsCodeIcon.Dots:
                    painter.FillCircle(16, 32, 3.5f);
                    painter.FillCircle(32, 32, 3.5f);
                    painter.FillCircle(48, 32, 3.5f);
                    break;
                case VsCodeIcon.Check:
                    painter.Line(14, 34, 27, 47, 7f);
                    painter.Line(27, 47, 51, 18, 7f);
                    break;
                case VsCodeIcon.CSharp:
                    DrawCSharp(painter);
                    break;
            }

            return painter.ToSprite();
        }

        private static void DrawCSharp(Painter painter)
        {
            // Leave a wide opening in the C so the hash stays distinct at 32 px.
            const int segments = 32;
            Vector2 previous = default;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (56f + 248f * i / segments) * Mathf.Deg2Rad;
                var point = new Vector2(22f + 15f * Mathf.Cos(angle), 32f + 18f * Mathf.Sin(angle));
                if (i > 0) painter.Line(previous.x, previous.y, point.x, point.y, 8.5f);
                previous = point;
            }

            painter.Line(44.5f, 20, 40, 44, 5f);
            painter.Line(55.5f, 20, 51, 44, 5f);
            painter.Line(37, 27, 59, 27, 5f);
            painter.Line(35, 37, 57, 37, 5f);
        }

        private static void DrawFile(Painter painter)
        {
            painter.Line(18, 8, 38, 8, 4f);
            painter.Line(38, 8, 48, 18, 4f);
            painter.Line(48, 18, 48, 56, 4f);
            painter.Line(48, 56, 18, 56, 4f);
            painter.Line(18, 56, 18, 8, 4f);
            painter.Line(38, 8, 38, 18, 4f);
            painter.Line(38, 18, 48, 18, 4f);

            painter.Line(25, 30, 41, 30, 3.5f);
            painter.Line(25, 39, 41, 39, 3.5f);
            painter.Line(25, 48, 35, 48, 3.5f);
        }

        private static void DrawSearch(Painter painter)
        {
            painter.CircleOutline(27, 29, 14, 5f);
            painter.Line(39, 41, 53, 55, 6f);
        }

        private static void DrawSourceControl(Painter painter)
        {
            painter.Line(16, 19, 16, 45, 4f);
            painter.Line(21, 15, 43, 29, 4f);
            painter.Line(21, 49, 43, 35, 4f);
            painter.FillCircle(16, 13, 6f);
            painter.FillCircle(16, 51, 6f);
            painter.FillCircle(48, 32, 6f);
        }

        private static void DrawExtensions(Painter painter)
        {
            painter.FillRect(11, 11, 27, 27);
            painter.FillRect(35, 11, 51, 27);
            painter.FillRect(11, 35, 27, 51);
            painter.RectOutline(33, 33, 53, 53, 4f);
        }

        private static void DrawBook(Painter painter)
        {
            painter.Line(16, 9, 48, 9, 4f);
            painter.Line(48, 9, 48, 55, 4f);
            painter.Line(48, 55, 16, 55, 4f);
            painter.Line(16, 55, 16, 9, 4f);
            painter.Line(24, 9, 24, 55, 4f);
            painter.Line(31, 20, 42, 20, 3.5f);
            painter.Line(31, 29, 42, 29, 3.5f);
            painter.Line(31, 38, 38, 38, 3.5f);
        }

        private static void DrawGear(Painter painter)
        {
            painter.CircleOutline(32, 32, 15, 5f);
            painter.FillCircle(32, 32, 5f);

            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                painter.Line(
                    32 + cos * 17f,
                    32 + sin * 17f,
                    32 + cos * 25f,
                    32 + sin * 25f,
                    5f);
            }
        }

        private sealed class Painter
        {
            private readonly int size;
            private readonly float[] alpha;

            public Painter(int size)
            {
                this.size = size;
                alpha = new float[size * size];
            }

            public void Line(float x0, float y0, float x1, float y1, float thickness)
            {
                float radius = thickness * 0.5f;
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - radius - 1));
                int maxX = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + radius + 1));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - radius - 1));
                int maxY = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + radius + 1));

                float dx = x1 - x0;
                float dy = y1 - y0;
                float lengthSquared = dx * dx + dy * dy;

                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        float t = 0f;
                        if (lengthSquared > 0.0001f)
                        {
                            t = ((x + 0.5f - x0) * dx + (y + 0.5f - y0) * dy) / lengthSquared;
                            t = Mathf.Clamp01(t);
                        }

                        float px = x0 + dx * t;
                        float py = y0 + dy * t;
                        float distance = Mathf.Sqrt((x + 0.5f - px) * (x + 0.5f - px) +
                                                    (y + 0.5f - py) * (y + 0.5f - py));
                        AddAlpha(x, y, Mathf.Clamp01(radius + 0.75f - distance));
                    }
                }
            }

            public void RectOutline(float x0, float y0, float x1, float y1, float thickness)
            {
                Line(x0, y0, x1, y0, thickness);
                Line(x1, y0, x1, y1, thickness);
                Line(x1, y1, x0, y1, thickness);
                Line(x0, y1, x0, y0, thickness);
            }

            public void FillRect(float x0, float y0, float x1, float y1)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(x0));
                int maxX = Mathf.Min(size - 1, Mathf.CeilToInt(x1) - 1);
                int minY = Mathf.Max(0, Mathf.FloorToInt(y0));
                int maxY = Mathf.Min(size - 1, Mathf.CeilToInt(y1) - 1);
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        AddAlpha(x, y, 1f);
                    }
                }
            }

            public void FillCircle(float cx, float cy, float radius)
            {
                Circle(cx, cy, radius, 0f);
            }

            public void CircleOutline(float cx, float cy, float radius, float thickness)
            {
                Circle(cx, cy, radius, thickness);
            }

            private void Circle(float cx, float cy, float radius, float thickness)
            {
                float outer = thickness <= 0f ? radius : radius + thickness * 0.5f;
                float inner = thickness <= 0f ? 0f : radius - thickness * 0.5f;
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - outer - 1));
                int maxX = Mathf.Min(size - 1, Mathf.CeilToInt(cx + outer + 1));
                int minY = Mathf.Max(0, Mathf.FloorToInt(cy - outer - 1));
                int maxY = Mathf.Min(size - 1, Mathf.CeilToInt(cy + outer + 1));

                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        float distance = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) +
                                                    (y + 0.5f - cy) * (y + 0.5f - cy));
                        float value;
                        if (thickness <= 0f)
                        {
                            value = Mathf.Clamp01(radius + 0.75f - distance);
                        }
                        else
                        {
                            value = Mathf.Min(
                                Mathf.Clamp01(outer + 0.75f - distance),
                                Mathf.Clamp01(distance + 0.75f - inner));
                        }

                        AddAlpha(x, y, value);
                    }
                }
            }

            public void Triangle(float x0, float y0, float x1, float y1, float x2, float y2, float softness)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, Mathf.Min(x1, x2)) - 1));
                int maxX = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(x0, Mathf.Max(x1, x2)) + 1));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, Mathf.Min(y1, y2)) - 1));
                int maxY = Mathf.Min(size - 1, Mathf.CeilToInt(Mathf.Max(y0, Mathf.Max(y1, y2)) + 1));

                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        float px = x + 0.5f;
                        float py = y + 0.5f;
                        float d0 = Edge(px, py, x0, y0, x1, y1);
                        float d1 = Edge(px, py, x1, y1, x2, y2);
                        float d2 = Edge(px, py, x2, y2, x0, y0);
                        float minimum = Mathf.Min(d0, Mathf.Min(d1, d2));
                        AddAlpha(x, y, Mathf.Clamp01(minimum / Mathf.Max(0.001f, softness) + 0.5f));
                    }
                }
            }

            private static float Edge(float px, float py, float ax, float ay, float bx, float by)
            {
                float dx = bx - ax;
                float dy = by - ay;
                float length = Mathf.Sqrt(dx * dx + dy * dy);
                if (length < 0.0001f)
                {
                    return 0f;
                }

                return ((px - ax) * dy - (py - ay) * dx) / length;
            }

            private void AddAlpha(int x, int y, float value)
            {
                if (value <= 0f)
                {
                    return;
                }

                // Icon coordinates start at the top left. Unity textures start at the bottom left.
                int index = (size - 1 - y) * size + x;
                alpha[index] = Mathf.Max(alpha[index], value);
            }

            public Sprite ToSprite()
            {
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.name = "VZCodeIcon";
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;

                Color32[] pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha[i]) * 255f);
                    pixels[i] = new Color32(255, 255, 255, a);
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, false);

                Sprite sprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, size, size),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                sprite.name = "VZCodeIcon";
                return sprite;
            }
        }
    }
}
