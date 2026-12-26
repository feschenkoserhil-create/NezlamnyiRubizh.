# Public online services

The repository contains a Node.js account API and a Docker deployment definition for the Unity dedicated servers.

## Account API setup

1. Copy .env.example to .env in this directory on a Linux host. Do not commit the real .env file.
2. Set NR_AUTH_JWT_SECRET and NR_SERVER_REGISTRATION_KEY to two different private random values of at least 32 characters. Set NR_SERVER_PUBLIC_ADDRESS to the public IP or DNS name of the host running the three game servers.
3. Set PUBLIC_BASE_URL to the public HTTPS URL of this service.
4. Create a Google OAuth Web application and set GOOGLE_CLIENT_ID / GOOGLE_CLIENT_SECRET if Google login is wanted.
5. Create a Facebook Login app and set FACEBOOK_APP_ID / FACEBOOK_APP_SECRET if Facebook login is wanted.
6. Start the API: docker compose --env-file deploy/.env -f deploy/docker-compose.yml up -d --build auth
7. Put the API behind HTTPS and check https://YOUR_HOST/health.

## Three dedicated game servers

The deployment defines three independent rooms with per-room human connection caps:
- Server 1: public UDP 7777, 60 players
- Server 2: public UDP 7778, 60 players
- Server 3: public UDP 7779, 78 players

All three containers use the same Unity Linux dedicated-server build, but have separate ports, IDs and names. Each publishes its own 15-second heartbeat, so the Android server browser lists them independently.

After a successful Unity Android workflow, download the NezlamnyiRubizh-Linux-Dedicated-Server artifact and extract it into deploy/server/build/ on the Linux host. Configure deploy/.env with the public address, HTTPS API URL and private registration key. Open inbound UDP 7777-7779 in the host firewall/security group.

Start all three:
docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile game up -d --build game-server-1 game-server-2 game-server-3

The three rooms provide up to 198 human player slots (60 + 60 + 78) in total. Server 3 deliberately has 18 more places than either of the first two rooms; its configured ceiling is 78, not 60. The 60/60/78 player limits are configured admission ceilings, not a measured performance guarantee. Load tests with 60 clients on servers 1 and 2 and 78 clients on server 3 are still required.

## Deployment boundary

These files prepare the services; they do not provision a public VM, DNS name, HTTPS certificate or OAuth developer applications. A reachable Linux host, successful Unity dedicated-server build artifact, valid secrets and public network access are still required. No public servers are currently claimed as deployed merely because these definitions exist.
