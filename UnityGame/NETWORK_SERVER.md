# Online session and dedicated-server entry point

`OnlineSessionController` now exposes three distinct entry points:
- `StartHost()` for a listen-host session;
- `StartDedicatedServer()` for a server process with no local player;
- `StartClient()` for a joining player.

The server entry points enable NGO connection approval and enforce a configurable hard ceiling (`maxPlayers`, default 128). A full server rejects additional connections with a Ukrainian message. The ceiling is an admission limit only: it does not demonstrate that the current simulation, bandwidth, physics or Android clients can sustain 128 players.

## Still required before this is a real online game

- A scene containing NetworkManager and UnityTransport;
- a registered, tested player prefab with NetworkObject and the required network components;
- a reachable public dedicated-server deployment, firewall/UDP configuration and monitoring;
- authentication/session discovery and protection against spoofed or abusive clients;
- bandwidth, latency, reconnect and disconnect testing with multiple real clients;
- load testing at progressively higher player counts before setting a public room size.

No public server is deployed by this source change. Do not advertise 128-player rooms until measured load tests pass.