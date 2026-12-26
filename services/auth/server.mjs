import http from "node:http";
import crypto from "node:crypto";

const PORT = Number(process.env.PORT || 8080);
const BASE_URL = (process.env.PUBLIC_BASE_URL || "").replace(/\/+$/, "");
const JWT_SECRET = process.env.NR_AUTH_JWT_SECRET || "";
const GOOGLE_CLIENT_ID = process.env.GOOGLE_CLIENT_ID || "";
const GOOGLE_CLIENT_SECRET = process.env.GOOGLE_CLIENT_SECRET || "";
const FACEBOOK_APP_ID = process.env.FACEBOOK_APP_ID || "";
const FACEBOOK_APP_SECRET = process.env.FACEBOOK_APP_SECRET || "";
const FACEBOOK_GRAPH_VERSION = process.env.FACEBOOK_GRAPH_VERSION || "v22.0";
const states = new Map();
const guestRates = new Map();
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
  if (req.method === "GET" && url.pathname === "/health") {
    return json(res, 200, { ok: true, service: "nezlamnyi-rubizh-auth",
      providers: { google: !!(GOOGLE_CLIENT_ID && GOOGLE_CLIENT_SECRET),
        facebook: !!(FACEBOOK_APP_ID && FACEBOOK_APP_SECRET) } });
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
