using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.ServerStickers.Dtos
{
    public sealed record ServerStickerDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public Guid ChatServerId { get; set; }
        public Guid CreatorId { get; set; }
        public Guid MediaFileId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime ModifiedAt { get; set; }
    }
}
