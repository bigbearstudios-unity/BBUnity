namespace BBUnity.Content {

    /// <summary>
    /// A plain owner of loads, made by <see cref="ContentService.CreateOwner"/>. Use it when the thing that holds the
    /// loads (a screen, a conversation) has no owner type of its own.
    /// </summary>
    public sealed class ContentOwner : IContentOwner {

        private readonly ContentService _service;

        internal ContentOwner(ContentService service, string name, Lifetime lifetime) {
            _service = service;
            Name = name;
            Lifetime = lifetime;
        }

        public string Name { get; }

        public Lifetime Lifetime { get; }

        /// <summary>Gives back everything this owner holds.</summary>
        public void ReleaseAll() {
            _service.ReleaseAll(this);
        }

        public override string ToString() {
            return Name;
        }
    }
}
