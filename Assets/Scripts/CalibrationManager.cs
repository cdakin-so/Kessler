using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Key = UnityEngine.InputSystem.Key;

namespace Kessler
{
    /// <summary>
    /// Keyboard-driven calibration overlays for dome projection tuning:
    /// - Press 1: toggle polar grid (concentric rings every 10 deg of dome angle,
    ///   0 deg at outer edge, 90 deg at center; labeled every 3rd; radial rays every 10 deg)
    /// - Press 2: toggle same-size calibration circles packed across the field without overlap
    /// Everything is drawn procedurally with sprites and TextMesh (no LineRenderer,
    /// which renders magenta without a URP line material).
    /// </summary>
    public class CalibrationManager : MonoBehaviour
    {
        private bool gridActive = false;
        private bool circlesActive = false;

        [Header("Polar Grid Settings")]
        [Tooltip("Rings every 10 degrees of dome angle (0=outer edge, 90=center) = 10 rings.")]
        [SerializeField] int ringCount = 9;
        [SerializeField] Color gridColor = new Color(1f, 1f, 1f, 0.8f);
        [Tooltip("Ring/ray line thickness in world units.")]
        [SerializeField] float lineWidth = 0.02f;
        [SerializeField] int labelFontSize = 36;

        [Header("Calibration Circles Settings")]
        [SerializeField] float circleRadius = 0.5f;
        [SerializeField] float circleSpacing = 0.25f; // gap between circle edges
        [SerializeField] Color circleColor = new Color(0.2f, 0.8f, 1f, 0.9f);

        private GameObject gridRoot;
        private GameObject circlesRoot;
        private Camera mainCam;
        private Sprite ringSprite;
        private Sprite discSprite;

        private void Awake()
        {
            mainCam = Camera.main;
            ringSprite = RingSprite(gridColor);
            discSprite = FilledCircleSprite(circleColor);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb[Key.Digit1].wasPressedThisFrame)
            {
                gridActive = !gridActive;
                ToggleGrid(gridActive);
            }
            if (kb[Key.Digit2].wasPressedThisFrame)
            {
                circlesActive = !circlesActive;
                ToggleCircles(circlesActive);
            }
        }

        // ---------- Polar grid ----------

        private void ToggleGrid(bool active)
        {
            if (gridRoot != null) { Destroy(gridRoot); gridRoot = null; }
            if (!active) return;

            gridRoot = new GameObject("CalibrationGrid");
            BuildPolarGrid(gridRoot.transform);
        }

        private void BuildPolarGrid(Transform root)
        {
            float halfH = mainCam.orthographicSize;
            float halfW = halfH * mainCam.aspect;
            // Radius reaching past the corner (rings extend past the screen for coverage).
            float outerR = Mathf.Sqrt(halfW * halfW + halfH * halfH) * 1.02f;
            // Screen radius: 0 deg maps here so the 0-deg ring sits ON the nearest edge,
            // not at the corner. Larger rings (up to 90 deg step) continue inward.
            float screenR = Mathf.Min(halfW, halfH) * 0.98f;

            int z = -5;

            // Concentric rings: 0° at outer edge (horizon), 90° at center (zenith).
            for (int angle = 0; angle <= 90; angle += 10)
            {
                float frac = angle / 90f;
                // angle 0 → screen edge, angle 90 → center.
                float r = screenR * (1f - frac);
                if (angle == 90) r = 0.001f; // prevent zero-size quad at center

                CreateSpriteQuad(root, "Ring_" + angle, Vector3.zero, r * 256f / 128f, ringSprite, z--);

                DrawLabel(root, "RingLabel_" + angle, angle.ToString() + "\u00B0",
                    new Vector3(0f, -r, 0));
            }

            float rayLen = outerR;
            for (int a = 0; a < 360; a += 10)
            {
                float rad = a * Mathf.Deg2Rad;
                // Ray sorting order uses positive range to draw on top of rings (negative z range).
                var q = CreateSpriteQuad(root, "Ray_" + a,
                    new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0) * rayLen * 0.5f,
                    0f, FilledRectSprite(gridColor), 100 + a);
                q.transform.localScale = new Vector3(rayLen, lineWidth, 1f);
                q.transform.rotation = Quaternion.Euler(0, 0, a);

                // Ray labels: compass azimuth with East/West reflected for dome projection.
                // Screen 90°(top)=North=0°, 180°(left)=West=90°, 270°(bottom)=South=180°, 0°(right)=East=270°.
                int azimuth = (a - 90 + 360) % 360;
                // Place labels 10° altitude above horizon: shift inward from screen edge.
                // Altitude 0 = screenR, altitude 90 = center. For 10° altitude: r = screenR * (1 - 10/90).
                float labelR = screenR * (1f - 10f / 90f);
                var lbl = DrawLabel(root, "RayLabel_" + a, azimuth.ToString() + "\u00B0",
                    new Vector3(Mathf.Cos(rad) * labelR, Mathf.Sin(rad) * labelR, 0));
                // Rotate so text bottom points toward the edge (radially outward).
                lbl.transform.rotation = Quaternion.Euler(0, 0, a + 90f);
            }

