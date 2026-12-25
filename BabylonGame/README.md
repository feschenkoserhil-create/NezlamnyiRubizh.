# Незламний рубіж — online 3D foundation

Ця гілка — окремий перехід від Unity до Babylon.js + Capacitor Android. Офлайн-геймплею немає: 3D-сцена створюється тільки після серверного повідомлення `welcome`. Втрата WebSocket з'єднання закриває ігрову сесію.

## Local build
`npm install`, `npm run build`, `npx cap add android`, `npx cap sync android`, then build Android debug APK from `android/`.

## Online server
`npm install`, `node server/server.js`. Expose port 7777 over WebSocket; for public Android use a TLS reverse proxy and `wss://`. Do not advertise a public match until a reachable server is deployed and load-tested.

## Current scope
Third-person 3D scene, mobile movement/look controls, server handshake, real-player position replication, 100-connection ceiling. This is a foundation, not a finished game: authoritative combat, persistence, matchmaking, anti-cheat, map/asset streaming, and real 100-player load tests remain.

## Public WSS deployment (prepared, not deployed)
The Docker Compose stack now includes Caddy as an automatic HTTPS reverse proxy. To deploy it, an always-on host, an owned DNS name, and DNS A/AAAA records pointing to that host are required. Set `GAME_DOMAIN` to that real DNS name, then run `docker compose up -d --build`. Caddy terminates TLS and proxies WebSocket traffic to the game server on port 7777. The resulting client endpoint is `wss://<your-real-domain>`; the placeholder is documentation only and must never be shipped as a server address.

No hosting account, DNS domain, or paid service has been created or purchased. A persistent public server is not live until a real host and domain are configured and externally tested.

## Approved Android launcher icon
Place the exact previously approved square icon at `public/assets/app-icon-approved.png` (minimum 512×512). The Android icon generator refuses to use a different image or a promotional collage. The workflow is manual-only; no APK packaging should be started until this source image exists and the online 3D browser test passes.


## Free online server preview (prepared)

The repository includes a Render Blueprint at the repository root (`render.yaml`) for a no-cost test server. To create it, sign in to Render, connect this GitHub repository, choose **New → Blueprint**, and deploy the detected Blueprint. Render will assign an HTTPS hostname such as `your-service.onrender.com`; use `wss://your-service.onrender.com` as the game's WebSocket address. No payment method or paid plan is needed for the Free instance, but the account owner must create and authorize the service.

Important Free-plan limits: the service sleeps after 15 minutes without inbound traffic, takes about a minute to wake, has an ephemeral filesystem, and is intended for testing rather than production. Server restarts disconnect players; the server now closes sessions gracefully. The 100-client workflow is a simulated load test, not proof of 100 real phones or stable production capacity. Do not treat the free preview as the final always-on multiplayer infrastructure.
