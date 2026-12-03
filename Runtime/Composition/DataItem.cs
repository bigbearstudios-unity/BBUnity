using System;

namespace BBUnity.Composition {

    /// <summary>
    /// The base of a data item that has behavior, such as a regeneration effector or a threshold condition. The item is
    /// <b>data</b>: its settings, its validation and its stable id. It never does the work. It creates an <b>instance</b>
    /// (<typeparamref name="TInstance"/>) for each owner, and the instance holds the logic and everything that changes while the
    /// game runs (a timer, what a damage window has gathered). One data object is shared by every owner of its definition, so
    /// anything it kept would be shared too.
    /// <para>To add a kind of item, write two small classes: a data class that derives from the family's base (itself a
    /// <c>DataItem</c>) and overrides <see cref="Create"/>, and an instance class. The compiler makes the pairing impossible to
    /// forget, because <see cref="Create"/> is abstract. Override <see cref="LayerItem.Validate"/> to report bad settings.</para>
    /// </summary>
    /// <typeparam name="TInstance">What does the work for one owner.</typeparam>
    /// <typeparam name="TContext">What an instance needs to be built from (the resource it acts on, the entity it belongs to).</typeparam>
    [Serializable]
    public abstract class DataItem<TInstance, TContext> : LayerItem where TInstance : class {

        /// <summary>Creates a new instance for one owner. Return a new object every time; never return null.</summary>
        protected abstract TInstance Create(TContext context);

        /// <summary>Creates the instance that does this item's work for one owner. Throws a clear error if <see cref="Create"/> returned null.</summary>
        public TInstance CreateInstance(TContext context) {
            var instance = Create(context);
            if (instance == null) {
                throw new InvalidOperationException(GetType().Name + ".Create returned null. It must return a new " + typeof(TInstance).Name + " for each owner.");
            }
            return instance;
        }
    }
}
