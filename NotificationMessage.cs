public record NotificationMessage
{
    public string Channel { get; init; } = string.Empty;
    public string Payload { get; init; } = string.Empty;
    public DateTime ReceivedAt { get; init; }
}