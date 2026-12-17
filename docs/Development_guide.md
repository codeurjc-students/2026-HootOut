# Development Guide:

## Introduction:

HootOut is a distributed web application, the client application is called frontend and all the server services are called backend.

The frontend is a Single Page Application ([SPA](https://developer.mozilla.org/en-US/docs/Glossary/SPA)) with [Vue.js 3](https://vuejs.org/).

The backend will consist of two applications built with [ASP.NET Core 10](https://dotnet.microsoft.com/en-us/apps/aspnet). One will be a REST API server and the other a WebSocket server. We will use RabbitMQ as a message broker to handle communication between servers. The main database will be PostgreSQL

| Servcie            | Type                  | Technologies                   | Tools                             | Quality Assurance                                             | Deployment                      | Development Proccess                                       |
| ------------------ | --------------------- | ------------------------------ | --------------------------------- | ------------------------------------------------------------- | ------------------------------- | ---------------------------------------------------------- |
| Fronted            | SPA                   | Vue.js 3, HTML, CSS, JS and TS | Visual Studio Code                | Vitest, Playwright, Sonar                                     | HTML, CSS and JS artifact       | Iterative and incremental with git, CI with Github Actions |
| Backend API        | REST API              | ASP.NET Core 10                | Visual Studio, Visual Studio Code | XUnit, TestContainers, Microsoft.AspNetCore.Mvc.Testing Sonar | Docker Image                    | Iterative and incremental with git, CI with Github Actions |
| Backend WebSockets | WebSocket Server      | ASP.NET Core 10                | Visual Studio, Visual Studio Code | XUnit, TestContainers, Microsoft.AspNetCore.Mvc.Testing Sonar | Docker Image                    | Iterative and incremental with git, CI with Github Actions |
| PostgreSQL DB      | Relational DB         | PostgreSQL v18.6               | pgadmin 4                         |                                                               | Docker Image, dedicated service | Iterative and Incremental                                  |
| RabbitMQ           | Message Broker        | RabbitMQ 4.3.6                 | Management Plugin                 |                                                               | Docker Image, dedicated service | Iterative and Incremental                                  |
| RedisDB            | In Memory DB          | valkey 8                       |                                   |                                                               | Docker Image, dedicated service | Iterative and Incremental                                  |
| RustFS             | S3 Compatible Storage | rustfs:1.0.3 8                 |                                   |                                                               | Docker Image, dedicated service | Iterative and Incremental                                  |

## Technologies:

### Frontend:

#### [Vue.js](https://vuejs.org/)

Vue is a JavaScript framework for building user interfaces. It builds on top of standard HTML, CSS, and JavaScript and provides a declarative, component-based programming model.

We will use Vue's [Composition API](https://vuejs.org/guide/introduction.html#composition-api) and [Singe-File Componets](https://vuejs.org/guide/scaling-up/sfc.html).

#### [TypeScript](https://www.typescriptlang.org/)

TypeScript is a strongly typed programming language that builds on JavaScript. We will use Vue with Typescript to write type-safe components.

#### [Vite](https://vite.dev/)

Vite is a build tool that aims to provide a faster and leaner development experience for modern web projects. Consists on a dev server that provides rich feature enhancements over native ES modules, for example extremely fast Hot Module Replacement (HMR) and a build command that bundles the code to output highly optimized static assets for production.

#### [Playwright](https://playwright.dev/)

Playwright is a framework for web automation and testing. It drives Chromium, Firefox, and WebKit with a single API — in your tests, in your scripts, and as a tool for AI agents.

### Backend:

#### [ASP.NET Core 10](https://dotnet.microsoft.com/en-us/apps/aspnet)

.NET is a developer platform made up of tools, programming languages, and libraries for building many different types of applications.

ASP.NET Core extends the .NET developer platform with tools and libraries specifically for building web apps. It's Cross-platform and Open source, and we will use it with C#.

#### [PostgreSQL](https://www.postgresql.org/)

PostgreSQL is a powerful, open source object-relational database system that uses and extends the SQL language combined with many features that safely store and scale the most complicated data workloads.

PostgreSQL has earned a strong reputation for its proven architecture, reliability, data integrity, robust feature set, extensibility, and the dedication of the open source community behind the software to consistently deliver performant and innovative solutions. PostgreSQL runs on all major operating systems, has been ACID-compliant since 2001, and has powerful add-ons

#### [Autofac](https://autofac.org/)

Autofac is an addictive Inversion of Control container for .NET Core, ASP.NET Core and more.

#### [Npgsql](https://www.npgsql.org/)

Npgsql is an open source ADO.NET Data Provider for PostgreSQL, it allows programs written in C#, Visual Basic, F# to access the PostgreSQL database server. It is implemented in 100% C# code, is free and is open source.

#### [Dapper](https://github.com/dapperlib/dapper)

Dapper is an open-source object-relational mapping (ORM) library for .NET and .NET Core applications. The library allows developers to quickly and easily access data from databases without the need to write tedious code. Dapper allows you to execute raw SQL queries, map the results to objects, and execute stored procedures, among other things. It is available as a NuGet package.

Dapper is lightweight and fast, making it an ideal choice for applications that require low latency and high performance.

#### [RabbitMQ](https://www.rabbitmq.com/)

RabbitMQ is a powerful, enterprise grade open source messaging and streaming broker that enables efficient, reliable and versatile communication for applications — perfect for distributed microservices, real-time data, and IoT. RabbitMQ is Free and Open Source

#### [RustFS](https://github.com/rustfs/rustfs)

RustFS is a high-performance, distributed object storage system built in Rust. It offers broad S3 API compatibility for supported features, is completely open-source, and is optimized for data lakes, AI, and big data workloads.

#### [Redis](https://github.com/redis/redis)

Redis is an in-memory key–value database, used as a distributed cache and message broker, with optional durability.
Redis offers low-latency reads and writes, making it particularly suitable for use cases that require a cache.

## Tools:

#### [Visual Studio Code](https://code.visualstudio.com/)

Visual Studio Code is an IDE developed by Microsoft for Windows, Linux, macOS and web browsers. It has extensions to add functionality and to support most programming languages.

Features include support for debugging, syntax highlighting, intelligent code completion, snippets, code refactoring, and embedded version control with Git. Visual Studio Code provides a fully featured integrated terminal that opens at the root of the current workspace

#### [Visual Studio 2026](https://visualstudio.microsoft.com/es/)

Visual Studio is and IDE developed by Microsoft. It supports syntax highlighting and code completion using IntelliSense for variables, functions, methods, loops, and LINQ queries. Visual Studio includes a debugger that works both as a source-level debugger and as a machine-level debugger. Visual Studio allows developers to write extensions for Visual Studio to extend its capabilities. These extensions "plug into" Visual Studio and extend its functionality. Extensions come in the form of macros, add-ins, and packages.

#### [Docker](https://www.docker.com/)

Docker is a set of products that uses operating system-level virtualization to deliver software in packages called containers. Docker automates the deployment of applications within lightweight containers, enabling them to run consistently across different computing environments.

#### [OpenAPI V3](https://www.openapis.org/)

The OpenAPI Specification (OAS) defines a standard, programming language-agnostic interface description for HTTP APIs, which allows both humans and computers to discover and understand the capabilities of a service without requiring access to source code, additional documentation, or inspection of network traffic.

## Architecture:

### Domain Model:

```mermaid
---
config:
  layout: elk
---
erDiagram
    UserInfo {
        uuid Id PK
        string Username
        string Email
        string PasswordHash
        uuid ProfilePictureId
    }
    MediaFile {
        uuid Id
        string FileName
        string Checksum
        long BytesSize
        string ContentType
        string Url
        uuid OwnerId
    }
    ChatServer {
        uuid Id PK
        string Name
        string Description "nullable"
        uuid OwnerId FK
        uuid ProfilePictureId FK "nullable"
    }
    ChatChannel {
        uuid Id PK
        string Name
        uuid ChatServerId FK
        uuid ChatConversationId FK "unique"
    }
    ChatConversation {
        uuid Id PK
        ChatConversationType ConversationType "Direct | Channel"
    }
    DirectConversation {
        uuid Id PK
        uuid ChatConversationId FK "unique"
        uuid User1Id FK "User1Id < User2Id"
        uuid User2Id FK
    }
    ChatMessage {
        uuid Id PK
        uuid AuthorId FK
        uuid ChatConversationId FK
        ChatMessageType Type "Text | Sticker"
        string Content
    }
    ChatMessageAttachment {
        uuid Id PK
        uuid MessageId FK
        uuid MediaFileId FK
    }
    ChatMessageSticker {
        uuid Id PK
        uuid MessageId FK "unique"
        uuid StickerId FK
    }
    ServerInvitation {
        uuid Id PK
        uuid ChatServerId FK
        uuid InvitedBy FK
        uuid UserId FK
        InvitationStatus Status "Pending | Accepted | Rejected | Revoked"
    }
    ServerMember {
        uuid Id PK
        uuid ChatServerId FK
        uuid UserId FK
        uuid InvitationId FK "nullable"
    }
    ServerRole {
        uuid Id PK
        string Name
        uuid ChatServerId FK
        ServerRoleType Type "Custom | Default | Admin"
    }
    RolePermission {
        uuid Id PK
        uuid ServerRoleId FK
        ServerPermissionType Permission
    }
    MemberRole {
        uuid Id PK
        uuid ServerMemberId FK
        uuid ServerRoleId FK
    }
    ServerEmoji {
        uuid Id PK
        string Name
        uuid ChatServerId FK
        uuid MediaFileId FK
        uuid CreatorId FK
    }
    ServerSticker {
        uuid Id PK
        string Name
        uuid ChatServerId FK
        uuid MediaFileId FK
        uuid CreatorId FK
    }
    FriendRequest {
        uuid Id PK
        uuid InvitedBy FK
        uuid UserId FK
        InvitationStatus Status "Pending | Accepted | Rejected | Cancelled"
    }
    FriendRelation {
        uuid Id PK
        uuid User1Id FK "User1Id < User2Id"
        uuid User2Id FK
        uuid FriendRequestId FK "nullable"
    }

    %% Users and files
    UserInfo ||--o{ MediaFile : uploads
    MediaFile |o--o{ UserInfo : "profile picture of"

    %% Servers
    UserInfo ||--o{ ChatServer : owns
    MediaFile |o--o{ ChatServer : "profile picture of"
    ChatServer ||--o{ ChatChannel : has
    ChatServer ||--o{ ServerMember : "has members"
    UserInfo ||--o{ ServerMember : "is member"
    ChatServer ||--o{ ServerInvitation : "has invitations"
    UserInfo ||--o{ ServerInvitation : invites
    UserInfo ||--o{ ServerInvitation : "is invited"
    ServerInvitation |o--o| ServerMember : "accepted as"

    %% Roles and permissions
    ChatServer ||--o{ ServerRole : has
    ServerRole ||--o{ RolePermission : grants
    ServerRole ||--o{ MemberRole : "assigned in"
    ServerMember ||--o{ MemberRole : has

    %% Emojis and stickers
    ChatServer ||--o{ ServerEmoji : has
    ChatServer ||--o{ ServerSticker : has
    MediaFile ||--o{ ServerEmoji : "image of"
    MediaFile ||--o{ ServerSticker : "image of"
    UserInfo ||--o{ ServerEmoji : creates
    UserInfo ||--o{ ServerSticker : creates

    %% Conversations and messages
    ChatConversation ||--o| ChatChannel : "messages of"
    ChatConversation ||--o| DirectConversation : "messages of"
    UserInfo ||--o{ DirectConversation : "user 1"
    UserInfo ||--o{ DirectConversation : "user 2"
    ChatConversation ||--o{ ChatMessage : contains
    UserInfo ||--o{ ChatMessage : writes
    ChatMessage ||--o{ ChatMessageAttachment : has
    MediaFile ||--o{ ChatMessageAttachment : "is attached as"
    ChatMessage ||--o| ChatMessageSticker : shows
    ServerSticker ||--o{ ChatMessageSticker : "used in"

    %% Friends
    UserInfo ||--o{ FriendRequest : sends
    UserInfo ||--o{ FriendRequest : receives
    UserInfo ||--o{ FriendRelation : "user 1"
    UserInfo ||--o{ FriendRelation : "user 2"
    FriendRequest |o--o| FriendRelation : creates
```

### Backend Architecture:

```mermaid
---
config:
  flowchart:
    curve: step
---
flowchart LR
    subgraph Controllers
        direction TB
        AuthenticationController
        UsersController
        FriendsController
        ChatServersController
        ServerRoleController
        ServerEmojiController
        ServerStickerController
        ChatChannelsController
        ChatConversationsController
        ChatMessagesController
        FilesController
        WebSocketController
    end

    subgraph Services
        direction TB
        AuthenticationService
        AuthTokenService
        PasswordHasherService
        RsaKeyProvider
        UserService
        FriendsService
        ChatServerService
        ServerMemberPresenceService
        PermissionsService
        ServerEmojiService
        ServerStickerService
        ChatChannelsService
        DirectConversationsService
        ChatConversationsService
        ChatMessageService
        ChatMessageAttachmentService
        MediaFileService
        FileStorageService
        MediaUrlService
        WSServices["WSConnectionManager<br/>WSConnectionHandler<br/>WSMessageDeserializer + WS handlers<br/>WSPubSubService<br/>PresenceTracker<br/>PresenceBackgroundService<br/>PubSubQueueConsumerService"]
    end

    subgraph Repositories["Repositories and Savers"]
        direction TB
        AuthData["RefreshTokenService<br/>WSTicketService<br/>(direct SQL)"]
        UserData["UserRepository<br/>UserSaver"]
        FriendData["FriendRequestRepository<br/>FriendRelationRepository<br/>FriendRequestSaver"]
        ServerData["ChatServerRepository<br/>ChatServerSaver<br/>ServerInvitationRepository<br/>ServerInvitationSaver<br/>ServerMemberRepository<br/>ServerMemberSaver"]
        PermissionData["PermissionsRepository<br/>ServerRoleSaver<br/>PermissionsSaver<br/>RoleMemberSaver"]
        EmojiData["ServerEmojiRepository<br/>ServerEmojiSaver"]
        StickerData["ServerStickerRepository<br/>ServerStickerSaver"]
        ChannelData["ChatChannelRepository<br/>ChatChannelsSaver"]
        ConversationData["ChatConversationRepository<br/>DirectConversationsRepository"]
        MessageData["ChatMessageRepository<br/>ChatMessageSaver<br/>ChatMessageStickerSaver"]
        AttachmentData["ChatMessageAttachmentRepository<br/>ChatMessageAttachmentSaver"]
        MediaData["MediaFileRepository<br/>MediaFileSaver"]
        RabbitPubSubService
        RedisPresenceStore
    end

    subgraph Providers
        direction TB
        PostgreSQLProvider[("PostgreSQLProvider<br/>IPersistenceProvider")]
        S3ClientProvider[("S3ClientProvider")]
        RabbitEnvironmentConnectionFactory[("RabbitEnvironment<br/>ConnectionFactory")]
        RedisEnvironmentConnectionFactory[("RedisEnvironment<br/>ConnectionFactory")]
    end

    %% Controllers -> services
    AuthenticationController --> AuthenticationService
    UsersController --> UserService
    FriendsController --> FriendsService
    ChatServersController --> ChatServerService
    ChatServersController --> ServerMemberPresenceService
    ServerRoleController --> PermissionsService
    ServerEmojiController --> ServerEmojiService
    ServerStickerController --> ServerStickerService
    ChatChannelsController --> ChatChannelsService
    ChatConversationsController --> DirectConversationsService
    ChatMessagesController --> ChatMessageService
    FilesController --> FileStorageService
    WebSocketController --> WSServices

    %% Services -> services (dashed)
    AuthenticationService -.-> UserService
    AuthenticationService -.-> AuthTokenService
    AuthenticationService -.-> PasswordHasherService
    AuthTokenService -.-> RsaKeyProvider
    UserService -.-> MediaFileService
    FriendsService -.-> UserService
    ChatServerService -.-> UserService
    ChatServerService -.-> PermissionsService
    ChatServerService -.-> MediaFileService
    ServerEmojiService -.-> ChatServerService
    ServerEmojiService -.-> PermissionsService
    ServerStickerService -.-> ChatServerService
    ServerStickerService -.-> PermissionsService
    ChatChannelsService -.-> ChatServerService
    ChatChannelsService -.-> PermissionsService
    ChatMessageService -.-> ChatServerService
    ChatMessageService -.-> FriendsService
    ChatMessageService -.-> ChatConversationsService
    ChatMessageService -.-> ChatMessageAttachmentService
    ChatMessageService -.-> ServerEmojiService
    ChatMessageService -.-> ServerStickerService
    WSServices -.-> ChatMessageService
    WSServices -.-> UserService
    WSServices -.-> FriendsService
    WSServices -.-> ChatServerService

    %% Services -> repositories and savers
    AuthenticationService --> AuthData
    AuthenticationService --> UserData
    UserService --> UserData
    FriendsService --> FriendData
    ChatServerService --> ServerData
    ServerMemberPresenceService --> ServerData
    PermissionsService --> PermissionData
    ServerEmojiService --> EmojiData
    ServerStickerService --> StickerData
    ChatChannelsService --> ChannelData
    DirectConversationsService --> ConversationData
    ChatConversationsService --> ConversationData
    ChatMessageService --> MessageData
    ChatMessageAttachmentService --> AttachmentData
    MediaFileService --> MediaData
    FileStorageService --> MediaData
    WSServices --> RabbitPubSubService
    WSServices --> RedisPresenceStore
    WebSocketController --> AuthData
    ServerMemberPresenceService --> RedisPresenceStore

    %% Repositories -> providers
    AuthData & UserData & FriendData & ServerData & PermissionData & EmojiData & StickerData & ChannelData & ConversationData & MessageData & AttachmentData & MediaData --> PostgreSQLProvider
    ChatServerService -- transactions --> PostgreSQLProvider
    FileStorageService --> S3ClientProvider
    MediaUrlService --> S3ClientProvider
    RabbitPubSubService --> RabbitEnvironmentConnectionFactory
    RedisPresenceStore --> RedisEnvironmentConnectionFactory

    classDef controller fill:#c8f08f,stroke:#333,color:#000
    classDef service fill:#ffc9d4,stroke:#333,color:#000
    classDef data fill:#a7c8f0,stroke:#333,color:#000
    classDef provider fill:#7b7bff,stroke:#333,color:#fff
    class AuthenticationController,UsersController,FriendsController,ChatServersController,ServerRoleController,ServerEmojiController,ServerStickerController,ChatChannelsController,ChatConversationsController,ChatMessagesController,FilesController,WebSocketController controller
    class AuthenticationService,AuthTokenService,PasswordHasherService,RsaKeyProvider,UserService,FriendsService,ChatServerService,ServerMemberPresenceService,PermissionsService,ServerEmojiService,ServerStickerService,ChatChannelsService,DirectConversationsService,ChatConversationsService,ChatMessageService,ChatMessageAttachmentService,MediaFileService,FileStorageService,MediaUrlService,WSServices service
    class AuthData,UserData,FriendData,ServerData,PermissionData,EmojiData,StickerData,ChannelData,ConversationData,MessageData,AttachmentData,MediaData,RabbitPubSubService,RedisPresenceStore data
    class PostgreSQLProvider,S3ClientProvider,RabbitEnvironmentConnectionFactory,RedisEnvironmentConnectionFactory provider
```

### Client Architecture:

Home, login and register

```mermaid
---
config:
  flowchart:
    curve: step
---
flowchart LR
    subgraph Views
        direction TB
        HomeView
        LoginView
        RegisterView
    end
    subgraph Layouts
        direction TB
        HomeLayout
    end
    subgraph Components
        direction TB
        Login
        Register
    end
    subgraph Stores
        direction TB
        AuthStore
    end

    %% Renders (imports, layouts and router children)
    RegisterView --> HomeLayout
    LoginView --> HomeLayout
    HomeView --> HomeLayout
    LoginView --> Login
    RegisterView --> Register

    %% Uses stores and services
    Login -.-> AuthStore
    Register -.-> AuthStore

    classDef view fill:#c8f08f,stroke:#333,color:#000
    classDef component fill:#e98bb4,stroke:#333,color:#000
    classDef store fill:#f0c430,stroke:#333,color:#000
    classDef service fill:#a7c8f0,stroke:#333,color:#000
    classDef infra fill:#7b7bff,stroke:#333,color:#fff
    class HomeView,LoginView,RegisterView view
    class Login,Register,HomeLayout component
    class AuthStore store
```

Chat (servers and direct conversations)

```mermaid
---
config:
  flowchart:
    curve: step
---
flowchart LR
    subgraph Views
        direction TB
        ChatView
        DirectConversationView
    end
    subgraph Layouts
        direction TB
        MainLayout
    end
    subgraph Components
        direction TB
        ChannelsList
        ChatConversationView
        ChatInfo
        ChatLayout
        ChatLeftBar
        ChatMessageBar
        ChatMessages
        ChatSideBar
        CreateChannel
        CreateChannelForm
        CreateServerForm
        FriendsBar
        FriendsList
        InviteMemberForm
        SendFriendRequestForm
        ServerChannelsBar
        ServerList
        ServerMembersPanel
        ServerName
        UpdateChannelForm
    end
    subgraph Stores
        direction TB
        ConversationStore
        DirectConversationStore
        PresenceStore
        ServerEmojisStore
        ServerInfoStore
        ServerMembersStore
        ServerStickersStore
    end
    subgraph Services
        direction TB
        ChatChannelService
        ChatServerService
        FriendsService
        MediaFileService
        WebSocketsMessageService
    end

    %% Renders (imports, layouts and router children)
    DirectConversationView --> MainLayout
    ChatView --> MainLayout
    ChatView --> ChatLayout
    DirectConversationView --> ChatConversationView
    DirectConversationView --> ChatSideBar
    DirectConversationView --> FriendsBar
    ChatLayout --> ChatConversationView
    ChatLayout --> ChatLeftBar
    ChatLayout --> ChatSideBar
    ChatLayout --> ServerMembersPanel
    ChatConversationView --> ChatInfo
    ChatConversationView --> ChatMessageBar
    ChatConversationView --> ChatMessages
    ChatSideBar --> CreateServerForm
    ChatSideBar --> ServerList
    FriendsBar --> FriendsList
    FriendsBar --> SendFriendRequestForm
    ChatLeftBar --> ServerChannelsBar
    ServerChannelsBar --> ChannelsList
    ServerChannelsBar --> CreateChannel
    ServerChannelsBar --> ServerName
    ChannelsList --> UpdateChannelForm
    CreateChannel --> CreateChannelForm
    ServerName --> InviteMemberForm

    %% Uses stores and services
    ChannelsList -.-> ServerInfoStore
    ChatConversationView -.-> ServerInfoStore
    ChatLayout -.-> ServerInfoStore
    ChatLayout -.-> WebSocketsMessageService
    ChatLeftBar -.-> ServerInfoStore
    ChatMessageBar -.-> ConversationStore
    ChatMessageBar -.-> MediaFileService
    ChatMessageBar -.-> ServerEmojisStore
    ChatMessageBar -.-> ServerInfoStore
    ChatMessageBar -.-> ServerStickersStore
    ChatMessageBar -.-> WebSocketsMessageService
    ChatMessages -.-> ConversationStore
    ChatMessages -.-> ServerEmojisStore
    ChatMessages -.-> ServerInfoStore
    ChatSideBar -.-> ServerInfoStore
    ChatView -.-> WebSocketsMessageService
    CreateChannel -.-> ServerInfoStore
    CreateChannelForm -.-> ChatChannelService
    CreateServerForm -.-> ChatServerService
    CreateServerForm -.-> MediaFileService
    DirectConversationView -.-> ConversationStore
    DirectConversationView -.-> DirectConversationStore
    DirectConversationView -.-> ServerInfoStore
    DirectConversationView -.-> WebSocketsMessageService
    FriendsList -.-> DirectConversationStore
    FriendsList -.-> FriendsService
    InviteMemberForm -.-> ChatServerService
    SendFriendRequestForm -.-> FriendsService
    ServerList -.-> ServerInfoStore
    ServerMembersPanel -.-> PresenceStore
    ServerMembersPanel -.-> ServerMembersStore
    ServerName -.-> ServerInfoStore
    UpdateChannelForm -.-> ChatChannelService
    UpdateChannelForm -.-> ServerInfoStore

    classDef view fill:#c8f08f,stroke:#333,color:#000
    classDef component fill:#e98bb4,stroke:#333,color:#000
    classDef store fill:#f0c430,stroke:#333,color:#000
    classDef service fill:#a7c8f0,stroke:#333,color:#000
    classDef infra fill:#7b7bff,stroke:#333,color:#fff
    class ChatView,DirectConversationView view
    class ChannelsList,ChatConversationView,ChatInfo,ChatLayout,ChatLeftBar,ChatMessageBar,ChatMessages,ChatSideBar,CreateChannel,CreateChannelForm,CreateServerForm,FriendsBar,FriendsList,InviteMemberForm,SendFriendRequestForm,ServerChannelsBar,ServerList,ServerMembersPanel,ServerName,UpdateChannelForm,MainLayout component
    class ConversationStore,DirectConversationStore,PresenceStore,ServerEmojisStore,ServerInfoStore,ServerMembersStore,ServerStickersStore store
    class ChatChannelService,ChatServerService,FriendsService,MediaFileService,WebSocketsMessageService service
```

Server settings

```mermaid
---
config:
  flowchart:
    curve: step
---
flowchart LR
    subgraph Views
        direction TB
        ServerSettingsView
    end
    subgraph Layouts
        direction TB
        MainLayout
    end
    subgraph Components
        direction TB
        ActiveMembers
        AddMemberToRole
        ChatSideBar
        CreateRoleForm
        CreateServerEmojiForm
        CreateServerStickerForm
        InviteMemberForm
        RoleMembers
        RolePermissions
        RoleSettings
        RoleSettingsSections
        RolesList
        ServerEmojis
        ServerInvitations
        ServerName
        ServerSettingsMember
        ServerSettingsProfile
        ServerSettingsSections
        ServerStickers
        UpdateServerEmojiForm
        UpdateServerStickerForm
    end
    subgraph Stores
        direction TB
        ServerEmojisStore
        ServerInfoStore
        ServerStickersStore
    end
    subgraph Services
        direction TB
        ChatServerService
        MediaFileService
        PermissionsService
        WebSocketsMessageService
    end

    %% Renders (imports, layouts and router children)
    ServerSettingsView --> MainLayout
    ServerSettingsView --> ChatSideBar
    ServerSettingsView --> RoleSettingsSections
    ServerSettingsView --> RolesList
    ServerSettingsView --> ServerEmojis
    ServerSettingsView --> ServerSettingsMember
    ServerSettingsView --> ServerSettingsProfile
    ServerSettingsView --> ServerSettingsSections
    ServerSettingsView --> ServerStickers
    RoleSettingsSections --> RoleMembers
    RoleSettingsSections --> RolePermissions
    RoleSettingsSections --> RoleSettings
    RolesList --> CreateRoleForm
    ServerEmojis --> CreateServerEmojiForm
    ServerEmojis --> UpdateServerEmojiForm
    ServerSettingsMember --> ActiveMembers
    ServerSettingsMember --> ServerInvitations
    ServerSettingsSections --> ServerName
    ServerStickers --> CreateServerStickerForm
    ServerStickers --> UpdateServerStickerForm
    RoleMembers --> AddMemberToRole
    ServerName --> InviteMemberForm

    %% Uses stores and services
    ActiveMembers -.-> ChatServerService
    ActiveMembers -.-> ServerInfoStore
    ActiveMembers -.-> WebSocketsMessageService
    AddMemberToRole -.-> PermissionsService
    AddMemberToRole -.-> ServerInfoStore
    CreateRoleForm -.-> PermissionsService
    CreateServerEmojiForm -.-> MediaFileService
    CreateServerEmojiForm -.-> ServerEmojisStore
    CreateServerStickerForm -.-> MediaFileService
    CreateServerStickerForm -.-> ServerStickersStore
    InviteMemberForm -.-> ChatServerService
    RoleMembers -.-> PermissionsService
    RoleMembers -.-> ServerInfoStore
    RoleMembers -.-> WebSocketsMessageService
    RolePermissions -.-> PermissionsService
    RolePermissions -.-> ServerInfoStore
    RoleSettings -.-> PermissionsService
    RoleSettings -.-> ServerInfoStore
    RoleSettingsSections -.-> PermissionsService
    RoleSettingsSections -.-> ServerInfoStore
    RolesList -.-> PermissionsService
    RolesList -.-> ServerInfoStore
    RolesList -.-> WebSocketsMessageService
    ServerEmojis -.-> ServerEmojisStore
    ServerEmojis -.-> ServerInfoStore
    ServerInvitations -.-> ChatServerService
    ServerInvitations -.-> ServerInfoStore
    ServerName -.-> ServerInfoStore
    ServerSettingsMember -.-> ServerInfoStore
    ServerSettingsProfile -.-> ChatServerService
    ServerSettingsProfile -.-> MediaFileService
    ServerSettingsProfile -.-> ServerInfoStore
    ServerSettingsSections -.-> ServerInfoStore
    ServerSettingsView -.-> ServerInfoStore
    ServerSettingsView -.-> WebSocketsMessageService
    ServerStickers -.-> ServerInfoStore
    ServerStickers -.-> ServerStickersStore
    UpdateServerEmojiForm -.-> ServerEmojisStore
    UpdateServerStickerForm -.-> ServerStickersStore

    classDef view fill:#c8f08f,stroke:#333,color:#000
    classDef component fill:#e98bb4,stroke:#333,color:#000
    classDef store fill:#f0c430,stroke:#333,color:#000
    classDef service fill:#a7c8f0,stroke:#333,color:#000
    classDef infra fill:#7b7bff,stroke:#333,color:#fff
    class ServerSettingsView view
    class ActiveMembers,AddMemberToRole,ChatSideBar,CreateRoleForm,CreateServerEmojiForm,CreateServerStickerForm,InviteMemberForm,RoleMembers,RolePermissions,RoleSettings,RoleSettingsSections,RolesList,ServerEmojis,ServerInvitations,ServerName,ServerSettingsMember,ServerSettingsProfile,ServerSettingsSections,ServerStickers,UpdateServerEmojiForm,UpdateServerStickerForm,MainLayout component
    class ServerEmojisStore,ServerInfoStore,ServerStickersStore store
    class ChatServerService,MediaFileService,PermissionsService,WebSocketsMessageService service
```

User settings

```mermaid
---
config:
  flowchart:
    curve: step
---
flowchart LR
    subgraph Views
        direction TB
        UserSettings
    end
    subgraph Layouts
        direction TB
        MainLayout
    end
    subgraph Components
        direction TB
        ChatSideBar
        FriendRequestsSettings
        ReceivedFriendRequests
        SentFriendRequests
        UserServerInvitations
        UserSettingsProfile
        UserSettingsSections
    end
    subgraph Stores
        direction TB
        ServerInfoStore
    end
    subgraph Services
        direction TB
        ChatServerService
        FriendsService
        MediaFileService
        UserService
        WebSocketsMessageService
    end

    %% Renders (imports, layouts and router children)
    UserSettings --> MainLayout
    UserSettings --> ChatSideBar
    UserSettings --> FriendRequestsSettings
    UserSettings --> UserServerInvitations
    UserSettings --> UserSettingsProfile
    UserSettings --> UserSettingsSections
    FriendRequestsSettings --> ReceivedFriendRequests
    FriendRequestsSettings --> SentFriendRequests

    %% Uses stores and services
    ReceivedFriendRequests -.-> FriendsService
    SentFriendRequests -.-> FriendsService
    UserServerInvitations -.-> ChatServerService
    UserSettings -.-> ServerInfoStore
    UserSettings -.-> WebSocketsMessageService
    UserSettingsProfile -.-> MediaFileService
    UserSettingsProfile -.-> UserService

    classDef view fill:#c8f08f,stroke:#333,color:#000
    classDef component fill:#e98bb4,stroke:#333,color:#000
    classDef store fill:#f0c430,stroke:#333,color:#000
    classDef service fill:#a7c8f0,stroke:#333,color:#000
    classDef infra fill:#7b7bff,stroke:#333,color:#fff
    class UserSettings view
    class ChatSideBar,FriendRequestsSettings,ReceivedFriendRequests,SentFriendRequests,UserServerInvitations,UserSettingsProfile,UserSettingsSections,MainLayout component
    class ServerInfoStore store
    class ChatServerService,FriendsService,MediaFileService,UserService,WebSocketsMessageService service
```

Stores and services

```mermaid
---
config:
  flowchart:
    curve: step
---
flowchart LR
    subgraph Stores
        direction TB
        AuthStore
        ConversationStore
        DirectConversationStore
        PresenceStore
        ServerEmojisStore
        ServerInfoStore
        ServerMembersStore
        ServerStickersStore
    end
    subgraph Services
        direction TB
        ChatChannelService
        ChatMessageService
        ChatServerService
        ConversationService
        FriendsService
        MediaFileService
        PermissionsService
        ServerEmojiService
        ServerStickerService
        UserService
        WebSocketsMessageService
        PresenceSync
        ApiService
        WebSocketService
    end

    %% Uses stores and services
    ApiService -.-> AuthStore
    AuthStore -.-> ApiService
    ChatChannelService -.-> ApiService
    ChatMessageService -.-> ApiService
    ChatServerService -.-> ApiService
    ConversationService -.-> ApiService
    ConversationStore -.-> ChatMessageService
    ConversationStore -.-> WebSocketsMessageService
    DirectConversationStore -.-> ConversationService
    FriendsService -.-> ApiService
    MediaFileService -.-> ApiService
    PermissionsService -.-> ApiService
    PresenceSync -.-> PresenceStore
    PresenceSync -.-> WebSocketsMessageService
    ServerEmojiService -.-> ApiService
    ServerEmojisStore -.-> ServerEmojiService
    ServerInfoStore -.-> ChatChannelService
    ServerInfoStore -.-> ChatServerService
    ServerInfoStore -.-> ConversationStore
    ServerInfoStore -.-> PermissionsService
    ServerMembersStore -.-> ChatServerService
    ServerMembersStore -.-> PresenceStore
    ServerStickerService -.-> ApiService
    ServerStickersStore -.-> ServerStickerService
    UserService -.-> ApiService
    WebSocketsMessageService -.-> ApiService
    WebSocketsMessageService -.-> WebSocketService

    classDef view fill:#c8f08f,stroke:#333,color:#000
    classDef component fill:#e98bb4,stroke:#333,color:#000
    classDef store fill:#f0c430,stroke:#333,color:#000
    classDef service fill:#a7c8f0,stroke:#333,color:#000
    classDef infra fill:#7b7bff,stroke:#333,color:#fff
    class AuthStore,ConversationStore,DirectConversationStore,PresenceStore,ServerEmojisStore,ServerInfoStore,ServerMembersStore,ServerStickersStore store
    class ChatChannelService,ChatMessageService,ChatServerService,ConversationService,FriendsService,MediaFileService,PermissionsService,ServerEmojiService,ServerStickerService,UserService,WebSocketsMessageService,PresenceSync service
    class ApiService,WebSocketService infra
```

### Deployment:

The Frontend compiled at build time, and generates an HTML, CSS and JS file. These three files. This is the client code.

The Backend is compiled at build time and there will be 2 services, HootOut Rest API and HootOut Websocket. It is expected to have a few instances of the REST API service, but many more HootOut WebSocket services to handle real time WebSocket communication. They will sync by messages using RabbitMQ, and the data will be stored on PostgreSQL.

```mermaid
flowchart TD
    A[Vue.js client] <-->|HTTPS| B[HootOut REST API]
    A[Vue.js client] <-->|HTTPS, WSS| C[HootOut WSS]

    C <-->D
    C1[HootOut WSS] <-->  D[RabbitMQ]
    C2[HootOut WSS] <-->  D

    A1[Vue.js client 2] <--> |HTTPS, WSS| C1
    A2[Vue.js client 3] <--> |HTTPS, WSS| C2

    A1 <--> |HTTPS| B
    A2 <--> |HTTPS| B

    B --> E[PostgreSQL]
    C --> E
    C1 --> E
    C2 --> E

    B --> F[Redis]
    C --> F
    C1 --> F
    C2 --> F

    B --> G[S3]
```

### REST API Documentation

The REST API will be documented with OpenAPI, and can be found in this repository on the [/docs/api folder](/docs/api/).

[An online version can be checked at raw.github following this link](https://raw.githack.com/codeurjc-students/2026-HootOut/main/docs/api/api-docs.html).

## Quality Assurance:

### Automatic Testing:

Automatic testing is in place for both backend and frontend.

- Unit tests are meant to test isolated pieces of code (functions, classes) without dependencies.
- Integration tests are meant to test larger parts of the aplication (services, workflows) and their interaction with their dependencies. These tests can interact with external components (like databases). In our backend tests, these external components will be managed with TestContainers.
- Backend API tests are meant to test api endpoints (urls) rather than internal parts of the application. They are used to validate the content of the replies/responses.
- Frontend component tests are used to validate Vue.js components behavior mocking the backend API.
- Frontend E2E tests are used to validate the browser behavior of the frontend, making API requests to the backend.

### Frontend:

#### Unit Testing and Component Testing:

We will use [Vitest](https://vitest.dev/) for Unit and Component testing. We will also use @vue/test-utils.

Test can be run with npm:

```sh
npm run test:unit
```

And this will be the ouptut at this stage.
![vitest terminal output](/docs/images/tests/Frontend-vitest.png)

#### E2E Testing with Playwright:

We will use [Playwright](https://playwright.dev/) for E2E testing. These tests require a the backend to be running. They will generate at the end a test report, and will run the tests on various browsers.

![playwright terminal output](/docs/images/tests/Frontend-playwright-1.png)

After running `npx playwright show-report` we can open the report on the browser
![playwright test report 1](/docs/images/tests/Frontend-playwright-2.png)

Here we test that the user list on the page is not empty.
![playwright test report 1](/docs/images/tests/Frontend-playwright-3.png)

Here we tests the interaction with the webSocket server, where it returns "HELLO FROM THE SERVER " + the messaged to uppercase.
![playwright test report 1](/docs/images/tests/Frontend-playwright-4.png)

### Backend:

### Unit Testing

We use [xUnit.net v3 MTP v2](https://xunit.net/?tabs=cs) as the testing framework along with [Fluent Assertions](https://fluentassertions.com/). For unit tests, we use [Moq](https://github.com/devlooped/moq) as our mocking library. We separate the unit test of a project on their UnitTest project.

This is a output example of running: (We ignore exit code 8 is because we only run Unit Tests Projects and we skip Integration Tests projects)

```sh
dotnet test --filter DisplayName~UnitTests --ignore-exit-code 8
```

![Backend Unit Test](/docs/images/tests/Backend-UnitTests.png)

### Backend Integration and API Testing

We use the same tools we use on Unit Testing (xUnit, Moq, FluentAssertions) and we add [TestContainers](https://dotnet.testcontainers.org/) to run Docker containers we need for testing (like PostgreSQL container).

For API testing, we have API Integration test projects, and we use [ASP.NET Core MVC Tesing](https://www.nuget.org/packages/Microsoft.AspNetCore.Mvc.Testing). We start the API server and we send it requests with a test client.

This is a output example of running:

```sh
dotnet test --filter DisplayName~IntegrationTests --ignore-exit-code 8
```

![Backend Integration Test](/docs/images/tests/Backend-IntegrationTests.png)

To run all the test we can simply run:

```sh
dotnet test
```

![Backend All Tests](/docs/images/tests/Backend-AllTests.png)

### Static Code Analysis with Sonar:

We added [SonarQube](https://www.sonarsource.com/products/sonarqube/) code analysis to have insights and traceability of code coverage, analytics, etc. We set up a project for the Backend and another one for the Frontend. We can see the results on a dashboard on SonarCloud

![Sonar Dashboard](/docs/images/sonar/sonar-projects-phase3.png)

For the Backend we use [dotnet-coverage](https://www.nuget.org/packages/dotnet-coverage) to get all the tests coverage results, and for the Frontend we use [V8 Code Coverage](https://v8.dev/blog/javascript-code-coverage)

As of now, we don't have any real functionality implemented, but we have Sonar setup for the future. We added it to the CI pipeline to generate reports on pull request to main and on code changes in main.

#### Frontend Summary:

![Sonar Frontend](/docs/images/sonar/sonar-frontend-phase3.png)

#### Backend Summary:

![Sonar Backend](/docs/images/sonar/sonar-backend-phase3.png)

## Deployment:

The /docker folder has all the necessary files to make a deployment using Docker compose.
There are two Dockerfiles, one for the REST API + web application and the other for the Websockets Servcie. The web application is bundled with the REST API server. It is build and copied to the wwwroot folder. It will be served on the same port as the REST API and Websockets service with Haproxy. Haproxy will manage the https certificate, the port and the routing based on the url (/api goes to the REST API service and /ws to the Webscokets service.)
An example .env file is also provided on the /docker folder, along with the docker compose files. To generate your own https certificates follow the README.md on /backend.
The docker images, and docker compose OCI files can be found on Dockerhub: https://hub.docker.com/u/ivanmotos

## Development Process:

### Tasks Management:

The development process is iterative and incremental, following Agile principles and Extreme Programming and Kanban practices.

There is a Github Project with a Kanban board, where Github Issues are the tasks to be completed. They are first added to the Backlog, and then moved to different columns following the task progress (Ready, In Progress, In Review, Done).

Since this is the end of Phase 2, most items are on the Done column.
![Kanban Board](/docs/images/development-process/Kanban-board.png)

If we click on an issue, we can see its timeline, the branch or pull request associated to it, and comments made during development.
![Task details](/docs/images/development-process/Task_details_view.png)

### Git

This project uses Git as its version control software. We use GitFlow as the branching strategy. For each new issue, we create a new branch from main following the pattern "gh-$issueNumber/issue-short-name". When the task is ready to review, a pull request to merge into main is created. After review, we merge the pull request into main and delete the feature branch to have a clean git environment.

There are only the main branch and the branches that are in development
![Github branches](/docs/images/development-process/ExampleGithubBranch.png)

We can see the pull requests merged into main.
![Github analytics pulse](/docs/images/development-process/Github-insights-pulse.png)

Since it is an iterative and incremental process, commits are being made over time.
![Github commits](/docs/images/development-process/Github-commits-history.png)

On the [Network graph](https://github.com/codeurjc-students/2026-HootOut/network), we can see how feature branches are coming in and out of main.
![Github Network Graph](/docs/images/development-process/Github-insights-network-graph.png)

### Continuous Integration

We have setup Github Actions as our Continuous Integration pipeline. We configure them with Workflows.

We have a basic workflow called "push-unit-tests-workflow.yml" that runs each time we push commits to origin (github). In this workflow be build the applications and we run the Unit Tests. They run only if there are changes on the /backend or /frontend folder.

![Github actions backend](/docs/images/development-process/github-actions-basic-backend.png)

![Github actions frontend](/docs/images/development-process/github-actions-basic-frontend.png)

We have three workflows depending on what triggers it. They use independent workflows for frontend testing, backend testing and docker hub publishing.

- pr_open_main.yml triggers when a pull request is open, synchronized or reopened against main. It will run only backend and frontend tests.
- push_main.yml will run backend and frontend tests. If they succeed, the docker images will be published with the tag 'dev'
- release_trigger.yml will trigger on a release, and runs backend and frontend tests. If they succeed, the docker images will be published with the tag of the release and also with the tag 'latest'
- manual_publish_trigger.yml can be triggered at any point and with any branch (that has this workflow in it.) . It will run backend and frontend tests. If they succeed, the docker images will be published with the tag 'branchName-date-commitHash'

![Github actions frontend](/docs/images/development-process/github-actions-push-main.png)
![Github actions frontend](/docs/images/development-process/github-actions-pr-open-main.png)
![Github actions frontend](/docs/images/development-process/github-actions-release-trigger.png)
![Github actions frontend](/docs/images/development-process/github-actions-manual-trigger.png)
![Github actions frontend](/docs/images/development-process/docker-hub-tags.png)

## Code Editing and Execution:

### Cloning the repository:

To download the repository, you can go to the [Github HootOut Page](https://github.com/codeurjc-students/2026-HootOut) and download as a .zip file.

To clone the repository, you need [git](https://git-scm.com/) installed on your system, and in a Terminal run the following command:

```sh
git clone https://github.com/codeurjc-students/2026-HootOut.git
```

### Project Execution and Testing

Each project has its own README.md with instructions on how to run and test locally these projects:

- [Backend Readme](/backend/README.md)
- [Frontend Readme](/frontend/README.md)
