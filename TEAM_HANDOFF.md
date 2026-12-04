# Current setup (4 December 2026)

The current implementation is on `main`; the historical handoff below describes
an earlier Windows/cloud setup. Prefer README.md for the local Pi reader,
SQLite API, separate cloud publisher and runtime Quest Server control.
Both local and cloud operation were verified during the presentation. Secrets
are configured separately and are deliberately absent from this repository.

# MeterLens MR — teammate handoff

Prepared 8 September 2026. The original developer is leaving the country and taking their laptop.
The team receives the Quest, meter and optical reader. A teammate's computer must take over the
meter reader and local API for live use. Unreal Engine is not used by this project.

## Start here

- Repository: https://github.com/harjeetks3/smart-meter .
- Working branch: **meterlens-ui**. Do not assume main contains the final implementation.
- Application baseline: **383653d5e2adbc27aced3d6055e3c7a7902a4ec8**. Local branch and cached
  origin reference matched at preparation; no fresh remote fetch was performed for this document.
- Unity project: **unity/MeterLensMR**; scene: **Assets/Scenes/MeterLensScene.unity**.
- Unity Editor: **6000.3.7f1**. Keep the committed Packages manifest and lock file.
- Installed Android app label: **cj1**. Package: `com.UnityTechnologies.com.unity.template.urpblank`.
- App version: **0.1.0**, Android version code **1**.
- User reports live readings, graphs, expanded interactions and the final energy effects working
  well on Quest. This is reported acceptance, not a recorded pass of every failure/comfort test.
- The source defaults to the original PC's API address. In an APK built with the Server
  setting, change this address in the headset. The original handoff APK predates the setting.

## What is finished

Quest passthrough; manual meter placement; compact watts/import/export panel; current-session
graph; expanded graph with sample inspection, grab/Move/Return; tether; new-reading pulses;
Pulses Off/Reduced Motion controls; optional high-usage warning and explicitly simulated spike.
The browser dashboard also supports bounded historical data. Historical tabs in MR, automatic
meter recognition, persistent anchors and measured phase bars are not implemented. Real phase
power/voltage/current/frequency are unavailable from the captured meter dataset; never invent them.

The physical data path is optical reader → Node meter reader → Firebase Firestore → Node REST API
→ browser/Quest. Running the API locally still needs internet access to Firestore. The optical
head connects to the teammate's computer, not directly to the Quest. A Raspberry Pi is optional
future hosting; it is not needed for the tested Windows setup.

## Files and equipment to transfer

- Quest 3, controllers, charging equipment and USB data cable.
- Holley DTZ541 meter/test assembly, Bayha SA0013 USB optical head and associated cables.
- The handoff ZIP containing this document, APK, checksum, .env.example and reference docs.
- GitHub access to the repository and branch above. The ZIP does not contain the whole source;
  clone the repository for source and development.
- A short demo video, if available. No video was supplied for packaging in this session.
- Account access and credentials via the separate procedure below. The ZIP contains no real keys.

Keep the assembled laboratory meter setup intact; mains wiring should be handled by qualified
laboratory staff. Photograph the existing connections for your team before disconnecting equipment.

## Fast fallback: demonstrate without the departing laptop

1. Open the installed **cj1** app on Quest. Keep the existing installation until transfer is tested.
2. Place and confirm the meter marker. If the old API host is absent, Offline/Invalid is expected.
3. Select **Use Demo**. This mode runs locally without Firebase, a server or a physical meter reading.
4. Show graph growth, Expand graph, rail grab/Move and Return to meter panel.
5. Choose **Effects → Warning On**, leave threshold at **2000 W**, then **Demo spike**. The menu
   closes and three simulated 2500 W samples enter the replay. Two high samples trigger the warning;
   two below 1800 W clear it. Keep Pulses On and Reduced Motion Off to demonstrate travelling pulses.
6. Keep SIMULATED visible and explain that this is the fallback demonstration.

Demo/Live mode, placement and effect settings are session-only. Reopening may require placement
and selecting Use Demo again. Demo cumulative totals are fixed fixture values, not live consumption.

## Set up live operation on a teammate's Windows PC

### 1. Get the source and dependencies

Install Git and Node.js 22 or newer. Use a folder outside OneDrive, such as C:\Dev.
Run the clone once (if a checkout already exists, open it instead of cloning over it):

