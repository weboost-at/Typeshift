using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Typeshift.Tests.Approval.Support;
using Typeshift.Tests.Decisions.Support;
using FluentAssertions;
using Microsoft.Extensions.AI;

namespace Typeshift.Tests.Decisions;

public class DecisionContentJsonTests : ApprovalTestBase
{
    [Fact]
    public async Task Given_Typeshift_Content_Added_A_Waiting_Response_Writes_Each_Decision()
    {
        // Arrange
        var response = await AskAsync();
        var id = response.Decisions.Single().Id;

        // Act
        var content = DecisionContents(Write(response, Added())).Single();

        // Assert
        content["decision"]!["kind"]!.GetValue<string>().Should().Be("approval");
        content["decision"]!["id"]!.GetValue<string>().Should().Be(id);
        content["decision"]!["tool"]!.GetValue<string>().Should().Be("close_ticket");
        content["decision"]!["arguments"]!["number"]!.GetValue<int>().Should().Be(Data.Agent.Ticket.Default);
        content["callId"]!.GetValue<string>().Should().Be(Data.Tool.CallId);
        content["requestId"]!.GetValue<string>().Should().Be(id);
    }

    [Fact]
    public async Task Given_A_Written_Waiting_Response_It_Reads_Back_With_Its_Decisions()
    {
        // Arrange
        var options = Added();
        var response = await AskAsync();
        var asked = response.Decisions.OfType<ApprovalDecision>().Single();

        // Act
        var read = Read<ChatResponse>(Write(response, options), options);

        // Assert
        var decision = read.Decisions.OfType<ApprovalDecision>().Single();
        decision.Id.Should().Be(asked.Id);
        decision.Tool.Should().Be(asked.Tool);
        decision.Arguments.GetProperty("number").GetInt32().Should().Be(Data.Agent.Ticket.Default);
        Contents(read.Messages).Select(content => content.CallId).Should().Equal(Data.Tool.CallId);
    }

    [Fact]
    public async Task Given_A_Streamed_Decision_Its_Last_Update_Writes_And_Reads_Back()
    {
        // Arrange
        var options = Added();
        ChatClient.Reply(CloseTicket(Data.Tool.CallId, Data.Agent.Ticket));

        var updates = await Chat.RunStreamingAsync(Data.Tool.Question, cancellationToken: Ct).ToListAsync(Ct);

        // Act
        var read = Read<ChatResponseUpdate>(Write(updates[^1], options), options);

        // Assert
        read.Decisions.Select(decision => decision.Id)
            .Should()
            .Equal(updates[^1].Decisions.Select(decision => decision.Id));
        read.Contents.OfType<DecisionRequestContent>()
            .Select(content => content.CallId)
            .Should()
            .Equal(Data.Tool.CallId);
    }

    [Fact]
    public async Task Given_A_Resolver_That_Does_Not_Know_The_Content_It_Is_Written_From_Typeshifts_Contract()
    {
        // Arrange
        var defaults = AIJsonUtilities.DefaultOptions.TypeInfoResolver!;
        var options = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions)
        {
            TypeInfoResolver = new ResolverWithout<DecisionRequestContent>(defaults)
        };
        options.AddTypeshiftContentTypes();
        var response = await AskAsync();

        // Act
        var content = DecisionContents(Write(response, options)).Single();

        // Assert
        content["decision"]!["id"]!.GetValue<string>().Should().Be(response.Decisions.Single().Id);
    }

    [Fact]
    public async Task Given_A_Resolver_Of_The_App_Added_First_It_Keeps_Answering_For_Its_Types()
    {
        // Arrange
        var options = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions)
        {
            TypeInfoResolver = AIJsonUtilities.DefaultOptions.TypeInfoResolver!.WithAddedModifier(RenameCallId)
        };
        options.AddTypeshiftContentTypes();
        var response = await AskAsync();

        // Act
        var content = DecisionContents(Write(response, options)).Single();

        // Assert
        content["appCallId"]!.GetValue<string>().Should().Be(Data.Tool.CallId);
    }

    [Fact]
    public async Task Given_Only_A_Context_Of_The_App_A_Waiting_Response_Writes_Its_Decision()
    {
        // Arrange
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = AppJsonContext.Default
        };
        options.AddTypeshiftContentTypes();
        var response = await AskAsync();

        // Act
        var content = DecisionContents(Write(response, options)).Single();

        // Assert
        content["requestId"]!.GetValue<string>().Should().Be(response.Decisions.Single().Id);
    }

    [Fact]
    public void Given_Read_Only_Options_Adding_The_Content_Throws()
    {
        // Arrange
        var options = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions);
        var resolver = options.TypeInfoResolver;
        options.MakeReadOnly();

        // Act
        var add = () => options.AddTypeshiftContentTypes();

        // Assert
        add.Should().Throw<InvalidOperationException>().WithMessage("*read-only*");
        options.TypeInfoResolver.Should().BeSameAs(resolver);
    }

    [Fact]
    public void Given_Null_Options_Adding_The_Content_Throws()
    {
        // Arrange
        JsonSerializerOptions options = null!;

        // Act
        var add = () => options.AddTypeshiftContentTypes();

        // Assert
        add.Should().Throw<ArgumentNullException>().WithParameterName("options");
    }

    [Fact]
    public async Task Given_Microsoft_Extensions_AI_Defaults_A_Waiting_Response_Does_Not_Write()
    {
        // Arrange
        var response = await AskAsync();

        // Act
        var write = () => Write(response, AIJsonUtilities.DefaultOptions);

        // Assert
        write.Should()
            .Throw<NotSupportedException>()
            .WithMessage(
                "Runtime type 'Typeshift.DecisionRequestContent' is not supported by polymorphic type "
                + "'Microsoft.Extensions.AI.AIContent'*");
    }

    [Fact]
    public async Task Given_The_Content_Added_Twice_The_First_Write_Throws()
    {
        // Arrange
        var options = Added();
        options.AddTypeshiftContentTypes();
        var response = await AskAsync();

        // Act
        var write = () => Write(response, options);

        // Assert
        write.Should().Throw<InvalidOperationException>().WithMessage("*InputRequestContent*DecisionRequestContent*");
    }

    private static JsonSerializerOptions Added()
    {
        var options = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions);
        options.AddTypeshiftContentTypes();

        return options;
    }

    private static string Write<T>(T value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(value, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)));

    private static T Read<T>(string json, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize(json, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)))!;

    private static IEnumerable<DecisionRequestContent> Contents(IEnumerable<ChatMessage> messages) =>
        messages.SelectMany(message => message.Contents).OfType<DecisionRequestContent>();

    private static List<JsonNode> DecisionContents(string json) =>
    [
        .. JsonNode.Parse(json)!["messages"]!.AsArray()
            .SelectMany(message => message!["contents"]!.AsArray())
            .Where(content => content!["$type"]?.GetValue<string>() == "decisionRequest")
            .Select(content => content!)
    ];

    // The app's own contract of a type Typeshift's context knows too
    private static void RenameCallId(JsonTypeInfo info)
    {
        if (info.Type != typeof(DecisionRequestContent)) return;

        info.Properties.Single(property => property.Name == "callId").Name = "appCallId";
    }

    private async Task<ChatResponse> AskAsync()
    {
        ChatClient.Reply(CloseTicket(Data.Tool.CallId, Data.Agent.Ticket));

        return await RunAsync(Data.Tool.Question);
    }
}
