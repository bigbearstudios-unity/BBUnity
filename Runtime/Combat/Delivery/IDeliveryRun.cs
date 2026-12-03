namespace BBUnity.Combat.Delivery {

    /// <summary>
    /// A delivery that lasts after the action is used (a beam, a lingering area). The controller that started it keeps it, so a state can stop it
    /// (the entity is staggered, the button is released) and it is stopped when the entity goes.
    /// </summary>
    public interface IDeliveryRun {

        CombatActionDefinition Action { get; }

        bool IsRunning { get; }

        /// <summary>Ends it now (a beam switches off, a zone's effects are removed). Safe to call twice.</summary>
        void Stop();
    }
}
