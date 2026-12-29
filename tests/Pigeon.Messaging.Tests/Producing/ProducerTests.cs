namespace Pigeon.Messaging.Tests.Producing
{
    using Microsoft.Extensions.Options;
    using NSubstitute;
    using Pigeon.Messaging.Contracts;
    using Pigeon.Messaging.Outbox;
    using Pigeon.Messaging.Producing;
    using Pigeon.Messaging.Producing.Management;
    using System.Text.Json;
    using System.Transactions;

    public class ProducerTests
    {
        [Fact]
        public void Constructor_Should_Throw_If_Deps_Null()
        {
            var manager = Substitute.For<IProducingManager>();
            var settings = new GlobalSettings { Domain = "test" };
            var interceptors = Enumerable.Empty<IPublishInterceptor>();
            var options = Options.Create(settings);

            Assert.Throws<ArgumentNullException>(() => new Producer(null, manager, options));
            Assert.Throws<ArgumentNullException>(() => new Producer(interceptors, null, options));
            Assert.Throws<ArgumentNullException>(() => new Producer(interceptors, manager, null));
        }

        [Fact]
        public async Task PublishAsync_Should_Call_PublishCore()
        {
            var interceptor = Substitute.For<IPublishInterceptor>();
            var manager = Substitute.For<IProducingManager>();
            var settings = new GlobalSettings { Domain = "test-domain" };
            var options = Options.Create(settings);

            var producer = new Producer(new[] { interceptor }, manager, options);

            await producer.PublishAsync("msg", "topic");

            await interceptor.Received(1).Intercept(Arg.Any<PublishContext>());
            await manager.Received(1).PushAsync(
                Arg.Any<WrappedPayload<string>>(),
                Arg.Is<PublishingRoute>(route =>
                    route.Topic == "topic" &&
                    route.RoutingKey == "topic" &&
                    route.Exchange == string.Empty),
                CancellationToken.None);
        }

        [Fact]
        public async Task PublishAsync_PreservesLegacyPublishCoreOverride()
        {
            var manager = Substitute.For<IProducingManager>();
            var producer = new LegacyProducer(manager);

            await producer.PublishAsync("message", "orders");

            Assert.True(producer.LegacyOverrideCalled);
            await manager.Received(1).PushAsync(
                Arg.Any<WrappedPayload<string>>(), Arg.Any<PublishingRoute>(), CancellationToken.None);
        }

        private sealed class LegacyProducer : Producer
        {
            public bool LegacyOverrideCalled { get; private set; }

            public LegacyProducer(IProducingManager manager)
                : base(Array.Empty<IPublishInterceptor>(), manager,
                    Options.Create(new GlobalSettings { Domain = "test-domain" }))
            {
            }

            protected override ValueTask PublishCore<T>(T message, PublishingRoute route,
                SemanticVersion version, CancellationToken cancellationToken = default)
            {
                LegacyOverrideCalled = true;
                return base.PublishCore(message, route, version, cancellationToken);
            }
        }

        [Fact]
        public async Task PublishAsync_WithMessageFields_CarriesHeadersAndMetadataInWrapper()
        {
            var manager = Substitute.For<IProducingManager>();
            var producer = new Producer(Array.Empty<IPublishInterceptor>(), manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }));

            await producer.PublishAsync(new TestMessage { Text = "hello" }, "orders", new SemanticVersion(1, 0, 0),
                new Dictionary<string, string> { ["x-request-id"] = "123" },
                new Dictionary<string, string> { ["source"] = "panel" });

            await manager.Received(1).PushAsync(
                Arg.Is<WrappedPayload<TestMessage>>(payload =>
                    payload.Headers["x-request-id"] == "123" &&
                    payload.Metadata["source"].ToString() == "panel"),
                Arg.Any<PublishingRoute>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task PublishAsync_Should_Call_Manager_With_Exchange_Route()
        {
            var interceptor = Substitute.For<IPublishInterceptor>();
            var manager = Substitute.For<IProducingManager>();
            var settings = new GlobalSettings { Domain = "test-domain" };
            var options = Options.Create(settings);
            var producer = new Producer(new[] { interceptor }, manager, options);

            await producer.PublishAsync("msg", "events", "user.created", "1.0.0");

            await interceptor.Received(1).Intercept(Arg.Any<PublishContext>());
            await manager.Received(1).PushAsync(
                Arg.Any<WrappedPayload<string>>(),
                Arg.Is<PublishingRoute>(route =>
                    route.Topic == "user.created" &&
                    route.RoutingKey == "user.created" &&
                    route.Exchange == "events"),
                CancellationToken.None);
        }

        [Fact]
        public async Task PublishRawAsync_Should_Call_Manager_Without_Interceptors()
        {
            var interceptor = Substitute.For<IPublishInterceptor>();
            var manager = Substitute.For<IProducingManager>();
            var settings = new GlobalSettings { Domain = "test-domain" };
            var options = Options.Create(settings);
            var producer = new Producer(new[] { interceptor }, manager, options);

            await producer.PublishRawAsync("msg", "topic");

            await interceptor.DidNotReceive().Intercept(Arg.Any<PublishContext>());
            await manager.Received(1).PushRawAsync(
                "msg",
                Arg.Is<PublishingRoute>(route =>
                    route.Topic == "topic" &&
                    route.RoutingKey == "topic" &&
                    route.Exchange == string.Empty),
                CancellationToken.None);
            await manager.DidNotReceive().PushAsync(Arg.Any<WrappedPayload<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task PublishRawAsync_Should_Call_Manager_With_Exchange_Route()
        {
            var interceptor = Substitute.For<IPublishInterceptor>();
            var manager = Substitute.For<IProducingManager>();
            var settings = new GlobalSettings { Domain = "test-domain" };
            var options = Options.Create(settings);
            var producer = new Producer(new[] { interceptor }, manager, options);

            await producer.PublishRawAsync("msg", "events", "user.created");

            await interceptor.DidNotReceive().Intercept(Arg.Any<PublishContext>());
            await manager.Received(1).PushRawAsync(
                "msg",
                Arg.Is<PublishingRoute>(route =>
                    route.Topic == "user.created" &&
                    route.RoutingKey == "user.created" &&
                    route.Exchange == "events"),
                CancellationToken.None);
        }

        [Fact]
        public async Task PublishAsync_Should_Store_Final_Intercepted_Payload_When_Outbox_Enabled()
        {
            var interceptor = Substitute.For<IPublishInterceptor>();
            interceptor
                .Intercept(Arg.Any<PublishContext>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    call.Arg<PublishContext>().AddMetadata("correlationId", "abc");
                    return ValueTask.CompletedTask;
                });

            var manager = Substitute.For<IProducingManager>();
            var storage = new TestOutboxStorage();
            var serializer = new TestSerializer();
            var settings = new GlobalSettings
            {
                Domain = "test-domain",
                Outbox = new OutboxSettings { Enabled = true }
            };
            var producer = new Producer(
                new[] { interceptor },
                manager,
                Options.Create(settings),
                storage,
                new OutboxMessageFactory(serializer));

            await producer.PublishAsync(new TestMessage { Text = "hello" }, "events", "orders.created", "1.0.0");

            await manager.DidNotReceive().PushAsync(
                Arg.Any<WrappedPayload<TestMessage>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());

            var stored = Assert.Single(storage.Messages);
            Assert.Equal(1, storage.SaveChangesCount);
            Assert.False(stored.IsRaw);
            Assert.Equal("events", stored.Exchange);
            Assert.Equal("orders.created", stored.RoutingKey);

            var payload = (WrappedPayload<TestMessage>)serializer.Deserialize(
                stored.Payload,
                Type.GetType(stored.PayloadType, throwOnError: true));

            Assert.Equal("test-domain", payload.Domain);
            Assert.Equal("hello", payload.Message.Text);
            Assert.Equal("abc", payload.Metadata["correlationId"].ToString());
        }

        [Fact]
        public async Task PublishRawAsync_Should_Store_Raw_Payload_When_Outbox_Enabled()
        {
            var manager = Substitute.For<IProducingManager>();
            var storage = new TestOutboxStorage();
            var serializer = new TestSerializer();
            var settings = new GlobalSettings
            {
                Domain = "test-domain",
                Outbox = new OutboxSettings { Enabled = true }
            };
            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(settings),
                storage,
                new OutboxMessageFactory(serializer));

            await producer.PublishRawAsync(new TestMessage { Text = "raw" }, "topic");

            await manager.DidNotReceive().PushRawAsync(
                Arg.Any<TestMessage>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());

            var stored = Assert.Single(storage.Messages);
            Assert.Equal(1, storage.SaveChangesCount);
            Assert.True(stored.IsRaw);
            Assert.Equal("topic", stored.Topic);

            var payload = (TestMessage)serializer.Deserialize(stored.Payload, Type.GetType(stored.PayloadType, throwOnError: true));
            Assert.Equal("raw", payload.Text);
        }

        [Fact]
        public async Task PublishAsync_Should_Suppress_Ambient_Transaction_For_Direct_Publish_By_Default()
        {
            Transaction observedTransaction = null;
            var manager = Substitute.For<IProducingManager>();
            manager
                .PushAsync(Arg.Any<WrappedPayload<string>>(), Arg.Any<PublishingRoute>(), Arg.Any<CancellationToken>())
                .Returns(_ =>
                {
                    observedTransaction = Transaction.Current;
                    return ValueTask.CompletedTask;
                });

            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }));

            using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

            await producer.PublishAsync("msg", "topic");

            Assert.Null(observedTransaction);
            Assert.NotNull(Transaction.Current);

            scope.Complete();
        }

        [Fact]
        public async Task PublishRawAsync_Should_Suppress_Ambient_Transaction_For_Direct_Publish_By_Default()
        {
            Transaction observedTransaction = null;
            var manager = Substitute.For<IProducingManager>();
            manager
                .PushRawAsync("msg", Arg.Any<PublishingRoute>(), Arg.Any<CancellationToken>())
                .Returns(_ =>
                {
                    observedTransaction = Transaction.Current;
                    return ValueTask.CompletedTask;
                });

            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }));

            using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

            await producer.PublishRawAsync("msg", "topic");

            Assert.Null(observedTransaction);
            Assert.NotNull(Transaction.Current);

            scope.Complete();
        }

        [Fact]
        public async Task PublishAsync_Should_Throw_In_Ambient_Transaction_When_Configured()
        {
            var manager = Substitute.For<IProducingManager>();
            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings
                {
                    Domain = "test-domain",
                    Publishing =
                    {
                        AmbientTransactionBehavior = AmbientTransactionPublishBehavior.Throw
                    }
                }));

            using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

            await Assert.ThrowsAsync<InvalidOperationException>(async () => await producer.PublishAsync("msg", "topic"));
            await manager.DidNotReceive().PushAsync(
                Arg.Any<WrappedPayload<string>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());

            scope.Complete();
        }

        [Fact]
        public async Task PublishAsync_Should_Not_Suppress_Ambient_Transaction_When_Outbox_Enabled()
        {
            var manager = Substitute.For<IProducingManager>();
            var storage = new TestOutboxStorage();
            var serializer = new TestSerializer();
            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings
                {
                    Domain = "test-domain",
                    Publishing =
                    {
                        AmbientTransactionBehavior = AmbientTransactionPublishBehavior.Throw
                    },
                    Outbox = new OutboxSettings { Enabled = true }
                }),
                storage,
                new OutboxMessageFactory(serializer));

            using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

            await producer.PublishAsync(new TestMessage { Text = "hello" }, "topic");

            Assert.NotNull(storage.TransactionOnAdd);
            await manager.DidNotReceive().PushAsync(
                Arg.Any<WrappedPayload<TestMessage>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());

            scope.Complete();
        }

        [Fact]
        public async Task PublishAsync_Should_Skip_When_Decision_Interceptor_Skips()
        {
            var manager = Substitute.For<IProducingManager>();
            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }),
                new[] { new FixedPublishDecisionInterceptor(PigeonPublishDecision.Skip) });

            await producer.PublishAsync(new TestMessage { Text = "hello" }, "topic");

            await manager.DidNotReceive().PushAsync(
                Arg.Any<WrappedPayload<TestMessage>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task PublishAsync_Should_Reject_When_Decision_Interceptor_Rejects()
        {
            var manager = Substitute.For<IProducingManager>();
            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }),
                new[] { new FixedPublishDecisionInterceptor(PigeonPublishDecision.Reject, "blocked") });

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await producer.PublishAsync(new TestMessage { Text = "hello" }, "topic"));

            Assert.Equal("blocked", exception.Message);
            await manager.DidNotReceive().PushAsync(
                Arg.Any<WrappedPayload<TestMessage>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task PublishAsync_Should_Use_Outbox_When_Decision_Interceptor_Forces_Outbox()
        {
            var manager = Substitute.For<IProducingManager>();
            var storage = new TestOutboxStorage();
            var serializer = new TestSerializer();
            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }),
                storage,
                new OutboxMessageFactory(serializer),
                new[] { new FixedPublishDecisionInterceptor(PigeonPublishDecision.UseOutbox) });

            await producer.PublishAsync(new TestMessage { Text = "hello" }, "topic");

            await manager.DidNotReceive().PushAsync(
                Arg.Any<WrappedPayload<TestMessage>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());
            Assert.Single(storage.Messages);
        }

        [Fact]
        public async Task PublishAsync_Should_Publish_Now_When_Decision_Interceptor_Forces_Direct_Publish()
        {
            var manager = Substitute.For<IProducingManager>();
            var storage = new TestOutboxStorage();
            var serializer = new TestSerializer();
            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings
                {
                    Domain = "test-domain",
                    Outbox = new OutboxSettings { Enabled = true }
                }),
                storage,
                new OutboxMessageFactory(serializer),
                new[] { new FixedPublishDecisionInterceptor(PigeonPublishDecision.PublishNow) });

            await producer.PublishAsync(new TestMessage { Text = "hello" }, "topic");

            await manager.Received(1).PushAsync(
                Arg.Any<WrappedPayload<TestMessage>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());
            Assert.Empty(storage.Messages);
        }

        [Fact]
        public async Task PublishAsync_Should_Include_Decision_Metadata_In_Wrapped_Payload()
        {
            var manager = Substitute.For<IProducingManager>();
            WrappedPayload<TestMessage> captured = null;
            manager
                .PushAsync(Arg.Any<WrappedPayload<TestMessage>>(), Arg.Any<PublishingRoute>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    captured = call.Arg<WrappedPayload<TestMessage>>();
                    return ValueTask.CompletedTask;
                });

            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }),
                new[] { new MetadataPublishDecisionInterceptor() });

            await producer.PublishAsync(new TestMessage { Text = "hello" }, "topic");

            Assert.NotNull(captured);
            Assert.Equal("corr-1", captured.Metadata["correlation-id"]);
            Assert.Equal(WrappedPayloadJsonPolicyNames.Default, captured.Pigeon.PropertyNamingPolicy);
        }

        [Fact]
        public async Task PublishAsync_Should_Allow_External_Outbox_To_Persist_Envelope_And_Skip_Inline_Publish()
        {
            var manager = Substitute.For<IProducingManager>();
            var serializer = new TestSerializer();
            var envelopeFactory = new PigeonPublishEnvelopeFactory(
                serializer,
                Options.Create(new GlobalSettings { Domain = "test-domain" }));
            var interceptor = new EnvelopePersistingPublishDecisionInterceptor(envelopeFactory);
            var publishInterceptor = Substitute.For<IPublishInterceptor>();
            publishInterceptor
                .Intercept(Arg.Any<PublishContext>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    var context = call.Arg<PublishContext>();
                    context.AddMetadata("tenant", "north");
                    context.CorrelationId = "corr-1";
                    return ValueTask.CompletedTask;
                });
            var producer = new Producer(
                new[] { publishInterceptor },
                manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }),
                new[] { interceptor });

            await producer.PublishAsync(new TestMessage { Text = "hello" }, "events", "orders.created", "1.0.0");

            await manager.DidNotReceive().PushAsync(
                Arg.Any<WrappedPayload<TestMessage>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());

            var envelope = Assert.Single(interceptor.Envelopes);
            Assert.False(envelope.IsRaw);
            Assert.Equal("events", envelope.Exchange);
            Assert.Equal("orders.created", envelope.RoutingKey);
            Assert.Equal("north", envelope.Metadata["tenant"]);
            Assert.Equal("corr-1", envelope.CorrelationId);
        }

        [Fact]
        public async Task PublishAsync_Should_Fail_When_External_Outbox_Persistence_Fails()
        {
            var manager = Substitute.For<IProducingManager>();
            var producer = new Producer(
                Enumerable.Empty<IPublishInterceptor>(),
                manager,
                Options.Create(new GlobalSettings { Domain = "test-domain" }),
                new[] { new ThrowingPublishDecisionInterceptor() });

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                async () => await producer.PublishAsync(new TestMessage { Text = "hello" }, "topic"));

            Assert.Equal("outbox unavailable", exception.Message);
            await manager.DidNotReceive().PushAsync(
                Arg.Any<WrappedPayload<TestMessage>>(),
                Arg.Any<PublishingRoute>(),
                Arg.Any<CancellationToken>());
        }

        [Fact]
        public async Task PublishAsync_Should_Throw_If_Message_Null()
        {
            var producer = GetProducer();
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await producer.PublishAsync<string>(null, "topic"));
        }

        [Fact]
        public async Task PublishRawAsync_Should_Throw_If_Message_Null()
        {
            var producer = GetProducer();
            await Assert.ThrowsAsync<ArgumentNullException>(async () => await producer.PublishRawAsync<string>(null, "topic"));
        }

        [Fact]
        public async Task PublishAsync_Should_Throw_If_Topic_Empty()
        {
            var producer = GetProducer();
            await Assert.ThrowsAsync<ArgumentException>(async () => await producer.PublishAsync("msg", ""));
        }

        [Fact]
        public async Task PublishRawAsync_Should_Throw_If_Topic_Empty()
        {
            var producer = GetProducer();
            await Assert.ThrowsAsync<ArgumentException>(async () => await producer.PublishRawAsync("msg", ""));
        }

        private Producer GetProducer()
        {
            var interceptor = Substitute.For<IPublishInterceptor>();
            var manager = Substitute.For<IProducingManager>();
            var settings = new GlobalSettings { Domain = "test" };
            var options = Options.Create(settings);
            return new Producer(new[] { interceptor }, manager, options);
        }

        private sealed class TestMessage
        {
            public string Text { get; set; }
        }

        private sealed class FixedPublishDecisionInterceptor : IPublishDecisionInterceptor
        {
            private readonly PigeonPublishDecision _decision;
            private readonly string _reason;

            public FixedPublishDecisionInterceptor(PigeonPublishDecision decision, string reason = null)
            {
                _decision = decision;
                _reason = reason;
            }

            public ValueTask<PigeonPublishDecisionResult> InterceptAsync(
                PublishContext context,
                CancellationToken cancellationToken = default)
                => ValueTask.FromResult(new PigeonPublishDecisionResult(_decision, _reason));
        }

        private sealed class MetadataPublishDecisionInterceptor : IPublishDecisionInterceptor
        {
            public ValueTask<PigeonPublishDecisionResult> InterceptAsync(
                PublishContext context,
                CancellationToken cancellationToken = default)
                => ValueTask.FromResult(new PigeonPublishDecisionResult(PigeonPublishDecision.Continue)
                {
                    Metadata = new Dictionary<string, object>
                    {
                        ["correlation-id"] = "corr-1"
                    }
                });
        }

        private sealed class EnvelopePersistingPublishDecisionInterceptor : IPublishDecisionInterceptor
        {
            private readonly IPigeonPublishEnvelopeFactory _envelopeFactory;

            public EnvelopePersistingPublishDecisionInterceptor(IPigeonPublishEnvelopeFactory envelopeFactory)
            {
                _envelopeFactory = envelopeFactory;
            }

            public List<PigeonPublishEnvelope> Envelopes { get; } = new();

            public async ValueTask<PigeonPublishDecisionResult> InterceptAsync(
                PublishContext context,
                CancellationToken cancellationToken = default)
            {
                Envelopes.Add(await _envelopeFactory.CreateAsync(context, cancellationToken));

                return new PigeonPublishDecisionResult(
                    PigeonPublishDecision.Skip,
                    "External outbox persisted the publish envelope.");
            }
        }

        private sealed class ThrowingPublishDecisionInterceptor : IPublishDecisionInterceptor
        {
            public ValueTask<PigeonPublishDecisionResult> InterceptAsync(
                PublishContext context,
                CancellationToken cancellationToken = default)
                => throw new InvalidOperationException("outbox unavailable");
        }

        private sealed class TestSerializer : ISerializer
        {
            private readonly JsonSerializerOptions _options = new()
            {
                Converters = { new SemanticVersionJsonConverter() }
            };

            public string Serialize(object payload)
                => JsonSerializer.Serialize(payload, _options);

            public object Deserialize(string rawJson, Type targetType)
                => JsonSerializer.Deserialize(rawJson, targetType, _options);
        }

        private sealed class TestOutboxStorage : IOutboxStorage
        {
            public List<OutboxMessage> Messages { get; } = new();

            public int SaveChangesCount { get; private set; }

            public Transaction TransactionOnAdd { get; private set; }

            public Task AddAsync(OutboxMessage message, CancellationToken cancellationToken = default)
            {
                TransactionOnAdd = Transaction.Current;
                Messages.Add(message);
                return Task.CompletedTask;
            }

            public Task<IReadOnlyCollection<OutboxMessage>> LockPendingAsync(int batchSize, TimeSpan lockTimeout, DateTimeOffset now, CancellationToken cancellationToken = default)
                => Task.FromResult<IReadOnlyCollection<OutboxMessage>>(Array.Empty<OutboxMessage>());

            public Task<OutboxMessage> LockAsync(Guid id, TimeSpan lockTimeout, DateTimeOffset now, CancellationToken cancellationToken = default)
                => Task.FromResult<OutboxMessage>(null);

            public Task MarkPublishedAsync(Guid id, DateTimeOffset publishedOnUtc, CancellationToken cancellationToken = default)
                => Task.CompletedTask;

            public Task MarkFailedAsync(Guid id, string error, DateTimeOffset now, DateTimeOffset? nextAttemptOnUtc, CancellationToken cancellationToken = default)
                => Task.CompletedTask;

            public Task<int> CleanPublishedAsync(DateTimeOffset olderThanUtc, int batchSize, CancellationToken cancellationToken = default)
                => Task.FromResult(0);

            public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            {
                SaveChangesCount++;
                return Task.CompletedTask;
            }
        }
    }
}
