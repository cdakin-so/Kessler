using UnityEngine;

/// <summary>
/// Wraps a rigidbody across a circular arena rim: crossing the rim
/// on one side re-appears on the opposite side (mirrored point),
/// so everything wraps like classic Asteroids but inside a circle.
/// The rim radius is supplied by WorldBounds.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class CircularWrap : MonoBehaviour
{
    public Rigidbody2D Body { get; private set; }

    void Awake()
    {
        Body = GetComponent<Rigidbody2D>();
    }

    void LateUpdate()
    {
        if (WorldBounds.Instance == null) return;

        float rim = WorldBounds.Instance.ArenaRadius;
        var pos = Body.position;
        float dist = pos.magnitude;

        if (dist > rim + 1f)
        {
            // Teleport to the diametrically opposite side, just inside the rim.
            Vector2 dir = pos.normalized;
            Body.position = -dir * (rim - 0.5f);
        }
    }
}