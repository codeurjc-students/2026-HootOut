namespace HootOut.Contracts.ServerEmojis
{
    public static class ServerEmojiLimits
    {
        public const int MaxEmojisPerServer = 50;
        public const long MaxEmojiBytes = 256 * 1024;
        public const int MinNameLength = 2;
        public const int MaxNameLength = 32;
        /// <summary>Letters, digits and underscores, 2 to 32 characters.</summary>
        public const string NamePattern = "^[a-zA-Z0-9_]{2,32}$";

        public static readonly IReadOnlySet<string> AllowedContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "image/png",
            "image/gif",
            "image/webp",
            "image/jpeg",
        };
    }
}
