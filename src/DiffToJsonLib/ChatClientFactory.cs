/*
    Copyright 2026 Alastair Lundy

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.
 */

using System.ClientModel;
using System.Net.Http.Headers;
using Anthropic;
using Anthropic.Core;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OpenAI;

namespace DiffToJsonLib;

public sealed class ChatClientFactory : IChatClientFactory
{
    private readonly string _provider;
    private readonly string _apiKey;
    private readonly string _endpoint;
    private readonly string _model;
    private IChatClient? _cachedClient;
    private readonly Lock _lock = new();

    public ChatClientFactory(string provider, string apiKey, string endpoint, string model)
    {
        _provider = provider;
        _apiKey = apiKey;
        _endpoint = endpoint;
        _model = model;
    }

    public IChatClient Create()
    {
        if (_cachedClient is not null)
            return _cachedClient;

        lock (_lock)
        {
            if (_cachedClient is not null)
                return _cachedClient;

            _cachedClient = BuildClient(_provider, _apiKey, _endpoint, _model);
            return _cachedClient;
        }
    }

    private IChatClient BuildClient(string provider, string apiKey, string endpoint, string model)
    {
        ArgumentException.ThrowIfNullOrEmpty(model);

        if (string.IsNullOrEmpty(provider))
            ArgumentException.ThrowIfNullOrEmpty(apiKey);

        // ToLowerInvariant preserves the original case-insensitive matching semantics while
        // removing the culture-sensitivity bug (e.g. Turkish dotted-I lowercasing of "I").
        switch (provider.ToLowerInvariant())
        {
            case "anthropic-compatible":
                return BuildAnthropicCompatibleClient(apiKey, endpoint, model);
            case "anthropic":
                return BuildAnthropicClient(apiKey, model);
            case "ollama-cloud":
                return BuildOllamaCloudClient(apiKey, model);
            case "ollama":
                return BuildOllamaClient(endpoint, model);
            case "openai":
                return BuildOpenAiClient(apiKey, model);
            // ReSharper disable once RedundantCaseLabel
            case "openai-compatible":
            default:
                return BuildOpenAiCompatibleClient(apiKey, endpoint, model);
        }
    }

    private static IChatClient BuildAnthropicCompatibleClient(string apiKey, string endpoint, string model)
    {
        ArgumentException.ThrowIfNullOrEmpty(endpoint);

        return new AnthropicClient(new ClientOptions
            {
                ApiKey = apiKey,
                BaseUrl = endpoint
            })
            .AsIChatClient(model);
    }

    private static IChatClient BuildAnthropicClient(string apiKey, string model)
    {
        return new AnthropicClient(new ClientOptions
            {
                ApiKey = apiKey,
            })
            .AsIChatClient(model);
    }

    private static IChatClient BuildOllamaCloudClient(string apiKey, string model)
    {
        HttpClient httpClient = new();
        httpClient.BaseAddress = new Uri("https://ollama.com");
        if (!string.IsNullOrEmpty(apiKey))
        {
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        return new OllamaApiClient(httpClient, model, OllamaJsonContext.Default);
    }

    private static IChatClient BuildOllamaClient(string endpoint, string model)
    {
        ArgumentException.ThrowIfNullOrEmpty(endpoint);

        OllamaApiClient.Configuration configuration = new()
        {
            JsonSerializerContext = OllamaJsonContext.Default,
            Model = model,
            Uri = new Uri(endpoint)
        };
        return new OllamaApiClient(configuration);
    }

    private static IChatClient BuildOpenAiClient(string apiKey, string model)
    {
        return new OpenAIClient(new ApiKeyCredential(apiKey))
            .GetChatClient(model)
            .AsIChatClient();
    }

    private static IChatClient BuildOpenAiCompatibleClient(string apiKey, string endpoint, string model)
    {
        ArgumentException.ThrowIfNullOrEmpty(endpoint);

        return new OpenAIClient(new ApiKeyCredential(apiKey), new OpenAIClientOptions
            {
                Endpoint = new Uri(endpoint)
            })
            .GetChatClient(model)
            .AsIChatClient();
    }
}
