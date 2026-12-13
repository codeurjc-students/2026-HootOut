namespace HootOut.ServerEmojis.Entities
{
    /// <summary>The fields of a MediaFile needed to check that it can be used as an emoji.</summary>
    public sealed record EmojiMediaFile
    {
        public Guid Id { get; set; }
        public Guid OwnerId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long BytesSize { get; set; }
    }
}
