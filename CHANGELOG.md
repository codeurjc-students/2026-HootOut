## [0.2.0] - 2026/12/20

#### Added

- Added custom Stickers in Servers. Users can upload images to a Server and send them as Stickers. Messages can be of type "text" or "sticker"
- Added custom Emojis in Servers. Users can upload images to a Server and send them as part of the messages as Emojis.
- Added roles and permissions in Servers. Users can create roles, assign members and permissions to a role.
- Users can see the connection status (connected or disconnected) of friends and server members.
- Users can see the profile picture of friends, server members and in direct messages.
- Users can upload a profile picture from server settings.
- Users can upload a profile picture when creating a new server.
- Users can see the connection status of friends and server members.
- Users have a connection status.
- Users can send direct messages to friends.
- Users can accept, reject or revoke friend requests.
- Users can send friend requests to other Users.

## [0.1.0] - 2026/11/12

#### Added

- Users can see the members of a Server.
- Users can see and revoke Server invitations inside a Server.
- Users can see, accept or reject their invitations to Servers.
- Users can invite other Users to a Server.
- Messages are retrieved paginated on the frontend, and the user can request more if there are any.
- Users can preview the attachments on the chat view, open them in a modal and download those files.
- Users can send images, gifs, videos, audio and document files as message attachments.
- Users can Create, Edit and Delete Channels inside Servers. Channels have only a name.
- Users can Create Servers with a Name and Description.
- Added RabbitMQ to the Backend, so we can have multiple WSServices running at the same time.
- Added Home page.
- Backend and frontend now uses HTTPS and WSS instead of HTTP and WS.
- User registration and Login. Auth with JWT access and refresh tokens.
- Frontend router redirection for Unauthorized users.
- Backend API and WebSocket secured with Authorization
- Users can send messages through WebSockets and other users subscribed to that channel will receive them.
- Saving Channels and Messages to DB.

#### Removed

- Removed temporal files and code that was used as a starting point (home page user list and ws communication).

## [0.0.1] - 2026/09/28

#### Added

- /frontend folder for Vue.js frontend project.
- /backend folder for the ASP.NET Core 10 backend solution.
- Minimal frontend page in / to show backend connection.
- Mininal backend API and Websocket services that connects to the PostgresDB.
- Initial frontend unit, component and E2E tests.
- Initial backend unit, integration and API tests.
- Continuos Integration with Github Actions on the .github/workflows folder.
- Docker compose file to run the backend locally.
- /docs folder to keep the project documentation.
- /docs/api folder to have OpenAPI documentation.
