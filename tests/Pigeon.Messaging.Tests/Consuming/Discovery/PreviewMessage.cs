#if NET10_0
namespace Pigeon.Messaging.Tests.Consuming.Discovery;

/// <summary>
/// Provides a simple payload contract for schema and sample tests.
/// </summary>
public sealed class PreviewMessage
{
    /// <summary>
    /// Gets or sets the order identifier.
    /// </summary>
    public string OrderId { get; set; }

    /// <summary>
    /// Gets or sets the order quantity.
    /// </summary>
    public int Quantity { get; set; }
}
#endif
