using UnityEngine;
using Unity.Scripting.LifecycleManagement;

/// <summary>
/// Tracks screen half-extents derived from the main camera's orthographic size
/// and aspect ratio, so all screen-wrapping and safe spawn logic agrees.
/// </summary>
[NoAutoStaticsCleanup]
public class WorldBounds : MonoBehaviour
{
    public static WorldBounds Instance { get; private set; }

    private Camera cam;

    void Awake()
    {
        Instance = this;
        cam = Camera.main;
    }

    /// <summary>
    /// Half-width and half-height of the visible area in world units.
    /// Objects should wrap one frame outside these values (margin applied by ScreenWrap).
    /// </summary>
    public Vector2 HalfExtents
    {
        get
        {
            if (cam == null) return new Vector2(12.8f, 7.2f);
            float h = cam.orthographicSize;
            float w = h * cam.aspect;
            return new Vector2(w, h);
        }
    }

    /// <summary>
    /// Radius of the circular arena: the largest circle that fits in the
    /// visible area (equal to the orthographic half-height), so the arena
    /// never spills off-screen in portrait or landscape aspect ratios.
    /// </summary>
    public float ArenaRadius
    {
        get
        {
            if (cam == null) return 7.2f;
            return cam.orthographicSize - 0.4f; // small margin so wrapped shots peek in
        }
    }

    /// <summary>
    /// Returns a random position just inside the circular rim, away from the
    /// player's starting point at the center (used to spawn asteroids).
    /// </summary>
    public Vector2 RandomEdgePosition()
    {
        float r = ArenaRadius - 0.5f;
        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
    }
}
