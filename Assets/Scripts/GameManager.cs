using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Scripting.LifecycleManagement;
using UnityEngine.UI;

namespace Kessler
{
    /// <summary>
    /// Core game loop manager: builds all actors procedurally at runtime
    /// (no imported assets), spawns asteroids in waves, tracks score/lives,
    /// handles ship death/respawn, game over, and restart.
    /// </summary>
    [NoAutoStaticsCleanup]
public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Prefabs (created procedurally in Awake)")]
        public GameObject ProjectilePrefab { get; private set; }
        public GameObject EnemyProjectilePrefab { get; private set; }
        private GameObject asteroidPrefab;
        private GameObject ufoPrefab;

        [Header("Waves")]
        public int startingAsteroids = 4;
        public int asteroidsPerWave = 2;
        public float interWaveDelay = 2.5f;

        [Header("Scoring")]
        public int largeScore = 20;
        public int mediumScore = 50;
        public int smallScore = 100;
        public int ufoScore = 200;

        [Header("Lives")]
        public int startingLives = 3;

        [Header("UFO")]
        public float ufoSpawnChancePerSecond = 0.12f;

        public int Score { get; private set; }
        public int Lives { get; private set; }

        public enum GameState { Menu, Settings, Playing, GameOver }
        public GameState State { get; private set; } = GameState.Menu;

        private PlayerShip player;
        private WorldBounds bounds;
        private TextMesh scoreText;
        private TextMesh messageText;
        private TextMesh menuText;
        private int menuSelection;         // index within the current menu
        private GameState previousState;   // where Settings exits back to
        private int settingsSelection;     // index within the settings submenu
        private string[] menuItems = { "Start Game", "Settings", "Exit" };
        private string[] settingsItems = { "Co-ordinates", "Asteroids" };
        private int coordinateChoice;      // 0 = Cartesian, 1 = Polar
        private int asteroidChoice;        // 0 = Passthrough, 1 = Collision
        private int waveNumber;
        private float nextUfoCheck;

