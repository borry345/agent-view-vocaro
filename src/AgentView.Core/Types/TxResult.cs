namespace AgentView.Core.Types;

/// <summary>Result of a currency-changing command. ReasonKey is a strings.ko.json key when Ok is false.</summary>
public sealed record TxResult(bool Ok, string? ReasonKey, long Cost);
