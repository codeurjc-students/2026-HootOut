using Autofac;
using HootOut.ChatChannels.Repositories;
using HootOut.ChatConversations.Repositories;
using HootOut.ChatMessages.Repositories;
using HootOut.ChatServers.Repositories;
using HootOut.CommonDomain.DefaultValues;
using HootOut.CommonDomain.Persistence;
using HootOut.Contracts.Common.Saver;
using HootOut.Friends.Repositories;
using HootOut.Infraestructure.DI;
using HootOut.MediaFiles.Repositories;
using HootOut.Permissions.Repositories;
using HootOut.PostgreSQL.Dapper;
using HootOut.PostgreSQL.DBScripts;
using HootOut.PostgreSQL.Repositories.ChatChannels;
using HootOut.PostgreSQL.Repositories.ChatConversation;
using HootOut.PostgreSQL.Repositories.ChatMessages;
using HootOut.PostgreSQL.Repositories.ChatServers;
using HootOut.PostgreSQL.Repositories.Friends;
using HootOut.PostgreSQL.Repositories.MediaFiles;
using HootOut.PostgreSQL.Repositories.Permissions;
using HootOut.PostgreSQL.Repositories.ServerEmojis;
using HootOut.PostgreSQL.Repositories.ServerStickers;
using HootOut.PostgreSQL.Repositories.Users;
using HootOut.PostgreSQL.Services;
using HootOut.ServerEmojis.Repositories;
using HootOut.ServerStickers.Repositories;
using HootOut.Users.Repositories;
using System.Reflection;

namespace HootOut.PostgreSQL
{
    public class RegistrationContainer : IRegistrationContainer
    {
        public void Register(ContainerBuilder builder)
        {
            builder.RegisterType<DBInit>().As<IDefaultValues>().SingleInstance();
            builder.RegisterType<InitTypeMappers>().As<IDefaultValues>().SingleInstance();
            builder.RegisterType<PostgreSQLProvider>().As<IPersistenceProvider>().SingleInstance();

            RegisterSavers(builder);
            RegisterSearchs(builder);
        }

        private static void RegisterSavers(ContainerBuilder builder)
        {
            var assembly = Assembly.GetExecutingAssembly(); ;
            builder.RegisterAssemblyTypes(assembly).AsClosedTypesOf(typeof(ISaver<>)).SingleInstance();
        }
        private static void RegisterSearchs(ContainerBuilder builder)
        {
            builder.RegisterType<UserRepository>().As<IUserRepository>().SingleInstance();
            builder.RegisterType<ChatChannelRepository>().As<IChatChannelRepository>().SingleInstance();
            builder.RegisterType<ChatMessageRepository>().As<IChatMessageRepository>().SingleInstance();
            builder.RegisterType<ChatServerRepository>().As<IChatServerRepository>().SingleInstance();
            builder.RegisterType<MediaFileRepository>().As<IMediaFileRepository>().SingleInstance();
            builder.RegisterType<ChatMessageAttachmentRepository>().As<IChatMessageAttachmentRepository>().SingleInstance();
            builder.RegisterType<ServerMemberRepository>().As<IServerMemberRepository>().SingleInstance();
            builder.RegisterType<ServerInvitationRepository>().As<IServerInvitationRepository>().SingleInstance();
            builder.RegisterType<FriendRequestRepository>().As<IFriendRequestRepository>().SingleInstance();
            builder.RegisterType<FriendRelationRepository>().As<IFriendRelationRepository>().SingleInstance();
            builder.RegisterType<ChatConversationRepository>().As<IChatConversationsRepository>().SingleInstance();
            builder.RegisterType<DirectConversationsRepository>().As<IDirectConversationsRepository>().SingleInstance();
            builder.RegisterType<PermissionsRepository>().As<IPermissionsRepository>().SingleInstance();
            builder.RegisterType<ServerEmojiRepository>().As<IServerEmojiRepository>().SingleInstance();
            builder.RegisterType<ServerStickerRepository>().As<IServerStickerRepository>().SingleInstance();
        }
    }
}
