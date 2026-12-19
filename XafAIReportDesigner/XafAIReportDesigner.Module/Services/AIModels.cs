#nullable enable
using LlmTornado;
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
        private readonly string? _anthropicKey, _openAiKey;

        public AIModels(string? anthropicKey, string? openAiKey, string? defaultModel)
        {
            (_anthropicKey, _openAiKey) = (anthropicKey, openAiKey);
            Default = string.IsNullOrWhiteSpace(defaultModel) ? "claude-opus-5-5" : defaultModel;
            Key(Default); // a missing key must stop the start of the app, not the first report
            string[] known = ["claude-opus-5-5", "claude-sonnet-5-5", "claude-haiku-5-5", "gpt-6-luna", "gpt-6.2-sol", "gpt-5.4-mini"];
            Available = known.Prepend(Default).Distinct().Where(HasKey).ToArray();
        }

        public string Default { get; }

        /// <summary>The default model first, then the other models that have a key.</summary>
        public string[] Available { get; }

        public IChatClient CreateChatClient(string model)
        {
            var provider = IsClaude(model) ? LLmProviders.Anthropic : LLmProviders.OpenAi;
            var client = new TornadoApi([new ProviderAuthentication(provider, Key(model))]).AsChatClient(model);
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
        /// For DevExpress's "Fix Issues with AI", which calls tools. gpt-6 models refuse those on the
        /// Chat Completions API that LLMTornado uses, so without a Claude key it runs on gpt-5.4-mini.
        /// </summary>
        public IChatClient CreateFixIssuesClient() =>
            CreateChatClient(HasKey("claude-opus-5-5") ? "claude-opus-5-5" : "gpt-5.4-mini");

        private static bool IsClaude(string model) => model.StartsWith("claude-", StringComparison.OrdinalIgnoreCase);

        private bool HasKey(string model) => !string.IsNullOrWhiteSpace(IsClaude(model) ? _anthropicKey : _openAiKey);

        private string Key(string model) => HasKey(model)
            ? (IsClaude(model) ? _anthropicKey : _openAiKey)!
            : throw new InvalidOperationException(
                $"The model {model} needs an API key. Set \"{(IsClaude(model) ? "Anthropic" : "OpenAI")}:ApiKey\" in appsettings.Development.json, " +
                "or choose another default model with \"AI:GenerateModel\".");
    }
}
