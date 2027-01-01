using Honeyslop.Worker.Generation.Internals;
using Honeyslop.Worker.Honeytokens;
using Honeyslop.Worker.Honeytokens.Internals;
using Honeyslop.Worker.Llm;
using Honeyslop.Worker.Llm.Internals;
using Honeyslop.Worker.Profiling;
using Honeyslop.Worker.Profiling.Internals;
using Honeyslop.Worker.Profiling.Internals.Rules;
using Honeyslop.Worker.Responses;
using Honeyslop.Worker.Responses.Internals;
using Honeyslop.Worker.Responses.Internals.Handlers;
using Honeyslop.Worker.Responses.Internals.PlaceholderRules;
using Honeyslop.Worker.Responses.Internals.Responders;

namespace Honeyslop.Worker.Generation;

// Within each group the order of the registrations is the order in which they run.
internal static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddResponseGeneration()
        {
            return services
                .AddRequestProfiling()
                .AddResponders()
                .AddResponsePipeline()
                .AddSingleton<IPromptBuilder, PromptBuilder>()
                .AddScoped<IHoneytokenIssuer, HoneytokenIssuer>()
                .AddScoped<IResponseGenerator, ResponseGenerator>();
        }

        // Before the model: what the request is for.
        private IServiceCollection AddRequestProfiling()
        {
            return services
                // What the client tries comes before what the path looks like, and the special before the general.
                .AddSingleton<IProfileRule, AttackRule>()
                .AddSingleton<IProfileRule, BinaryFileRule>()
                .AddSingleton<IProfileRule, ExposedFileRule>()
                .AddSingleton<IProfileRule, SoftwareRule>()
                .AddSingleton<IProfileRule, FileRule>()
                .AddSingleton<IProfileRule, ApiRule>()
                .AddSingleton<IProfileRule, LoginPageRule>()
                .AddSingleton<IProfileRule, HomePageRule>()
                .AddSingleton<IRequestProfiler, RequestProfiler>();
        }

        // Instead of the model.
        private IServiceCollection AddResponders()
        {
            return services
                .AddSingleton<INotFoundPages, NotFoundPages>()
                .AddSingleton<IResponder, GitReferenceResponder>()
                .AddSingleton<IResponder, BinaryFileResponder>();
        }

        // After the model.
        private IServiceCollection AddResponsePipeline()
        {
            return services
                .AddSingleton<IPlaceholderRule, JwtRule>()
                .AddSingleton<IPlaceholderRule, AwsKeyRule>()
                .AddSingleton<IPlaceholderRule, UuidRule>()
                .AddSingleton<IPlaceholderRule, SequenceRule>()
                .AddSingleton<IPlaceholderRule, NumberRule>()
                .AddSingleton<IPlaceholderRule, ConnectionPasswordRule>()
                .AddSingleton<IPlaceholderRule, MacAddressRule>()
                .AddSingleton<IPlaceholderRule, NamedSecretRule>()
                // Last: the others would change what looks counted in a key that is real by then.
                .AddSingleton<IPlaceholderRule, PrivateKeyRule>()
                .AddSingleton<IResponseHandler, NotFoundHandler>()
                .AddSingleton<IResponseHandler, StatusHandler>()
                .AddSingleton<IResponseHandler, EscapesHandler>()
                .AddSingleton<IResponseHandler, PlaceholderHandler>()
                .AddSingleton<IResponseHandler, LeftoverHandler>()
                .AddSingleton<IResponseHandler, DisclosureHandler>()
                .AddSingleton<IResponseHandler, HeaderHandler>()
                .AddSingleton<IResponseHandler, ServerHeaderHandler>()
                // The next ones have to know whether the body is a page.
                .AddSingleton<IResponseHandler, ContentTypeHandler>()
                .AddSingleton<IResponseHandler, OwnHostHandler>()
                .AddSingleton<IResponseHandler, HoneytokenHandler>()
                .AddSingleton<IResponseHandler, LengthHandler>()
                .AddSingleton<IResponseHandler, HoneytokenCheckHandler>()
                .AddSingleton<IResponsePipeline, ResponsePipeline>();
        }
    }
}
