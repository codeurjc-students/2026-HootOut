using Autofac;
using HootOut.Contracts.Permissions.Services;
using HootOut.Infraestructure.DI;
using HootOut.Permissions.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace HootOut.Permissions
{
    public sealed class RegistrationContiner : IRegistrationContainer
    {
        public void Register(ContainerBuilder builder)
        {
            builder.RegisterType<PermissionsService>().As<IPermissionsService>().SingleInstance();
        }
    }
}
