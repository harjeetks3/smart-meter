# Security

## Exposed Firebase service-account key

A Firebase Admin service-account JSON file was previously committed to this
repository. Removing the file from the latest checkout does **not** make that
key safe because it remains in Git history and may exist in clones, caches, or
GitHub archives.

The Firebase/Google Cloud project owner must complete these external actions:

1. In Google Cloud IAM & Admin, open **Service Accounts**, select the affected
   Firebase Admin service account, and revoke/delete the exposed key.
2. Create a replacement key only if local development genuinely needs one.
   Prefer workload identity or tightly scoped environment-managed credentials
   where available.
3. Replace the Firebase environment variables in Vercel and any meter host,
   then redeploy or restart them.
4. Verify that the old key can no longer access the project.

Do not postpone revocation until after history cleanup. Key rotation is the
step that removes the immediate access risk.

## Git-history cleanup

History rewriting affects every clone and any open branch or pull request, so
coordinate it with all collaborators before proceeding. After taking a backup
and installing `git-filter-repo`, a repository owner can remove the old file
from all history with a command of this form:

```text
git filter-repo --path path/to/exposed-service-account.json --invert-paths
```

Then review the rewritten repository, force-push the affected branches and
tags, and have collaborators make fresh clones. GitHub Support may need to
purge cached views for a public exposure. Even after cleanup, the old key must
remain revoked permanently.

## Runtime secrets

- Never commit service-account JSON, private keys, `.env` files, or ingestion
  tokens.
- Keep `SMART_METER_INGEST_TOKEN` different from Firebase credentials and use a
  long random value.
- Configure the token in both Vercel and the one authorised ingestion client.
- Rotate the token if it appears in logs, screenshots, source control, or a
  shared command transcript.
- `GET /api/data` is intentionally public for the current university demo.
  `POST /api/data` fails closed when its token is missing and accepts only a
  valid Bearer token.

Report suspected credential exposure privately to the repository owner rather
than opening a public issue containing the secret.

## Publication review (4 December 2026)

The publication review checks both current files and Git history, not only
`.gitignore`. The early service-account credential is removed from the prepared
publication branches. Personal Windows home paths are replaced with placeholders;
the Unity server configuration has no personal IP address. Historical local
backups and audit reports stay in the ignored `.utmp` directory and must never
be uploaded or attached to a public issue or release.

The historical key differs from the current runtime key and was absent from
Google's published service-account certificate list at review time. This is a
limited check, not an IAM audit. Keep the exposed key revoked permanently and
check all other clones, forks and cached references if it was shared elsewhere.

The GitHub workflow scans the complete fetched history using checksum-verified
Gitleaks, with redacted output. Checkout/setup actions are pinned to commit SHAs,
workflow permissions are read-only, and tests run without real Firebase access.

Runtime credentials belong in environment-managed configuration. The Pi cloud
publisher can load a separate private `~/.config/meterlens/cloud.env` after its
legacy `.env`; keep the directory at mode `700` and the file at `600`. The Quest
receives readings from the API and has no Firebase key. Neither local web server
serves arbitrary files from the application directory.

## Dependency audit status

On 4 December 2026, `npm audit fix --ignore-scripts` applied compatible updates,
reducing the production audit from 23 findings to 6: 4 moderate and 2 critical.
The remaining findings are in the legacy `smartmeter-obis` dependency chain:
`request`, `form-data`, `qs`, `tough-cookie`, and `uuid`. npm reports no automatic
fix for this chain.

These are unresolved dependency advisories. A successful secret scan or test run
does not mean that the dependency audit is clean. The current reader uses serial
SML transport; avoid the legacy library's HTTP transports and keep the meter host
on a trusted private network. Replacing the obsolete reader dependency needs
separate hardware validation.

Do not use `npm audit fix --force` or hide these findings with an audit allowlist.
Re-run `npm audit --omit=dev` after dependency changes and review the current
advisories before deploying a publicly reachable service.
