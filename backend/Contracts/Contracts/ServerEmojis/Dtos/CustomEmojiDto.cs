namespace HootOut.Contracts.ServerEmojis.Dtos
{
    /// <summary>A custom emoji used in a message: what the client needs to draw it.</summary>
    public sealed record CustomEmojiDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }
}
