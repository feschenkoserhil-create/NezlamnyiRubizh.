# Незламний рубіж — online 3D foundation

Ця гілка — окремий перехід від Unity до Babylon.js + Capacitor Android. Офлайн-геймплею немає: 3D-сцена створюється тільки після серверного повідомлення `welcome`. Втрата WebSocket з'єднання закриває ігрову сесію.

## Local build
`npm install`, `npm run build`, `npx cap add android`, `npx cap sync android`, then build Android debug APK from `android/`.

## Online server
`npm install`, `node server/server.js`. Expose port 7777 over WebSocket; for public Android use a TLS reverse proxy and `wss://`. Do not advertise a public match until a reachable server is deployed and load-tested.

## Current scope
Third-person 3D scene, mobile movement/look controls, server handshake, real-player position replication, 100-connection ceiling. This is a foundation, not a finished game: authoritative combat, persistence, matchmaking, anti-cheat, map/asset streaming, and real 100-player load tests remain.
