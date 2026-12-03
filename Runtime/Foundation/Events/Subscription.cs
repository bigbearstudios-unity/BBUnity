using System;

namespace BBUnity.Events {
    /// <summary>
    /// A handle to one subscription. Ending the lifetime it was made with removes it; <see cref="Dispose"/> removes it
    /// early. Disposing twice, or after the lifetime ended, is harmless.
    /// </summary>
    public readonly struct Subscription : IDisposable {

        private readonly IEventChannel _channel;
        private readonly int _id;

        internal Subscription(IEventChannel channel, int id) {
            _channel = channel;
            _id = id;
        }

        /// <summary>True while the handler is still subscribed.</summary>
        public bool IsActive => _channel != null && _channel.IsSubscribed(_id);

        public void Dispose() {
            _channel?.Remove(_id);
        }
    }
}
