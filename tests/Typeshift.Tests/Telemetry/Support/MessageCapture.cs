using Microsoft.Extensions.AI;

namespace Typeshift.Tests.Telemetry.Support;

public static class MessageCapture
{
    extension<TAgent>(AgentHost<TAgent> host) where TAgent : Agent
    {
        // Capture as OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT sets it for a process, here for one host's
        // backend
        public async Task CaptureMessagesAsync(bool capture, CancellationToken ct)
        {
            var options = await host.ResolveOptionsAsync(cancellationToken: ct);
            using var client = await host.CreateChatClientAsync(options, ct);

            client.GetService<OpenTelemetryChatClient>()!.EnableSensitiveData = capture;
        }
    }
}
