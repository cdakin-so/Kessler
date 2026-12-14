using UnityEngine;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.InputSystem;
using Key = UnityEngine.InputSystem.Key;

namespace Kessler
{
    /// <summary>
    /// Player ship: rotates, thrusts (with space drag), fires projectiles with
    /// a cooldown, and can hyperspace-jump. Screen-wrap is on the shared
    /// CircularWrap component. Death and respawn are orchestrated by GameManager.
    /// Controls: A/D steer (or rotate in Cartesian, orbit in Polar), W thrust, S in
    /// Polar changes radius, Space fires, H for hyperspace. Cursor keys reserved for menus.
    /// </summary>
    [RequireComponent(typeof(CircularWrap))]
    [RequireComponent(typeof(SpriteRenderer))]
    [NoAutoStaticsCleanup]
    public class PlayerShip : MonoBehaviour
    {
        [Header("Movement")]
        public float rotateSpeed = 180f;
        public float thrustForce = 10f;
        [Tooltip("Space drag applied when not thrusting, so the ship slows naturally.")]
        public float drag = 0.6f;
        public float maxSpeed = 4.5f;

        [Header("Firing")]
        public float projectileSpeed = 14f;
        public float fireCooldown = 0.25f;
        public int maxProjectiles = 4;

        [Header("Hyperspace")]
        public float hyperspaceCooldown = 3f;

        public bool Invulnerable { get; private set; }
        public int LiveProjectiles => liveProjectiles;

        public static event System.Action OnDeath;

        private Rigidbody2D body;
        private SpriteRenderer sr;
        private GameObject flame;
        private float nextFireTime;
        private int liveProjectiles;
        private float nextHyperspaceTime;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            sr = GetComponent<SpriteRenderer>();

            var flameSprite = AsteroidShape.CreateThrustFlameSprite(48, 2.5f, new Color(1f, 0.6f, 0.1f));
            flame = new GameObject("Flame");
            flame.transform.SetParent(transform, false);
            flame.transform.localPosition = new Vector3(-0.55f, 0f, 0f);
            flame.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            var fsr = flame.AddComponent<SpriteRenderer>();
            fsr.sprite = flameSprite;
            fsr.sortingOrder = 1;
            flame.SetActive(false);
        }

