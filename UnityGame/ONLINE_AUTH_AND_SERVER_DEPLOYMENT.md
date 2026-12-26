# Online authentication and dedicated server

## Account login

The Android scene now has a sign-in gate with:
- Persistent email/password registration and login (salted scrypt password hashes).
- Guest account creation through the auth API.
- Google OAuth authorization-code flow.
- Facebook Login authorization-code flow.
- Android deep-link return to the game using nezlamnyirubizh://auth.
- Short-lived HMAC-signed account tokens stored locally by the client.
- Server-side HTTPS token verification during NGO connection approval; no signing secret is embedded in the APK.

The auth API lives in services/auth/server.mjs. It uses Node.js built-in modules and has no paid SDK dependency. It supports persistent email/password accounts (salted scrypt hashes), guest accounts, Google OAuth and Facebook Login. It validates provider callbacks on the server and signs a 12-hour game JWT. Email verification and password reset are not implemented yet. Provider secrets never belong in the APK.

## Deploy the auth service

1. Copy deploy/.env.example to deploy/.env on a Linux host. Keep .env private.
2. Set NR_AUTH_JWT_SECRET to a random secret of at least 32 characters.
3. Set PUBLIC_BASE_URL to the public HTTPS URL of the API.
4. Configure a Google OAuth Web application. Add https://YOUR_HOST/auth/google/callback as an authorized redirect URI and set GOOGLE_CLIENT_ID / GOOGLE_CLIENT_SECRET.
5. Configure Facebook Login. Add https://YOUR_HOST/auth/facebook/callback to valid OAuth redirect URIs and set FACEBOOK_APP_ID / FACEBOOK_APP_SECRET.
6. Run docker compose -f deploy/docker-compose.yml up -d --build auth from the repository root.
7. Open https://YOUR_HOST/health and confirm the provider flags are enabled.

The Android sign-in screen requires the public HTTPS API URL. It is editable on the entry screen and saved locally. For a release build, set the AccountAuthController authApiBaseUrl field in the scene/bootstrap configuration to the deployed URL.

## Dedicated game server

The Unity Android workflow already builds a Linux headless server, packages it, and smoke-tests UDP binding. Download the NezlamnyiRubizh-Linux-Dedicated-Server artifact only after a successful workflow run. Extract it to deploy/server/build/ on the Linux host, then start the game profile:

docker compose --env-file deploy/.env -f deploy/docker-compose.yml --profile game up -d --build game-server

Open the configured UDP port (default 7777). The dedicated server checks every joining player's signed account token by calling the auth API over HTTPS during deferred NGO connection approval. A live room registry publishes dedicated servers through authenticated 15-second heartbeats; the Android lobby can refresh and join listed rooms. The JWT signing secret stays only on the auth service; it is not embedded in the APK or exposed to the game server. The game-server container receives PUBLIC_BASE_URL as NR_AUTH_API_URL.

## Honest deployment status

Source code and container definitions do not create a public cloud host. A reachable Linux host, HTTPS reverse proxy/DNS, Google/Facebook developer credentials, NR_AUTH_JWT_SECRET on the auth service and a successful Unity build artifact are required. The 100-player setting remains an admission cap, not a tested capacity guarantee.
