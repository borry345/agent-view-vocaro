using System.Collections.Generic;

namespace AgentView.Core.Types;

/// <summary>furniture.json: comfort cap, furniture rows and default furniture placement.</summary>
public sealed record FurnitureData(int SchemaVersion, int ComfortCap, IReadOnlyList<FurnitureDef> Furniture,
                                   IReadOnlyList<DefaultFurniture> Defaults);
