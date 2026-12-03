using System;

namespace BBUnity.Composition {

    /// <summary>
    /// The base of every trait: an optional capability a definition can have, with its own data and, through the
    /// interfaces it implements, a contract that systems read (<c>definition.Get&lt;IStackable&gt;()</c>). A trait is a plain
    /// serializable class held in a <c>[SerializeReference]</c> list; the editor offers the concrete types through the type
    /// index. A trait needs a parameterless constructor. It is a <see cref="LayerItem"/>: it has a stable id, so a child definition can replace or remove it. New capability means a new class, never a change to core.
    /// <para>Which kind of definition may hold a trait is set by its family (<see cref="EntityTrait"/>, <see cref="ItemTrait"/>)
    /// or by <see cref="TraitForAttribute"/> and <see cref="TraitForAllAttribute"/>.</para>
    /// </summary>
    [ExtensionPoint, Serializable]
    public abstract class Trait : LayerItem {
    }

    /// <summary>The family of traits for item definitions (Stackable, Weighted, Valued, Equippable, Usable).</summary>
    [Serializable]
    public abstract class ItemTrait : Trait {
    }

    /// <summary>The family of traits for entity definitions: anything placed in a world, including a chest or a door.</summary>
    [Serializable]
    public abstract class EntityTrait : Trait {
    }

    /// <summary>The sub-family of entity traits for entities that act and fight (HealthBased, ManaBased, PoiseBased).</summary>
    [Serializable]
    public abstract class CharacterTrait : EntityTrait {
    }
}
