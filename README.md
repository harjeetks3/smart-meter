# Smart Meter Energy Transparency

**Teammates taking over the project:** start with [TEAM_HANDOFF.md](TEAM_HANDOFF.md) for the
final branch, APK, account transfer, Windows/Quest setup and operation without the original laptop.

This repository contains the existing web and data layer for the **Smartify a
Digital Meter for Energy Transparency** university project. It reads a Holley
DTZ541 meter, stores readings locally in SQLite, and serves the browser dashboard and
**MeterLens MR** on Meta Quest 3. An optional publisher also sends current
readings to Firebase Firestore for the hosted Vercel dashboard.

## Current data path

```text
Holley DTZ541 -> Bayha SA0013 USB optical head -> local reader -> SQLite + local API -> Quest / local dashboard
                                                        -> cloud publisher -> Firestore -> Vercel API / dashboard
```

Use `meter-local.cjs` for local acquisition, with `meter-cloud-publisher.cjs`
when cloud uploads are wanted. `meter.cjs` remains an alternative direct-to-cloud
reader. Run only one physical reader at a time. The mapping supports:

- `1-0:16.7.0*255`: current total active power in watts
- `1-0:1.8.0*255`: cumulative imported energy in kWh
- `1-0:2.8.0*255`: cumulative exported energy in kWh
- `1-0:36.7.0`, `56.7.0`, `76.7.0`: L1/L2/L3 active power when present
- `1-0:32.7.0`, `52.7.0`, `72.7.0`: L1/L2/L3 voltage when present
- `1-0:31.7.0`, `51.7.0`, `71.7.0`: L1/L2/L3 current when present
- `1-0:14.7.0`: frequency when present

Optional fields are stored only when they are present with the expected unit.
Missing registers remain `null`; a missing value is never changed to zero. A
safe raw OBIS map contains the recognized electrical measurements but excludes
meter identity fields. The capabilities route derives availability from the
latest stored reading, because the DTZ541 manufacturer-specific INFO dataset
may not be enabled on every meter.

The physical SA0013 capture on 2026-07-15 confirmed that this meter currently
sends the **complete** INFO dataset: import total, export total, and signed
total power. It does not currently send phase power, voltage, current, or
frequency through the optical interface.

## API routes

| Route | Purpose |
|---|---|
| `GET /api/v1/readings/latest` | One normalized newest reading, never served from the legacy 60-second cache |
| `GET /api/v1/readings` | Validated, bounded history plus cumulative-register energy deltas |
| `GET /api/v1/capabilities` | Actual field, transport, unit, and limit availability |
| `GET /api/data` | Backward-compatible newest-first array for the existing dashboard |
| `POST /api/data` | Bearer-authenticated legacy ingestion route |

The application currently uses REST polling. It has no WebSocket or SSE
endpoint. See `docs/API_V1.md` for the exact payload and error contract.

The browser dashboard loads at most 20 historical readings once when the
page opens, then polls only `/api/v1/readings/latest` every 10 seconds. New
samples are merged into the page in memory. Older pages are fetched only when
the user selects **Load 20 older records**. Loaded samples stay in the graph
while new live samples are merged in memory. All history requests are capped
at 20 records on the server; larger requested limits return `400`. The legacy
`/api/data` route also returns at most 20 records. It remains
available for compatibility but is no longer used by the dashboard refresh
loop.

## Requirements

- Node.js 24 or newer for local SQLite operation
- A Firebase project with Firestore for optional cloud operation
- For real meter capture: the Bayha SA0013 USB optical head visible as a serial port

## Install and run locally

Install the locked dependency versions:

```powershell
npm ci
```

Create the ignored local environment file from the safe template:

```powershell
Copy-Item .env.example .env
```

Fill in `.env` with your own Firebase service-account values and a long random
ingestion token. `FIREBASE_PRIVATE_KEY` must be one quoted line containing the
literal `\n` separators from the JSON `private_key` value; do not paste the
whole service-account JSON object into that variable.

Important local values:

```dotenv
FIREBASE_PROJECT_ID=your-project-id
FIREBASE_CLIENT_EMAIL=service-account@your-project.iam.gserviceaccount.com
FIREBASE_PRIVATE_KEY="-----BEGIN PRIVATE KEY-----\n...\n-----END PRIVATE KEY-----\n"
SMART_METER_INGEST_TOKEN=replace-with-a-long-random-secret
METER_ID=dtz541-demo
PORT=3000
```

Start the local server. The `dev` script loads `.env` automatically:

```powershell
npm run dev
```

Then inspect the local contract:

```powershell
Invoke-RestMethod http://localhost:3000/api/v1/capabilities
Invoke-RestMethod http://localhost:3000/api/v1/readings/latest
Invoke-RestMethod "http://localhost:3000/api/v1/readings?limit=20&order=asc"
```

## Run the physical meter reader

First capture one telegram without writing anything to Firebase. This reports
whether the meter is sending the reduced, complete, or manufacturer-specific
dataset and prints the observed OBIS values:

```powershell
npm run meter:capture
```

Then start continuous acquisition:

```powershell
npm run meter
```

For a one-document Firestore verification that exits automatically, use:

```powershell
npm run meter:once
```

