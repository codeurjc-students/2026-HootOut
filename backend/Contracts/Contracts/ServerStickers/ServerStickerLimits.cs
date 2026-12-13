using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.ServerStickers
{
    public static class ServerStickerLimits
    {
        public const int MaxStickersPerServer = 20;
        public const long MaxStickerBytes = 512 * 1024;
        public const int MinNameLength = 2;
        public const int MaxNameLength = 30;

        public static readonly IReadOnlySet<string> AllowedContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "image/png",
            "image/gif",
            "image/webp",
            "image/jpeg",
        };

        /// <summary>
        /// A sticker is not written in the text, so its name can have spaces and any character but control ones.
        /// It counts without the spaces around it.
        /// </summary>
        public static bool IsValidName(string? name)
        {
            if (name == null)
            {
                return false;
            }
            var trimmed = name.Trim();
            return trimmed.Length >= MinNameLength
                && trimmed.Length <= MaxNameLength
                && !trimmed.Any(char.IsControl);
        }
    }
}
