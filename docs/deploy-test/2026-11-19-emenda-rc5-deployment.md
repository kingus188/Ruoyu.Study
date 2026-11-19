# Emenda test deployment — 2026-11-19

**Result: deployed and verified.** Scope was one Emenda service on `zhf@192.168.31.5`, using the already-published RC. No new source release, database upgrade or platform-wide rollout was performed. Other services and uncommitted workspace changes were not deployed.

## Artifact and running instance

| Item | Verified value |
|---|---|
| GitHub release | [v0.1.1-rc.5](https://github.com/philfanzhou/Emenda/releases/tag/v0.1.1-rc.5) |
| Source commit | `01bdf543424f769813e83ff79b6a9d047728bb7d` |
| Publication | [Release workflow succeeded](https://github.com/philfanzhou/Emenda/actions/runs/44439011844); CI and CodeQL also succeeded for the same commit |
| Registry tag | `ghcr.io/philfanzhou/emenda:0.1.1-rc.5` |
| Deployed immutable reference | `ghcr.io/philfanzhou/emenda@sha256:311ee309adbe30e0d525f36941d074ae16c025e6001d75665e4b624b16b02a70` |
| Platform | `linux/amd64` |
| Platform manifest | `sha256:164652d27633d3d57e0ee6d0d1a48034e29584f0e86512e6065e49f16e5a7274` |
| Running container | `emenda`, ID `e22d7e17ba665e4d2863bfa60fc771266d685ea0d6dab8381867920e740aae93` |
| Existing endpoints | `http://192.168.31.5:5007` and `http://192.168.31.5:15007`, both mapped to this single instance |
| Deployment interval | `2026-11-19T07:04:01Z`–`07:04:07Z` (15:04:01–15:04:07 Asia/Shanghai) |
| Stop-to-readiness measurement | 5 seconds |
| Gitee delivery | Not applicable to this Emenda artifact-only redeployment; no Ruoyu.Study commit was delivered |

The RC tag was resolved against GHCR, pulled by immutable digest and matched to the running image and GitHub tag source. The server's existing `~/docker/emenda/start.sh` now pins that digest instead of the tag. The other start parameters, environment file, persistent data mount, network membership, network alias and ports were preserved.

## Verification

The same 20 read-only HTTP checks passed before and after replacement: for each existing port, liveness, readiness, intake contract and admin page returned 200; anonymous and invalid-key business requests returned 401; each of the two configured caller credentials could read the mistake list and extraction list with 200 responses. Credentials and response contents were not printed or copied into this report. Independent requests from the development machine also received 200 from both readiness endpoints.

The initial smoke request omitted required list-query parameters and received 400 before deployment. The probe was corrected to the endpoint contract (`subject`, `grade`, `reviewStatus`, `page`, `size`); the corrected checks passed before any container was stopped. No application code or validation was changed to make the probe pass.

The following persistence checks passed:

- Runtime configuration still matches its pre-deployment copy.
- The persistent caller registry is byte-identical before and after replacement.
- Database migration-history entries are identical before and after replacement.
- Counts remained `mistake_item=69`, `extraction_job=0`, `extraction_question=0`.
- One container using this Emenda artifact is running. The previous instance is stopped.

## Recovery material

On the test server, `~/docker/emenda/releases/rc5-redeploy-20261119T070059Z/` contains the pre-deployment database dump, caller/data directory copy, environment file, original start script, before/after container inspection, migration histories, row counts, smoke results and executed deployment script. The parent directory is mode 0700; sensitive inspection/configuration/backup files are retained on the server, not in Git.

The PostgreSQL custom-format backup is 185,839 bytes and its archive listing passed `pg_restore --list`. A full restoration rehearsal was not performed. Object storage was not changed or backed up as part of this same-artifact replacement.

The rollback container `emenda-before-redeploy-20261119T070059Z` is stopped and retains the previous configuration and mounts. For a deployment regression, stop the new instance, restore the saved start script and return the retained container to the `emenda` name before starting it. Do not run both instances simultaneously. Because this redeployment uses the same binary and migration history, routine container rollback does not require restoring the database. The deployment script included automatic recovery on failed startup or smoke checks; that failure path was not exercised because deployment passed.

## Acceptance limits

This verifies artifact identity, service replacement, persistence readback, network reachability and read-only API authentication. It does not verify a new image upload, real-model extraction, review/practice writes, a browser sign-in/sign-out journey or full student workflow. Existing AI Tutor instances and other platform images were not consolidated or upgraded in this operation. No live credentials, registrations or feature flags were changed.

## Subsequent image cleanup

At the user's request, seven superseded Emenda images and the nine stopped containers referencing them were removed on 2026-11-19. Only the current `0.1.1-rc.5` Emenda image digest remains. The stopped rollback container from this redeployment references that same retained image, so it does not keep a second image version.

All 31 running containers retained their original IDs, and the 20 read-only HTTP checks passed again after cleanup. Mounted data directories, current caller credentials, database backups, AI Tutor, object storage and other services' images were preserved. Before removal, old container metadata and any Data Protection keys in their writable layers were archived under the owner-only server directory `~/docker/emenda/releases/image-cleanup-20261119T072803Z/`. No force removal, volume removal or server-wide prune was used. Historical locally patched Emenda images are no longer available for direct restart.
