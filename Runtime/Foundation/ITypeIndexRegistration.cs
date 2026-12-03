namespace BBUnity {
    /// <summary>
    /// Implemented only by the generated <c>TypeIndex.g.cs</c> classes. <see cref="Register"/> adds one assembly's
    /// extension point implementations to <see cref="TypeIndex"/>. In a player it runs at startup from a
    /// <c>RuntimeInitializeOnLoadMethod</c> in the generated class; in the editor, outside play mode, the type index
    /// updater runs every registration it finds.
    /// </summary>
    public interface ITypeIndexRegistration {
        void Register();
    }
}
