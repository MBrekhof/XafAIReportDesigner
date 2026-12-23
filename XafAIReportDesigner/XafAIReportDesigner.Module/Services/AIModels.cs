#nullable enable
using LlmTornado;
using LlmTornado.Chat.Models;
using LlmTornado.Code;
using LlmTornado.Microsoft.Extensions.AI;
using Microsoft.Extensions.AI;

namespace XafAIReportDesigner.Module.Services
{
    /// <summary>
    /// The models both hosts offer and the chat client for each (RPT-026). Claude is the default;
    /// a provider takes part when its API key is set.
    /// </summary>
    public sealed class AIModels
    {
        private readonly string? _anthropicKey, _openAiKey, _mistralKey, _googleKey;

        public AIModels(string? anthropicKey, string? openAiKey, string? mistralKey, string? defaultModel, string? googleKey = null)
        {
            (_anthropicKey, _openAiKey, _mistralKey, _googleKey) = (anthropicKey, openAiKey, mistralKey, googleKey);
            Default = string.IsNullOrWhiteSpace(defaultModel) ? "claude-opus-5-5" : defaultModel.Trim();
            Key(Default); // a missing key must stop the start of the app, not the first report
            string[] known =
            [
                "claude-opus-5-5", "claude-sonnet-5-5", "claude-haiku-5-5",
                "gpt-6-luna", "gpt-6.2-sol", "gpt-5.4-mini",
                "mistral-5-flash",
                "gemini-helium",
            ];
            Available = known.Prepend(Default).Distinct().Where(HasKey).ToArray();
        }

        public string Default { get; }

        /// <summary>The default model first, then the other models that have a key.</summary>
        public string[] Available { get; }

        public IChatClient CreateChatClient(string model)
        {
            // Only Mistral's EU address promises that the data is processed in the EU; the default one does not.
            IChatClient client = IsMistral(model)
                ? new TornadoApi(new Uri("https://api.eu.mistral.ai"), Key(model), LLmProviders.Mistral)
                    .AsChatClient(new ChatModel(model, LLmProviders.Mistral))
                : IsGoogle(model)
                    ? new TornadoApi([new ProviderAuthentication(LLmProviders.Google, Key(model))])
                        .AsChatClient(new ChatModel(model, LLmProviders.Google))
                    : new TornadoApi([new ProviderAuthentication(IsClaude(model) ? LLmProviders.Anthropic : LLmProviders.OpenAi, Key(model))])
                        .AsChatClient(model);
            // Two corrections for "Fix Issues with AI", which calls tools (RPT-031).
            if (IsMistral(model))
                return client.AsBuilder().Use(async (messages, options, inner, cancel) =>
                {
                    // Mistral refuses an answer schema next to a forced tool call. The later calls, which give the answer, keep it.
                    if (options?.ToolMode is RequiredChatToolMode)
                    {
                        options = options.Clone();
                        options.ResponseFormat = null;
                    }
                    var response = await inner.GetResponseAsync(messages, options, cancel);
                    // Mistral comments on some tool calls. DevExpress puts that text in front of the JSON answer and cannot read it.
                    if (response.Messages.Any(m => m.Contents.Any(c => c is FunctionCallContent)))
                        foreach (var message in response.Messages)
                            message.Contents = message.Contents.Where(c => c is not TextContent).ToList();
                    return response;
                }, null).Build();
            if (!IsClaude(model)) return client;
            return client.AsBuilder().ConfigureOptions(o =>
            {
                // Without a limit LLMTornado asks Claude for 1024 tokens at most, which cuts off a larger report spec.
                o.MaxOutputTokens ??= 16000;
                // Claude refuses the answer schema of DevExpress's "Fix Issues with AI" (it has objects
                // with free property names), so the schema goes along as an instruction.
                if (o.ResponseFormat is ChatResponseFormatJson { Schema: { } schema })
                {
                    o.ResponseFormat = null;
                    o.Instructions += "\n\nYour final answer must be only a JSON object that matches this JSON schema, " +
                        "without any text or code fence around it:\n" + schema.GetRawText();
                }
            }).Build();
        }

        /// <summary>
        /// The model for DevExpress's "Fix Issues with AI", which calls tools; null switches the feature off.
        /// gpt-6 models refuse tools on the Chat Completions API that LLMTornado uses, so without a Claude key
        /// it runs on gpt-5.4-mini. Gemini refuses the second call of every tool conversation that goes through
        /// LLMTornado (RPT-032). With a Mistral model as default it stays on that model: Mistral is there to
        /// keep data in the EU (RPT-031).
        /// </summary>
        public string? FixIssuesModel => IsMistral(Default) ? Default
            : HasKey("claude-opus-5-5") ? "claude-opus-5-5"
            : HasKey("gpt-5.4-mini") ? "gpt-5.4-mini" : null;

        private static bool IsClaude(string model) => model.StartsWith("claude-", StringComparison.OrdinalIgnoreCase);

        private static bool IsMistral(string model) => model.StartsWith("mistral-", StringComparison.OrdinalIgnoreCase);

        private static bool IsGoogle(string model) => model.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase);

        private (string Provider, string? Key) KeyOf(string model) =>
            IsClaude(model) ? ("Anthropic", _anthropicKey)
            : IsMistral(model) ? ("Mistral", _mistralKey)
            : IsGoogle(model) ? ("Google", _googleKey)
            : ("OpenAI", _openAiKey);

        private bool HasKey(string model) => !string.IsNullOrWhiteSpace(KeyOf(model).Key);

        private string Key(string model) => HasKey(model)
            ? KeyOf(model).Key!
            : throw new InvalidOperationException(
                $"The model {model} needs an API key. Set \"{KeyOf(model).Provider}:ApiKey\" in appsettings.Development.json, " +
                "or choose another default model with \"AI:GenerateModel\".");
    }
}
