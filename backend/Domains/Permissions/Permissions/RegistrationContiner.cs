using Autofac;
using HootOut.Contracts.Permissions.Services;
using HootOut.Infraestructure.DI;
using HootOut.Permissions.Services;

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
