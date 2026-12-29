namespace Microsoft.Extensions.DependencyInjection
{
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.Options;
    using Pigeon.Messaging;
    using Pigeon.Messaging.Consuming.Configuration;
    using Pigeon.Messaging.Consuming;
    using Pigeon.Messaging.Consuming.Dispatching;
    using Pigeon.Messaging.Consuming.Discovery;
    using Pigeon.Messaging.Consuming.Management;
    using Pigeon.Messaging.Contracts;
    using Pigeon.Messaging.Outbox;
    using Pigeon.Messaging.Producing;
    using Pigeon.Messaging.Producing.Management;
    using Pigeon.Messaging.Topology;
    using System.Text.Json;

    /// <summary>
    /// Provides extension methods for registering the Pigeon messaging infrastructure
    /// into the <see cref="IServiceCollection"/>.
    /// </summary>
    public static class ServicesExtensions
    {
        private const string PigeonSettingsKeyMap = "Pigeon";

        /// <summary>
        /// Registers core Pigeon services, configuration, and consumers.
        /// This is the main entry point for enabling the messaging framework.
        /// </summary>
        /// <param name="services">The DI service collection to configure.</param>
        /// <param name="configuration">The root application configuration.</param>
        /// <param name="config">
        /// An action that allows further configuration of global settings,
        /// consuming handlers, features, or adapters.
        /// </param>
        /// <returns>An <see cref="IPigeonServiceBuilder"/> for fluent configuration.</returns>
        public static IPigeonServiceBuilder AddPigeon(
            this IServiceCollection services,
            IConfiguration configuration,
            Action<GlobalSettingsBuilder> config)
        {
            // Register core consuming components.
            IConsumingConfigurator consumingConfigurator = new ConsumingConfigurator();
            services.AddSingleton(consumingConfigurator);
            var consumerCatalog = new ConsumerCatalog();
            services.AddSingleton<IConsumerCatalog>(consumerCatalog);
            services.AddSingleton<ConsumeContextAccessor>();
            services.AddSingleton<IConsumeContextAccessor>(provider => provider.GetRequiredService<ConsumeContextAccessor>());
            services.AddSingleton<ConsumerExecutionDiagnostics>();
            services.AddSingleton<IConsumerExecutionDiagnostics>(provider => provider.GetRequiredService<ConsumerExecutionDiagnostics>());
            services.AddSingleton<IConsumingDispatcher, ConsumingDispatcher>();
            services.AddSingleton<IManualConsumerInvoker, ManualConsumerInvoker>();
            services.AddSingleton<IRawPayloadFactory, RawPayloadFactory>();
            services.AddSingleton<IConsumeHandlerPipeline, ConsumeHandlerPipeline>();
            services.AddSingleton<IPigeonConsumeEnvelopeFactory, PigeonConsumeEnvelopeFactory>();
            services.AddSingleton<IPigeonConsumerInvoker, PigeonConsumerInvoker>();
            services.AddSingleton<ITopologyProvisioningService, TopologyProvisioningService>();
            services.AddHostedService<TopologyProvisioningHostedService>();
            services.AddSingleton<IConsumingManager, ConsumingManager>();
            services.AddHostedService<ConsumeBackgroundService>();

            services.AddScoped<IProducer, Producer>();
            services.AddSingleton<IProducingManager, ProducingManager>();
            services.AddSingleton<IPigeonPublishEnvelopeFactory, PigeonPublishEnvelopeFactory>();
            services.AddSingleton<IPigeonPublisherInvoker, PigeonPublisherInvoker>();
            services.AddSingleton<OutboxMessageFactory>();

            // Bind the MessagingSettings from configuration.
            var settings = configuration
                .GetSection(PigeonSettingsKeyMap)
                .Get<MessagingSettings>();

            services.AddSingleton(Options.Create(settings));

            // Initialize the global settings builder.
            var settingsBuilder = new GlobalSettingsBuilder(
                services, configuration, consumingConfigurator, settings);

            configuration
                .GetSection(PigeonSettingsKeyMap)
                .Bind(settingsBuilder.GlobalSettings);

            // Apply user configuration via the callback.
            config(settingsBuilder);

            services.AddSingleton(settingsBuilder.RouteInterceptorRegistry);

            services.AddSingleton(settingsBuilder.JsonSerializerOptions);
            services.AddSingleton<IWrappedPayloadJsonPolicyProvider>(new WrappedPayloadJsonPolicyProvider(settingsBuilder.JsonSerializerOptions));
            services.AddSingleton<ISerializer>(p => new DefaultSerializer(settingsBuilder.JsonSerializerOptions));

            // Scan assemblies for consumers and register them.
            new ConsumerScanner(services, consumingConfigurator, consumerCatalog)
                .Scan(settingsBuilder.GlobalSettings.TargetAssemblies);

            return new PigeonServiceBuilder(settingsBuilder);
        }

        /// <summary>
        /// Registers a custom consume interceptor that can run logic before or after
        /// dispatching messages to consumers.
        /// </summary>
        /// <typeparam name="TInterceptor">
        /// The interceptor type implementing <see cref="IConsumeInterceptor"/>.
        /// </typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeInterceptor<TInterceptor>(
            this IPigeonServiceBuilder builder)
            where TInterceptor : class, IConsumeInterceptor
        {
            builder.GlobalSettingsBuilder.AddService<IConsumeInterceptor, TInterceptor>(ServiceLifetime.Scoped);
            return builder;
        }

        /// <summary>
        /// Registers a global consume decision interceptor.
        /// </summary>
        /// <typeparam name="TInterceptor">The interceptor type.</typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeDecisionInterceptor<TInterceptor>(
            this IPigeonServiceBuilder builder)
            where TInterceptor : class, IConsumeDecisionInterceptor
        {
            builder.GlobalSettingsBuilder.AddService<IConsumeDecisionInterceptor, TInterceptor>(ServiceLifetime.Scoped);
            return builder;
        }

        /// <summary>Registers a global observer for terminal consume decisions.</summary>
        /// <typeparam name="TObserver">The observer type.</typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <returns>The same builder for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeDecisionObserver<TObserver>(this IPigeonServiceBuilder builder)
            where TObserver : class, IConsumeDecisionObserver
        {
            builder.GlobalSettingsBuilder.AddService<IConsumeDecisionObserver, TObserver>(ServiceLifetime.Scoped);
            return builder;
        }

        /// <summary>Registers a global observer with its failure policy.</summary>
        /// <typeparam name="TObserver">The observer type.</typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="failureBehavior">How an observer failure affects processing.</param>
        /// <returns>The same builder for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeDecisionObserver<TObserver>(this IPigeonServiceBuilder builder, ObserverFailureBehavior failureBehavior)
            where TObserver : class, IConsumeDecisionObserver
        {
            builder.GlobalSettingsBuilder.AddGlobalConsumeDecisionObserver<TObserver>(failureBehavior);
            return builder;
        }

        /// <summary>
        /// Registers a global consume execution interceptor.
        /// </summary>
        /// <typeparam name="TInterceptor">The interceptor type.</typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeExecutionInterceptor<TInterceptor>(
            this IPigeonServiceBuilder builder)
            where TInterceptor : class, IConsumeExecutionInterceptor
        {
            builder.GlobalSettingsBuilder.AddService<IConsumeExecutionInterceptor, TInterceptor>(ServiceLifetime.Scoped);
            return builder;
        }

        /// <summary>
        /// Registers a custom publish interceptor that can run logic before or after
        /// publishing messages to the message broker.
        /// </summary>
        /// <typeparam name="TInterceptor">
        /// The interceptor type implementing <see cref="IPublishInterceptor"/>.
        /// </typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddPublishInterceptor<TInterceptor>(
            this IPigeonServiceBuilder builder)
            where TInterceptor : class, IPublishInterceptor
        {
            builder.GlobalSettingsBuilder.AddService<IPublishInterceptor, TInterceptor>(ServiceLifetime.Scoped);
            return builder;
        }

        /// <summary>
        /// Registers a global publish decision interceptor.
        /// </summary>
        /// <typeparam name="TInterceptor">The interceptor type.</typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddPublishDecisionInterceptor<TInterceptor>(
            this IPigeonServiceBuilder builder)
            where TInterceptor : class, IPublishDecisionInterceptor
        {
            builder.GlobalSettingsBuilder.AddService<IPublishDecisionInterceptor, TInterceptor>(ServiceLifetime.Scoped);
            return builder;
        }

        /// <summary>
        /// Begins route-specific consume configuration.
        /// </summary>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="route">The route key to configure.</param>
        /// <returns>A route-specific consumer builder.</returns>
        public static PigeonConsumerRouteBuilder ForConsumer(
            this IPigeonServiceBuilder builder,
            PigeonRouteKey route)
            => new(builder.GlobalSettingsBuilder, route);

        /// <summary>
        /// Begins route-specific consume configuration.
        /// </summary>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="topic">The topic name.</param>
        /// <param name="version">The semantic version.</param>
        /// <param name="subscription">The optional subscription, queue name, or consumer group.</param>
        /// <returns>A route-specific consumer builder.</returns>
        public static PigeonConsumerRouteBuilder ForConsumer(
            this IPigeonServiceBuilder builder,
            string topic,
            SemanticVersion version,
            string subscription = null)
            => builder.ForConsumer(new PigeonRouteKey(topic, version, subscription));

        /// <summary>
        /// Begins route-specific publish configuration.
        /// </summary>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="route">The route key to configure.</param>
        /// <returns>A route-specific publish builder.</returns>
        public static PigeonPublishRouteBuilder ForPublish(
            this IPigeonServiceBuilder builder,
            PigeonRouteKey route)
            => new(builder.GlobalSettingsBuilder, route);

        /// <summary>
        /// Begins route-specific publish configuration.
        /// </summary>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="topic">The topic name.</param>
        /// <param name="version">The semantic version.</param>
        /// <param name="subscription">The optional logical subscription for route matching.</param>
        /// <returns>A route-specific publish builder.</returns>
        public static PigeonPublishRouteBuilder ForPublish(
            this IPigeonServiceBuilder builder,
            string topic,
            SemanticVersion version,
            string subscription = null)
            => builder.ForPublish(new PigeonRouteKey(topic, version, subscription));

        /// <summary>
        /// Registers a custom consume handler for a specific topic and version.
        /// </summary>
        /// <typeparam name="T">
        /// The type of message that the handler consumes.
        /// </typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="topic">The topic name that the handler should listen to.</param>
        /// <param name="version">The semantic version of the message contract.</param>
        /// <param name="handler">The delegate that handles incoming messages.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeHandler<T>(
            this IPigeonServiceBuilder builder,
            string topic,
            SemanticVersion version,
            ConsumeHandler<T> handler)
            where T : class
        {
            builder.GlobalSettingsBuilder.AddConsumeHandler(topic, version, handler);
            return builder;
        }

        /// <summary>
        /// Registers a custom consume handler for a specific route key.
        /// </summary>
        /// <typeparam name="T">The type of message that the handler consumes.</typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="route">The route key that the handler should listen to.</param>
        /// <param name="handler">The delegate that handles incoming messages.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeHandler<T>(
            this IPigeonServiceBuilder builder,
            PigeonRouteKey route,
            ConsumeHandler<T> handler)
            where T : class
        {
            builder.GlobalSettingsBuilder.AddConsumeHandler(route.Topic, route.Version, route.Subscription, handler);
            return builder;
        }

        /// <summary>
        /// Registers a custom consume handler for a specific topic, version, and subscription.
        /// </summary>
        /// <typeparam name="T">
        /// The type of message that the handler consumes.
        /// </typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="topic">The topic name that the handler should listen to.</param>
        /// <param name="version">The semantic version of the message contract.</param>
        /// <param name="subscription">The subscription, queue name, or consumer group for this handler.</param>
        /// <param name="handler">The delegate that handles incoming messages.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeHandler<T>(
            this IPigeonServiceBuilder builder,
            string topic,
            SemanticVersion version,
            string subscription,
            ConsumeHandler<T> handler)
            where T : class
        {
            builder.GlobalSettingsBuilder.AddConsumeHandler(topic, version, subscription, handler);
            return builder;
        }

        /// <summary>
        /// Registers a custom consume handler for a specific topic
        /// using the default semantic version.
        /// </summary>
        /// <typeparam name="T">
        /// The type of message that the handler consumes.
        /// </typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="topic">The topic name that the handler should listen to.</param>
        /// <param name="handler">The delegate that handles incoming messages.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddConsumeHandler<T>(
            this IPigeonServiceBuilder builder,
            string topic,
            ConsumeHandler<T> handler)
            where T : class
        {
            builder.GlobalSettingsBuilder.AddConsumeHandler(topic, handler);
            return builder;
        }


        /// <summary>
        /// Registers a custom JSON serializer implementation for use in the messaging infrastructure.
        /// </summary>
        /// <typeparam name="TSerializer">The serializer type implementing <see cref="ISerializer"/>.</typeparam>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        public static IPigeonServiceBuilder AddJsonSerializer<TSerializer>(
            this IPigeonServiceBuilder builder)
            where TSerializer : class, ISerializer
        {
            builder.GlobalSettingsBuilder.AddService<ISerializer, TSerializer>(ServiceLifetime.Singleton);
            return builder;
        }

        /// <summary>
        /// Configures the global <see cref="JsonSerializerOptions"/> used for message serialization and deserialization.
        /// </summary>
        /// <param name="builder">The Pigeon service builder.</param>
        /// <param name="configure">An action to configure the <see cref="JsonSerializerOptions"/>.</param>
        /// <returns>The same <see cref="IPigeonServiceBuilder"/> instance for chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown if <paramref name="configure"/> is null.</exception>
        public static IPigeonServiceBuilder ConfigureJsonOptions(this IPigeonServiceBuilder builder, Action<JsonSerializerOptions> configure)
        {
            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            configure(builder.GlobalSettingsBuilder.JsonSerializerOptions);
            return builder;
        }
    }
}
