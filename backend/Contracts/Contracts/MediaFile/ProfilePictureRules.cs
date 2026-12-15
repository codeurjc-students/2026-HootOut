using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.MediaFile
{
    public static class ProfilePictureRules
    {
        /// <summary>Images allowed as a profile picture. No SVG: it can carry scripts.</summary>
        public static readonly IReadOnlySet<string> AllowedContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg",
            "image/png",
            "image/webp",
            "image/tiff",
            "image/bmp"
        };
    }
}
