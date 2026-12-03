using UnityEngine;

using System;
using System.Collections.Generic;

using BBUnity.UI.Transitions;

using BBUnity.UI.Controllers;
namespace BBUnity.UI {

    /// <summary>
    /// Generic "named set of UIScreens, one active at a time" controller — the reusable building
    /// block behind both UIMainMenuController (splash/menu/settings) and, later, UIGameMenuController
    /// (in-game map/options). Concrete subclasses only need to add whatever domain-specific
    /// behavior they need on top (e.g. UIMainMenuController's TransitionToGameplay()); switching
    /// between named screens, and how that switch animates, lives here once.
    /// </summary>
    [AddComponentMenu("BBUnity/UI/UI Screen Controller")]
    public class UIScreenController : MonoBehaviour {

        private static readonly BBUnity.Diagnostics.LogChannel Channel = new BBUnity.Diagnostics.LogChannel("UI");

        [SerializeField]
        private List<UIScreenEntry> _screens = new List<UIScreenEntry>();

        [SerializeReference, Tooltip("Used by ShowScreen(name) overloads that don't specify a transition explicitly.")]
        private UIScreenTransition _defaultTransition = new UIInstantScreenTransition();

        private UIScreen _current;

        public UIScreen CurrentScreen {
            get { return _current; }
        }

        public UIScreen GetScreen(string name) {
            foreach (UIScreenEntry entry in _screens) {
                if (entry.Name == name) { return entry.Screen; }
            }

            Game.Log.Warning(Channel, "UIScreenController on '{0}' has no screen named '{1}'.", gameObject.name, name);
            return null;
        }

        public void ShowScreen(string name, Action onComplete = null) {
            ShowScreen(name, _defaultTransition, onComplete);
        }

        public void ShowScreen(string name, UIScreenTransition transition, Action onComplete = null) {
            UIScreen target = GetScreen(name);
            if (target == null) { return; }

            UIScreen previous = _current;
            _current = target;

            transition.Play(previous, target, onComplete);
        }
    }
}
