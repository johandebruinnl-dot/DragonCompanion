using System.Collections;
using System.IO;
using Unity.AI.Navigation;
using UnityEngine;

namespace DragonCompanion
{
    /// <summary>
    /// Scene entry point. Builds the world once (environment, Mother Island, NavMesh), then runs the
    /// title → starter selection → play flow. Command-line switches:
    ///   -autotest [-shotdir path]   run the scripted gameplay test, write screenshots + report, quit
    ///   -artshots [-shotdir path]   capture art review screenshots, quit
    ///   -savedir path               use a separate save folder (keeps tests away from real saves)
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        public GameSession Session { get; private set; }
        public UIRoot Ui { get; private set; }
        public CameraRig Cam { get; private set; }
        public TitleScreen Title { get; private set; }
        public StarterSelectScreen Starter { get; private set; }
        public IslandBuildResult Island { get; private set; }
        public bool WorldReady { get; private set; }

        public static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        public static bool HasArg(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

        void Awake()
        {
            Instance = this;
            GameEvents.Reset();
            Interactable.All.Clear();
        }

        IEnumerator Start()
        {
            bool mobile = Application.isMobilePlatform;
            Application.targetFrameRate = mobile ? 60 : 120;
            QualitySettings.vSyncCount = mobile ? 0 : 1;
            GameData.LoadAll();

            var saves = new SaveService(Arg("-savedir"));
            var settings = saves.LoadSettings();

            var world = new GameObject("World").transform;
            EnvironmentBuilder.Build(world, mobile);
            Island = IslandBuilder.Build(world);
            Island.ScaleChart.SetActive(settings.showScaleChart);
            var surface = Island.Root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = (1 << IslandBuilder.GroundLayer) | (1 << IslandBuilder.ObstacleLayer) | (1 << IslandBuilder.BoundaryLayer);
            surface.BuildNavMesh();

            Cam = CameraRig.Create(mobile);
            Cam.Distance = Mathf.Clamp(settings.cameraZoom, Cam.MinDistance, Cam.MaxDistance);
            gameObject.AddComponent<InputAdapter>();
            var audio = AudioDirector.Create(settings);
            audio.AddEmitter("Fountain", new Vector3(0, 1f, 0));
            foreach (var w in IslandBuilder.WaterfallPoints) audio.AddEmitter("Waterfall", w);

            Ui = UIRoot.Create();
            Session = gameObject.AddComponent<GameSession>();
            Session.Init(Island, Cam, Ui, audio, saves, settings);
            Ui.BindSession(Session);

            Title = Ui.ScreenLayer.gameObject.AddComponent<TitleScreen>();
            Title.Build(Ui.ScreenLayer);
            Title.OnNewGame = () => StartCoroutine(NewGameFlow());
            Title.OnContinue = () => StartCoroutine(ContinueFlow());
            Title.OnQuit = () => Application.Quit();
            Starter = Ui.ScreenLayer.gameObject.AddComponent<StarterSelectScreen>();
            Starter.Build(Ui.ScreenLayer, Cam);
            Starter.OnChosen = el => StartCoroutine(BeginWithDragon(el));
            Starter.OnBack = () => { Starter.Hide(); ShowTitle(); };

            WorldReady = true;
            yield return null;

            if (HasArg("-autotest")) { gameObject.AddComponent<AutoTest>(); yield break; }
            if (HasArg("-artshots")) { gameObject.AddComponent<AutoTest>().ArtOnly = true; yield break; }
            ShowTitle();
            Ui.Fader.SetAlpha(1f);
            yield return Ui.Fader.FadeTo(0f, 1.2f);
        }

        public void ShowTitle()
        {
            Session.EndSession();
            Ui.SetGameplayVisible(false);
            Ui.ModalScreenOpen = true;
            Cam.Target = null;
            Cam.SetOverride(new Vector3(-4f, 2f, 4f), 72f, 34f, 200f, 4f);
            Cam.SnapTo(new Vector3(-4f, 2f, 4f));
            Title.Show(Session.Saves.HasSave);
            Session.Audio.SetMusic(MusicState.Exploration, true);
        }

        public IEnumerator NewGameFlow()
        {
            yield return Ui.Fader.FadeTo(1f, 0.4f);
            Title.Hide();
            Starter.Show();
            yield return Ui.Fader.FadeTo(0f, 0.4f);
        }

        public IEnumerator BeginWithDragon(ElementId element)
        {
            yield return Ui.Fader.FadeTo(1f, 0.5f);
            Starter.Hide();
            Cam.ClearOverride();
            Session.StartNew(element);
            Ui.ModalScreenOpen = false;
            Ui.SetGameplayVisible(true);
            yield return Ui.Fader.FadeTo(0f, 0.7f);
        }

        public IEnumerator ContinueFlow()
        {
            var save = Session.Saves.Load();
            if (save == null) { GameEvents.RaiseNotice("No saved game found.", NoticeKind.Warning); yield break; }
            yield return Ui.Fader.FadeTo(1f, 0.4f);
            Title.Hide();
            Cam.ClearOverride();
            Session.Continue(save);
            Ui.ModalScreenOpen = false;
            Ui.SetGameplayVisible(true);
            yield return Ui.Fader.FadeTo(0f, 0.6f);
        }

        public void ReturnToTitle()
        {
            Session.SaveNow();
            StartCoroutine(ReturnRoutine());
        }

        IEnumerator ReturnRoutine()
        {
            yield return Ui.Fader.FadeTo(1f, 0.4f);
            ShowTitle();
            yield return Ui.Fader.FadeTo(0f, 0.6f);
        }
    }
}