`meter.cjs` writes directly to Firestore, so it does not use the API ingestion
token. The SA0013 normally appears as `COMn` on Windows and `/dev/ttyUSBn` on
Linux/Raspberry Pi. Set `METER_SERIAL_PORT`, `METER_SERIAL_BAUDRATE=9600`,
`METER_POLL_INTERVAL_MS`, and `METER_READ_TIMEOUT_MS` in `.env`. Alternatively,
`GOOGLE_APPLICATION_CREDENTIALS` can point to a service-account file stored
outside this repository.

## Run entirely locally, without Firebase

Use Node.js 24 or newer for this mode. Connect the optical USB reader to the
computer serving the API, stop any other meter reader/API using the same serial
port or TCP port, then run:

```powershell
npm run local
```

This separate runner stores real readings in `meter-local.db` (SQLite), serves
the same dashboard and v1 API on port 3000, and never initializes Firebase or
uploads local readings. It does not import the existing cloud history. The
headset uses the serving computer's LAN IP exactly as before. Check
`/api/local-status`: it must report `mode: "local"` and `firebaseEnabled: false`.
Verify that `/api/v1/readings/latest` reports `quality.source: "meter"`,
`quality.isSimulated: false`, and advancing timestamps. Wi-Fi/LAN connectivity
is still required between the headset and server; internet is not required.

For a credential-free Pi launch from the project directory:

```bash
METER_SERIAL_PORT=/dev/ttyUSB0 node meter-local.cjs
```

For this project's Pi (`pi3`, `/home/pi3/Desktop/Smart-meter-final`), the unit in
`hardware/meterlens-local.service` starts the local reader/API after reboot and
restricts that service's IP traffic to private/local networks. Adjust paths and
user before installing it on another machine. Run only one service at a time:

```bash
# Switch to local mode after installing the local service unit.
sudo systemctl disable --now smartmeter.service
sudo systemctl enable --now meterlens-local.service

# Switch back to the original Firebase mode if needed.
sudo systemctl disable --now meterlens-local.service
sudo systemctl enable --now smartmeter.service
```

The older Pi-specific `database.sqlite` fallback is separate from this local
database. Saving a fallback reading there does not make the original
Firestore-backed API work without internet.

## Local VR plus live Vercel readings

Keep `meterlens-local.service` running as the only USB meter reader. The separate
`meter-cloud-publisher.cjs` reads its loopback API and uploads a fresh physical
sample to Firestore about every 10 seconds. It opens no serial port, queries no
Firestore documents, skips stale/simulated samples, and uses deterministic cloud
document IDs to avoid duplicates on retries. Upload failures do not stop local
VR. The measurement timestamp is preserved independently of the upload timestamp.

For the configured Pi, install `hardware/meterlens-cloud-publisher.service` as
`/etc/systemd/system/meterlens-cloud-publisher.service`, reload systemd, and run:

```bash
sudo systemctl enable --now meterlens-cloud-publisher.service
journalctl -u meterlens-cloud-publisher.service -f
```

The publisher can load Firebase credentials from an ignored `.env`. The Pi
service additionally loads `/home/pi3/.config/meterlens/cloud.env` afterward,
so this private file overrides older values. Keep its directory at mode `700`
and the file at `600`; adjust paths for your own user. Never commit or copy
these credentials into Unity or the dashboard. The local reader retains its LAN-only network restriction. The publisher
verifies `/api/local-status` before reading latest, so switching the Pi back to
the original cloud-backed API cannot create a publishing feedback loop. Leave
`smartmeter.service` disabled while using this arrangement.

Ten-second publishing is approximately 8,640 writes per full day, plus other
project writers. Vercel browser polling uses the project's separate read quota.
This mode enables Firebase usage again for the publisher. The local API's
`firebaseEnabled: false` describes the local reader/API, not the separate
publisher. To return to local-only operation:

```bash
sudo systemctl disable --now meterlens-cloud-publisher.service
```

For a manual publisher instead of its background service, run `npm run
publish:cloud` in a separate terminal; do not run both publisher instances.

## Run the API simulator

The simulator posts labeled simulated readings and requires an explicit URL and
the same ingestion token used by the server:

```powershell
$env:METER_API_URL = "http://localhost:3000/api/data"
node --env-file=.env hardware/simulate.js
```

Simulator records are exposed by v1 with `quality.source: "simulator"` and
`quality.isSimulated: true`, allowing the future Quest UI to show an honest
simulation badge.

## Verification

```powershell
npm run check
npm test
```

See `SECURITY.md` for credential rotation and Git-history cleanup. See
`METERLENS_MR_CONTEXT.md` for the code-aware handoff and the next build phase.


## Public source and security checks

The published Unity configuration has no personal server IP. After confirming
placement, use **Server** in the headset to enter your own server IPv4 and port.
No Firebase credentials are required on the Quest.

The local web servers serve only `/` and `/index.html`, alongside the API routes.
They do not serve the project directory, credential files, SQLite files or source.
Keep runtime secrets outside the served application directory where possible.

The GitHub workflow scans the complete fetched history with Gitleaks and runs
syntax checks and tests without Firebase credentials. See [SECURITY.md](SECURITY.md)
for the publication audit and remaining dependency advisories. A successful
secret scan is not a guarantee that every security issue has been eliminated.
