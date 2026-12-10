using HootOut.Contracts.Common.Saver;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.ServerEmojis.Entities
{
    public sealed class ServerEmoji: Persistable
    {
        public string Name { get; set; } = string.Empty;
        public Guid ChatServerId { get; set; }
        public Guid MediaFileId { get; set; }
        public Guid CreatorId { get; set; }
    }
}
