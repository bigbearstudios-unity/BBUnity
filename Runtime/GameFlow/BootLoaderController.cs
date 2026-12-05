using UnityEngine;
using UnityEngine.SceneManagement;

using System.Collections.Generic;

using BBUnity.Support.Scenes;
namespace BBUnity.GameFlow {

    /// <summary>
    /// The first thing guaranteed to be running regardless of which scene the game is started
    /// from. EnsureLoaded (a RuntimeInitializeOnLoadMethod hook, so it runs before any scene's
    /// own Awake calls) always guarantees the OnBoot scene is loaded — and, if the scene actually
    /// being entered isn't part of the OnBoot/MainMenu/Gameplay chain itself (e.g. a developer
    /// pressed Play with a Level/combat scene open directly in the Editor), also guarantees
    /// Gameplay's persistent systems (Player, shared UI, ...) exist, so that scene isn't missing
    /// everything it depends on. MainMenu is deliberately skipped in that case — testing a Level
    /// shouldn't require clicking through a splash screen and main menu first every time. A scene
    /// listed in BootSettings.OtherSessionScenes is a session shell of its own, so Gameplay is not
    /// added to it either.
    /// Nothing is loaded when the Unity Test Runner starts Play, so tests build their own world.
    ///
    /// Once this controller itself wakes up (i.e. the OnBoot scene is actually running), it
    /// async-loads everything in ScenesToLoad additively — this is the normal path MainMenu gets
    /// loaded through when the game starts properly from OnBoot. That only happens when the game was
    /// actually entered at the OnBoot scene: entering at a Level (or Gameplay) scene loads OnBoot too,
    /// but must not then pile the main menu splash/menu on top of it.
    /// </summary>
    [AddComponentMenu("BBUnity/GameFlow/Boot Loader Controller")]
    public class BootLoaderController : MonoBehaviour {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("GameFlow");

        private const string BootSettingsResourcePath = "BootSettings";

        // Unity's PlayMode test runner starts in a temporary scene with this prefix.
        private const string TestRunnerScenePrefix = "InitTestScene";

        [SerializeField, Tooltip("Scenes async-loaded (additively) as soon as this controller wakes up — MainMenu belongs here.")]
        private List<SceneReference> _scenesToLoad = new List<SceneReference>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureLoaded() {
            if (SceneManager.GetActiveScene().name.StartsWith(TestRunnerScenePrefix, System.StringComparison.Ordinal)) { return; }

            BootSettings settings = Resources.Load<BootSettings>(BootSettingsResourcePath);
            if (settings == null) {
                Game.Log.Error(Channel, "BootLoaderController: no BootSettings asset found — create one at 'Resources/{0}.asset'.", BootSettingsResourcePath);
                return;
            }

            EnsureSceneLoadedImmediate(settings.OnBootScene, "OnBoot Scene");

            string activeSceneName = SceneManager.GetActiveScene().name;
            bool isKnownTierScene = IsScene(settings.OnBootScene, activeSceneName)
                || IsScene(settings.MainMenuScene, activeSceneName)
                || IsScene(settings.GameplayScene, activeSceneName)
                || IsOtherSessionScene(settings, activeSceneName);

            if (!isKnownTierScene) {
                EnsureSceneLoadedImmediate(settings.GameplayScene, "Gameplay Scene");
            }
        }

        // The scene that was active when Play was pressed / the build started — OnBoot itself is
        // only ever loaded additively on top of that. Defaults to true if there are no settings to
        // compare against, which is the original (always load ScenesToLoad) behavior.
        private static bool WasEnteredAtOnBootScene() {
            BootSettings settings = Resources.Load<BootSettings>(BootSettingsResourcePath);
            if (settings == null) { return true; }

            return IsScene(settings.OnBootScene, SceneManager.GetActiveScene().name);
        }

        private static bool IsOtherSessionScene(BootSettings settings, string sceneName) {
            foreach (SceneReference scene in settings.OtherSessionScenes) {
                if (IsScene(scene, sceneName)) { return true; }
            }
            return false;
        }

        private static bool IsScene(SceneReference scene, string sceneName) {
            return scene != null && scene.IsSet && scene.SceneName == sceneName;
        }

        // Deliberately not SceneLoader.Load(): this runs before any scene exists yet, so it needs
        // the synchronous, "fully loaded (Awake included) before returning" guarantee LoadScene
        // gives — SceneLoader's async/skip-if-loaded behavior is for everything after this point.
        private static void EnsureSceneLoadedImmediate(SceneReference scene, string label) {
            if (scene == null || !scene.IsSet) {
                Game.Log.Error(Channel, "BootLoaderController: no {0} configured in BootSettings.", label);
                return;
            }

            if (SceneManager.GetSceneByName(scene.SceneName).isLoaded) { return; }

            SceneManager.LoadScene(scene.SceneName, LoadSceneMode.Additive);
        }

        private void Awake() {
            // The boot scene stays loaded for the whole run, so the game root lives here.
            GameHost.Ensure(gameObject);

            if (!WasEnteredAtOnBootScene()) { return; }

            foreach (SceneReference scene in _scenesToLoad) {
                if (scene == null || !scene.IsSet) {
                    Game.Log.Warning(Channel, "BootLoaderController on '{0}' has a Scenes To Load entry with no scene picked — it will be skipped.", gameObject.name);
                    continue;
                }

                SceneLoader.Load(scene);
            }
        }
    }
}
