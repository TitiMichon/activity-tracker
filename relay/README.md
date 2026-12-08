# Sync relay

A tiny mailbox that lets linked devices sync (#49, #213). Each group of linked devices has one mailbox holding its
latest data, **encrypted on the devices** with a key the relay never sees, and a version number. A device only writes on
top of the latest version; when another device wrote first, it gets the newer data, merges it and writes again.

| Request | Answer |
|---|---|
| `GET /v1/rooms/<room>?after=<n>` | `200 {version, data}`, `204` when nothing is newer than `n`, `404` when empty |
| `PUT /v1/rooms/<room>` `{base, data}` | `200 {version}`, or `409 {version}` when `base` is not the latest version |
| `DELETE /v1/rooms/<room>` | `200`: the mailbox is emptied |

Every request carries `Authorization: Bearer <token>`. The room and the token are derived from the secret key by the
devices; the first write keeps a hash of the token and later requests must show the same one.

## Deploy on Cloudflare (free plan)

```sh
cd relay
npx wrangler login     # once: opens the browser to allow access to your Cloudflare account
npx wrangler deploy    # prints the address, e.g. https://activity-tracker-sync.<you>.workers.dev
```

## Test

```sh
cd relay
npm test
```

## Self-hosting

The mailbox logic (`src/mailbox.js`) only needs a key-value storage, so it can run elsewhere (e.g. on a Raspberry Pi
behind HTTPS) with a small HTTP wrapper. The app's relay address can then point there.
