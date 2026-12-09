using System.Collections.Generic;
using System;

namespace AgentView.Core.Types;

/// <summary>items.json: snack items and character x item exceptions (empty in v1).</summary>
public sealed record ItemsData(int SchemaVersion, IReadOnlyList<ItemDef> Items, IReadOnlyList<SnackException> SnackExceptions);