```powershell
New-Item -ItemType Directory -Path C:\Dev -Force
cd C:\Dev
git clone --branch meterlens-ui https://github.com/harjeetks3/smart-meter.git
cd C:\Dev\smart-meter
npm ci
Copy-Item .env.example .env
```

Only copy the template if .env does not already exist. Fill the local .env with the team's Firebase
values. Required for the API: FIREBASE_PROJECT_ID, FIREBASE_CLIENT_EMAIL, FIREBASE_PRIVATE_KEY.
Preserve the private key's quoted value with literal `\n` separators as shown in .env.example.
Do not paste an entire JSON credential into FIREBASE_PRIVATE_KEY. A credential-file path alone
does not configure this API; api/firebase.js requires the three environment values above.

Keep METER_ID consistent (current template: dtz541-demo). Set SMART_METER_INGEST_TOKEN to a team
secret for authenticated HTTP ingestion. The physical meter reader writes directly to Firestore
and does not use that token. Ordinary read-only Quest requests require no credential in Unity.

### 2. Connect and test the optical reader

Attach the Bayha head to the meter's optical interface and connect USB to the PC. In Windows
Device Manager, find its COM port under Ports (COM & LPT). Install the appropriate vendor driver
if it does not appear. Set METER_SERIAL_PORT in .env to that port; COM5 was the previous PC's port.
Keep 9600 baud, 10000 ms poll interval and 15000 ms timeout from the template.

```powershell
cd C:\Dev\smart-meter
npm run meter:capture
```

This captures one telegram without a Firebase write. Expect signed total W and cumulative
import/export kWh. Null phase values are expected. Once successful, start continuous acquisition:

```powershell
npm run meter
```

Keep that terminal open. Do not run two readers against the same COM port.

### 3. Start and check the API

In a second terminal:

```powershell
cd C:\Dev\smart-meter
npm run dev
```

In a third terminal, check:

```powershell
Invoke-RestMethod http://localhost:3000/api/v1/capabilities
Invoke-RestMethod http://localhost:3000/api/v1/readings/latest
```

Open http://localhost:3000 for the dashboard. Check that timestamp advances and the source is meter.
Keep the API and reader running, with the PC awake and connected to internet. Stop each with Ctrl+C
after the session to avoid consuming the shared Firestore quota unnecessarily.

### 4. Connect the Quest to the new PC

Install Unity Hub and **6000.3.7f1**, including Android Build Support, SDK/NDK tools and OpenJDK.
Add/open **C:\Dev\smart-meter\unity\MeterLensMR** in Unity Hub; wait for package import.
No Unreal Engine, Claude account or AI API key is required to run/build this application.
Keep Meta XR 83.0.4, Inference 2.2.1, OpenXR 1.16.1 and Meta OpenXR 2.2.0 as committed.

Connect PC and Quest to the same trusted Wi-Fi. Guest/campus networks may isolate devices;
use an approved network where they can reach each other. Run `ipconfig` and use the active
network adapter's IPv4 address, not its gateway, VPN address or localhost.

Allow the Node server through Windows Firewall on the trusted Private network if prompted;
do not disable the firewall. Test `http://NEW-PC-IP:3000/api/v1/readings/latest` from another
device on that network before troubleshooting Unity.

Open MeterLensScene and use the existing Meta Quest build platform/profile with **Development Build**
enabled for local HTTP. Verify MeterLensScene is included. Leave Object Detection and Passthrough
Camera Access disabled; the normal passthrough layer remains enabled. Do not run the old scene builder.
Connect Quest by a data-capable USB cable, authorize USB debugging, select it as Run Device, and
Build And Run. In the updated app, place and confirm the meter marker, then select **Server**.
Tap **Clear** to replace the old address, enter the PC's IPv4 address (add `:PORT` if the server
uses a port other than 3000), then select **Connect**. The app switches to Live and saves the
address on the headset. Use the same controls whenever the IP changes.

## APK backup and installation

The package contains **MeterLensMR-cleanlatestwithlatestfix.apk**, selected as the latest named
build in Builds (8 September 2026, 12:33:52 local time), 150229277 bytes.

SHA-256:
`52F3CA16FADA7BCCF81BBD9A003BBE837383A2EEE11220A47647B74C516F525B`

Archive integrity and manifest were checked. This session did not independently establish that
this exact binary is the installed/tested headset binary or prove its embedded API URL. Keep
the currently working installation and verify this backup before relying on it for reinstall.

With authorized developer access and Android platform-tools installed:

