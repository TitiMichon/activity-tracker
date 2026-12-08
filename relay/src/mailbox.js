// The sync mailbox (#213, sync #49): one per group of linked devices. It holds the latest data of the group, encrypted
// by the devices (it can't read it), and its version number. A device writes only on top of the latest version, so two
// devices never overwrite each other: the late one gets the newer data, merges it and writes again.

export const MAX_DATA = 1_900_000; // characters of encrypted data (a Durable Object value holds 2 MB)

const json = (status, body) => ({ status, body });

async function sha256(text) {
  const bytes = new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text)));
  return [...bytes].map((b) => b.toString(16).padStart(2, "0")).join("");
}

/**
 * The mailbox logic, apart from Cloudflare so it can be tested with a plain map.
 * storage: { get(key), put(key, value), deleteAll() } (a Durable Object's storage).
 * token: the access token a device derives from the group's secret key. The first write keeps its hash; every
 * later request must show the same token.
 */
export class Mailbox {
  constructor(storage) {
    this.storage = storage;
  }

  async handle(method, token, after, body) {
    if (!token || token.length < 32) return json(401, { error: "token" });
    const saved = await this.storage.get("box");
    if (saved && saved.tokenHash !== (await sha256(token))) return json(403, { error: "token" });

    if (method === "GET") {
      if (!saved) return json(404, { version: 0 });
      if (after !== null && saved.version <= after) return json(204, null);
      return json(200, { version: saved.version, data: saved.data });
    }

    if (method === "PUT") {
      if (!body || typeof body.data !== "string" || !Number.isInteger(body.base)) return json(400, { error: "body" });
      if (body.data.length > MAX_DATA) return json(413, { error: "size" });
      const version = saved?.version ?? 0;
      if (body.base !== version) return json(409, { version });
      const box = { version: version + 1, data: body.data, tokenHash: saved?.tokenHash ?? (await sha256(token)) };
      await this.storage.put("box", box);
      return json(200, { version: box.version });
    }

    if (method === "DELETE") {
      await this.storage.deleteAll();
      return json(200, {});
    }

    return json(405, { error: "method" });
  }
}
