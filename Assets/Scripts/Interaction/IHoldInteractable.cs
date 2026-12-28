public interface IHoldInteractable : IInteractable
{
    bool IsHolding { get; }
    float HoldProgress { get; }
    string GetHoldLabel();
    void BeginHold();
    void UpdateHold(float deltaTime);
    void EndHold();
}
