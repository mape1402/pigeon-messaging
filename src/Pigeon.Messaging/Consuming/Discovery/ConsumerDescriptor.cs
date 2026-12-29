namespace Pigeon.Messaging.Consuming.Discovery
{
    /// <summary>
    /// Describes a discovered consumer handler for display in a host control panel.
    /// </summary>
    public sealed record ConsumerDescriptor(
        string Topic,
        string Version,
        string Subscription,
        string ConsumerType,
        string Method,
        string MessageType,
        Type PayloadType = null);
}
