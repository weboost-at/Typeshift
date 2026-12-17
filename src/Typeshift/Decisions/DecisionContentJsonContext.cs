using System.Text.Json;
using System.Text.Json.Serialization;

namespace Typeshift;

// D94: the content's own contract, which AddTypeshiftContentTypes appends after an app's resolvers, so the content
// is written where reflection is off
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(DecisionRequestContent))]
internal sealed partial class DecisionContentJsonContext : JsonSerializerContext;
