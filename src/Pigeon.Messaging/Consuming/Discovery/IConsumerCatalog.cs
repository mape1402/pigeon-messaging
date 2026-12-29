namespace Pigeon.Messaging.Consuming.Discovery
{
    /// <summary>
    /// Exposes handlers discovered from the host's configured consumer assemblies.
    /// </summary>
    public interface IConsumerCatalog
    {
        /// <summary>
        /// Returns a snapshot of the registered consumer handlers.
        /// </summary>
        IReadOnlyList<ConsumerDescriptor> GetConsumers();
    }
}
