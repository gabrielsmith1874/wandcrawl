namespace Wandcrawl.Core.Simulation;

/// <summary>
/// One step of simulation logic, run once per tick in the fixed order it was added to its
/// <see cref="Run"/>. A system that needs randomness takes its own stream from <see cref="Run.Stream"/>.
/// </summary>
public interface ISystem
{
    void Update(Run run);
}
