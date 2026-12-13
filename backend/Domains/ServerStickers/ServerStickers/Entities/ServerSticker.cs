using HootOut.Contracts.Common.Saver;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.ServerStickers.Entities
{
    public sealed class ServerSticker : Persistable
    {
        public string Name { get; set; } = string.Empty;
        public Guid ChatServerId { get; set; }
        public Guid MediaFileId { get; set; }
        public Guid CreatorId { get; set; }
    }
}
