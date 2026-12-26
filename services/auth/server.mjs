import http from "node:http";
import crypto from "node:crypto";
import fs from "node:fs/promises";

const PORT = Number(process.env.PORT || 8080);
const BASE_URL = (process.env.PUBLIC_BASE_URL || "").replace(/\/+$/, "");
const JWT_SECRET = process.env.NR_AUTH_JWT_SECRET || "";
const GOOGLE_CLIENT_ID = process.env.GOOGLE_CLIENT_ID || "";
const GOOGLE_CLIENT_SECRET = process.env.GOOGLE_CLIENT_SECRET || "";
const FACEBOOK_APP_ID = process.env.FACEBOOK_APP_ID || "";
const FACEBOOK_APP_SECRET = process.env.FACEBOOK_APP_SECRET || "";
const FACEBOOK_GRAPH_VERSION = process.env.FACEBOOK_GRAPH_VERSION || "v22.0";
const DATA_DIR = process.env.DATA_DIR || "/data";
const ACCOUNT_FILE = DATA_DIR + "/accounts.json";
const states = new Map();
let accountStore = null;
let accountWriteQueue = Promise.resolve();
let profileStore = null;
let profileWriteQueue = Promise.resolve();
const guestRates = new Map();
const liveServers = new Map();
const SERVER_REGISTRATION_KEY = process.env.NR_SERVER_REGISTRATION_KEY || "";
const APP_REDIRECT = "nezlamnyirubizh://auth";

