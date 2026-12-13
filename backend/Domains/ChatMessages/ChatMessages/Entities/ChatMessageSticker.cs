using HootOut.Contracts.Common.Saver;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.ChatMessages.Entities
{
    /// <summary>The sticker that a message of type Sticker sends.</summary>
    public sealed class ChatMessageSticker : Persistable
    {
        public Guid MessageId { get; set; }
        public Guid StickerId { get; set; }
    }
}
