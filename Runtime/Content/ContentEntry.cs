using System.Collections.Generic;

namespace BBUnity.Content {

    /// <summary>One asset the service has loaded or is loading, shared by every handle that asked for it.</summary>
    internal sealed class ContentEntry {

        public ContentEntry(ContentAddress address) {
            Address = address;
        }

        public ContentAddress Address { get; }

        public ContentStatus Status { get; set; } = ContentStatus.Pending;

        public UnityEngine.Object Asset { get; set; }

        public string Error { get; set; }

        public List<ContentHandle> Handles { get; } = new List<ContentHandle>();
    }
}
