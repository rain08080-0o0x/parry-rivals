using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ParryRivals
{
    public sealed class ParryGame : MonoBehaviour
    {
        private readonly List<Enemy> _enemies = new List<Enemy>();
        private readonly List<float> _respawnTimes = new List<float>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();

        private PlayerFighter _player;
        private RivalFighter _rival;
        private Fighter _focusOwner;
        private Camera _viewCamera;
        private float _timeRemaining;
        private float _feedRemaining;
        private float _elapsed;
        private string _feedMessage = string.Empty;
        private MatchOutcome _outcome;
        private bool _built;
        private bool _isPlaying;

        private GUIStyle _titleStyle;
        private GUIStyle _scoreStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _centerStyle;
        private GUIStyle _resultStyle;
        private GUIStyle _resultSubStyle;

        public bool IsPlaying => _isPlaying;
        public PlayerFighter Player => _player;
        public RivalFighter Rival => _rival;
        public int LivingEnemyCount => _enemies.Count;

        private void Awake()
        {
            if (FindObjectsOfType<ParryGame>().Length > 1)
            {
                Destroy(gameObject);
                return;
            }

            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 0;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }

        private void Start()
        {
            BuildGame();

            if (HasCommandLineArgument("-smokeTest"))
            {
                StartCoroutine(RunSmokeTest());
            }
        }

        private void Update()
        {
            if (!_built)
            {
                return;
            }

            if (_isPlaying)
            {
                float unscaledDelta = Time.unscaledDeltaTime;
                _elapsed += unscaledDelta;
                _timeRemaining = Mathf.Max(0f, _timeRemaining - unscaledDelta);
                _feedRemaining = Mathf.Max(0f, _feedRemaining - unscaledDelta);
                TickRespawns();

                if (_timeRemaining <= 0f)
                {
                    FinishMatch();
                }
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                Restart();
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            foreach (Material material in _runtimeMaterials)
            {
                if (material != null)
                {
                    Destroy(material);
                }
            }
        }

        public float GetActorDeltaTime(Fighter fighter)
        {
            return _focusOwner == fighter ? Time.unscaledDeltaTime : Time.deltaTime;
        }

        public bool IsFocusOwner(Fighter fighter)
        {
            return _focusOwner == fighter;
        }

        public Material CreateMaterial(Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Standard");
            Material material = new Material(shader)
            {
                color = color
            };
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", smoothness);
            _runtimeMaterials.Add(material);
            return material;
        }

        public void ResolveAttack(Fighter fighter)
        {
            Enemy selected = null;
            float selectedScore = float.MaxValue;

            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null)
                {
                    _enemies.RemoveAt(i);
                    continue;
                }

                if (!enemy.IsAlive)
                {
                    continue;
                }

                Vector3 offset = enemy.transform.position - fighter.transform.position;
                offset.y = 0f;
                float distance = offset.magnitude;
                if (distance > GameConfig.AttackRange)
                {
                    continue;
                }

                float angle = Vector3.Angle(fighter.transform.forward, offset);
                if (angle > GameConfig.AttackArc * 0.5f)
                {
                    continue;
                }

                float score = distance + (angle * 0.012f);
                if (score < selectedScore)
                {
                    selected = enemy;
                    selectedScore = score;
                }
            }

            if (selected != null)
            {
                selected.Kill(fighter);
            }
        }

        public void RegisterParry(Fighter fighter, Enemy attacker)
        {
            if (!_isPlaying)
            {
                return;
            }

            attacker.OnParried();

            if (_focusOwner != null && _focusOwner != fighter)
            {
                _focusOwner.CancelCombo();
            }

            _focusOwner = fighter;
            fighter.BeginCombo();
            Time.timeScale = GameConfig.SlowTimeScale;
            Time.fixedDeltaTime = 0.02f * GameConfig.SlowTimeScale;
            ShowFeed(fighter.IsPlayer ? "PARRY!  YOUR RUSH" : "RIVAL PARRY!", 1.25f);
        }

        public void RegisterFighterHit(Fighter fighter)
        {
            bool lostRush = _focusOwner == fighter;
            fighter.CancelCombo();

            if (lostRush)
            {
                ClearFocus();
            }

            ShowFeed(
                fighter.IsPlayer ? "HIT — RUSH LOST" : "RIVAL WAS HIT",
                1.1f);
        }

        public void RegisterComboExpired(Fighter fighter)
        {
            if (_focusOwner != fighter)
            {
                return;
            }

            ClearFocus();
            ShowFeed(
                fighter.IsPlayer ? "CHAIN BROKEN" : "RIVAL CHAIN BROKEN",
                1.1f);
        }

        public void RegisterComboHit(Fighter fighter)
        {
            if (fighter.Combo.Current > 0 && fighter.Combo.Current % 5 == 0)
            {
                ShowFeed(
                    fighter.IsPlayer
                        ? $"{fighter.Combo.Current} CHAIN!"
                        : $"RIVAL {fighter.Combo.Current} CHAIN",
                    0.7f);
            }
        }

        public void EnemyDefeated(Enemy enemy, Fighter attacker)
        {
            _enemies.Remove(enemy);
            _respawnTimes.Add(Time.unscaledTime + GameConfig.EnemyRespawnDelay);
            SpawnBurst(enemy.transform.position + (Vector3.up * 0.8f), attacker);
        }

        public Enemy FindNearestEnemy(Vector3 position)
        {
            Enemy nearest = null;
            float nearestSqrDistance = float.MaxValue;

            foreach (Enemy enemy in _enemies)
            {
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                float sqrDistance = (enemy.transform.position - position).sqrMagnitude;
                if (sqrDistance < nearestSqrDistance)
                {
                    nearest = enemy;
                    nearestSqrDistance = sqrDistance;
                }
            }

            return nearest;
        }

        public Fighter FindNearestFighter(Vector3 position)
        {
            if (_player == null)
            {
                return _rival;
            }

            if (_rival == null)
            {
                return _player;
            }

            float playerDistance = (_player.transform.position - position).sqrMagnitude;
            float rivalDistance = (_rival.transform.position - position).sqrMagnitude;
            return playerDistance <= rivalDistance ? _player : _rival;
        }

        public static GameObject CreateVisualPrimitive(
            PrimitiveType type,
            string objectName,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = objectName;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = localPosition;
            primitive.transform.localScale = localScale;

            Collider collider = primitive.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }

            return primitive;
        }

        private void BuildGame()
        {
            gameObject.name = "ParryRivalsGame";
            BuildArena();
            BuildFighters();
            BuildCamera();

            for (int i = 0; i < GameConfig.EnemyCount; i++)
            {
                SpawnEnemy(i);
            }

            _timeRemaining = GameConfig.MatchDuration;
            _isPlaying = true;
            _built = true;
            ShowFeed("PARRY AN ATTACK TO START A RUSH", 4f);
        }

        private void BuildArena()
        {
            RenderSettings.ambientLight = new Color(0.24f, 0.28f, 0.34f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.055f, 0.07f, 0.1f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 48f;

            GameObject lightObject = new GameObject("Key Light");
            lightObject.transform.SetParent(transform);
            Light keyLight = lightObject.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.78f, 0.88f, 1f);
            keyLight.intensity = 1.15f;
            keyLight.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            GameObject fillObject = new GameObject("Warm Fill");
            fillObject.transform.SetParent(transform);
            Light fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = new Color(1f, 0.35f, 0.14f);
            fill.intensity = 2.8f;
            fill.range = 22f;
            fillObject.transform.position = new Vector3(0f, 6f, 0f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Arena Floor";
            floor.transform.SetParent(transform);
            floor.transform.position = new Vector3(0f, -0.16f, 0f);
            floor.transform.localScale =
                new Vector3(GameConfig.ArenaRadius, 0.15f, GameConfig.ArenaRadius);
            floor.GetComponent<Renderer>().sharedMaterial =
                CreateMaterial(new Color(0.075f, 0.095f, 0.13f), 0.15f, 0.38f);

            Material wallMaterial =
                CreateMaterial(new Color(0.16f, 0.22f, 0.3f), 0.5f, 0.35f);
            Material accentMaterial =
                CreateMaterial(new Color(0.12f, 0.74f, 0.9f), 0.35f, 0.65f);

            const int wallSegments = 40;
            for (int i = 0; i < wallSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / wallSegments;
                Vector3 position = new Vector3(
                    Mathf.Sin(angle) * GameConfig.ArenaRadius,
                    0.7f,
                    Mathf.Cos(angle) * GameConfig.ArenaRadius);
                GameObject wall = CreateVisualPrimitive(
                    PrimitiveType.Cube,
                    $"Wall {i:00}",
                    transform,
                    position,
                    new Vector3(2.65f, 1.4f, 0.4f));
                wall.transform.rotation = Quaternion.Euler(
                    0f,
                    (angle * Mathf.Rad2Deg),
                    0f);
                wall.GetComponent<Renderer>().sharedMaterial =
                    i % 5 == 0 ? accentMaterial : wallMaterial;
            }

            Material lineMaterial =
                CreateMaterial(new Color(0.1f, 0.55f, 0.7f), 0.2f, 0.8f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                GameObject line = CreateVisualPrimitive(
                    PrimitiveType.Cube,
                    $"Arena Line {i}",
                    transform,
                    new Vector3(0f, 0.015f, 0f),
                    new Vector3(0.08f, 0.025f, GameConfig.ArenaRadius * 1.75f));
                line.transform.rotation = Quaternion.Euler(0f, angle, 0f);
                line.GetComponent<Renderer>().sharedMaterial = lineMaterial;
            }
        }

        private void BuildFighters()
        {
            GameObject playerObject = new GameObject("Player");
            playerObject.transform.SetParent(transform);
            _player = playerObject.AddComponent<PlayerFighter>();
            _player.Initialize(
                this,
                "YOU",
                new Color(0.08f, 0.5f, 0.95f),
                new Vector3(0f, 0f, -4.5f),
                true);

            GameObject rivalObject = new GameObject("Rival");
            rivalObject.transform.SetParent(transform);
            _rival = rivalObject.AddComponent<RivalFighter>();
            _rival.Initialize(
                this,
                "RIVAL",
                new Color(0.95f, 0.28f, 0.08f),
                new Vector3(0f, 0f, 4.5f),
                false);
            _rival.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        private void BuildCamera()
        {
            GameObject cameraObject = new GameObject("Third Person Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(transform);
            _viewCamera = cameraObject.AddComponent<Camera>();
            _viewCamera.fieldOfView = 67f;
            _viewCamera.nearClipPlane = 0.15f;
            _viewCamera.farClipPlane = 75f;
            _viewCamera.backgroundColor = new Color(0.035f, 0.045f, 0.065f);
            cameraObject.AddComponent<AudioListener>();

            ThirdPersonCamera cameraRig = cameraObject.AddComponent<ThirdPersonCamera>();
            cameraRig.Initialize(_player.transform);
            _player.SetCamera(cameraRig);
        }

        private void SpawnEnemy(int variant)
        {
            Vector3 position = FindSpawnPosition();
            GameObject enemyObject = new GameObject($"Enemy {variant:00}");
            enemyObject.transform.SetParent(transform);
            Enemy enemy = enemyObject.AddComponent<Enemy>();
            enemy.Initialize(this, position, variant);
            _enemies.Add(enemy);
        }

        private Vector3 FindSpawnPosition()
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 circle = UnityEngine.Random.insideUnitCircle.normalized *
                                 UnityEngine.Random.Range(6f, 14.5f);
                Vector3 position = new Vector3(circle.x, 0f, circle.y);
                if ((_player == null ||
                     (position - _player.transform.position).sqrMagnitude > 10f) &&
                    (_rival == null ||
                     (position - _rival.transform.position).sqrMagnitude > 10f))
                {
                    return position;
                }
            }

            Vector2 fallback = UnityEngine.Random.insideUnitCircle * 13f;
            return new Vector3(fallback.x, 0f, fallback.y);
        }

        private void TickRespawns()
        {
            for (int i = _respawnTimes.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < _respawnTimes[i])
                {
                    continue;
                }

                _respawnTimes.RemoveAt(i);
                SpawnEnemy(UnityEngine.Random.Range(0, 99));
            }
        }

        private void ClearFocus()
        {
            _focusOwner = null;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }

        private void FinishMatch()
        {
            _isPlaying = false;
            ClearFocus();
            _player.CancelCombo();
            _rival.CancelCombo();
            _outcome = MatchRules.Decide(_player.Combo.Best, _rival.Combo.Best);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Restart()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void SpawnBurst(Vector3 position, Fighter attacker)
        {
            Color color = attacker.IsPlayer
                ? new Color(0.2f, 0.85f, 1f)
                : new Color(1f, 0.36f, 0.12f);

            for (int i = 0; i < 6; i++)
            {
                GameObject fragment = CreateVisualPrimitive(
                    PrimitiveType.Cube,
                    "Slash Fragment",
                    transform,
                    position,
                    Vector3.one * UnityEngine.Random.Range(0.08f, 0.18f));
                fragment.GetComponent<Renderer>().sharedMaterial =
                    CreateMaterial(color, 0.25f, 0.65f);
                SlashFragment piece = fragment.AddComponent<SlashFragment>();
                piece.Initialize(
                    UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(3f, 6f));
            }
        }

        private void ShowFeed(string message, float duration)
        {
            _feedMessage = message;
            _feedRemaining = duration;
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperCenter,
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            _scoreStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                richText = true,
                normal = { textColor = Color.white }
            };
            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 15,
                normal = { textColor = new Color(0.8f, 0.88f, 0.95f) }
            };
            _centerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 25,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.75f, 0.95f, 1f) }
            };
            _resultStyle = new GUIStyle(_centerStyle)
            {
                fontSize = 52
            };
            _resultSubStyle = new GUIStyle(_smallStyle)
            {
                fontSize = 21
            };
        }

        private void OnGUI()
        {
            if (!_built || _player == null || _rival == null)
            {
                return;
            }

            EnsureStyles();

            if (_focusOwner != null)
            {
                Color old = GUI.color;
                GUI.color = _focusOwner.IsPlayer
                    ? new Color(0.05f, 0.55f, 0.95f, 0.09f)
                    : new Color(1f, 0.25f, 0.05f, 0.09f);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = old;
            }

            DrawPanel(new Rect(18f, 18f, 230f, 94f), new Color(0.02f, 0.16f, 0.3f, 0.86f));
            GUI.Label(
                new Rect(18f, 23f, 230f, 84f),
                $"<color=#63DDFF>YOU</color>\nCHAIN  {_player.Combo.Current:00}     BEST  {_player.Combo.Best:00}",
                _scoreStyle);

            DrawPanel(
                new Rect(Screen.width - 248f, 18f, 230f, 94f),
                new Color(0.3f, 0.08f, 0.025f, 0.86f));
            GUI.Label(
                new Rect(Screen.width - 248f, 23f, 230f, 84f),
                $"<color=#FF7540>RIVAL</color>\nCHAIN  {_rival.Combo.Current:00}     BEST  {_rival.Combo.Best:00}",
                _scoreStyle);

            GUI.Label(
                new Rect((Screen.width * 0.5f) - 150f, 18f, 300f, 44f),
                $"{Mathf.CeilToInt(_timeRemaining):00}",
                _titleStyle);

            if (_focusOwner != null)
            {
                float barWidth = 300f;
                float ratio = Mathf.Clamp01(_focusOwner.Combo.Remaining / GameConfig.ComboWindow);
                Rect barBack = new Rect(
                    (Screen.width - barWidth) * 0.5f,
                    65f,
                    barWidth,
                    13f);
                DrawPanel(barBack, new Color(0f, 0f, 0f, 0.7f));
                DrawPanel(
                    new Rect(barBack.x, barBack.y, barBack.width * ratio, barBack.height),
                    _focusOwner.IsPlayer
                        ? new Color(0.15f, 0.8f, 1f, 0.95f)
                        : new Color(1f, 0.28f, 0.08f, 0.95f));
            }

            if (_feedRemaining > 0f)
            {
                GUI.Label(
                    new Rect(0f, Screen.height * 0.22f, Screen.width, 56f),
                    _feedMessage,
                    _centerStyle);
            }

            DrawCrosshair();
            DrawRivalMarker();

            if (_elapsed < 13f && _isPlaying)
            {
                DrawPanel(
                    new Rect((Screen.width * 0.5f) - 280f, Screen.height - 82f, 560f, 54f),
                    new Color(0.02f, 0.035f, 0.055f, 0.82f));
                GUI.Label(
                    new Rect((Screen.width * 0.5f) - 275f, Screen.height - 80f, 550f, 50f),
                    "WASD  MOVE    MOUSE  LOOK    LMB  SLASH    RMB / SPACE  PARRY",
                    _smallStyle);
            }

            if (!_isPlaying)
            {
                DrawResult();
            }
        }

        private void DrawResult()
        {
            DrawPanel(
                new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(0.015f, 0.02f, 0.035f, 0.9f));

            string headline;
            Color color;
            switch (_outcome)
            {
                case MatchOutcome.PlayerWin:
                    headline = "YOU WIN";
                    color = new Color(0.25f, 0.9f, 1f);
                    break;
                case MatchOutcome.RivalWin:
                    headline = "RIVAL WINS";
                    color = new Color(1f, 0.35f, 0.15f);
                    break;
                default:
                    headline = "DRAW";
                    color = Color.white;
                    break;
            }

            Color oldColor = _resultStyle.normal.textColor;
            _resultStyle.normal.textColor = color;
            GUI.Label(
                new Rect(0f, (Screen.height * 0.5f) - 145f, Screen.width, 76f),
                headline,
                _resultStyle);
            _resultStyle.normal.textColor = oldColor;

            GUI.Label(
                new Rect(0f, (Screen.height * 0.5f) - 55f, Screen.width, 100f),
                $"YOUR BEST     {_player.Combo.Best:00}\nRIVAL BEST    {_rival.Combo.Best:00}",
                _resultSubStyle);
            GUI.Label(
                new Rect(0f, (Screen.height * 0.5f) + 82f, Screen.width, 44f),
                "PRESS  R  TO PLAY AGAIN",
                _centerStyle);
        }

        private void DrawCrosshair()
        {
            if (!_isPlaying)
            {
                return;
            }

            Color old = GUI.color;
            GUI.color = new Color(0.8f, 0.95f, 1f, 0.8f);
            float x = Screen.width * 0.5f;
            float y = Screen.height * 0.5f;
            GUI.DrawTexture(new Rect(x - 7f, y - 1f, 14f, 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - 1f, y - 7f, 2f, 14f), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void DrawRivalMarker()
        {
            if (_viewCamera == null || !_isPlaying)
            {
                return;
            }

            Vector3 screen = _viewCamera.WorldToScreenPoint(
                _rival.transform.position + (Vector3.up * 2.35f));
            if (screen.z <= 0f)
            {
                return;
            }

            GUI.Label(
                new Rect(screen.x - 55f, Screen.height - screen.y - 18f, 110f, 28f),
                "RIVAL",
                _smallStyle);
        }

        private static void DrawPanel(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static bool HasCommandLineArgument(string argument)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            foreach (string value in arguments)
            {
                if (string.Equals(value, argument, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private IEnumerator RunSmokeTest()
        {
            yield return null;
            yield return null;

            bool constructionPassed =
                _built &&
                _isPlaying &&
                _player != null &&
                _rival != null &&
                _enemies.Count == GameConfig.EnemyCount &&
                _viewCamera != null;

            bool playerRulesPassed = false;
            bool rivalRulesPassed = false;
            if (constructionPassed)
            {
                Enemy testEnemy = _enemies[0];
                RegisterParry(_player, testEnemy);
                _player.RegisterSlash();
                _player.RegisterSlash();
                playerRulesPassed =
                    _focusOwner == _player &&
                    _player.Combo.IsActive &&
                    _player.Combo.Current == 2 &&
                    Mathf.Approximately(Time.timeScale, GameConfig.SlowTimeScale);
                RegisterFighterHit(_player);
                playerRulesPassed &=
                    _focusOwner == null &&
                    !_player.Combo.IsActive &&
                    _player.Combo.Best == 2 &&
                    Mathf.Approximately(Time.timeScale, 1f);

                RegisterParry(_rival, testEnemy);
                _rival.RegisterSlash();
                rivalRulesPassed =
                    _focusOwner == _rival &&
                    _rival.Combo.IsActive &&
                    _rival.Combo.Current == 1;
                RegisterFighterHit(_rival);
                rivalRulesPassed &=
                    _focusOwner == null &&
                    !_rival.Combo.IsActive &&
                    _rival.Combo.Best == 1;
            }

            bool passed = constructionPassed && playerRulesPassed && rivalRulesPassed;
            if (passed)
            {
                Debug.Log(
                    $"[SMOKE TEST PASS] Player={_player.name}, Rival={_rival.name}, " +
                    $"Enemies={_enemies.Count}, Camera={_viewCamera.name}, " +
                    $"PlayerRules={playerRulesPassed}, RivalRules={rivalRulesPassed}");
                Application.Quit(0);
            }
            else
            {
                Debug.LogError(
                    $"[SMOKE TEST FAIL] Built={_built}, Playing={_isPlaying}, " +
                    $"Enemies={_enemies.Count}, PlayerRules={playerRulesPassed}, " +
                    $"RivalRules={rivalRulesPassed}");
                Application.Quit(2);
            }
        }
    }

    public sealed class SlashFragment : MonoBehaviour
    {
        private Vector3 _velocity;
        private float _lifetime = 0.55f;

        public void Initialize(Vector3 velocity)
        {
            _velocity = velocity;
        }

        private void Update()
        {
            float deltaTime = Time.unscaledDeltaTime;
            _lifetime -= deltaTime;
            _velocity += Vector3.down * (11f * deltaTime);
            transform.position += _velocity * deltaTime;
            transform.Rotate(240f * deltaTime, 180f * deltaTime, 100f * deltaTime);

            if (_lifetime <= 0f)
            {
                Destroy(gameObject);
            }
        }
    }
}
