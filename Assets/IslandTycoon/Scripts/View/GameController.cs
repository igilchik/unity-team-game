using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IslandTycoon
{
    /// <summary>
    /// Creates the game at runtime in whatever scene is open, so nothing
    /// has to be wired by hand in the editor. Just press Play.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (UnityEngine.Object.FindAnyObjectByType<GameController>() != null) return;
            new GameObject("IslandTycoon").AddComponent<GameController>();
        }
    }

    /// <summary>
    /// SCRUM-15: Home / Island View. Connects the model with the island view and the camera.
    /// The island sits behind the main menu; PLAY hides the menu and shows it.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        public GameModel Model { get; private set; }
        public CameraRig Rig { get; private set; }
        /// <summary>Building whose worker panel is open, -1 = none.</summary>
        public int Selected { get; private set; } = -1;
        /// <summary>Building a worker is being taken from (MOVE pressed), -1 = none.</summary>
        public int TransferFrom { get; private set; } = -1;

        /// <summary>The game waits while the main menu covers it.</summary>
        public bool Paused => MainMenu.Instance != null && MainMenu.Instance.IsOpen;

        Camera _cam;
        WorldView _world;
        HudView _hud;
        NeedsPanel _needs;
        WorkerPanel _workers;
        WaveCompleteView _waveComplete;
        ForecastPanel _forecast;
        UpgradeSuggestionView _suggestion;

        void Awake()
        {
            Model = new GameModel(GameConfig.Load());

            SetupCamera();
            SetupEventSystem();
            Rig = new CameraRig(_cam);

            _world = new GameObject("World").AddComponent<WorldView>();
            _world.transform.SetParent(transform, false);
            _world.Build(this);

            _hud = new GameObject("Hud").AddComponent<HudView>();
            _hud.transform.SetParent(transform, false);
            _hud.Build(Model, StartWave);

            _needs = _hud.gameObject.AddComponent<NeedsPanel>();
            _needs.Build(Model, _hud.Root);

            _workers = _hud.gameObject.AddComponent<WorkerPanel>();
            _workers.Build(Model, _hud.Root, () => Selected, MoveWorker, () => SelectBuilding(-1),
                StartTransfer, () => TransferFrom >= 0);

            // SCRUM-29: forecast of the next wave on the right edge
            _forecast = _hud.gameObject.AddComponent<ForecastPanel>();
            _forecast.Build(Model, _hud.Root);

            // SCRUM-118: upgrade suggestion between waves
            _suggestion = _hud.gameObject.AddComponent<UpgradeSuggestionView>();
            _suggestion.Build(Model, _hud.Root);
            _suggestion.LaterPressed += ReturnToMainView;   // SCRUM-124

            // SCRUM-94: results of the finished wave, above all other HUD panels
            _waveComplete = _hud.gameObject.AddComponent<WaveCompleteView>();
            _waveComplete.Build(Model, _hud.Root);

            MainMenu.PlayPressed += OnPlay;
        }

        void OnDestroy() => MainMenu.PlayPressed -= OnPlay;

        /// <summary>PLAY in the main menu: show the island from its default view.</summary>
        void OnPlay() => Rig.Reset();

        // ------------------------------------------------------------------ commands from the UI

        /// <summary>
        /// SCRUM-124: back to the main island view after LATER: no building panel, no worker move
        /// in progress, the camera shows the whole island; START WAVE and the forecast stay on screen.
        /// </summary>
        public void ReturnToMainView()
        {
            Selected = -1;
            TransferFrom = -1;
            Rig.Reset();
            Model.NotifyChanged();
        }

        /// <summary>The main island view is on screen: no modal, no building panel, no move in progress.</summary>
        public bool InMainView => Selected < 0 && TransferFrom < 0 && !_suggestion.IsOpen && !_waveComplete.IsOpen;

        /// <summary>START WAVE button.</summary>
        public void StartWave() => Model.StartWave();

        /// <summary>
        /// Tap on a building (again = close), -1 closes the worker panel.
        /// After MOVE the tapped building gets the worker of the original one, instantly.
        /// </summary>
        public void SelectBuilding(int need)
        {
            if (Paused) return;
            if (TransferFrom >= 0)
            {
                int from = TransferFrom;
                TransferFrom = -1;
                if (need >= 0 && need != from && Model.TransferWorker(from, need)) Selected = need;
                return;   // any other tap cancels the move
            }
            Selected = need < 0 || Selected == need ? -1 : need;
            if (need >= 0 && _world != null) _world.SeenArea(need);   // SCRUM-129: a tapped new area is no longer new
        }

        /// <summary>MOVE in the worker panel: take a worker out of the selected building.</summary>
        public void StartTransfer()
        {
            if (Selected < 0 || !Model.CanMoveWorkers || Model.Workers(Selected) <= 0) return;
            TransferFrom = Selected;
        }

        /// <summary>- / + in the worker panel for the selected building.</summary>
        public void MoveWorker(int delta)
        {
            if (Selected < 0) return;
            if (delta > 0) Model.PullWorker(Selected);
            else Model.MoveWorker(Selected, -1);
        }

        // ------------------------------------------------------------------ feedback

        /// <summary>Pop-up sprite that rises and fades (e.g. a puff when a worker moves).</summary>
        public void Fx(string sprite, Vector3 pos, float size, float rise)
        {
            if (!isActiveAndEnabled) return;
            StartCoroutine(FxRoutine(sprite, pos, size, rise));
        }

        IEnumerator FxRoutine(string sprite, Vector3 pos, float size, float rise)
        {
            var holder = new GameObject("Fx").transform;
            holder.position = new Vector3(pos.x, pos.y, 0);
            var sr = Art.MakeSprite("Sprite", holder, sprite, 9800);
            Art.FitCenter(sr, size);
            float t = 0, dur = 0.9f;
            while (t < dur && sr != null)
            {
                t += Time.deltaTime;
                float k = t / dur;
                float pop = k < 0.2f ? Mathf.Lerp(0.3f, 1.15f, k / 0.2f) : Mathf.Lerp(1.15f, 1f, (k - 0.2f) / 0.2f);
                holder.localScale = Vector3.one * pop;
                holder.position = new Vector3(pos.x, pos.y + rise * k, 0);
                sr.color = new Color(1, 1, 1, k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f);
                yield return null;
            }
            if (holder != null) Destroy(holder.gameObject);
        }

        void SetupCamera()
        {
            _cam = Camera.main;
            if (_cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                _cam = go.AddComponent<Camera>();
            }
            _cam.orthographic = true;
            _cam.transform.position = new Vector3(0, 0, -10);
            _cam.transform.rotation = Quaternion.identity;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.05f, 0.62f, 0.78f);
            // world sprites receive taps and drags through 2D physics
            if (_cam.GetComponent<Physics2DRaycaster>() == null) _cam.gameObject.AddComponent<Physics2DRaycaster>();
            if (_cam.GetComponent<AudioListener>() == null && UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null)
                _cam.gameObject.AddComponent<AudioListener>();
        }

        static void SetupEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            // new Input System if the project uses it, otherwise the classic module
            var t = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (t != null) go.AddComponent(t);
            else go.AddComponent<StandaloneInputModule>();
        }

        void Update()
        {
            if (Paused) return;
            Rig.Update();
            Model.Tick(Time.deltaTime);
        }
    }
}
