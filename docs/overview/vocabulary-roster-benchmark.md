# Vocabulary roster API benchmark

On 2026-11-29, the same authenticated HTTP client fetched `GET /api/admin/vocabulary/roster` with the batch flag off and on. Each duration starts before sending the GET and ends when its entire JSON body arrives. Each path had four warm-ups and 50 timed requests per class. Request order alternated within pairs. Percentiles use nearest rank. Every request checked semantic equality of the complete response, student order, returned plans and seeded error counts. Each hop's HTTP count was checked on every request.

| Managed students | Path | Teacher → Student | Student → Lexarbor | Lexarbor learner DB reads | API P50 (ms) | API P95 (ms) |
|---:|---|---:|---:|---:|---:|---:|
| 4 | Individual | 14 | 13 | 48 | 32.06 | 58.06 |
| 4 | Batch | 2 | 1 | 11 | 18.91 | 33.51 |
| 30 | Individual | 92 | 91 | 334 | 131.40 | 144.65 |
| 30 | Batch | 2 | 1 | 11 | 22.48 | 26.42 |

The first hop includes the teacher's single account-to-student lookup. The database counter records learner read commands through EF, including parameterized SQL. It excludes transactions, the Student routing database, Teacher authorization and catalog lookups. The benchmark uses the actual Teacher controller, a local signed teacher token, real teacher/subject checks, both HTTP clients, the Student routing gate and Lexarbor's individual and batch report handlers. All handlers share one loopback Kestrel process with PostgreSQL 15.20. The class directory and 80-word catalog are fixtures. Per-request Lexarbor business-key middleware, external identity, separate service networks and concurrent teacher traffic are outside these timings.

The four-student class has four active plans. The 30-student class has 24. Each learner has 31–60 cards, mastered and due words and two eligible error-prone meanings (one from answers, one from reported forgetting). Active plans have both a completed plan day and archived check-in history. The clock is fixed and both paths read the same database.

To reproduce, check out the matching ST-05 versions of Ruoyu.Study (base `f83974e2`) and Lexarbor (base `54ee3e1`) in sibling directories. Set `ST05_TEST_DATABASE` in the process environment to a dedicated loopback PostgreSQL admin connection, with a numeric loopback host and permission to create databases. The runner creates and drops a random database. Run from the Ruoyu.Study root.

```sh
dotnet run --project tests/performance/roster/RosterBenchmark.csproj -c Release
```

For the current runner, build the matching Studia benchmark participant with `dotnet build tests/RosterGateway -c Release` in Studia and set `STUDIA_ROSTER_GATEWAY_DLL` to the absolute path of its resulting RosterGateway.dll. The participant now runs in its own loopback process.

For a different checkout location, pass `-p:LexarborRoot=/absolute/path/to/Lexarbor`. Pass `-- --baseline` to sample only the individual path.

For a deployed comparison, set `ST05_TEACHER_TOKEN` to an authorized test teacher's bearer token in the environment. Set `ST05_ROSTER_URL` to the full HTTPS teacher roster URL (or use a loopback SSH tunnel). Run this API-only sampler once per flag setting and class, using the same quiet fixtures. It emits response digests, partial-response counts and complete-body times. Matching single digests across modes establish field and row-order parity. Multiple digests indicate that the payload changed during sampling. A denied request or unexpected class size stops the run. In Loki, group outbound HTTP send events by Teacher Portal instance and inbound roster request ID to count first-hop calls in the same window.

```powershell
python tests/performance/roster/sample-deployment.py --url $env:ST05_ROSTER_URL --size 4 --samples 50
```

**Release decision.** The measured gain supports a test-environment rollout. Keep the flag off for production until the deployed services reproduce field parity and the latency improvement. Deploy compatible Lexarbor, Student and Teacher artifacts in dependency order. On the test host, use the same authorized English teacher and class for each flag setting, count complete responses and unavailable fields, check fallback logs and compare P50/P95 for both sizes. Disable `Teacher:Statistics:BatchVocabularyRoster` to return to individual reads. The seven-day Loki sample below covers the deployed individual path. Its downstream span and the loopback API times have different boundaries. An unauthenticated probe of the deployed teacher route returned 401.

## Deployed individual path

From 2026-11-22 13:10 through 2026-11-29 13:10 Asia/Shanghai (end exclusive), the test host recorded nine vocabulary roster loads with four students. Each load sent 14 HTTP requests to Student, including one lookup, four overviews, four calendars, four error-prone reads and one plan-statistics read. All 126 sends completed with HTTP 200. Measured from the first outbound send through the final outbound completion, P50 was 233.83 ms and P95 was 359.83 ms. With nine samples, nearest-rank P95 is the observed maximum.
