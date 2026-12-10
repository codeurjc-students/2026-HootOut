using Autofac;
using HootOut.Contracts.ServerEmojis.Services;
using HootOut.Infraestructure.DI;
using HootOut.ServerEmojis.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.ServerEmojis
{
    public class RegistrationContainer : IRegistrationContainer
    {
        public void Register(ContainerBuilder builder)
        {
            builder.RegisterType<ServerEmojiService>().As<IServerEmojiService>().SingleInstance();
        }
    }
}
