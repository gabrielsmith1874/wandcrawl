namespace Wandcrawl.Core.Determinism;

/// <summary>
/// State that feeds the State Hash field by field, in a fixed order. Explicit fields, not raw
/// struct bytes, because padding bytes are not guaranteed to match between runs.
/// </summary>
public interface IStateHashed
{
    void AddTo(StateHasher hasher);
}
