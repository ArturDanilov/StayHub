using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using StayHub.Api.Assistant;
using StayHub.Business.Models;
using Xunit;

namespace StayHub.Api.IntegrationTests;

public sealed class OllamaAssistantClientTests
{
    [Fact]
    public async Task CompleteAsync_SendsConfiguredAnswerLimit()
    {
        using var handler = new CapturingHandler();
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://ollama.test/") };
        var client = new OllamaAssistantClient(
            httpClient,
            Options.Create(new AiAssistantOptions { Enabled = true, Model = "test-model", MaxOutputTokens = 123 }));

        var answer = await client.CompleteAsync(
            [new AssistantPromptMessage("user", "Hallo")],
            TestContext.Current.CancellationToken);

        Assert.Equal("Guten Tag", answer);
        using var request = JsonDocument.Parse(handler.RequestBody);
        Assert.Equal(123, request.RootElement.GetProperty("options").GetProperty("num_predict").GetInt32());
        Assert.False(request.RootElement.GetProperty("think").GetBoolean());
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string RequestBody { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { message = new { content = "Guten Tag" } })
            };
        }
    }
}
