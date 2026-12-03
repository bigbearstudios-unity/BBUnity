# Extending BBUnity

How to add your own kind of behavior (a new resource effector, and later a threshold condition, a state, an AI rule) without changing the package. The worked example below is also a test (`Tests/Statistics/ExtendingExampleTests.cs`), so it is always up to date.

## The idea: data and instance

A behavior is two small classes.

- The **data class** holds the settings, reports bad settings, and says how to make its instance. It is saved in a definition, and every entity that uses the definition shares it, so it never holds anything that changes while the game runs.
- The **instance class** does the work for one owner. It holds the logic and the live state (a timer, a running total). It is plain C#, not saved, and is made when the entity is built.

The base class of the family joins the two: a resource effector's base is `DataItem<ResourceEffectorInstance, ResourceStatistic>`, so the data class has to say how to create its instance. You cannot forget the pairing: it does not compile.

## Adding a resource effector

```csharp
// 1. The data class: settings only.
[Serializable, System.ComponentModel.DisplayName("Drain")]
public sealed class DrainEffector : ResourceEffector {

    [SerializeField, Tooltip("Points lost per second of game time.")]
    private float _perSecond = 1f;

    public DrainEffector() { }
    public DrainEffector(float perSecond) { _perSecond = perSecond; }

    public float PerSecond => _perSecond;

    protected override ResourceEffectorInstance Create(ResourceStatistic resource) {
        return new Instance(this, resource);
    }

    // 2. Say what is wrong with the settings.
    public override void Validate(ItemValidationContext context, List<ValidationIssue> issues) {
        if (_perSecond <= 0f) issues.Add(ValidationIssue.Error("The drain on '" + context.OwnerName + "' must lose more than zero per second.", context.Owner));
    }

    // 3. The instance class: the logic, and anything that changes while the game runs.
    private sealed class Instance : ResourceEffectorInstance {
        private readonly DrainEffector _data;
        public Instance(DrainEffector data, ResourceStatistic resource) : base(resource) { _data = data; }
        public override void Tick(float deltaTime) {
            Resource.Change(-_data._perSecond * deltaTime, StatisticChangeKind.Effect);
        }
    }
}
```

That is all. The type picker finds the class through the type index, with no registration, and offers it in the Regenerating trait's list as "Drain".

## Adding a threshold reaction

A reaction is what happens when a statistic threshold fires (grant a tag, raise an event, refill the resource). Same two classes: the data class (`StatisticThresholdReaction`) and the instance (`StatisticThresholdReactionInstance`). The example is also a test (`ThresholdInstanceTests`).

```csharp
[Serializable]
public sealed class RefillReaction : StatisticThresholdReaction {

    [SerializeField] private float _amount = 50f;

    public RefillReaction() { }
    public RefillReaction(float amount) { _amount = amount; }

    protected override StatisticThresholdReactionInstance Create(ResourceStatistic resource) {
        return new Instance(_amount);
    }

    private sealed class Instance : StatisticThresholdReactionInstance {
        private readonly float _amount;
        public Instance(float amount) { _amount = amount; }

        public override void Reached(in StatisticThresholdContext context) {
            context.Resource.Change(_amount, StatisticChangeKind.Effect);
        }
        // Left and Released are optional: undo what Reached gave (a tag) when the condition stops holding or is reset.
    }
}
```

Override `Problem` on the data class to report a setup mistake ("has no tag") as a validation warning.

## Adding a threshold condition

- **A question about where the resource is now** (below a quarter, at its maximum): the data class holds the settings and makes the instance in `Create`; the instance derives from `LevelConditionInstance` and writes only `Holds()`. The library remembers whether it held and reports "reached" and "left". `BelowFraction` is the model to copy.
- **Anything that gathers state over time** (a window, a counter): derive from `StatisticThresholdCondition` and write an instance deriving from `StatisticThresholdConditionInstance`, with `Evaluate` and, if it gathers anything, `Reset`. `AccumulatedChange` is the model to copy: it keeps its total and window in its instance, so two entities sharing one asset never share a total.

## What BBUnity checks for you

Every behavior item is validated by the package, so you write none of these checks:

- the item has an id (a hidden, permanent id, given when it is added; it is what lets a child definition override it);
- the class is marked `[Serializable]` (each class needs its own mark, derived classes included);
- the class has a constructor with no parameters (the type picker and Unity need it);
- no saved field is a type Unity cannot save (a `Dictionary`, a `HashSet`, an interface without `[SerializeReference]`);
- `Create` does not return null (a clear error names your class if it does).

Your own `Validate` reports bad settings. Messages should name the asset (`context.OwnerName`) and say what to do.

## Rules for your classes

- Keep **settings in the data class** and **state in the instance class**. If a field changes while the game runs, it belongs in the instance.
- A data class needs a public or private parameterless constructor, and fields marked `[SerializeField]`.
- Tick with the time you are given (`deltaTime`), never `Time.deltaTime`, so the item pauses and slows with the game.
- Do not use `UnityEngine.Random` in gameplay code; use the session's random service.
