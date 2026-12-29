namespace Pigeon.Messaging.Consuming.Discovery
{
    /// <summary>
    /// Stores descriptors for consumers registered during host configuration.
    /// </summary>
    internal sealed class ConsumerCatalog : IConsumerCatalog
    {
        private readonly List<ConsumerDescriptor> _consumers = new();

        public IReadOnlyList<ConsumerDescriptor> GetConsumers() => _consumers.ToArray();

        internal void Add(ConsumerDescriptor descriptor) => _consumers.Add(descriptor);
    }
}
