using UnityEngine;
using BBUnity.Controllers;

namespace BBUnity.GameFlow {

    /// <summary>
    /// The scene component that hosts the <see cref="GameRoot"/>: it creates the root (with the time controller on its own
    /// object) when it wakes, installs it as <c>Game</c>'s root, keeps the pause service tidy each frame and shuts the game
    /// down when it is destroyed. It lives in the boot scene, which stays loaded for the whole run, so nothing needs
    /// <c>DontDestroyOnLoad</c>. The boot loader adds one; a session shell adds one itself if it finds none.
    /// </summary>
    [AddComponentMenu("BBUnity/GameFlow/Game Host")]
    [DefaultExecutionOrder(-10000)]
    public sealed class GameHost : MonoBehaviour {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("GameFlow");

        private GameRoot _root;

        /// <summary>Makes sure a game root exists, adding a host to <paramref name="host"/> if not. Returns true if it added one.</summary>
        public static bool Ensure(GameObject host) {
            if (Game.HasRoot) return false;
            host.AddComponent<GameHost>();
            return true;
        }

        private void Awake() {
            if (Game.HasRoot) {
                Game.Log.Warning(Channel, "GameHost on '{0}': a Game root already exists, so this host does nothing.", name);
                return;
            }

            var time = GetComponent<TimeController>();
            if (time == null) time = gameObject.AddComponent<TimeController>();

            _root = new GameRoot(time);
            Game.Use(_root);
        }

        private void Update() {
            if (_root != null) _root.Pause.Update();
        }

        private void OnDestroy() {
            if (_root == null) return;
            _root.Shutdown();
            if (Game.HasRoot && Game.Root == _root) Game.Reset();
            _root = null;
        }
    }
}
