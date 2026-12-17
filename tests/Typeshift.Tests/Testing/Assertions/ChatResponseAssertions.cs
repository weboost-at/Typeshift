using System.Text.Json;
using Typeshift.Generated;
using FluentAssertions;
using Microsoft.Extensions.AI;

namespace Typeshift.Tests.Testing.Assertions;

public sealed class ChatResponseAssertions(ChatResponse response)
{
    public T ToolResult<T>(string callId, ToolJson json)
    {
        var result = ToolResult(callId);
        result.Exception.Should().BeNull();
        result.Result.Should().BeOfType<JsonElement>();
        return ((JsonElement)result.Result!).Deserialize(json.GetTypeInfo<T>())!;
    }

    public FunctionResultContent ToolResult(string callId)
    {
        var results = response.Messages
            .SelectMany(message => message.Contents)
            .OfType<FunctionResultContent>()
            .Where(result => result.CallId == callId)
            .ToList();

        results.Should().ContainSingle();
        return results[0];
    }

    public void DecisionsNameTheCallsTheyWaitFor()
    {
        var calls = Contents<FunctionCallContent>().Select(call => call.CallId).ToList();

        calls.Should().NotBeEmpty();
        Contents<DecisionRequestContent>().Select(content => content.CallId).Should().Equal(calls);
    }

    private IEnumerable<T> Contents<T>() => response.Messages.SelectMany(message => message.Contents).OfType<T>();
}

public static class ChatResponseAssertionExtensions
{
    extension(ChatResponse response)
    {
        public ChatResponseAssertions Assert => new(response);
    }
}
