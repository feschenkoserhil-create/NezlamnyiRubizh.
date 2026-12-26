import { spawn } from "node:child_process";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const port = 18000 + Math.floor(Math.random() * 10000);
const base = "http://127.0.0.1:" + port;
const dataDir = mkdtempSync(join(tmpdir(), "nr-auth-test-"));
const secret = "ci-only-test-secret-not-for-production-2026";
const registrationKey = "ci-only-server-registration-key";
const child = spawn(process.execPath, ["server.mjs"], {
  cwd: fileURLToPath(new URL(".", import.meta.url)),
  env: { ...process.env, PORT: String(port), DATA_DIR: dataDir,
    NR_AUTH_JWT_SECRET: secret, NR_SERVER_REGISTRATION_KEY: registrationKey },
  stdio: "ignore"
});

async function waitForApi() {
  for (let i = 0; i < 50; i++) {
    try {
      const response = await fetch(base + "/health");
      if (response.ok) return await response.json();
    } catch {}
    await new Promise(resolve => setTimeout(resolve, 100));
  }
  throw new Error("Auth API did not become healthy");
}
async function post(path, body, headers = {}) {
  return fetch(base + path, {
    method: "POST",
    headers: { "content-type": "application/json", ...headers },
    body: JSON.stringify(body)
  });
}
async function put(path, body, headers = {}) {
  return fetch(base + path, {
    method: "PUT",
    headers: { "content-type": "application/json", ...headers },
    body: JSON.stringify(body)
  });
}
try {
  const health = await waitForApi();
  if (!health.ok || !health.providers.email || !health.providers.guest)
    throw new Error("Health check did not report ready auth service");

  const guestResponse = await post("/auth/guest", {});
  const guest = await guestResponse.json();
  if (!guestResponse.ok || !guest.token) throw new Error("Guest login failed");
  const guestVerify = await post("/auth/verify", { token: guest.token });
  if (!(await guestVerify.json()).valid) throw new Error("Guest token verification failed");

  const email = "ci-" + Date.now() + "@example.test";
  const password = "Correct-Horse-Battery-42";
  const registerResponse = await post("/auth/register", { email, password });
  const registered = await registerResponse.json();
  if (registerResponse.status !== 201 || !registered.token)
    throw new Error("Email registration failed: " + JSON.stringify(registered));
  const loginResponse = await post("/auth/login", { email, password });
  const loggedIn = await loginResponse.json();
  if (!loginResponse.ok || !loggedIn.token) throw new Error("Email login failed");
  const badLogin = await post("/auth/login", { email, password: "incorrect-password" });
  if (badLogin.status !== 401) throw new Error("Invalid password was not rejected");

  const profileHeaders = { authorization: "Bearer " + guest.token, "x-server-key": registrationKey };
  const initialProfileResponse = await fetch(base + "/profile", { headers: profileHeaders });
  const initialProfile = await initialProfileResponse.json();
  if (!initialProfileResponse.ok || initialProfile.profile.credits !== 500 ||
      initialProfile.profile.ownedHair !== 1 || initialProfile.profile.ownedVehiclePaints !== 1 ||
      initialProfile.profile.ownedCamouflageSuits !== 1 ||
      initialProfile.profile.equippedCamouflageSuit !== 0 ||
      initialProfile.profile.cigarettes !== 0 ||
      initialProfile.profile.energyDrinks !== 0 ||
      initialProfile.profile.repairKits !== 0)
    throw new Error("Default account profile initialization failed");

  const savedProfile = { credits: 1375, ownedHair: 5, equippedHair: 2,
    ownedVehiclePaints: 9, equippedVehiclePaint: 3,
    ownedCamouflageSuits: 5, equippedCamouflageSuit: 2,
    cigarettes: 4, energyDrinks: 3, repairKits: 2 };
  const saveProfileResponse = await put("/profile", savedProfile, profileHeaders);
  if (!saveProfileResponse.ok) throw new Error("Trusted server profile save failed");
  const loadedProfileResponse = await fetch(base + "/profile", { headers: profileHeaders });
  const loadedProfile = await loadedProfileResponse.json();
  if (!loadedProfileResponse.ok || JSON.stringify(loadedProfile.profile) !== JSON.stringify(savedProfile))
    throw new Error("Account profile did not persist across API requests");

  // A legacy client that doesn't know the camouflage fields must not erase them.
  const legacySave = { credits: 1400, ownedHair: 5, equippedHair: 2,
    ownedVehiclePaints: 9, equippedVehiclePaint: 3 };
  const legacySaveResponse = await put("/profile", legacySave, profileHeaders);
  const migratedProfile = await fetch(base + "/profile", { headers: profileHeaders }).then(r => r.json());
  if (!legacySaveResponse.ok || migratedProfile.profile.credits !== 1400 ||
      migratedProfile.profile.ownedCamouflageSuits !== 5 ||
      migratedProfile.profile.equippedCamouflageSuit !== 2 ||
      migratedProfile.profile.cigarettes !== 4 ||
      migratedProfile.profile.energyDrinks !== 3 ||
      migratedProfile.profile.repairKits !== 2)
    throw new Error("Legacy profile save erased persistent camouflage inventory");

  const rejectedClientWrite = await put("/profile", savedProfile, {
    authorization: "Bearer " + guest.token
  });
  if (rejectedClientWrite.status !== 403)
    throw new Error("Android client without dedicated-server key could write account currency");
  const rejectedInvalidProfile = await put("/profile", {
    credits: 99999999, ownedHair: 1, equippedHair: 0,
    ownedVehiclePaints: 1, equippedVehiclePaint: 0
  }, profileHeaders);
  if (rejectedInvalidProfile.status !== 400)
    throw new Error("Profile API accepted out-of-range account data");

  const heartbeat = await post("/servers/heartbeat", {
    id: "ci-room-12345678", name: "CI test room", host: "203.0.113.10",
    port: 7777, players: 1, maxPlayers: 100, map: "Test", region: "CI"
  }, { "x-server-key": registrationKey });
  if (!heartbeat.ok) throw new Error("Server heartbeat registration failed");
  const listing = await fetch(base + "/servers").then(r => r.json());
  if (!listing.servers || listing.servers.length !== 1 ||
      listing.servers[0].id !== "ci-room-12345678" || listing.servers[0].maxPlayers !== 100)
    throw new Error("Live room listing failed");
  const rejectedOversizeRoom = await post("/servers/heartbeat", {
    id: "ci-room-99999999", host: "203.0.113.12", port: 7777,
    players: 0, maxPlayers: 101
  }, { "x-server-key": registrationKey });
  if (rejectedOversizeRoom.status !== 400)
    throw new Error("Server registry accepted a room larger than the 100-player cap");

  const rejectedHeartbeat = await post("/servers/heartbeat", {
    id: "ci-room-87654321", host: "203.0.113.11", port: 7777,
    players: 0, maxPlayers: 100
  }, { "x-server-key": "wrong-key" });
  if (rejectedHeartbeat.status !== 403) throw new Error("Unauthenticated server registration was accepted");

  console.log("PASS: guest/email auth, JWT verification, persistent account profiles, trusted-server-only profile writes and protected live-server discovery");
} finally {
  child.kill("SIGTERM");
  await new Promise(resolve => setTimeout(resolve, 100));
  rmSync(dataDir, { recursive: true, force: true });
}
