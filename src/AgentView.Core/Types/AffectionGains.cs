namespace AgentView.Core.Types;

/// <summary>Affection gained per action (multiplied by the mood multiplier).</summary>
public sealed record AffectionGains(double Talk, double Snack, double Pet, double PetSpecialBonus,
                                    double GiftBig, double GiftSmall, double Cheer);
