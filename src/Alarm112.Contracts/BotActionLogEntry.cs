namespace Alarm112.Contracts;

/// <summary>
/// Pojedynczy wpis w logu akcji bota — przechowywany w cache ring-buffer (ostatnie 10 akcji).
/// </summary>
public sealed record BotActionLogEntry(
    string SessionId,
    string Role,
    string ActionType,
    string Reason,
    DateTimeOffset Timestamp);