```powershell
adb devices
adb install -r .\MeterLensMR-cleanlatestwithlatestfix.apk
```

If more than one device appears, use `adb -s DEVICE_SERIAL install -r ...`. The app is named cj1.
Another PC's rebuild may use a different debug signing key and fail with
INSTALL_FAILED_UPDATE_INCOMPATIBLE. Do not uninstall reflexively: keep the backup and confirm
the teammate can install their new build first. Uninstalling clears app data; after agreeing to
that reset, uninstall cj1 on the headset and install the new build. No signing key is in this ZIP.

## Accounts and ownership: complete together before departure

Assign one named teammate as operator and another as backup. Record completion below; these
items cannot be completed merely by copying this document.

- [ ] Operator: __________  Backup: __________
- [ ] Both can access the private GitHub repository and meterlens-ui branch using their own accounts.
- [ ] A teammate has project administration access to the existing Firebase/Google Cloud project,
  can view Firestore and quota, and can maintain the necessary service account.
- [ ] A teammate has configured and successfully tested credentials on their PC. Prefer a separate
  team credential; keep it outside Git and transfer secrets through a password manager or encrypted
  channel. Do not revoke the currently used key until its replacement is tested and deployed where needed.
- [ ] Vercel access is transferred if teammates will maintain the deployed website. Record the project
  and environment-variable ownership there. Vercel does not run the physical USB reader. Cloud deployment
  was not changed or reverified for this handoff, and is not required for the local MR demonstration.
- [ ] Quest account/device ownership and developer access are agreed. Use teammates' own accounts;
  do not hand over a personal Meta password. Test install access before any account reset that removes apps.
- [ ] APK, equipment and optional video received. Passwords/keys remain separate from the handoff ZIP.

## Acceptance test without the departing laptop

Switch the departing laptop off for this test. On the teammate's PC, start acquisition and API,
then launch their configured Quest build. Confirm fresh W/import/export, compare a load change
with the browser, expand/grab/return, and see a pulse on subsequent new readings. Demonstrate
labelled Demo spike, then return to Live. Finally close/reopen the app and repeat startup from
these instructions. A working Demo alone does not prove live host migration.

- [ ] Teammate live test completed: name __________ date __________ PC/API address __________
- [ ] Backup APK installation checked, or working installed app deliberately retained.
- [ ] Recovery/Demo fallback explained and demonstrated.
- [ ] Equipment received by __________ on __________

## Common problems

| Symptom | Check/action |
|---|---|
| Missing Firebase configuration / private key parse error | Run from repository root with npm run dev; fix .env values and quoted PEM newline format. |
| COM port busy / no telegram | Close other readers; verify Device Manager port, reader position, driver and meter power; run capture first. |
| API reachable but Stale | Reader may be stopped; compare timestamp. Repeated API polling does not make an old sample fresh. |
| RESOURCE_EXHAUSTED / quota exceeded | Check Firestore usage; close unused polling clients/servers and coordinate quota recovery with project owner. Local API still depends on Firestore. Use local Quest Demo in the meantime. |
| Browser works on PC but Quest is Offline | New PC IP must be in the installed build; check network isolation, Private firewall allowance and Development Build for HTTP. |
| No pulse immediately | Confirm placement; first fresh reading is baseline. Wait for another timestamp, check Pulses On/Reduced Motion Off and valid tracking. |
| Demo spike unavailable | Select local Use Demo and Warning On. API-simulated readings do not enable the local spike control. |
| App cannot be found | Look for cj1 in the headset's installed/developer app list; package ID is above. |

## Reference and verification

- README.md: Node installation and acquisition.
- docs/API_V1.md: exact reading/capability/history routes and field names.
- docs/meterlens/HANDOFF.md: implementation history and detailed interaction acceptance checklist.
- METERLENS_MR_CONTEXT.md and unity/MeterLensMR/METERLENS_UNITY_CONTEXT.md: current state and history.
- Prior implementation checks: 121 pure C# checks, 29 backend tests and runtime/Editor compilation passed.
  This handoff task checks documentation/package integrity; it does not repeat headset or teammate-PC tests.
- In Unity, MeterLens menus 5/6/7 provide REST/graph/pulse checks; menu 3 runs Editor interaction checks.

This document and updated contexts require a final documentation commit/push by the repository owner.
The APK ZIP is in the ignored Builds directory and must be shared separately through the team's
private file storage or USB drive. No application feature changes are part of this handoff.
