namespace AgentView.Core.Types;

/// <summary>SaveStore.Load result. Save is null for Fresh and TooNew; NoticeKey is a strings key or null.</summary>
public sealed record LoadResult(SaveModel? Save, LoadStatus Status, string? NoticeKey);