function json(res, status, body) {
  res.writeHead(status, { "content-type": "application/json; charset=utf-8", "cache-control": "no-store" });
  res.end(JSON.stringify(body));
}
function b64url(value) {
  return Buffer.from(value).toString("base64").replace(/=/g, "").replace(/\+/g, "-").replace(/\//g, "_");
}
function signToken(identity) {
  if (JWT_SECRET.length < 32) throw new Error("NR_AUTH_JWT_SECRET must contain at least 32 characters");
  const now = Math.floor(Date.now() / 1000);
  const head = b64url(JSON.stringify({ alg: "HS256", typ: "JWT" }));
  const body = b64url(JSON.stringify({
    iss: "nezlamnyi-rubizh-auth", aud: "nezlamnyi-rubizh-game",
    sub: identity.id, provider: identity.provider, name: identity.name || "Гравець",
    email: identity.email || "", iat: now, exp: now + 43200
  }));
  const input = head + "." + body;
  return input + "." + b64url(crypto.createHmac("sha256", JWT_SECRET).update(input).digest());
}
function safeRedirect(value) { return value === APP_REDIRECT ? value : APP_REDIRECT; }
function redirect(res, location) {
  res.writeHead(302, { location, "cache-control": "no-store" });
  res.end();
}
function newState(provider, redirectUri) {
  const state = crypto.randomBytes(24).toString("hex");
  states.set(state, { provider, redirectUri: safeRedirect(redirectUri), expires: Date.now() + 300000 });
  return state;
}
function takeState(state, provider) {
  const item = states.get(state);
  states.delete(state);
  return item && item.provider === provider && item.expires > Date.now() ? item : null;
}
function verifyToken(token) {
  if (JWT_SECRET.length < 32) return null;
  const parts = String(token || "").split(".");
  if (parts.length !== 3) return null;
  const input = parts[0] + "." + parts[1];
  const expected = crypto.createHmac("sha256", JWT_SECRET).update(input).digest();
  let supplied;
  try {
    const normalized = parts[2].replace(/-/g, "+").replace(/_/g, "/");
    supplied = Buffer.from(normalized + "=".repeat((4 - normalized.length % 4) % 4), "base64");
  } catch { return null; }
  if (expected.length !== supplied.length || !crypto.timingSafeEqual(expected, supplied)) return null;
  let claims;
  try {
    const body = parts[1].replace(/-/g, "+").replace(/_/g, "/");
    claims = JSON.parse(Buffer.from(body + "=".repeat((4 - body.length % 4) % 4), "base64").toString("utf8"));
  } catch { return null; }
  if (claims.iss !== "nezlamnyi-rubizh-auth" || claims.aud !== "nezlamnyi-rubizh-game" ||
      !claims.sub || claims.exp <= Math.floor(Date.now() / 1000)) return null;
  return claims;
}
async function readBody(req) {
  const chunks = [];
  let size = 0;
  for await (const chunk of req) {
    size += chunk.length;
    if (size > 16384) throw new Error("Request body too large");
    chunks.push(chunk);
  }
  return Buffer.concat(chunks).toString("utf8");
}
async function loadAccounts() {
  if (accountStore) return accountStore;
  try {
    accountStore = JSON.parse(await fs.readFile(ACCOUNT_FILE, "utf8"));
  } catch (error) {
    if (error.code !== "ENOENT") throw error;
    accountStore = {};
    await fs.mkdir(DATA_DIR, { recursive: true });
    await fs.writeFile(ACCOUNT_FILE, "{}", { mode: 0o600 });
  }
  return accountStore;
}
async function saveAccounts() {
  const snapshot = JSON.stringify(accountStore);
  accountWriteQueue = accountWriteQueue.then(async () => {
    await fs.mkdir(DATA_DIR, { recursive: true });
    const temporary = ACCOUNT_FILE + ".tmp";
    await fs.writeFile(temporary, snapshot, { mode: 0o600 });
    await fs.rename(temporary, ACCOUNT_FILE);
  });
  await accountWriteQueue;
}
async function loadProfiles() {
  if (profileStore) return profileStore;
  const file = DATA_DIR + "/profiles.json";
  try {
    profileStore = JSON.parse(await fs.readFile(file, "utf8"));
  } catch (error) {
    if (error.code !== "ENOENT") throw error;
    profileStore = {};
    await fs.mkdir(DATA_DIR, { recursive: true });
    await fs.writeFile(file, "{}", { mode: 0o600 });
  }
  return profileStore;
}
async function saveProfiles() {
  const snapshot = JSON.stringify(profileStore);
  profileWriteQueue = profileWriteQueue.then(async () => {
    await fs.mkdir(DATA_DIR, { recursive: true });
    const file = DATA_DIR + "/profiles.json";
    const temporary = file + ".tmp";
    await fs.writeFile(temporary, snapshot, { mode: 0o600 });
    await fs.rename(temporary, file);
  });
  await profileWriteQueue;
}
function defaultProfile() {
  return { credits: 500, ownedHair: 1, equippedHair: 0,
    ownedVehiclePaints: 1, equippedVehiclePaint: 0,
    ownedCamouflageSuits: 1, equippedCamouflageSuit: 0,
    cigarettes: 0, energyDrinks: 0, repairKits: 0 };
}
function normalizeProfile(value) {
  const defaults = defaultProfile();
  const profile = { ...defaults, ...(value && typeof value === "object" ? value : {}) };
  // Migrate profiles created before persistent ghillie/camouflage suit inventory.
  if (!Number.isInteger(profile.ownedCamouflageSuits) ||
      profile.ownedCamouflageSuits < 1 || profile.ownedCamouflageSuits > 15)
    profile.ownedCamouflageSuits = 1;
  if (!Number.isInteger(profile.equippedCamouflageSuit) ||
      profile.equippedCamouflageSuit < 0 || profile.equippedCamouflageSuit > 3 ||
      (profile.ownedCamouflageSuits & (1 << profile.equippedCamouflageSuit)) === 0)
    profile.equippedCamouflageSuit = 0;
  // Legacy accounts migrate with an empty consumable inventory.
  for (const key of ["cigarettes", "energyDrinks", "repairKits"]) {
    if (!Number.isInteger(profile[key]) || profile[key] < 0 || profile[key] > 30)
      profile[key] = 0;
  }
  return profile;
}
function validProfile(value) {
  return value && Number.isSafeInteger(value.credits) && value.credits >= 0 && value.credits <= 999999 &&
    Number.isInteger(value.ownedHair) && value.ownedHair >= 1 && value.ownedHair <= 15 &&
    Number.isInteger(value.equippedHair) && value.equippedHair >= 0 && value.equippedHair <= 3 &&
    (value.ownedHair & (1 << value.equippedHair)) !== 0 &&
    Number.isInteger(value.ownedVehiclePaints) && value.ownedVehiclePaints >= 1 && value.ownedVehiclePaints <= 31 &&
    Number.isInteger(value.equippedVehiclePaint) && value.equippedVehiclePaint >= 0 &&
    value.equippedVehiclePaint <= 4 &&
    (value.ownedVehiclePaints & (1 << value.equippedVehiclePaint)) !== 0 &&
    Number.isInteger(value.ownedCamouflageSuits) && value.ownedCamouflageSuits >= 1 &&
    value.ownedCamouflageSuits <= 15 &&
    Number.isInteger(value.equippedCamouflageSuit) && value.equippedCamouflageSuit >= 0 &&
    value.equippedCamouflageSuit <= 3 &&
    (value.ownedCamouflageSuits & (1 << value.equippedCamouflageSuit)) !== 0 &&
    Number.isInteger(value.cigarettes) && value.cigarettes >= 0 && value.cigarettes <= 30 &&
    Number.isInteger(value.energyDrinks) && value.energyDrinks >= 0 && value.energyDrinks <= 30 &&
    Number.isInteger(value.repairKits) && value.repairKits >= 0 && value.repairKits <= 30;
}
function bearerClaims(req) {
  const header = String(req.headers.authorization || "");
  if (!header.startsWith("Bearer ") || header.length > 4200) return null;
  return verifyToken(header.slice(7));
}
function rateAllowed(ip) {
  const now = Date.now();
  const entry = guestRates.get(ip);
  if (!entry || now - entry.started > 60000) {
    guestRates.set(ip, { started: now, count: 1 });
    return true;
  }
  return ++entry.count <= 12;
}
async function handle(req, res) {
  const url = new URL(req.url, BASE_URL || ("http://" + (req.headers.host || "localhost")));
  if (req.method === "GET" && url.pathname === "/servers") {
    const now = Date.now();
    for (const [id, server] of liveServers)
      if (now - server.lastSeen > 60000) liveServers.delete(id);
    const servers = Array.from(liveServers.values()).map(server => ({
      id: server.id, name: server.name, host: server.host, port: server.port,
      players: server.players, maxPlayers: server.maxPlayers, map: server.map,
      region: server.region, lastSeen: server.lastSeen
    }));
    return json(res, 200, { servers });
  }
  if (req.method === "POST" && url.pathname === "/servers/heartbeat") {
    if (!SERVER_REGISTRATION_KEY ||
        req.headers["x-server-key"] !== SERVER_REGISTRATION_KEY)
      return json(res, 403, { error: "Server registration denied." });
    let body;
    try { body = JSON.parse(await readBody(req)); }
    catch { return json(res, 400, { error: "Invalid heartbeat." }); }
    const id = String(body.id || "").slice(0, 80);
    const host = String(body.host || "").trim();
    const port = Number(body.port);
    const maxPlayers = Number(body.maxPlayers);
    const players = Number(body.players);
    if (!/^[a-zA-Z0-9_-]{8,80}$/.test(id) ||
        !/^[a-zA-Z0-9.:-]{3,253}$/.test(host) ||
        !Number.isInteger(port) || port < 1 || port > 65535 ||
        !Number.isInteger(maxPlayers) || maxPlayers < 2 || maxPlayers > 100 ||
        !Number.isInteger(players) || players < 0 || players > maxPlayers)
      return json(res, 400, { error: "Invalid server fields." });
    liveServers.set(id, { id, host, port, players, maxPlayers,
      name: String(body.name || "Незламний рубіж").slice(0, 64),
      map: String(body.map || "Тактичний світ").slice(0, 64),
      region: String(body.region || "EU").slice(0, 24), lastSeen: Date.now() });
    return json(res, 200, { ok: true });
  }
  if (req.method === "GET" && url.pathname === "/health") {
    const ready = JWT_SECRET.length >= 32;
    return json(res, ready ? 200 : 503, { ok: ready, service: "nezlamnyi-rubizh-auth",
      providers: { email: ready, guest: ready,
        google: !!(ready && GOOGLE_CLIENT_ID && GOOGLE_CLIENT_SECRET),
        facebook: !!(ready && FACEBOOK_APP_ID && FACEBOOK_APP_SECRET) } });
  }
  if ((req.method === "GET" || req.method === "PUT") && url.pathname === "/profile") {
    // Profile writes are restricted to trusted dedicated servers. The Android client
    // never receives NR_SERVER_REGISTRATION_KEY and cannot mint its own credits.
    if (!SERVER_REGISTRATION_KEY || req.headers["x-server-key"] !== SERVER_REGISTRATION_KEY)
      return json(res, 403, { error: "Game server authorization required." });
    const claims = bearerClaims(req);
    if (!claims) return json(res, 401, { error: "Valid account token required." });
    const profiles = await loadProfiles();
    if (req.method === "GET") {
      const previous = profiles[claims.sub];
      const normalized = normalizeProfile(previous);
      if (!previous || JSON.stringify(previous) !== JSON.stringify(normalized)) {
        profiles[claims.sub] = normalized;
        await saveProfiles();
      }
      return json(res, 200, { profile: normalized });
    }
    let body;
    try { body = JSON.parse(await readBody(req)); }
    catch { return json(res, 400, { error: "Invalid profile payload." }); }
    const previous = normalizeProfile(profiles[claims.sub]);
    // Older game clients may omit the newer camouflage fields; preserve the
    // server-stored inventory rather than wiping it during a legacy profile save.
    const next = {
      credits: body.credits ?? previous.credits,
      ownedHair: body.ownedHair ?? previous.ownedHair,
      equippedHair: body.equippedHair ?? previous.equippedHair,
      ownedVehiclePaints: body.ownedVehiclePaints ?? previous.ownedVehiclePaints,
      equippedVehiclePaint: body.equippedVehiclePaint ?? previous.equippedVehiclePaint,
      ownedCamouflageSuits: body.ownedCamouflageSuits ?? previous.ownedCamouflageSuits,
      equippedCamouflageSuit: body.equippedCamouflageSuit ?? previous.equippedCamouflageSuit,
      cigarettes: body.cigarettes ?? previous.cigarettes,
      energyDrinks: body.energyDrinks ?? previous.energyDrinks,
      repairKits: body.repairKits ?? previous.repairKits
    };
    if (!validProfile(next))
      return json(res, 400, { error: "Profile fields are outside allowed ranges." });
    profiles[claims.sub] = next;
    await saveProfiles();
    return json(res, 200, { ok: true });
  }
  if (req.method === "POST" && url.pathname === "/auth/verify") {
    let body;
    try { body = JSON.parse(await readBody(req)); }
    catch { return json(res, 400, { valid: false }); }
    const claims = verifyToken(body.token);
    return json(res, claims ? 200 : 401, claims ? {
      valid: true, userId: claims.sub, provider: claims.provider, displayName: claims.name
    } : { valid: false });
  }
  if (req.method === "POST" && (url.pathname === "/auth/register" || url.pathname === "/auth/login")) {
    if (!rateAllowed("email:" + (req.socket.remoteAddress || "unknown")))
      return json(res, 429, { error: "Забагато спроб. Спробуйте пізніше." });
    let body;
    try { body = JSON.parse(await readBody(req)); }
    catch { return json(res, 400, { error: "Некоректні дані запиту." }); }
    const email = String(body.email || "").trim().toLowerCase();
    const password = String(body.password || "");
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email) || email.length > 254 ||
        password.length < 10 || password.length > 128)
      return json(res, 400, { error: "Вкажіть коректну пошту та пароль від 10 до 128 символів." });
    const accounts = await loadAccounts();
    if (url.pathname === "/auth/register") {
      if (accounts[email]) return json(res, 409, { error: "Акаунт з такою поштою вже існує." });
      const id = "email_" + crypto.randomUUID();
      const salt = crypto.randomBytes(16).toString("hex");
      const passwordHash = crypto.scryptSync(password, salt, 64).toString("hex");
      const name = String(body.displayName || email.split("@")[0]).trim().slice(0, 40) || "Гравець";
      accounts[email] = { id, email, salt, passwordHash, name };
      await saveAccounts();
      const token = signToken({ id, provider: "email", name, email });
      return json(res, 201, { token, userId: id, displayName: name, provider: "email" });
    }
    const account = accounts[email];
    if (!account) return json(res, 401, { error: "Неправильна пошта або пароль." });
    const candidate = crypto.scryptSync(password, account.salt, 64);
    const stored = Buffer.from(account.passwordHash, "hex");
    if (candidate.length !== stored.length || !crypto.timingSafeEqual(candidate, stored))
      return json(res, 401, { error: "Неправильна пошта або пароль." });
    const token = signToken({ id: account.id, provider: "email", name: account.name, email });
    return json(res, 200, { token, userId: account.id, displayName: account.name, provider: "email" });
  }
  if (req.method === "POST" && url.pathname === "/auth/guest") {
    if (!rateAllowed(req.socket.remoteAddress || "unknown"))
      return json(res, 429, { error: "Забагато спроб. Спробуйте пізніше." });
    const id = "guest_" + crypto.randomUUID();
    return json(res, 200, { token: signToken({ id, provider: "guest", name: "Гість" }),
      userId: id, displayName: "Гість", provider: "guest" });
  }
  if (req.method === "GET" && url.pathname === "/auth/google") {
    if (!BASE_URL || !GOOGLE_CLIENT_ID || !GOOGLE_CLIENT_SECRET)
      return json(res, 503, { error: "Google OAuth не налаштований на сервері." });
    const state = newState("google", url.searchParams.get("redirect_uri"));
    const target = new URL("https://accounts.google.com/o/oauth2/v2/auth");
    target.search = new URLSearchParams({ client_id: GOOGLE_CLIENT_ID,
      redirect_uri: BASE_URL + "/auth/google/callback", response_type: "code",
      scope: "openid email profile", state, prompt: "select_account" }).toString();
    return redirect(res, target.toString());
  }
  if (req.method === "GET" && url.pathname === "/auth/facebook") {
    if (!BASE_URL || !FACEBOOK_APP_ID || !FACEBOOK_APP_SECRET)
      return json(res, 503, { error: "Facebook Login не налаштований на сервері." });
    const state = newState("facebook", url.searchParams.get("redirect_uri"));
    const target = new URL("https://www.facebook.com/" + FACEBOOK_GRAPH_VERSION + "/dialog/oauth");
    target.search = new URLSearchParams({ client_id: FACEBOOK_APP_ID,
      redirect_uri: BASE_URL + "/auth/facebook/callback", response_type: "code",
      scope: "public_profile,email", state }).toString();
    return redirect(res, target.toString());
  }
  if (req.method === "GET" && url.pathname === "/auth/google/callback") {
    const state = takeState(url.searchParams.get("state"), "google");
    if (!state || url.searchParams.has("error"))
      return json(res, 400, { error: "Google авторизацію скасовано або state недійсний." });
    const exchange = await fetch("https://oauth2.googleapis.com/token", {
      method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" },
      body: new URLSearchParams({ code: url.searchParams.get("code") || "",
        client_id: GOOGLE_CLIENT_ID, client_secret: GOOGLE_CLIENT_SECRET,
        redirect_uri: BASE_URL + "/auth/google/callback", grant_type: "authorization_code" })
    });
    const credentials = await exchange.json();
    if (!exchange.ok || !credentials.access_token)
      return json(res, 401, { error: "Google не підтвердив вхід." });
    const response = await fetch("https://openidconnect.googleapis.com/v1/userinfo", {
      headers: { authorization: "Bearer " + credentials.access_token }
    });
    const profile = await response.json();
    if (!response.ok || !profile.sub)
      return json(res, 401, { error: "Не вдалося прочитати профіль Google." });
    const token = signToken({ id: "google_" + profile.sub, provider: "google",
      name: profile.name, email: profile.email });
    return redirect(res, state.redirectUri + "?token=" + encodeURIComponent(token));
  }
  if (req.method === "GET" && url.pathname === "/auth/facebook/callback") {
    const state = takeState(url.searchParams.get("state"), "facebook");
    if (!state || url.searchParams.has("error"))
      return json(res, 400, { error: "Facebook авторизацію скасовано або state недійсний." });
    const exchangeUrl = new URL("https://graph.facebook.com/" + FACEBOOK_GRAPH_VERSION + "/oauth/access_token");
    exchangeUrl.search = new URLSearchParams({ client_id: FACEBOOK_APP_ID,
      client_secret: FACEBOOK_APP_SECRET, redirect_uri: BASE_URL + "/auth/facebook/callback",
      code: url.searchParams.get("code") || "" }).toString();
    const exchange = await fetch(exchangeUrl);
    const credentials = await exchange.json();
    if (!exchange.ok || !credentials.access_token)
      return json(res, 401, { error: "Facebook не підтвердив вхід." });
    const profileUrl = new URL("https://graph.facebook.com/" + FACEBOOK_GRAPH_VERSION + "/me");
    profileUrl.search = new URLSearchParams({ fields: "id,name,email",
      access_token: credentials.access_token }).toString();
    const response = await fetch(profileUrl);
    const profile = await response.json();
    if (!response.ok || !profile.id)
      return json(res, 401, { error: "Не вдалося прочитати профіль Facebook." });
    const token = signToken({ id: "facebook_" + profile.id, provider: "facebook",
      name: profile.name, email: profile.email });
    return redirect(res, state.redirectUri + "?token=" + encodeURIComponent(token));
  }
  return json(res, 404, { error: "Not found" });
}
const server = http.createServer((req, res) => {
  handle(req, res).catch(error => {
    console.error("[auth]", error && (error.stack || error));
    if (!res.headersSent) json(res, 500, { error: "Внутрішня помилка сервісу авторизації." });
    else res.end();
  });
});
server.listen(PORT, "0.0.0.0", () => console.log("[auth] listening on " + PORT));
