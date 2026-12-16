using System.Text.Json.Serialization;
using Typeshift.Tools.Performance.Budget;

namespace Typeshift.Tools.Performance.Measuring;

// Every JSON file the tool writes, through source-generated metadata: the ledger now, the results with the scenarios
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(LedgerDocument))]
[JsonSerializable(typeof(MeasureReport))]
internal sealed partial class ResultJsonContext : JsonSerializerContext;
