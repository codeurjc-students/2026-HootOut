using Autofac;
using HootOut.Contracts.ServerStickers.Services;
using HootOut.Infraestructure.DI;
using HootOut.ServerStickers.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.ServerStickers
{
    public class RegistrationContainer : IRegistrationContainer
    {
        public void Register(ContainerBuilder builder)
        {
            builder.RegisterType<ServerStickerService>().As<IServerStickerService>().SingleInstance();
        }
    }
}
