import { DurableObject } from "cloudflare:workers";
import { Mailbox } from "./mailbox.js";

// The sync relay (#213): https://<worker>/v1/rooms/<room>, where <room> is 64 hex characters derived from the secret
// key by the devices. Each room is a Durable Object, so writes to one room happen one at a time.

const CORS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Methods": "GET, PUT, DELETE, OPTIONS",
  "Access-Control-Allow-Headers": "Authorization, Content-Type",
  "Access-Control-Max-Age": "86400",
};

const reply = (status, body) =>
  new Response(body === null ? null : JSON.stringify(body), {
    status,
    headers: { ...CORS, ...(body === null ? {} : { "Content-Type": "application/json" }) },
  });

export class Room extends DurableObject {
  async fetch(request) {
    const url = new URL(request.url);
    const token = (request.headers.get("Authorization") ?? "").replace(/^Bearer /, "");
    const after = url.searchParams.has("after") ? Number(url.searchParams.get("after")) : null;
    let body = null;
    if (request.method === "PUT") {
      try {
        body = await request.json();
      } catch {
        return reply(400, { error: "body" });
      }
    }
    const { status, body: out } = await new Mailbox(this.ctx.storage).handle(request.method, token, after, body);
    return reply(status, out);
  }
}

export default {
  async fetch(request, env) {
    if (request.method === "OPTIONS") return new Response(null, { status: 204, headers: CORS });
    const match = new URL(request.url).pathname.match(/^\/v1\/rooms\/([0-9a-f]{64})$/);
    if (!match) return reply(404, { error: "not found" });
    const room = env.ROOMS.get(env.ROOMS.idFromName(match[1]));
    return room.fetch(request);
  },
};