        static bool UpPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            return kb.upArrowKey.wasPressedThisFrame;
        }

        static bool DownPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            return kb.downArrowKey.wasPressedThisFrame;
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            bounds = FindAnyObjectByType<WorldBounds>();
            if (bounds == null)
            {
                bounds = Camera.main.gameObject.AddComponent<WorldBounds>();
            }

            CreateAsteroidPrefab();
            CreateProjectilePrefab();
            CreateEnemyProjectilePrefab();
            CreateUfoPrefab();
            CreateArenaRing();
        }

        void Start()
        {
            CreatePlayer();
            BuildHud();
            gameObject.AddComponent<CalibrationManager>(); // Dome calibration overlays (keys 1/2)

            PlayerShip.OnDeath += HandlePlayerDeath;

            State = GameState.Menu;
            menuSelection = 0;
            messageText.text = string.Empty;
            RenderMainMenu();
        }

        static bool EnterPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            return kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
        }

        void Update()
        {
            // Hidden god-mode toggle; color handled by PlayerShip.UpdateBlink.
            if (Keyboard.current != null && Keyboard.current.digit0Key.wasPressedThisFrame)
            {
                GameSettings.GodMode = !GameSettings.GodMode;
                Debug.Log($"[Kessler] God mode {(GameSettings.GodMode ? "ON" : "OFF")}");
            }

            switch (State)
            {
                case GameState.Menu:
                    UpdateMainMenu();
                    break;

                case GameState.Settings:
                    UpdateSettingsMenu();
                    break;

                case GameState.Playing:
                    if (menuText != null && menuText.text.Length > 0) menuText.text = string.Empty;
                    UpdatePlaying();
                    break;

                case GameState.GameOver:
                    UpdateGameOverMenu();
                    break;
            }
        }

        void UpdateMainMenu()
        {
            if (DownPressed()) menuSelection = (menuSelection + 1) % menuItems.Length;
            if (UpPressed()) menuSelection = (menuSelection - 1 + menuItems.Length) % menuItems.Length;

            if (EnterPressed())
            {
                if (menuSelection == 0) StartNewGame();
                else if (menuSelection == 1) { State = GameState.Settings; settingsSelection = 0; RenderSettingsMenu(); }
                else Application.Quit();
            }

            RenderMainMenu();
        }
        void UpdateGameOverMenu()
        {
            if (DownPressed()) menuSelection = (menuSelection + 1) % menuItems.Length;
            if (UpPressed()) menuSelection = (menuSelection - 1 + menuItems.Length) % menuItems.Length;

            if (EnterPressed())
            {
                if (menuSelection == 0) StartNewGame();
                else if (menuSelection == 1) { previousState = State; State = GameState.Settings; settingsSelection = 0; RenderSettingsMenu(); }
                else Application.Quit();
            }

            RenderMainMenu(keepMessage: true);
        }

        // keepMessage: at GameOver, keep the GAME OVER / score text above the menu.
        void RenderMainMenu(bool keepMessage = false)
        {
            var sb = new System.Text.StringBuilder();
            if (!keepMessage) sb.Append("KESSLER\n\n");
            for (int i = 0; i < menuItems.Length; i++)
            {
                sb.Append(i == menuSelection ? "> " : "  ");
                sb.Append(menuItems[i]);
                sb.Append('\n');
            }
            menuText.text = sb.ToString();
            if (!keepMessage) messageText.text = string.Empty;
        }

        void UpdateSettingsMenu()
        {
            if (DownPressed()) settingsSelection = (settingsSelection + 1) % settingsItems.Length;
            if (UpPressed()) settingsSelection = (settingsSelection - 1 + settingsItems.Length) % settingsItems.Length;

            if (EscPressed() || kbBackspace())
            {
                if (previousState == GameState.GameOver)
                {
                    State = GameState.GameOver; menuSelection = 0;
                    RenderMainMenu(keepMessage: true);
                }
                else
                {
                    State = GameState.Menu; menuSelection = 1;
                    RenderMainMenu(); // restores KESSLER title + menu
                }
                return;
            }

            if (EnterPressed())
            {
                if (settingsSelection == 0)
                {
                    // Cycle Cartesian -> Polar -> Cartesian.
                    coordinateChoice = (coordinateChoice + 1) % 2;
                    GameSettings.Movement = coordinateChoice == 0
                        ? GameSettings.MovementMode.Cartesian
                        : GameSettings.MovementMode.Polar;
                }
                else
                {
                    // Cycle Passthrough -> Collision -> Passthrough.
                    asteroidChoice = (asteroidChoice + 1) % 2;
                    GameSettings.Asteroids = asteroidChoice == 0
                        ? GameSettings.AsteroidMode.Passthrough
                        : GameSettings.AsteroidMode.Collision;
                }
            }

            RenderSettingsMenu();
        }

        static bool kbBackspace()
        {
            var kb = Keyboard.current;
            return kb != null && kb.backspaceKey.wasPressedThisFrame;
        }

        static bool EscPressed()
        {
            var kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
        }

        void RenderSettingsMenu()
        {
            string coord = coordinateChoice == 0 ? "Cartesian" : "Polar";
            string ast = asteroidChoice == 0 ? "Passthrough" : "Collision";
            var sb = new System.Text.StringBuilder("SETTINGS\n\n");
            sb.Append(settingsSelection == 0 ? "> " : "  ");
            sb.Append($"Co-ordinates: {coord}\n");
            sb.Append(settingsSelection == 1 ? "> " : "  ");
            sb.Append($"Asteroids: {ast}\n");
            sb.Append("\nENTER to change, BACKSPACE to go back");
            menuText.text = sb.ToString();
            messageText.text = string.Empty;
        }

        private bool waveSpawnInFlight;

        void UpdatePlaying()
        {
            // Next wave starts only when the screen is truly clear of rocks.
            // A live counter drifts during splits (parent hits 0 while two
            // children still fly), which used to launch overlapping waves.
            if (CountLiveAsteroids() == 0 && !waveSpawnInFlight
                && player != null && player.gameObject.activeInHierarchy)
            {
                StartCoroutine(SpawnNextWave());
            }

            if (Time.time >= nextUfoCheck)
            {
                nextUfoCheck = Time.time + 1f;
                if (FindAnyObjectByType<EnemyUfo>() == null && Random.value < ufoSpawnChancePerSecond)
                {
                    SpawnUfo();
                }
            }

            scoreText.text = $"SCORE {Score:D6}    LIVES {Lives}";
        }

        public void StartNewGame()
        {
            StopAllCoroutines();
            waveSpawnInFlight = false; // old chain may have been killed mid-flight
            Score = 0;
            Lives = startingLives;
            waveNumber = 1;
            State = GameState.Playing;
            messageText.text = string.Empty;
            menuText.text = string.Empty; // hide menu during gameplay

            // Clear live actors WITHOUT touching the runtime prefabs themselves:
            // instantiating a destroyed prefab causes MissingReferenceException.
            void ClearSceneObjects<T>() where T : Component
            {
                foreach (var c in FindObjectsByType<T>(FindObjectsInactive.Include))
                {
                    if (c == null) continue;
                    var go = c.gameObject;
                    if (go != asteroidPrefab && go != ProjectilePrefab
                        && go != EnemyProjectilePrefab && go != ufoPrefab)
                        Destroy(go);
                }
            }
            ClearSceneObjects<Asteroid>();
            ClearSceneObjects<Projectile>();
            ClearSceneObjects<EnemyUfo>();

            player.Respawn();
            StartCoroutine(SpawnNextWave());
        }

        IEnumerator SpawnNextWave()
        {
            waveSpawnInFlight = true;
            waveNumber++;

            yield return new WaitForSeconds(interWaveDelay);

            int count = startingAsteroids + asteroidsPerWave * (waveNumber - 1);
            for (int i = 0; i < count; i++)
            {
                SpawnAsteroid(3);
                yield return new WaitForSeconds(0.15f);
            }
            waveSpawnInFlight = false;
        }

        int CountLiveAsteroids()
        {
            int n = 0;
            foreach (var a in FindObjectsByType<Asteroid>(FindObjectsInactive.Exclude))
                if (a != null && a.gameObject != asteroidPrefab) n++;
            return n;
        }

        void SpawnAsteroid(int size)
        {
            Vector2 pos;
            int attempts = 0;
            do
            {
                pos = bounds.RandomEdgePosition();
                attempts++;
            } while (player != null && player.gameObject.activeInHierarchy
                     && Vector2.Distance(pos, player.transform.position) < 5f
                     && attempts < 20);

            var go = Instantiate(asteroidPrefab, pos, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            go.SetActive(true);
            go.GetComponent<Asteroid>().ApplySize(size);
        }

        void SpawnUfo()
        {
            var he = bounds.HalfExtents;
            float side = Random.value < 0.5f ? -1f : 1f;
            var go = Instantiate(ufoPrefab,
                new Vector3(side * (he.x + 1f), Random.Range(-he.y * 0.6f, he.y * 0.6f), 0f),
                Quaternion.identity);
            go.SetActive(true);
        }

        // --- Runtime prefab construction ---

        void CreateAsteroidPrefab()
        {
            var go = new GameObject("AsteroidPrefab");
            // Tag intentionally omitted: runtime creation avoids TagManager registration entirely.
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 0;
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<CircleCollider2D>().isTrigger = true;
            go.AddComponent<CircularWrap>();
            go.AddComponent<Asteroid>();
            DontDestroyOnLoad(go);
            go.SetActive(false);
            asteroidPrefab = go;
        }

        void CreateProjectilePrefab()
        {
            var go = new GameObject("ProjectilePrefab");
            // No custom tag; Projectile component marks this prefab.
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = MakeDotSprite(16, Color.yellow, 2);
            go.transform.localScale = Vector2.one * 0.09f; // 0.3x of the previous 0.3-unit dot
            sr.sortingOrder = 3;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.linearDamping = 0f;
            go.AddComponent<CircleCollider2D>().isTrigger = true;
            go.AddComponent<CircularWrap>();
            go.AddComponent<Projectile>();
            DontDestroyOnLoad(go);
            go.SetActive(false);
            ProjectilePrefab = go;
        }

        void CreateEnemyProjectilePrefab()
        {
            var go = new GameObject("EnemyProjectilePrefab");
            // No custom tag; Projectile.Hostile marks hostile shots.
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = MakeDotSprite(16, new Color(1f, 0.4f, 0.3f), 2);
            go.transform.localScale = Vector2.one * 0.3f;
            sr.sortingOrder = 3;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.linearDamping = 0f;
            go.AddComponent<CircleCollider2D>().isTrigger = true;
            go.AddComponent<CircularWrap>();
            go.AddComponent<Projectile>();
            DontDestroyOnLoad(go);
            go.SetActive(false);
            EnemyProjectilePrefab = go;
        }

        void CreateUfoPrefab()
        {
            var go = new GameObject("UfoPrefab");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AsteroidShape.CreateIrregularCircleSprite(8, 0.05f, 28f, 2.5f, new Color(1f, 0.35f, 0.35f));
            sr.sortingOrder = 1;
            go.transform.localScale = new Vector3(0.55f, 0.3f, 1f); // squashed disc look
            go.AddComponent<Rigidbody2D>();
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.4f;
            go.AddComponent<CircularWrap>();
            go.AddComponent<EnemyUfo>();
            DontDestroyOnLoad(go);
            go.SetActive(false);
            ufoPrefab = go;
        }

        void CreateArenaRing()
        {
            // Thin ring sprite scaled up to the arena rim, marking the wrap edge.
            var go = new GameObject("ArenaRing");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = MakeRingSprite(512, 1.5f); // 512px texture, 1.5px line -> hairline at screen scale
            sr.color = new Color(0.4f, 0.6f, 0.95f, 0.5f);
            sr.sortingOrder = 1;
            // No inflation: sit exactly on the arena rim so the ring reads as the very edge.
            float diameter = bounds.ArenaRadius * 2f;
            go.transform.localScale = new Vector3(diameter, diameter, 1f);
            DontDestroyOnLoad(go);
        }

        // White ring sprite with a thin circular band; colored by the renderer.
        static Sprite MakeRingSprite(int res, float halfThicknessPx)
        {
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            var pixels = new Color[res * res];
            float c = (res - 1) * 0.5f;
            float rim = c - halfThicknessPx; // band centered right at the texture edge
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(halfThicknessPx - Mathf.Abs(d - rim) + 0.5f);
                    pixels[y * res + x] = new Color(1f, 1f, 1f, alpha);
                }
            tex.SetPixels(pixels);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
        }

        void CreatePlayer()
        {
            var go = new GameObject("PlayerShip");
            // "Player" is a built-in Unity tag; safe to set.

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AsteroidShape.CreateTriangleShipSprite(64, 2.5f, Color.white);
            sr.sortingOrder = 2;
            go.transform.localScale = Vector3.one * 0.35f; // smaller ship, roomier arena

            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.linearDamping = 0f;
            body.rotation = 90f; // nose up

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.32f * 0.35f; // match the visual shrink

            go.AddComponent<CircularWrap>();
            player = go.AddComponent<PlayerShip>();
            player.transform.position = Vector2.zero;
        }

        static Sprite MakeDotSprite(int res, Color color, int inset)
        {
            var t = new Texture2D(res, res, TextureFormat.RGBA32, false);
            var pixels = new Color[res * res];
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float dx = x - res / 2f + 0.5f;
                    float dy = y - res / 2f + 0.5f;
                    pixels[y * res + x] = dx * dx + dy * dy <= (res / 2f - inset) * (res / 2f - inset) ? color : new Color(0, 0, 0, 0);
                }
            t.SetPixels(pixels);
            t.Apply();
            // Pivot is normalized (0-1): 0.5,0.5 = center.
            return Sprite.Create(t, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), res);
        }

        // --- HUD ---

        void BuildHud()
        {
            // HUD is drawn as TextMesh quads parented to the camera: camera-canvas
            // render objects are ignored by URP's 2D renderer, so a Canvas never
            // gets fisheye-warped — TextMesh quads do, exactly like sprites.
            var hud = new GameObject("HUD");
            hud.transform.SetParent(Camera.main.transform, false);

            // "SCORE xxx   LIVES n" as one centered string along the bottom.
            scoreText = MakeTextMesh(hud.transform, "Score", 2.5f, TextAnchor.MiddleCenter,
                                     new Vector2(0f, -0.82f));
            // GAME OVER / score text sits a little below center.
            messageText = MakeTextMesh(hud.transform, "Message", 2.0f, TextAnchor.MiddleCenter,
                                       new Vector2(0f, -0.15f));
            messageText.text = string.Empty;
            // Menu lines render slightly above center so the score line stays clear.
            menuText = MakeTextMesh(hud.transform, "Menu", 2.0f, TextAnchor.MiddleCenter,
                                    new Vector2(0f, -0.4f));
        }

        static Font uiFont;

        TextMesh MakeTextMesh(Transform parent, string name, float worldHeight, TextAnchor alignment,
                              Vector2? screenPos01 = null)
        {
            uiFont ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<TextMesh>();
            t.font = uiFont;
            t.fontSize = 64;
            t.alignment = alignment switch {
                TextAnchor.MiddleLeft => TextAlignment.Left,
                TextAnchor.MiddleRight => TextAlignment.Right,
                _ => TextAlignment.Center
            };
            t.characterSize = 0.09f;
            t.color = Color.white;
            t.anchor = alignment; // TextMesh.anchor takes TextAnchor

            // Place in camera-local space so the text sticks to the screen.
            float ortho = Camera.main != null ? Camera.main.orthographicSize : 7.2f;
            Vector3 pos = screenPos01.HasValue
                ? ScreenLocalPositionFrom01(screenPos01.Value, ortho)
                : ScreenLocalPosition(alignment, ortho);
            t.transform.localPosition = pos;
            // Uniform scale = desired world height / native glyph height.
            float textHeight = t.fontSize * t.characterSize;
            t.transform.localScale = Vector3.one * (worldHeight / textHeight);
            return t;
        }

        // screenPos01: x in [-1 bottom-left .. 1 right] of half-width,
        // y likewise; (0,0) = center. z=11 is in front of the camera near clip.
        static Vector3 ScreenLocalPositionFrom01(Vector2 p01, float ortho)
        {
            float halfW = ortho;
            var cam = Camera.main;
            if (cam != null) halfW = ortho * cam.aspect;
            return new Vector3(p01.x * halfW, p01.y * ortho, 11f);
        }

        static Vector3 ScreenLocalPosition(TextAnchor alignment, float ortho)
        {
            float halfW = ortho;
            var cam = Camera.main;
            if (cam != null) halfW = ortho * cam.aspect;

            Vector2 pos;
            switch (alignment)
            {
                case TextAnchor.MiddleLeft:
                    pos = new Vector2(-halfW + 1f, ortho - 1f); break;
                case TextAnchor.MiddleRight:
                    pos = new Vector2(1f, -ortho + 1f); break; // default: near bottom
                case TextAnchor.MiddleCenter:
                default:
                    pos = new Vector2(0f, -ortho * 0.45f); break; // messages halfway down
            }
            return new Vector3(pos.x, pos.y, 11f);
        }

        // --- Callbacks ---

        internal void NotifyAsteroidDestroyed(int size)
        {
            // Score only; wave progress is derived from live objects, not a counter.
            Score += size switch { 3 => largeScore, 2 => mediumScore, _ => smallScore };
        }

        internal void NotifyUfoKilled()
        {
            Score += ufoScore;
        }

        void HandlePlayerDeath()
        {
            Lives--;
            if (Lives <= 0)
            {
                State = GameState.GameOver;
                // Show score, then menu above it (no "Press ENTER" prompt).
                messageText.text = $"GAME OVER\n\nSCORE {Score:D6}";
                menuSelection = 0;
                RenderMainMenu(keepMessage: true); // menu appears above the GAME OVER score
            }
            else
            {
                Invoke(nameof(RespawnAfterDelay), 1.5f);
            }
        }

        void RespawnAfterDelay()
        {
            if (State == GameState.Playing && player != null)
            {
                player.Respawn();
            }
        }
    }
}



