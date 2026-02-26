namespace Client.Models;

public class ChatMessage
{
    public string SenderName { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }

    public string Display => $"[{SentAt:HH:mm}] {SenderName}: {Text}";
}
