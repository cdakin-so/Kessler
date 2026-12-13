using UnityEngine;

namespace Kessler
{
    /// <summary>
    /// Bullet-style UFO enemy that crosses the screen and fires at the player.
    /// Spawned by GameManager between waves.
    /// </summary>
    [RequireComponent(typeof(CircularWrap))]
    public class EnemyUfo : MonoBehaviour
    {
        public float speed = 1.25f;
        public float fireInterval = 2.2f;

        private Rigidbody2D body;
        private PlayerShip player;
        private float nextFireTime;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
        }

        void Start()
        {
            player = Object.FindAnyObjectByType<PlayerShip>();
            float dir = Random.value < 0.5f ? 1f : -1f;
            body.linearVelocity = new Vector2(speed * dir, 0f);
            nextFireTime = Time.time + fireInterval;
        }

        void Update()
        {
            if (Time.time >= nextFireTime && player != null && player.gameObject.activeInHierarchy)
            {
                FireAtPlayer();
                nextFireTime = Time.time + fireInterval;
            }
        }

        void FireAtPlayer()
        {
            var proj = GameManager.Instance?.ProjectilePrefab;
            if (proj == null) return;

            Vector2 dir;
            if (UnityEngine.Random.value < 0.35f)
            {
                dir = Vector2.left * (transform.position.x > 0 ? -1f : 1f); // dumb spray
            }
            else
            {
                dir = ((Vector2)player.transform.position - (Vector2)transform.position).normalized;
            }

            // Player projectiles wrap and can't hit the ship (ship ignores
            // "Projectile"), so UFO shots use a separate tagged prefab.
            var prefab = GameManager.Instance?.EnemyProjectilePrefab;
            if (prefab == null) return;
            var go = Instantiate(prefab, transform.position, Quaternion.identity);
            go.SetActive(true);
            var p = go.GetComponent<Projectile>();
            p.Setup(dir * 9f, 0f, null, hostile: true);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            // Component checks instead of tags: tag registration can fail silently.
            var asteroid = other.GetComponent<Asteroid>();
            if (asteroid != null)
            {
                asteroid.Split();
                Destroy(gameObject);
                return;
            }
            if (other.GetComponent<Projectile>() != null)
            {
                GameManager.Instance?.NotifyUfoKilled();
                Destroy(gameObject);
            }
        }
    }
}

