using UnityEngine;

namespace Kessler
{
    /// <summary>
    /// Projectile fired by the player. Travels straight, wraps around screen
    /// bounds, and despawns after a lifetime. Returns itself to the ship's
    /// projectile counter when it expires.
    /// </summary>
    [RequireComponent(typeof(CircularWrap))]
    public class Projectile : MonoBehaviour
    {
        /// <summary>True when fired by the UFO â€” kills the player instead of asteroids.</summary>
        public bool Hostile { get; private set; }
        public float lifetime = 1.4f;

        private Rigidbody2D body;
        private System.Action onExpire;
        private float dieTime;

        public void Setup(Vector2 velocity, float spin, System.Action expired, bool hostile = false)
        {
            Hostile = hostile;
            onExpire = expired;
            body = GetComponent<Rigidbody2D>();
            body.linearVelocity = velocity;
            body.angularVelocity = spin;
            dieTime = Time.time + lifetime;
        }

        void Update()
        {
            if (Time.time >= dieTime)
            {
                onExpire?.Invoke();
                Destroy(gameObject);
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (Hostile) return; // handled by PlayerShip

            // Component checks instead of tags: registration can fail silently.
            var asteroid = other.GetComponent<Asteroid>();
            if (asteroid != null)
            {
                asteroid.Split();
                onExpire?.Invoke();
                Destroy(gameObject);
            }
        }
    }
}
