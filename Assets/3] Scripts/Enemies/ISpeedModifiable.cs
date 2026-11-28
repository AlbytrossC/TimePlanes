// Interface for enemy movement scripts so formations can scale their speed together
public interface ISpeedModifiable
{
    /// <summary>Applies a speed multiplier before the movement script starts.</summary>
    void SetSpeedMultiplier(float multiplier);

    float CurrentSpeed { get; }
}
