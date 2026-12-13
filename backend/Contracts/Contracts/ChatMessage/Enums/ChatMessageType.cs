using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Contracts.ChatMessage.Enums
{
    /// <summary>
     /// What a message is: how it is validated and drawn. The data of each type that is not text
     /// lives in a table of its own with the id of the message (e.g. ChatMessageSticker).
     /// When a type is added, add it to the CHECK of ChatMessage."Type" and bump its version.
     /// </summary>1
    public enum ChatMessageType : short
    {
        /// <summary>Text, attachments or both.</summary>
        Text = 10,
        /// <summary>Only a sticker of the server of the channel: no text nor attachments.</summary>
        Sticker = 20,
    }
}
