
using UnityEngine;
using BBUnity.Entities;

namespace BBUnity.Input {

    /// <summary>
    /// The base of an entity's input controllers: an <see cref="IntentSource"/> (so its <see cref="IntentSource.Current"/> intent is what states and movement read). Still exposes _horizontal / _vertical movement as standard,
    /// everything else is left up to the developer.
    ///
    /// Execution order intent: input must be readable before any <see cref="StateController"/>
    /// queries it inside a state's Start()/Update(), and both must run before
    /// <see cref="BBUnity.Statistics.StatisticController"/> resets its statistics — hence
    /// InputController/StateController = 5, StatisticController = 10.
    ///
    /// IMPORTANT: DefaultExecutionOrder is NOT inherited by subclasses. Concrete input
    /// controllers (e.g. UnityPlayerInputController) and state controllers (e.g.
    /// PlayerStateController, EnemyStateController) — the types actually attached to
    /// GameObjects — do not currently redeclare this statistic, so in practice they run in
    /// Unity's default order-0 group rather than at 5/10. Any subclass that needs to honor
    /// this ordering must apply its own [DefaultExecutionOrder] statistic; the value here only
    /// affects components typed exactly as InputController/StateController/StatisticController.
    /// </summary>
    [AddComponentMenu("BBUnity/Input/Input Controller")]
    [DefaultExecutionOrder(5)]
    public class InputController : IntentSource {
        protected float _horizontalMovement = 0.0f;
        protected float _verticalMovement = 0.0f;

        public float HorizontalMovement { get { return _horizontalMovement; } }
        public float VerticalMovement { get { return _verticalMovement; } }

        public bool HasHorizontalMovement { get { return _horizontalMovement != 0.0f; } }
        public bool HasVerticalMovement { get { return _verticalMovement != 0.0f; } }
    }
}