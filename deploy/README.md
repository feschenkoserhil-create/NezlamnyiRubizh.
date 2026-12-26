# Public online services

The repository now contains a Node.js account API and a Docker deployment definition for the Unity dedicated server.

## Account API setup

1. Copy .env.example to .env in this directory on a Linux host. Do not commit the real .env file.
2. Set NR_AUTH_JWT_SECRET and NR_SERVER_REGISTRATION_KEY to two different private random values of at least 32 characters. Set NR_SERVER_PUBLIC_ADDRESS to the public IP or DNS name of the dedicated server.
3. Set PUBLIC_BASE_URL to the public HTTPS URL of this service.
4. Create a Google OAuth Web application. Add https://YOUR_HOST/auth/google/callback as an authorized redirect URI, then set GOOGLE_CLIENT_ID and GOOGLE_CLIENT_SECRET.
5. Create a Facebook Login app. Add https://YOUR_HOST/auth/facebook/callback to its valid OAuth redirect URIs, then set FACEBOOK_APP_ID and FACEBOOK_APP_SECRET.
6. Start the API from the repository root:
   docker compose --env-file deploy/.env -f deploy/docker-compose.yml up -d --build auth
7. Check https://YOUR_HOST/health. Google and Facebook should both report true when configured. Email registration/login is available without an external provider.

The API supports persistent email/password accounts, guest accounts, Google OAuth, Facebook Login, signed 12-hour game tokens and a live dedicated-server registry. Email passwords are stored as salted scrypt hashes in a persistent Docker volume; email confirmation and password reset are not implemented yet. Email passwords are stored as salted scrypt hashes in a Docker volume; plaintext passwords are not stored. Email verification and password-reset flows are not included yet. The signing secret remains on the auth API. Do not put provider credentials or the signing secret in the APK or source control. Put the API behind an HTTPS reverse proxy before public use.

## Dedicated game server

The Unity Android workflow builds a Linux headless dedicated server and runs a UDP startup smoke test. After a successful run, download the NezlamnyiRubizh-Linux-Dedicated-Server artifact and extract its contents into deploy/server/build/ on the Linux host.

Start the server:
docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile game up -d --build game-server

Open the configured UDP port (default 7777) in the host firewall/security group. The server verifies each player's signed token by calling the auth API over HTTPS. The same public HTTPS address is passed to the dedicated server as NR_AUTH_API_URL. The server publishes a room heartbeat every 15 seconds using NR_SERVER_REGISTRATION_KEY; the Android lobby can list and join live rooms.

## Deployment boundary

These files prepare the services; they do not provision a public VM, DNS name, HTTPS certificate or OAuth developer applications. A reachable Linux host and valid Google/Facebook application credentials are still required. The 128-player room value is an admission ceiling, not a measured capacity guarantee.
