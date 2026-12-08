import { test } from "node:test";
import assert from "node:assert/strict";
import { Mailbox, MAX_DATA } from "../src/mailbox.js";

const memory = () => {
  const map = new Map();
  return { get: async (k) => map.get(k), put: async (k, v) => map.set(k, v), deleteAll: async () => map.clear() };
};
const token = "a".repeat(64);
const other = "b".repeat(64);

test("the first write creates the mailbox, reads get the latest version", async () => {
  const box = new Mailbox(memory());
  assert.equal((await box.handle("GET", token, null)).status, 404);
  assert.deepEqual(await box.handle("PUT", token, null, { base: 0, data: "x1" }), { status: 200, body: { version: 1 } });
  assert.deepEqual(await box.handle("GET", token, null), { status: 200, body: { version: 1, data: "x1" } });
});

test("a write must build on the latest version", async () => {
  const box = new Mailbox(memory());
  await box.handle("PUT", token, null, { base: 0, data: "x1" });
  await box.handle("PUT", token, null, { base: 1, data: "x2" });
  assert.deepEqual(await box.handle("PUT", token, null, { base: 1, data: "late" }), { status: 409, body: { version: 2 } });
  assert.equal((await box.handle("GET", token, null)).body.data, "x2");
});

test("nothing new since a version: no data sent", async () => {
  const box = new Mailbox(memory());
  await box.handle("PUT", token, null, { base: 0, data: "x1" });
  assert.equal((await box.handle("GET", token, 1)).status, 204);
  assert.equal((await box.handle("GET", token, 0)).status, 200);
});

test("only devices with the key's token get in", async () => {
  const box = new Mailbox(memory());
  await box.handle("PUT", token, null, { base: 0, data: "x1" });
  assert.equal((await box.handle("GET", other, null)).status, 403);
  assert.equal((await box.handle("PUT", other, null, { base: 1, data: "evil" })).status, 403);
  assert.equal((await box.handle("DELETE", other, null)).status, 403);
  assert.equal((await box.handle("GET", "", null)).status, 401);
});

test("bad or too big writes are refused, unlinking empties the mailbox", async () => {
  const box = new Mailbox(memory());
  assert.equal((await box.handle("PUT", token, null, { data: "x" })).status, 400);
  assert.equal((await box.handle("PUT", token, null, { base: 0, data: "x".repeat(MAX_DATA + 1) })).status, 413);
  await box.handle("PUT", token, null, { base: 0, data: "x1" });
  assert.equal((await box.handle("DELETE", token, null)).status, 200);
  assert.equal((await box.handle("GET", token, null)).status, 404);
});
