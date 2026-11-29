namespace Electrostatics.Core.Domain.Entities;

public sealed record Charge(Guid Id, string Label, double Coulombs, Vector2D Position);
public sealed record Probe(Guid Id, string Label, Vector2D Position);
