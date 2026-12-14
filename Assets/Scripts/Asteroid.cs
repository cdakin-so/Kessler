using UnityEngine;

namespace Kessler
{
    /// <summary>
    /// Asteroid rigidbody: drifts with constant velocity, wraps around screen
    /// bounds, and splits into smaller pieces when destroyed. Each instance
    /// gets a unique procedurally-generated silhouette sprite.
    /// </summary>
    [RequireComponent(typeof(CircularWrap))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class Asteroid : MonoBehaviour
    {
        /// <summary>Scale multipliers per size (index = size-1): small, medium, large.</summary>
        static readonly float[] Scales = { 0.4f, 0.65f, 1.0f };

        /// <summary>Collider radius in local units, before size scaling.</summary>
        const float BaseRadius = 0.5f;

        [Tooltip("3 = large, 2 = medium, 1 = small. Small ones vanish instead of splitting.")]
        public int size = 3;

        public float speed;

        private Rigidbody2D body;
        private CircularWrap wrap;
        private SpriteRenderer sr;
        private CircleCollider2D col;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            wrap = GetComponent<CircularWrap>();
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<CircleCollider2D>();
            body.gravityScale = 0f;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
        }

        private float lastBounceTime = -1f;

        void OnEnable()
        {
            // Unique silhouette per asteroid instance.
            int res = 64;
            sr.sprite = AsteroidShape.CreateIrregularCircleSprite(
                Random.Range(9, 13), 0.09f, res / 2f - 4f, 2.5f,
                new Color(0.85f, 0.85f, 0.85f));
            ApplySize(size);
        }

        /// <summary>
        /// Applies size scale, speed, and a fresh random drift direction.
        /// Called for both initial spawns and split children.
        /// </summary>
        public void ApplySize(int newSize)
        {
            size = Mathf.Clamp(newSize, 1, 3);
            transform.localScale = Vector3.one * Scales[size - 1];

            speed = 0.5f * (5f / size + Random.Range(-0.5f, 0.5f));
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            body.linearVelocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
            body.angularVelocity = Random.Range(-40f, 40f) / size;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (GameSettings.Asteroids != GameSettings.AsteroidMode.Collision) return;

            var otherRock = other.GetComponent<Asteroid>();
            if (otherRock == null || otherRock == this) return;

            // Debounce: only bounce once per pair per 0.2s to avoid jitter.
            if (Time.time - lastBounceTime < 0.2f) return;
            lastBounceTime = Time.time;

            // Mass-weighted elastic collision along the collision normal.
            Vector2 normal = (otherRock.transform.position - transform.position).normalized;
            if (normal == Vector2.zero) normal = Vector2.right;

            float m1 = MassOf(size);
            float m2 = MassOf(otherRock.size);
            float v1 = Vector2.Dot(body.linearVelocity, normal);
            float v2 = Vector2.Dot(otherRock.body.linearVelocity, normal);

            // Only bounce if the rocks are approaching along the normal.
            if (v1 - v2 <= 0f) return;

            // Elastic collision: momentum-conserving exchange of normal velocity,
            // scaled by mass — a heavy rock is deflected less by a light one.
            float v1n = (2f * m2 * v2 + (m1 - m2) * v1) / (m1 + m2);
            float v2n = (2f * m1 * v1 + (m2 - m1) * v2) / (m1 + m2);

            body.linearVelocity += normal * (v1n - v1);
            otherRock.body.linearVelocity += normal * (v2n - v2);
            otherRock.lastBounceTime = Time.time;
        }

        /// <summary>Small=1, medium=2, large=4.</summary>
        static float MassOf(int asteroidSize) => (1 << asteroidSize) / 2f;

        /// <summary>
        /// Called by projectiles on overlap. Splits into two smaller
        /// asteroids at this position, or removes the rock if already smallest.
        /// </summary>
        public void Split()
        {
            GameManager.Instance?.NotifyAsteroidDestroyed(size);

            if (size <= 1)
            {
                Destroy(gameObject);
                return;
            }

            Vector2 parentVel = body.linearVelocity;
            float parentAngle = Mathf.Atan2(parentVel.y, parentVel.x) * Mathf.Rad2Deg;

            for (int i = 0; i < 2; i++)
            {
                var child = Instantiate(gameObject, transform.position, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
                child.SetActive(true);
                var script = child.GetComponent<Asteroid>();
                script.ApplySize(size - 1);

                float spread = (i == 0 ? 60f : -60f) + Random.Range(-25f, 25f);
                float rad = (parentAngle + spread) * Mathf.Deg2Rad;
                float newSpeed = 0.5f * (6f / script.size + Random.Range(-0.5f, 0.5f));
                script.body.linearVelocity = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * newSpeed;
                script.body.angularVelocity = Random.Range(-60f, 60f) / script.size;
            }

            Destroy(gameObject);
        }
    }
}
