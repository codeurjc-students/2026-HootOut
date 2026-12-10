using HootOut.Contracts.Common.Saver;
using HootOut.ServerEmojis.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.ServerEmojis.Services
{
    public sealed class ServerEmojiService
    {
        private readonly ISaver<ServerEmoji> saver;

        public ServerEmojiService(ISaver<ServerEmoji> saver)
        {
            this.saver = saver ?? throw new ArgumentNullException(nameof(saver));
        } 
    }
}
