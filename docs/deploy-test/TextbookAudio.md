# Real textbook audio deployment acceptance

> **Provider changed (ADR-0021).** Lexarbor removed textbook recordings
> (Lexarbor#323); Student now reads them from Doctheca's internal API
> ([ADR-0021](../adr/0021-textbook-audio-from-doctheca.md)). The Lexarbor-based
> procedure and the `05-textbook-audio.py` case below are retained only as the
> historical record and **cannot pass against current code**. They are rewritten
> with the frontend migration. Until then, deployment needs:
>
> 1. Doctheca with [Doctheca#122](https://github.com/philfanzhou/Doctheca/issues/122),
>    `InternalApi__Enabled=true`, `DocumentAudio` enabled with internal S3, and
>    `/internal/*` reachable only from the internal network. Set
>    `DocumentAudio__PlaybackLinkSeconds=1800` so long recordings do not expire mid-play.
>    Tokens are process-local: run one Doctheca instance.
> 2. Student `Doctheca__BaseUrl` (Consul `Doctheca:BaseUrl`) pointing to Doctheca,
>    including any PathBase. See [Student deployment](../../src/services/ruoyu.student/docs/development/Deployment.md).
> 3. Reverse proxies must not log query strings of `/api/textbook-audio/*/content`
>    (they carry the playback token) and must pass `Range`, `Content-Range` and
>    `Accept-Ranges` through unchanged.

The [Student adapter](../../src/services/ruoyu.student/docs/modules/TextbookAudio.md),
[User Portal player](../../src/user_portal/docs/modules/TextbookAudio.md) and
[Lexarbor content contract](https://github.com/philfanzhou/Lexarbor/blob/main/docs/api/TextbookAudio.md)
own the product behavior. This entry describes the deployment inputs and the
explicit real-service case. Controlled frontend responses, real local deployment,
shared test-host deployment and physical-device results are separate evidence.

## Compatible versions and upgrade order

Pin immutable images and record their actual source revisions and architectures.
Lexarbor must contain its textbook catalog, conditional MP3 upload, administrator
webpage/preview and public playback changes (PRs 316–319). The complete source
baseline is `91021ec374fcf9e7e31301ab6874eddbb2ec6d8c`; its official ARM64 image is
`ghcr.io/philfanzhou/lexarbor@sha256:efe5d2bb33ea34b29634845b28bdf891fe273bd40874108a5b7f7e177abe4f44`.
A cached `latest` tag is insufficient. Verify the running administration version
and the image's source-revision label, retaining the actual digest in the report.

1. Back up Lexarbor SQLite, its matching Data Protection root key and its private
   audio bucket consistently. Preserve published historical objects and operation
   receipts. Do not introduce an orphan purge or object-expiration lifecycle rule.
2. Install the compatible SignaCore instance and register the applications through
   its supported installation/administration surface. The audited source
   `f2f75611f425cff4a292692ff7c843805cbe8d3e` has official AMD64 image
   `ghcr.io/philfanzhou/signacore@sha256:0bc43595a61fd5f518559a3004e43180303a845acf9a88da48dd6af7d480ee88`;
   use a compatible architecture or build that exact source for the target.
3. Upgrade Lexarbor and configure/prove private storage and administrator preview.
4. Deploy Student and User Portal BFF containing the textbook adapters, with
   `Lexarbor:BaseUrl` pointing to the trusted internal Lexarbor and
   `StudentService:Url` pointing to Student. Existing Identity authority, issuer,
   audience and User application credentials must match the actual provider.
5. Deploy the User frontend containing the fourth Vocabulary section. Run this
   real-service case before exposing the new entry to users.

SignaCore bootstrap and setup are distinct phases. Use the current source's
`/management/v1/status`, protected `/management/v1/bootstrap`, then
`/management/v1/setup` flow; a live bootstrap host is not ready. Current setup
accepts exactly `code` and `input`, where `input` has `publicBaseUrl`, `jwtAudience`,
`username`, `password`. The retired `allowNonHttpsIssuer` input is rejected.
Reconcile completed installation after uncertain responses; never overwrite its
bootstrap root key or repeat setup against an initialized database. Register a
Confidential PerApplication Lexarbor Code/S256 client with the exact external
`/admin/auth/callback` and `/admin/auth/logout/return` URIs, `openid profile` and
no refresh token. Use the actual bootstrap administrator for its hosted login.
The User application retains the existing Shared-audience password-login contract.
Create a wholly synthetic ordinary account through the authenticated management
API and two linked Student profiles through the actual Student API. Create no
vocabulary plan, card, attempt or check-in for these students.

## Private media and HTTPS proxy

Use a dedicated private audio bucket/prefix and synthetic credentials. Lexarbor's
current online Audio storage panel/API or its documented `Audio__...` environment
settings configure InternalEndpoint, PublicEndpoint, Region, Bucket, KeyPrefix and
credentials. The internal endpoint is the server's S3 origin; PublicEndpoint is
the exact HTTPS address reachable by the browser. No Study service proxies media.

With SeaweedFS, leave writable volume capacity for the bucket's collection as
well as the filer's default collection. A server limited to three volumes can
exhaust those slots during initial filer writes: bucket HEAD succeeds while the
first audio PUT fails with no writable volumes. Size the volume limit/growth for
both collections, or attach a separately owned volume node to that master. For a
small disposable fixture, a volume node with `-max=12`, the exact master address
and its own data directory leaves room for the default seven-volume collection
growth. When attaching that node to the pinned all-in-one `weed server`, give
it a distinct explicit gRPC port such as `-port.grpc=18081`. Its local gRPC
shortcut registers sockets by port; sharing the all-in-one volume port can send
allocation to its already-full local volume store. Keep the master/S3 address
stable and record the actual node's IP, HTTP/gRPC ports and volume ownership.
Verify actual available disk/memory and an authenticated audio PUT and matching GET;
bucket existence and an anonymous 403 alone do not prove upload readiness.

For a prefixed public endpoint such as `https://media.example.test:34443/audio/`,
the media proxy strips only `/audio/`, preserves the signed Host including port
and retains the original encoded object path and query. Forward Range and keep
206/Content-Range/Accept-Ranges intact. Disable media request/response buffering
where needed and do not log signed queries. A minimal location is:

```nginx
location /audio/ {
    proxy_pass http://owned-private-s3:8333/;
    proxy_set_header Host $http_host;
    proxy_set_header Range $http_range;
    proxy_http_version 1.1;
    proxy_buffering off;
    add_header Cache-Control no-store always;
}
```

The real deployment additionally needs an exact origin allowlist for User and
Lexarbor media requests: permit GET/HEAD/OPTIONS and Range, expose Content-Range,
Accept-Ranges and Content-Length, and vary by Origin. Do not use a credentialed
wildcard. Make one layer own CORS: if the proxy adds these headers, hide the
upstream `Access-Control-Allow-*`, `Access-Control-Expose-Headers` and matching
`Vary` headers first. Even two identical Allow-Origin values fail browser CORS.
Native anonymous media must send no Portal Bearer or Cookie. Test both
the browser's media request and a signed `Range: bytes=0-127` read; a successful
metadata list does not prove the object is readable.

Check all upload layers. Lexarbor's default textbook file cap is 64 MiB with at
most 64 KiB multipart overhead and a 7,200-second decoded duration cap; vocabulary
pronunciation has separate limits. Configure ingress body limits to at least the
selected file cap plus overhead, and proxy timeouts beyond the selected bounded
server operation budget. The administration upload-policy response is the actual
effective limit, not the filename/MIME or browser duration. Choose the supported
60-second playback TTL for the expiry case, retaining the actual signing time and
expiry only privately. No fake clock or forged signature substitutes for waiting.

Use normal certificate validation throughout. An isolated deployment may use a
task CA and matching SAN leaf, trusted only in its own service processes and fresh
browser container/profile. Keep its private key outside the checkout. Do not
change host/global trust, reuse a user's browser profile, disable certificate
validation, or expose internal Student/Lexarbor/S3 ports publicly.

## Explicit real-service case

The case creates one owned book, two zero-word units and three legal MP3 tracks
(two in one unit to test previous/next). It uploads through the actual authenticated
Lexarbor admin page/API, previews through that page, explicitly publishes and
orders tracks, then uses the real User login/page/BFF/Student/Lexarbor chain.
Media remains the native browser decoder and the actual private S3 HTTPS route.

Create a canonical, regular, owner-readable-only (`0600`) JSON file outside the
repository. `tests/e2e/lib/textbook_audio.py` is its exact version-1 schema:

```json
{
  "version": 1,
  "owner": "owned-textbook-run",
  "origins": {
    "identity": "https://identity.example.test:34443",
    "lexarbor": "https://lexarbor.example.test:34443",
    "user": "https://user.example.test:34443",
    "media": "https://media.example.test:34443"
  },
  "admin": {"username": "synthetic-admin", "password": "operator-supplied"},
  "learner": {"username": "synthetic-learner", "password": "operator-supplied"},
  "studentIds": ["11111111-1111-4111-8111-111111111111", "22222222-2222-4222-8222-222222222222"],
  "mp3File": "/outside/owned/tone.mp3",
  "mp3Sha256": "replace-with-the-exact-64-character-lowercase-digest",
  "components": {
    "study": {"commit": "replace-with-40-character-source-revision", "image": "sha256:replace-with-64-character-image-id"},
    "signacore": {"commit": "replace-with-40-character-source-revision", "image": "sha256:replace-with-64-character-image-id"},
    "lexarbor": {"commit": "replace-with-40-character-source-revision", "image": "sha256:replace-with-64-character-image-id"}
  }
}
```

The two actual Student names are `<owner> student 1` and `<owner> student 2`, both
linked to the ordinary synthetic account. The fixture digest must match the legal
MP3 bytes. The generated tone's [provenance](../../tests/frontend/fixtures/textbook-audio/README.md)
is reusable; no real student recording is required. Image references must be
immutable IDs/digests, and the browser must already trust the deployment CA.

With the existing external Playwright runtime available, execute:

```bash
export E2E_TEXTBOOK_FIXTURE_FILE=/outside/owned/fixture.json
export E2E_TEXTBOOK_OUTPUT_DIR=/outside/owned/results
export E2E_TEXTBOOK_BROWSER_PROFILE=/outside/owned/fresh-browser-profile
# Optional: E2E_NODE, E2E_CHROMIUM_EXECUTABLE, NODE_PATH for the supplied runtime.
bash tests/e2e/run.sh 05-textbook-audio.py
```

Use a fresh owner profile for each independent attempt. Results must be canonical
owner-only directories; input files and existing output symlinks are refused.
The case is explicitly selected, never part of the default Worker batch. Its
`owned-content.json` retains exact create/upload targets and operation keys.
Reconcile any pending upload against its original key and bytes before restarting;
do not delete published content to make a failed run appear clean.

The expiry and lifecycle checks deliberately delay four **unchanged responses
from the real BFF** to make pending pause/seek, track change, student change and
logout response ordering repeatable.
No identity, catalog, playback response, signature or MP3 is fabricated. Record
that controlled scheduling layer separately from native network/media execution.
The upload request is held only long enough to persist its actual browser-generated
operation key privately, then continued without changing its body or headers.

## Explicit disposable storage faults

Start the fault helper only for an authorized disposable stack. Supply a second
genuine private S3 instance with the same credential/region and the **same exact
bucket namespace**, but no selected object. An internal gateway switches only the
TCP upstream, preserving the signed Host/path/query. Confirm a real authenticated
NoSuchKey/404 first; a rewritten bucket or signature denial is not missing-object
coverage. Original published objects remain intact. The separate outage stops and
restores only the exact owned storage container.

The private resources JSON contains `owner`, full `networkId`, `proxy`, `storage`,
`emptyStorage` (each exactly `{id,image}` with full immutable container/image IDs),
and canonical `normalConfig`/`missingConfig` file paths. Every container carries
`ruoyu.textbook.owner=<owner>` and belongs to that exact network. The normal S3
container name resolves inside that network; the owned nginx image includes
its normal `wget` readiness probe. Both complete nginx configs preserve the
public TLS/CORS/media settings; only the internal S3 gateway upstream differs.
These secret-adjacent files are `0600` outside the repository.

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
private-S3 403. Before acknowledging restoration to the browser, an operator's
controller must additionally prove an authenticated GET of the selected original
object and a PUT/GET with matching bytes on a separate unpublished readiness key.
An anonymous denial or an existing-object read does not prove write readiness.
Keep that authenticated proof private and preserve published objects. Failure
leaves the case unfinished and recoverable.

## Evidence, checks and stopping

Retain exact source hashes, image IDs/digests/architectures, configuration limits,
public CA fingerprint, redacted protocol statuses, browser version, assertion
results and inspected screenshots. `browser-result.json` contains no credentials
or signed URLs. `private-failure.json`, profiles, operation inputs and raw service
logs stay private; stdout intentionally reports only the failed phase. A failed
or missing case is unfinished, irrespective of unit counts or merged PRs.

```bash
python3 -m unittest tests.e2e.test_textbook_audio
python3 -m py_compile tests/e2e/cases/05-textbook-audio.py tests/e2e/textbook-audio-faults.py
node --check tests/e2e/textbook-audio.browser.cjs
python3 tests/documentation/check_docs.py
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

The standard-library suite proves fixture/output and exact-resource safety only.
Report real Chromium, mobile **viewport** emulation, physical phones, shared-host
deployment and Internet reachability separately. No attached physical device means
no physical-phone pass. Disable the new entry by rolling back the additive User
UI/routes or disabling audio in Lexarbor; new requests are refused, while already
signed links may work until expiry. Retain SQLite/root-key/bucket backups and all
published objects. Finish a disposable test by removing only its verified entire
owned environment after exporting evidence; never clean shared objects/history.
