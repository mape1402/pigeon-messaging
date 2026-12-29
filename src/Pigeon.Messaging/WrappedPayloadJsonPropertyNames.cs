namespace Pigeon.Messaging
{
    internal sealed class WrappedPayloadJsonPropertyNames
    {
        public WrappedPayloadJsonPropertyNames(
            string domain,
            string messageVersion,
            string createdOnUtc,
            string message,
            string metadata,
            string headers = "Headers")
        {
            Domain = domain ?? throw new ArgumentNullException(nameof(domain));
            MessageVersion = messageVersion ?? throw new ArgumentNullException(nameof(messageVersion));
            CreatedOnUtc = createdOnUtc ?? throw new ArgumentNullException(nameof(createdOnUtc));
            Message = message ?? throw new ArgumentNullException(nameof(message));
            Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
            Headers = headers ?? throw new ArgumentNullException(nameof(headers));
        }

        public string Domain { get; }

        public string MessageVersion { get; }

        public string CreatedOnUtc { get; }

        public string Message { get; }

        public string Metadata { get; }

        public string Headers { get; }

        public string[] Required => new[] { Domain, MessageVersion, CreatedOnUtc, Message };
    }
}
