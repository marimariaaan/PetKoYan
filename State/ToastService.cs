namespace PetKoYan.State;

public enum ToastLevel
{
    Info,
    Success,
    Error
}

public sealed record ToastMessage(Guid Id, string Text, ToastLevel Level, DateTime CreatedAt);

public class ToastService
{
    private readonly List<ToastMessage> messages = new();

    public IReadOnlyList<ToastMessage> Messages => messages.AsReadOnly();

    public event Action? OnChange;

    public void ShowInfo(string text) => Add(text, ToastLevel.Info);

    public void ShowSuccess(string text) => Add(text, ToastLevel.Success);

    public void ShowError(string text) => Add(text, ToastLevel.Error);

    public void Dismiss(Guid id)
    {
        if (messages.RemoveAll(m => m.Id == id) > 0)
        {
            OnChange?.Invoke();
        }
    }

    public void Clear()
    {
        if (messages.Count > 0)
        {
            messages.Clear();
            OnChange?.Invoke();
        }
    }

    private void Add(string text, ToastLevel level)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        messages.Add(new ToastMessage(Guid.NewGuid(), text.Trim(), level, DateTime.UtcNow));
        OnChange?.Invoke();
    }
}
