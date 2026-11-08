# Real textbook audio deployment acceptance

Textbook recordings are owned by Doctheca ([ADR-0021](../adr/0021-textbook-audio-from-doctheca.md)).
The [Student adapter](../../src/services/ruoyu.student/docs/modules/TextbookAudio.md),
[User Portal boundary and player](../../src/user_portal/docs/modules/TextbookAudio.md) and
Doctheca's [structure audio](https://github.com/philfanzhou/Doctheca/blob/main/docs/modules/StructureAudio.md)
and [internal API](https://github.com/philfanzhou/Doctheca/blob/main/docs/Integration/InternalApi.md#direct-node-audio-and-temporary-playback)
documents own the product behavior. This entry describes the deployment inputs and the
explicit real-service case. Controlled frontend responses, real local deployment,
shared test-host deployment and physical-device results are separate evidence.

## Compatible versions and upgrade order

Pin immutable images and record their actual source revisions and architectures.
Use Doctheca v0.1.2 or later. It contains the internal node-audio proxy (Doctheca#101),
the `hasAudio` filter and `audioCount` fields (Doctheca#122), the removal of the
`InternalApi:Enabled` and `DocumentAudio:Enabled` switches (Doctheca#127) and books
built from a structure without source text (Doctheca#128). A cached `latest` tag is
insufficient; retain the actual digest and source-revision label in the report.

1. Back up Doctheca's PostgreSQL database and its object storage consistently, as
   described in Doctheca's structure-audio upgrade procedure. Preserve imported
   recordings; do not introduce an orphan purge or object-expiration lifecycle rule
   beyond Doctheca's own grace-period sweep.
2. Install the compatible SignaCore instance and register the applications through
   its supported installation/administration surface.
3. Upgrade Doctheca with complete internal S3 settings and
   `DocumentAudio__PlaybackLinkSeconds=1800`. Its internal API is always on and audio
   is available whenever internal S3 is complete; there is no switch to enable. Block
   `/internal/*` at public ingress so it is reachable only from the internal network.
   Remove obsolete `InternalApi__Enabled` / `DocumentAudio__Enabled` settings (they
   only produce a startup warning). Doctheca tokens are process-local: run one
   Doctheca instance.
4. Deploy Student with `Doctheca__BaseUrl` (Consul `Doctheca:BaseUrl`) pointing to
   the trusted internal Doctheca address including any PathBase, and the User Portal
   BFF with `StudentService:Url` pointing to Student. See
   [Student deployment](../../src/services/ruoyu.student/docs/development/Deployment.md).
   Existing Identity authority, issuer, audience and User application credentials must
   match the actual provider.
5. Deploy the User frontend containing the 听课文 daily module. Run this real-service
   case before announcing the entry to users.

SignaCore bootstrap and setup are distinct phases. Use the current source's
`/management/v1/status`, protected `/management/v1/bootstrap`, then
`/management/v1/setup` flow; a live bootstrap host is not ready. Reconcile completed
installation after uncertain responses; never overwrite its bootstrap root key or
repeat setup against an initialized database. Register Doctheca's administrator
client as Doctheca's hosted-login documentation requires, with the exact external
`/admin/auth/oidc/callback` and `/admin/auth/oidc/logout/return` URIs; the
administrator account needs the `admin` role. The User application retains the
existing Shared-audience password-login contract. Create a wholly synthetic ordinary
account through the authenticated management API and two linked Student profiles
through the actual Student API. Create no vocabulary plan, card, attempt or check-in
for these students.

## Relay, proxy and limits

The browser never reaches Doctheca or object storage. Bytes flow browser → User
Portal → Student → Doctheca → internal S3, each hop a same-network HTTP request; the
playback link is the User Portal's own relative path
`/api/textbook-audio/nodes/{nodeId}/audio/{audioId}/content?token=...`. No media
origin, public S3 address or CORS rule is needed for students. Doctheca's
`Oss:PublicBaseUrl` remains only an administrator-preview requirement. For
continuous playback the browser may also pre-download the next Unit recording in
full while the current one plays: an anonymous same-origin `GET` of the content
route that need not use `Range`, so proxies and evidence collection must accept
full responses alongside ranged media requests. That download carries no cookie,
Portal bearer or storage location; only the content capability token appears, in
the query string that must stay out of access logs.

Reverse proxies in front of the User Portal must not log query strings of
`/api/textbook-audio/*/content` (they carry the playback token), must pass `Range`,
`Content-Range`, `Accept-Ranges` and `Content-Length` through unchanged, and should
disable response buffering for that path. Keep framework request diagnostics at
Warning or higher in Student and the User Portal. Doctheca buffers each requested
object to a bounded temporary file before serving ranges; allow temporary disk up to
`DocumentAudio:MaxFileBytes` per active transfer.

Check upload layers. Doctheca's defaults are 20 MiB per file and 200 MiB per request
(`DocumentAudio:MaxFileBytes`, `MaxArchiveBytes`); the administration audio metadata
response reports the effective limits. Configure Doctheca's ingress body limit to at
least the selected request cap plus 1 MiB. For production, set
`DocumentAudio__PlaybackLinkSeconds` above the longest single recording plus the
browser's 10-second prefetch margin. Continuous playback loops over the whole
Unit, and a prepared next recording is normally downloaded into page memory and
switches without needing a link at all; the lifetime rule remains a backstop for
recordings that stream from the network (the first or a manually chosen one, and
any fallback when buffering is unavailable, oversized or refused) and for a
suspended or locked page whose timers do not run the browser's best-effort
60-second preparation refresh. 1800 is recommended; the default 300 only covers
recordings up to about 4.8 minutes. Set
`DocumentAudio__PlaybackLinkSeconds=60` for this case so expiry is observed in real
time; the owned recordings are short enough that the prefetched wrap link remains
valid. No fake clock or forged token substitutes for waiting.

Use normal certificate validation throughout. An isolated deployment may use a task CA
and matching SAN leaf, trusted only in its own service processes and fresh browser
container/profile. Keep its private key outside the checkout. Do not change host/global
trust, reuse a user's browser profile, disable certificate validation, or expose
internal Student/Doctheca/S3 ports publicly.

## Explicit real-service case

The operator supplies one owned, synthetic document whose selected current parse has
status `parsed` and a saved structure tree with at least two leaf nodes. The case reads
that tree through the authenticated Doctheca administrator API, takes the first two
leaves in tree order, imports three legal MP3 recordings with owned source paths
`<owner>/recording-{1,2,3}.mp3` (two for the first leaf so the queue has
multiple recordings and a wrap target, one for the second to cover a second
node and the unlink/relink checks), and saves their links in one review save.
It then uses the real User login/page/BFF/Student/Doctheca chain with the
native browser decoder.

Create a canonical, regular, owner-readable-only (`0600`) JSON file outside the
repository. `tests/e2e/lib/textbook_audio.py` is its exact version-2 schema (version 1
described the removed Lexarbor contract and is refused):

```json
{
  "version": 2,
  "owner": "owned-textbook-run",
  "origins": {
    "identity": "https://identity.example.test:34443",
    "doctheca": "https://doctheca.example.test:34443",
    "user": "https://user.example.test:34443"
  },
  "admin": {"username": "synthetic-admin", "password": "operator-supplied"},
  "learner": {"username": "synthetic-learner", "password": "operator-supplied"},
  "studentIds": ["11111111-1111-4111-8111-111111111111", "22222222-2222-4222-8222-222222222222"],
  "documentFileId": "33333333-3333-4333-8333-333333333333",
  "parseId": "44444444-4444-4444-8444-444444444444",
  "mp3File": "/outside/owned/tone.mp3",
  "mp3Sha256": "replace-with-the-exact-64-character-lowercase-digest",
  "components": {
    "study": {"commit": "replace-with-40-character-source-revision", "image": "sha256:replace-with-64-character-image-id"},
    "signacore": {"commit": "replace-with-40-character-source-revision", "image": "sha256:replace-with-64-character-image-id"},
    "doctheca": {"commit": "replace-with-40-character-source-revision", "image": "sha256:replace-with-64-character-image-id"}
  }
}
```

The two actual Student names are `<owner> student 1` and `<owner> student 2`, both
linked to the ordinary synthetic account. The fixture digest must match the legal MP3
bytes. The generated tone's [provenance](../../tests/frontend/fixtures/textbook-audio/README.md)
is reusable; no real student recording is required. Image references must be immutable
IDs/digests, and the browser must already trust the deployment CA. The Doctheca origin
is used only for the administrator session; students use only the User origin.

With the existing external Playwright runtime available, execute:

```bash
export E2E_TEXTBOOK_FIXTURE_FILE=/outside/owned/fixture.json
export E2E_TEXTBOOK_OUTPUT_DIR=/outside/owned/results
export E2E_TEXTBOOK_BROWSER_PROFILE=/outside/owned/fresh-browser-profile
# Optional: E2E_NODE, E2E_CHROMIUM_EXECUTABLE, NODE_PATH for the supplied runtime.
bash tests/e2e/run.sh 05-textbook-audio.py
```

Use a fresh owner profile for each independent attempt. Results must be canonical
owner-only directories; input files and existing output symlinks are refused. The case
is explicitly selected, never part of the default Worker batch. Its `owned-content.json`
retains the owned source paths and audio IDs. Source paths are unique per parse, so a
rerun reconciles existing owned rows by reading the parse's audio metadata instead of
importing a second copy; do not delete imported content to make a failed run appear
clean.

The case checks: hosted administrator login and session; available Doctheca audio
storage without storage locations; import metadata and saved links; the owned document
in the student's documents list with its pruned tree; no vocabulary plan; the
same-origin relative playback link and an anonymous `Range: bytes=0-127` 206 relay;
tampered and node-mismatched tokens refused; Chromium PCM decode; choosing a text
starting continuous Unit playback on one shared media element, advancing through the
Unit queue and wrapping from the last recording to its first; with 自动连播 off, native
pause/seek/speed/loop; previous/next inside the Unit queue with media release; real
60-second expiry with exactly one renewal preserving the latest intent; unlink refusing
new and already-issued links, relink restoring; an unlinked student refused; delayed
responses after rapid change, student change and logout; mobile viewport overflow;
no links in browser storage and no Portal bearer on native media requests.

The prepared buffered advance download is covered by the controlled Chromium case;
this real-service case does not assert it. When collecting real evidence, also observe
separately from the automated pass that a later recording is fetched in full as an
anonymous same-origin `GET` with no cookie or Portal bearer while the previous
recording plays, and that the recording switch needs no network request at the
boundary where buffering is available.

The expiry and lifecycle checks deliberately delay four **unchanged responses from the
real BFF** to make pending pause/seek, recording change, student change and logout
response ordering repeatable. No identity, directory, playback response, token or MP3
is fabricated. Record that controlled scheduling layer separately from native
network/media execution.

## Explicit disposable storage faults

Start the fault helper only for an authorized disposable stack. Point Doctheca's
internal S3 endpoint (`Oss:InternalEndpoint`) at an owned nginx gateway in front of
the owned S3 container. For the missing-object case, supply a second genuine S3
instance with the same credential/region and the **same exact bucket namespace**, but
no selected object; the gateway switches only the TCP upstream, preserving the signed
Host/path/query. Confirm a real authenticated NoSuchKey/404 first; a rewritten bucket
or signature denial is not missing-object coverage. Original imported objects remain
intact. The separate outage stops and restores only the exact owned storage container.
Link issuance and directory reads are relational and keep succeeding; only byte
requests fail (fixed 404/503, never JSON appended to a started stream).

The private resources JSON contains `owner`, full `networkId`, `proxy`, `storage`,
`emptyStorage` (each exactly `{id,image}` with full immutable container/image IDs),
and canonical `normalConfig`/`missingConfig` file paths. Every container carries
`ruoyu.textbook.owner=<owner>` and belongs to that exact network. The normal S3
container name resolves inside that network; the owned nginx image includes its
normal `wget` readiness probe. Both complete nginx configs are identical except for
the S3 upstream. These secret-adjacent files are `0600` outside the repository.

```bash
python3 tests/e2e/textbook-audio-faults.py \
  --resources-file /outside/owned/resources.json \
  --output-dir /outside/owned/results \
  --docker-context explicitly-owned-context
```

Run alongside the browser case with the same private output directory. The helper
validates every ID, image, owner label and network before any mutation. Its only
commands are selected-object-missing, storage-outage and restore; no object delete,
bucket purge, global prune or unknown-container cleanup exists. It always attempts
restore on failure/deadline. Its built-in readiness probe requires the real anonymous
S3 403. Before acknowledging restoration to the browser, an operator's controller must
additionally prove an authenticated GET of the selected original object. An anonymous
denial alone does not prove readiness. Failure leaves the case unfinished and
recoverable.

## Evidence, checks and stopping

Retain exact source hashes, image IDs/digests/architectures, configuration limits,
public CA fingerprint, redacted protocol statuses, browser version, assertion results
and inspected screenshots. `browser-result.json` contains no credentials, tokens or
links. `private-failure.json`, profiles, operation inputs and raw service logs stay
private; stdout intentionally reports only the failed phase. A failed or missing case
is unfinished, irrespective of unit counts or merged PRs.

```bash
python3 -m unittest tests.e2e.test_textbook_audio
python3 -m py_compile tests/e2e/cases/05-textbook-audio.py tests/e2e/textbook-audio-faults.py
node --check tests/e2e/textbook-audio.browser.cjs
python3 tests/documentation/check_docs.py
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

The standard-library suite proves fixture/output and exact-resource safety only.
Report real Chromium, mobile **viewport** emulation, physical phones, shared-host
deployment and Internet reachability separately. No attached physical device means no
physical-phone, locked-screen or screen-off pass; those remain separate physical-device
verification. The buffered next-recording switch exists to keep a backgrounded Android
phone playing, so its real acceptance also needs a physical device locked across
several automatic recording changes; the controlled browser case cannot establish it.
Disable the entry by rolling back the User UI, clearing Student's
`Doctheca:BaseUrl` (routes return 503) or blocking Student's access to Doctheca's
`/internal/*`; new
requests are refused, while already issued links stop at the next byte request once
Doctheca refuses them. Retain database/object backups and imported recordings. Finish
a disposable test by removing only its verified entire owned environment after
exporting evidence; never clean shared objects/history.
