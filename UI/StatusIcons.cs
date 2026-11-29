using ContainerFilterLists.Data;
using UnityEngine;

namespace ContainerFilterLists.UI
{
    public static class StatusIcons
    {
        private static Sprite _none;
        private static Sprite _all;
        private static Sprite _specific;
        private static Sprite _parent;

        public static Sprite For(FilterDisplayState state)
        {
            Ensure();
            switch (state)
            {
                case FilterDisplayState.All:
                    return _all;
                case FilterDisplayState.Specific:
                    return _specific;
                case FilterDisplayState.ActiveByParent:
                    return _parent;
                default:
                    return _none;
            }
        }

        public static Color TintFor(FilterDisplayState state)
        {
            switch (state)
            {
                case FilterDisplayState.All:
                    return new Color(0.45f, 0.85f, 0.55f, 1f);
                case FilterDisplayState.Specific:
                    return new Color(0.90f, 0.72f, 0.35f, 1f);
                case FilterDisplayState.ActiveByParent:
                    // Clearly different from All — cool blue, not green check
                    return new Color(0.45f, 0.72f, 0.95f, 1f);
                default:
                    return new Color(0.55f, 0.54f, 0.48f, 1f);
            }
        }

        private static void Ensure()
        {
            if (_none != null)
            {
                return;
            }

            _none = MakeNone();
            _all = MakeAll();
            _specific = MakeSpecific();
            _parent = MakeInherited();
        }

        private static Sprite MakeNone()
        {
            const int size = 32;
            Texture2D tex = Blank(size);
            Color ink = Color.white;
            DrawRect(tex, 5, 5, 22, 22, ink, fill: false, thickness: 2);
            return ToSprite(tex);
        }

        private static Sprite MakeAll()
        {
            const int size = 32;
            Texture2D tex = Blank(size);
            Color ink = Color.white;
            DrawRect(tex, 5, 5, 22, 22, ink, fill: false, thickness: 2);
            DrawLine(tex, 9, 15, 14, 10, ink, 2);
            DrawLine(tex, 14, 10, 23, 20, ink, 2);
            return ToSprite(tex);
        }

        private static Sprite MakeSpecific()
        {
            const int size = 32;
            Texture2D tex = Blank(size);
            Color ink = Color.white;
            DrawRect(tex, 5, 5, 22, 22, ink, fill: false, thickness: 2);
            DrawRect(tex, 10, 14, 12, 4, ink, fill: true, thickness: 1);
            return ToSprite(tex);
        }

        /// <summary>
        /// Inherited-from-parent: hollow box + downward arrow (not a green check).
        /// </summary>
        private static Sprite MakeInherited()
        {
            const int size = 32;
            Texture2D tex = Blank(size);
            Color ink = Color.white;

            // Hollow box
            DrawRect(tex, 5, 3, 22, 18, ink, fill: false, thickness: 2);

            // Soft fill to show "active"
            for (int y = 6; y <= 17; y++)
            {
                for (int x = 8; x <= 23; x++)
                {
                    Set(tex, x, y, new Color(1f, 1f, 1f, 0.25f));
                }
            }

            // Arrow shaft down from top into the box
            DrawRect(tex, 15, 20, 2, 8, ink, fill: true, thickness: 1);
            // Arrow head
            Set(tex, 13, 22, ink);
            Set(tex, 14, 21, ink);
            Set(tex, 15, 20, ink);
            Set(tex, 16, 20, ink);
            Set(tex, 17, 21, ink);
            Set(tex, 18, 22, ink);
            Set(tex, 14, 22, ink);
            Set(tex, 17, 22, ink);

            return ToSprite(tex);
        }

        private static Texture2D Blank(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    tex.SetPixel(x, y, clear);
                }
            }

            return tex;
        }

        private static Sprite ToSprite(Texture2D tex)
        {
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void DrawRect(Texture2D tex, int x, int y, int w, int h, Color color, bool fill, int thickness)
        {
            if (fill)
            {
                for (int py = y; py < y + h; py++)
                {
                    for (int px = x; px < x + w; px++)
                    {
                        Set(tex, px, py, color);
                    }
                }

                return;
            }

            for (int t = 0; t < thickness; t++)
            {
                for (int px = x; px < x + w; px++)
                {
                    Set(tex, px, y + t, color);
                    Set(tex, px, y + h - 1 - t, color);
                }

                for (int py = y; py < y + h; py++)
                {
                    Set(tex, x + t, py, color);
                    Set(tex, x + w - 1 - t, py, color);
                }
            }
        }

        private static void DrawLine(Texture2D tex, int x0, int y0, int x1, int y1, Color color, int thickness)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dy = Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;
            int x = x0;
            int y = y0;
            while (true)
            {
                for (int oy = -thickness / 2; oy <= thickness / 2; oy++)
                {
                    for (int ox = -thickness / 2; ox <= thickness / 2; ox++)
                    {
                        Set(tex, x + ox, y + oy, color);
                    }
                }

                if (x == x1 && y == y1)
                {
                    break;
                }

                int e2 = 2 * err;
                if (e2 > -dy)
                {
                    err -= dy;
                    x += sx;
                }

                if (e2 < dx)
                {
                    err += dx;
                    y += sy;
                }
            }
        }

        private static void Set(Texture2D tex, int x, int y, Color color)
        {
            if (x < 0 || y < 0 || x >= tex.width || y >= tex.height)
            {
                return;
            }

            tex.SetPixel(x, y, color);
        }
    }
}
