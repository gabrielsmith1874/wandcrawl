namespace Wandcrawl.Core.Enemies;

/// <summary>
/// Walks straight at the Wizard. The first time it runs out of Health, unless it is Burning, it falls into a
/// heap of wrappings, out of reach of the Wizard's Spells, and rises again after <see cref="DownTicks"/> ticks
/// with <see cref="RisePercent"/> of its Health; fire catching the wrappings meanwhile slays it for good. Once
/// risen (its <see cref="Enemy.Stage"/> 1) it falls for good.
/// </summary>
public sealed class ShroudBrain : EnemyBrain
{
    public const byte Shamble = Start;
    public const byte Wrapped = 2;

    public int DownTicks { get; init; } = 150;

    public int RisePercent { get; init; } = 50;

    public override bool Untouchable(in Enemy self) => self.Phase == Wrapped;

    public override bool Downed(in Enemy self) => self.Phase == Wrapped;

    public override int Fall(ref Enemy self, in Health health)
    {
        if (self.Stage != 0 || health.Burning > 0)
        {
            return 0;
        }

        (self.Phase, self.Timer, self.Stage) = (Wrapped, DownTicks, 1);
        return Math.Max(1, health.Max * RisePercent / 100);
    }

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        if (self.Phase == Wrapped)
        {
            if (--self.Timer <= 0)
            {
                self.Phase = Shamble;
                return EnemyAct.Still with { Surface = true };
            }

            return EnemyAct.Still;
        }

        return Walk(ref self, sense, sense.ToWizardX, sense.ToWizardY, sense.Kind.Speed);
    }
}
