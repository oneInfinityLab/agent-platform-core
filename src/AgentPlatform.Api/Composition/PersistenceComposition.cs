using System.ClientModel;
using AgentPlatform.Api.Models;
using AgentPlatform.Api.Persistence;
using AgentPlatform.Api.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using OpenAI;

namespace AgentPlatform.Api.Composition;

internal static class PersistenceComposition
{
    public static (ModelProviderSettings ModelSettings, PersistenceSettings PersistenceSettings, PromptRegistry Prompts) AddPlatformCoreServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var modelSettings = ModelProviderSettings.Read(configuration);
        var persistenceSettings = PersistenceSettings.Read(configuration);
        var promptRegistry = PromptRegistry.FromConfiguration(configuration);
        var usageGuard = InMemoryTenantUsageGuard.FromConfiguration(configuration);

        services.TryAddSingleton<IPromptRegistry>(promptRegistry);
        services.TryAddSingleton<ITenantUsageGuard>(usageGuard);

        if (modelSettings.Kind == ModelProviderKind.OpenAI)
        {
            services.TryAddSingleton<IModelProvider>(_ =>
            {
                var chatService = modelSettings.Endpoint is null
                    ? new OpenAIChatCompletionService(modelSettings.ModelId!, modelSettings.ApiKey!)
                    : new OpenAIChatCompletionService(
                        modelSettings.ModelId!,
                        new OpenAIClient(
                            new ApiKeyCredential(modelSettings.ApiKey!),
                            new OpenAIClientOptions { Endpoint = modelSettings.Endpoint }));
                return new SemanticKernelModelProvider(
                    chatService,
                    pinnedModelId: modelSettings.ModelId!,
                    providerName: "openai",
                    timeout: modelSettings.Timeout,
                    maxRetries: modelSettings.MaxRetries);
            });
        }
        else
        {
            services.TryAddSingleton<IModelProvider, MockModelProvider>();
        }

        if (persistenceSettings.Kind == PersistenceProviderKind.PostgreSQL)
        {
            services.AddPooledDbContextFactory<AgentPlatformDbContext>(options =>
                options.UseNpgsql(persistenceSettings.ConnectionString!));
            services.TryAddSingleton<IConversationStore, EfConversationStore>();
            services.TryAddSingleton<IResourceOwnershipLookup, EfResourceOwnershipLookup>();
            services.TryAddSingleton<IApprovalStore, EfApprovalStore>();
            services.TryAddSingleton<IInferenceReceiptStore, EfInferenceReceiptStore>();
            services.TryAddSingleton<IKnowledgeSearchStore, EfKnowledgeSearchStore>();
        }
        else
        {
            services.TryAddSingleton<IConversationStore>(_ => new JsonFileConversationStore(persistenceSettings.LocalFilePath!));
            services.TryAddSingleton<IResourceOwnershipLookup>(_ => new InMemoryResourceOwnershipLookup());
            services.TryAddSingleton<IApprovalStore, InMemoryApprovalStore>();
            services.TryAddSingleton<IInferenceReceiptStore, InMemoryInferenceReceiptStore>();
            services.TryAddSingleton<IKnowledgeSearchStore, InMemoryKnowledgeSearchStore>();
        }

        return (modelSettings, persistenceSettings, promptRegistry);
    }
}
