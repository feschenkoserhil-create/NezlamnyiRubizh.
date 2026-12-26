# Global online services and regional dedicated servers

The game is designed for players worldwide. The Android client discovers rooms through one shared HTTPS account/server-registry API; it does not restrict matchmaking to the player's nearby area or local network. A player in any country may join any region that is online and has an available slot. Region choice must never be used as an access-control rule.

## Global architecture

- One public HTTPS account API and live server registry shared by every region.
- Independent Unity Linux dedicated-server hosts in multiple geographic regions.
- Each host advertises its public address, UDP port, region, room name and live player count through a 15-second heartbeat. The region value is descriptive metadata for server discovery; it does not block cross-region connections.
- Players anywhere can browse and join any advertised region. Region selection is a latency preference, not a geographic access restriction.
- Each room has a configured admission ceiling of up to 100 human clients. This is a configuration limit, not a measured capacity guarantee.

## Account API

1. Copy `.env.example` to `.env` on the API host. Never commit the real file.
2. Set `NR_AUTH_JWT_SECRET` and `NR_SERVER_REGISTRATION_KEY` to different private random values of at least 32 characters.
3. Set `PUBLIC_BASE_URL` to the public HTTPS URL of the API.
4. Configure OAuth credentials only if those sign-in methods are enabled.
5. Start the API from the deployment directory: `docker compose --env-file .env -f docker-compose.yml up -d --build auth`.
6. Put the API behind HTTPS and verify `https://YOUR_HOST/health`.

Keep the API's `auth-data` Docker volume when updating containers; it stores player profiles.

## Deploy a regional game-server host

Use a separate Linux host with a public IP/DNS name for each region. On each host:

1. Copy the repository's `deploy/.env.example` to `deploy/.env`.
2. Set the same `PUBLIC_BASE_URL` and `NR_SERVER_REGISTRATION_KEY` used by the central API.
3. Set a unique `NR_SERVER_ID`, `NR_SERVER_NAME`, `NR_SERVER_PUBLIC_ADDRESS`, and the region code. Suggested regions: `EU`, `NA`, `SA`, `ASIA`, `OCEANIA`.
4. Set `NR_SERVER_PUBLIC_PORT` and `NR_SERVER_BIND_PORT` to the UDP port opened on that host (default 7777), and `NR_SERVER_MAX_PLAYERS=100`.
5. Build the Linux headless dedicated-server artifact in Unity and extract it into `deploy/server/build/`.
6. Open the configured inbound UDP port in both the host firewall and cloud security group.
7. Start the room: `docker compose --env-file .env -f docker-compose.yml --profile game up -d --build game-server`.

Example regional IDs:
- Europe: `nr-global-eu-01`, region `EU`
- North America: `nr-global-na-01`, region `NA`
- South America: `nr-global-sa-01`, region `SA`
- Asia: `nr-global-asia-01`, region `ASIA`
- Oceania: `nr-global-oc-01`, region `OCEANIA`

These are deployment slots, not claims that hosts have already been provisioned. The registry and client can list globally deployed regions, but real worldwide availability requires one reachable dedicated host per region plus the shared public API.

## Validation before release

Run connection and latency tests from multiple continents, test reconnection and room discovery, then progressively load each host up to its intended player ceiling. Do not advertise 100-player performance until measured on the actual server hardware and network.
