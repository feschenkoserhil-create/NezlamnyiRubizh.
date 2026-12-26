# Online authentication and dedicated servers

## Account login

The Android scene includes email/password, guest, Google OAuth and Facebook OAuth login paths. The server verifies signed account tokens over HTTPS during network connection approval. The signing secret remains on the auth API and must never be embedded in the APK.

## Three-server layout

The intended public fleet is three independent dedicated servers, with these human-player admission caps:
- Server 1: UDP 7777 — 60 players
- Server 2: UDP 7778 — 60 players
- Server 3: UDP 7779 — 78 players

The Android lobby reads the live registry and displays each room's current player count and configured room capacity. Each dedicated process has its own registry ID and name and publishes heartbeats every 15 seconds. Bots are supplementary battlefield population only; an empty server does not spawn bots before real players arrive.

## Deployment

1. Configure deploy/.env from deploy/.env.example on a Linux host.
2. Set the private JWT and server-registration secrets, HTTPS API URL and public host address.
3. Build the Linux headless dedicated server in the Unity workflow and extract its artifact to deploy/server/build/.
4. Open UDP ports 7777-7779.
5. Start the auth API and all three rooms using the commands in deploy/README.md.

The three rooms provide up to 198 configured human slots (60 + 60 + 78). This is not a load-tested capacity claim. A public Linux host, HTTPS reverse proxy/DNS, valid server build artifact and 60-client load tests on servers 1 and 2 and a 78-client load test on server 3 are required before calling the fleet operational.
