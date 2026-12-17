namespace Typeshift.Tools.Performance.Configuration;

// Configuration the tool refuses to run with: a missing or invalid variable, or a ledger that does not parse. Its
// message names what to set or restore, never a value, and the command exits 2 before any request
internal sealed class ConfigurationException(string message) : Exception(message);