        static bool Held(Key primary, Key alt = Key.None)
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            bool down = kb[primary].isPressed;
            if (!down && alt != Key.None) down = kb[alt].isPressed;
            return down;
        }

        static bool Down(Key primary, Key alt)
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            return kb[primary].wasPressedThisFrame || kb[alt].wasPressedThisFrame;
        }

        void Update()
        {
            if (GameSettings.Movement == GameSettings.MovementMode.Polar)
                UpdatePolar();
            else
                UpdateCartesian();

            // Reconcile the projectile counter with reality: StartNewGame
            // destroys in-flight shots without invoking their expire callbacks,
            // which used to leak the counter and silently block Fire forever.
            int realProjectiles = 0;
            foreach (var p in Object.FindObjectsByType<Projectile>(FindObjectsInactive.Exclude))
            {
                if (p != null && !p.Hostile) realProjectiles++;
            }
            liveProjectiles = realProjectiles;

            if (Down(Key.Space, Key.J) && Time.time >= nextFireTime && liveProjectiles < maxProjectiles)
            {
                Fire();
                nextFireTime = Time.time + fireCooldown;
            }

            if (Down(Key.H, Key.LeftShift) && Time.time >= nextHyperspaceTime)
            {
                Hyperspace();
                nextHyperspaceTime = Time.time + hyperspaceCooldown;
            }

            UpdateBlink();
        }

        /// <summary>Classic asteroids feel: rotate, thrust along heading, drift.</summary>
        void UpdateCartesian()
        {
            if (Held(Key.A)) body.rotation += rotateSpeed * Time.deltaTime;
            if (Held(Key.D)) body.rotation -= rotateSpeed * Time.deltaTime;

            bool thrusting = Held(Key.W);
            flame.SetActive(thrusting);
            if (thrusting)
            {
                Vector2 dir = DirFor(body.rotation);
                body.AddForce(dir * thrustForce);
                if (body.linearVelocity.magnitude > maxSpeed)
                    body.linearVelocity = body.linearVelocity.normalized * maxSpeed;
            }
        }

        /// <summary>
        /// Polar movement: left/right steer the heading around the arena center,
        /// up/down change altitude (distance from center). Position is driven by
        /// (radius, angle) instead of free x/y thrust.
        /// </summary>
        void UpdatePolar()
        {
            Vector2 pos = transform.position;
            float radius = pos.magnitude;
            float heading = Mathf.Atan2(pos.y, pos.x) * Mathf.Rad2Deg;

            const float polarRotate = 90f;      // deg/sec around the center
            const float polarRadial = 3.0f;     // world units/sec toward/away from center

            bool thrusting = false;
            if (Held(Key.A) || Held(Key.D))
            {
                float dir = Held(Key.A) ? 1f : -1f;
                heading += polarRotate * dir * Time.deltaTime;
                thrusting = true;
            }
            if (Held(Key.W)) { radius -= polarRadial * Time.deltaTime; thrusting = true; }
            if (Held(Key.S)) { radius += polarRadial * Time.deltaTime; thrusting = true; }

            radius = Mathf.Max(0f, radius);
            float rad = heading * Mathf.Deg2Rad;
            body.linearVelocity = Vector2.zero;
            transform.position = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;

            // Ship nose points along travel: tangential (perpendicular to the radius).
            body.rotation = heading + 90f;
            flame.SetActive(thrusting);
        }

        void FixedUpdate()
        {
            // Space drag: ease velocity toward zero when not thrusting.
            if (!Held(Key.W))
            {
                float ease = 1f - drag * Time.fixedDeltaTime;
                body.linearVelocity *= ease;
            }
        }

        void Fire()
        {
            var prefab = GameManager.Instance?.ProjectilePrefab;
            if (prefab == null) return;

            liveProjectiles++;
            var go = Instantiate(prefab, (Vector2)transform.position + DirFor(body.rotation) * 0.7f, Quaternion.identity);
            go.SetActive(true);
            go.GetComponent<Projectile>().Setup(DirFor(body.rotation) * projectileSpeed, 0f, () => liveProjectiles--);
        }

        void Hyperspace()
        {
            body.linearVelocity = Vector2.zero;
            transform.position = new Vector2(Random.Range(-6f, 6f), Random.Range(-4f, 4f));
            // Brief invulnerability after the jump so you don't re-materialize inside a rock.
            StartCoroutine(BriefInvulnerability(0.8f));
        }

        System.Collections.IEnumerator BriefInvulnerability(float duration)
        {
            Invulnerable = true;
            yield return new WaitForSeconds(duration);
            Invulnerable = false;
        }

        /// <summary>
        /// Unit direction for a Z-rotation, matching the ship sprite's +X nose.
        /// </summary>
        public static Vector2 DirFor(float zDeg)
        {
            return Quaternion.Euler(0f, 0f, zDeg) * Vector2.right;
        }

        void UpdateBlink()
        {
            if (sr == null) return;
            if (GameSettings.GodMode)
            {
                // God mode overrides the blink; keep the ship solid red.
                sr.color = new Color(1f, 0.25f, 0.25f, 1f);
            }
            else if (Invulnerable)
            {
                float alpha = Mathf.PingPong(Time.time * 6f, 1f) * 0.5f + 0.5f;
                var c = sr.color; c.a = alpha; sr.color = c;
            }
            else
            {
                sr.color = Color.white;
            }
        }

        internal void Die()
        {
            if (GameSettings.GodMode) return;
            liveProjectiles = 0;
            gameObject.SetActive(false);
            OnDeath?.Invoke();
        }

        public void Respawn()
        {
            StopAllCoroutines();
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.rotation = 90f; // nose up
            transform.position = Vector2.zero;
            gameObject.SetActive(true);
            Invulnerable = true;
            StartCoroutine(RespawnGrace(2.5f));
        }

        System.Collections.IEnumerator RespawnGrace(float duration)
        {
            yield return new WaitForSeconds(duration);
            Invulnerable = false;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (Invulnerable || !gameObject.activeInHierarchy) return;

            // Component checks instead of tags: registration can fail silently.
            if (other.GetComponent<Asteroid>() != null)
            {
                Die();
                return;
            }
            var shot = other.GetComponent<Projectile>();
            if (shot != null && shot.Hostile)
            {
                Die();
            }
        }
    }
}


