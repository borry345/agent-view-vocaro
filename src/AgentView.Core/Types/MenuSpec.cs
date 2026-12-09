using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>One menu item. LabelKey is a strings key; the header and the affection label are filled in by the caller.</summary>
public sealed record MenuItem(string Id, string LabelKey, bool Enabled, bool Selectable);

/// <summary>A group of menu items; groups are separated by a line.</summary>
public sealed record MenuGroup(string Id, IReadOnlyList<MenuItem> Items);

/// <summary>The unified right-click menu (F22). DefaultItemId runs on Enter.</summary>
public sealed record MenuSpec(IReadOnlyList<MenuGroup> Groups, string? DefaultItemId);
