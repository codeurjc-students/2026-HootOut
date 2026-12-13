namespace HootOut.Contracts.ServerStickers.Dtos
{
    /// <summary>The sticker of a message: what the client needs to draw it.</summary>
    public sealed record MessageStickerDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }
}