            // Center dot.
            var dot = CreateSpriteQuad(root, "Center", Vector3.zero, lineWidth * 8f, discSprite, z);
            dot.GetComponent<SpriteRenderer>().color = gridColor;
        }

        private GameObject DrawLabel(Transform root, string name, string text, Vector3 pos)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(root);
            obj.transform.position = pos;

            var tm = obj.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = labelFontSize;
            tm.characterSize = 0.04f;
            tm.color = gridColor;
            tm.alignment = TextAlignment.Center;
            return obj;
        }

        // ---------- Calibration circles ----------

        private void ToggleCircles(bool active)
        {
            if (circlesRoot != null) { Destroy(circlesRoot); circlesRoot = null; }
            if (!active) return;

            circlesRoot = new GameObject("CalibrationCircles");
            BuildPackedCircles(circlesRoot.transform);
        }

        private void BuildPackedCircles(Transform root)
        {
            float halfH = mainCam.orthographicSize;
            float halfW = halfH * mainCam.aspect;

            float step = circleRadius * 2f + circleSpacing;
            int count = 0;
            for (float y = -halfH + circleRadius; y <= halfH - circleRadius; y += step)
            {
                for (float x = -halfW + circleRadius; x <= halfW - circleRadius; x += step)
                {
                    CreateSpriteQuad(root, "Circle_" + count++, new Vector3(x, y, 0), circleRadius * 2f, discSprite, -6);
                }
            }
        }

        // ---------- Sprite/quad helpers ----------

        private GameObject CreateSpriteQuad(Transform parent, string name, Vector3 pos, float size, Sprite sprite, int sortingOrder)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent);
            obj.transform.position = pos;
            obj.transform.localScale = new Vector3(size, size, 1f);
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sortingOrder = sortingOrder;
            if (sprite != null) sr.sprite = sprite;
            return obj;
        }

        private Sprite RingSprite(Color color)
        {
            const int size = 256;
            const float halfThickPx = 1f; // 2px ring = thin crisp line
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = Mathf.Abs(r - half) - halfThickPx;
                    float a = 1f - Mathf.Clamp01(d + 1f);
                    tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private Sprite FilledCircleSprite(Color color)
        {
            if (discSprite != null) return discSprite;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            float c = size * 0.5f;
            float rad = size * 0.5f - 1f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = 1f - Mathf.Clamp01(d - rad + 1.5f);
                    tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * a));
                }
            tex.Apply();
            discSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return discSprite;
        }

        private Sprite FilledRectSprite(Color color)
        {
            const int size = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int i = 0; i < size * size; i++) tex.SetPixel(i % size, i / size, color);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
