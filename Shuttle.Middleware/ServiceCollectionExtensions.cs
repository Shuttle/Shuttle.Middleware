using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Shuttle.Middleware;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public MiddlewareBuilder AddMiddleware(Action<MiddlewareOptions>? configureOptions = null)
        {
            Guard.AgainstNull(services);

            services.TryAddSingleton<IMiddlewareDefinitionProvider, MiddlewareDefinitionProvider>();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<MiddlewareDefinition>, MiddlewareDefinitionValidator>());

            services.AddOptions<MiddlewareOptions>().Configure(options =>
            {
                configureOptions?.Invoke(options);
            });

            return new(services);
        }

        /// <summary>
        ///     Modifies the definition of the given composite middleware type, e.g. to insert a middleware before or after an existing
        ///     one.  Modifications are always applied after the base definition, regardless of registration order.
        /// </summary>
        public IServiceCollection ConfigureMiddleware<TMiddleware>(Action<MiddlewareDefinition> configure) where TMiddleware : class
        {
            Guard.AgainstNull(services);
            Guard.AgainstNull(configure);

            services.AddMiddlewareDefinitionOptions(typeof(TMiddleware))
                .PostConfigure(definition => definition.Apply(typeof(TMiddleware), configure));

            return services;
        }

        /// <summary>
        ///     Returns the named options builder of the given composite middleware type's definition, with the definition registered for
        ///     validation, including on startup.
        /// </summary>
        internal OptionsBuilder<MiddlewareDefinition> AddMiddlewareDefinitionOptions(Type compositeType)
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<MiddlewareDefinition>, MiddlewareDefinitionValidator>());

            return services.AddOptions<MiddlewareDefinition>(MiddlewareDefinition.GetName(compositeType)).ValidateOnStart();
        }
    }
}
