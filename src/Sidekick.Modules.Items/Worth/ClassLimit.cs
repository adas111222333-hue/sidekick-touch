namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// The best bases of a class. The game data of the app has no numbers for bases, and what an item could have is what its own numbers are compared with.
/// </summary>
/// <param name="Damage">The average physical damage of a hit of the best base, or 0.</param>
/// <param name="Speed">Its attacks per second.</param>
/// <param name="Armour">The armour of the base with the most of it, or 0.</param>
/// <param name="Evasion">The same for evasion.</param>
/// <param name="EnergyShield">The same for energy shield.</param>
internal sealed record ClassLimit(double Damage = 0, double Speed = 0, double Armour = 0, double Evasion = 0, double EnergyShield = 0);
