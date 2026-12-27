# PostgreSQL and SeaweedFS capacity checks

Run these tools with Python 3.10+ from the repository root. They do not deploy services.
Follow [release and deployment](release-and-deployment.md) for environment selection,
backups, exact artifact versions and rollback. Keep credentials out of profiles and reports.

## Size a PostgreSQL server

Copy [the example](../script/ops/postgres_budget.example.json) to a private planning
directory. Use one profile for the nine PostgreSQL clients sharing one server. The User
Portal forwards requests without a local pool. Use actual server values and login limits.

```sql
SHOW max_connections;
SHOW superuser_reserved_connections;
SELECT rolname, rolconnlimit FROM pg_roles WHERE rolcanlogin;
SELECT application_name, state, count(*) FROM pg_stat_activity
WHERE backend_type = 'client backend' GROUP BY 1, 2 ORDER BY 1, 2;
```

- Include all reserved slots in `reserved`. Allow for monitoring, migrations, maintenance
  databases, emergency access and unrelated applications in `other`.
- Group services using the same login under one role alias. Set the role budget to the
  sessions available to these services after other consumers. Give unlimited roles a
  finite operational budget. Check per-database limits separately.
- Use peak replicas before rollout, additional simultaneous instances in `surge`, and
  independent physical pools per instance in `pools`. Count separate data sources,
  distinct connection strings and independent worker pools. If sizes differ, budget
  each at the largest maximum. Include old instances with larger limits during migration.
- The example has 42 normal slots and 84 during simultaneous replacement. From 100
  slots it protects 3 reserved and 12 other sessions. This is an example for a small
  server. Measure checkout time, request latency and database CPU before adopting it.

```sh
python3 script/ops/postgres_budget.py script/ops/postgres_budget.example.json
python3 script/ops/postgres_budget.py script/ops/postgres_budget.example.json --env Quaestura
```

Validation fails before printing settings for an incomplete inventory, disabled pooling,
invalid limits or overcommit. The input is a declaration. Verify actual settings on each
running replica. For Teacher Portal, Studia, Exercita, Quaestura and Doctheca, export the
printed variables privately for that service's updated launch script or supply them
directly to its container. See [shared PostgreSQL options](../src/ruoyu.common/docs/consul-shared.md).
For Emenda, Lexarbor, StructaDoc and SignaCore, merge the reported Npgsql options into the
existing protected PostgreSQL connection setting indicated by `merge_into`. Preserve all
credentials, TLS and product-specific options. Remove conflicting aliases first. Confirm
the effective connection source in bootstrap-managed installations. The settings fragment
alone is not a connection string. Roll back by restoring the previous private settings and
image together. Avoid a shared Consul maximum across unrelated services.

### Idle sessions after a burst

The optional per-service `idle` object takes `lifetime_seconds` and `prune_seconds`.
Both must be positive integers with the interval no greater than the lifetime.
Omit the object to preserve existing settings. In the example only Quaestura uses
60 seconds and a 5-second pruning interval. Validate this choice against the actual
traffic pattern. A short lifetime can repeatedly drain a pool between small groups
of requests. Increasing the minimum also keeps sessions allocated during long
idle periods. Neither setting increases the approved maximum.

After a peak, compare physical connection creation counts, checkout P95/P99 and
the idle session count over several quiet intervals. Include the time to open
a new physical connection in recovery tests. Verify that idle sessions return to
the intended floor before the next burst. Restore the previous pair or remove
both private overrides to roll back.

## Check SeaweedFS process budgets

The [single-node launcher](../script/env-script/02-seaweedfs/start.sh) keeps its
512 MiB Docker limit. Both runtime settings are optional and unset by default.
The launcher checks them before touching the running container.

| Launcher variable | Effect | Accepted values |
|---|---|---|
| `SEAWEEDFS_GO_MEMORY_MIB` | Passes a soft Go runtime memory limit as `GOMEMLIMIT` in MiB | Integer from 1 to 511 |
| `SEAWEEDFS_GO_MAX_PROCS` | Passes `GOMAXPROCS` to limit simultaneous Go execution | Integer from 1 to 9999 |

These ranges describe input validation. Extremely small memory budgets can cause
excessive garbage collection. A runtime limit does not cap RSS, mappings, page cache
or every allocation charged to a container. Leave headroom for those costs. A Go
parallelism setting does not reserve a CPU. Match it to the available CPU budget
and check the effective behavior of the deployed image. See the
[Go memory limit guide](https://go.dev/doc/gc-guide#Memory_limit).

For a single-CPU test, compare defaults with a 320 MiB runtime limit, then repeat
with parallelism 1. Hold the dataset, concurrency, storage backend and server CPU
quota constant. Include random reads, concurrent replacements of one question,
new question uploads, deletion and a complete idle period. Verify file contents
after each burst. Compare container memory.current, memory.events, CPU throttling,
storage writes, queue waits, CRUD P95/P99 and timeouts. A reduction in private bytes
alone does not establish a safe setting. Restore the prior variables and recreate
the container through the normal deployment procedure if errors, CPU pressure or
tail latency increase. No file conversion is involved.

Run `bash script/ops/test_seaweed_runtime.sh` for offline argument validation.
This test uses a temporary copy and a stubbed Docker command. It does not
start or replace a server.

## Reclaim deleted volume data

Use this procedure only with the single local SeaweedFS 4.21 server in
[the infrastructure script](../script/env-script/02-seaweedfs/start.sh). The script reads
inventory via Docker on the host. Keep the master and filer ports private. For a native
test server use `--weed PATH --data DIRECTORY --master HTTP.GRPC --filer HTTP.GRPC`
with loopback port pairs. Supply the literal collection from the volume listing.
A logical object deletion can leave bytes in the volume until compaction.

```sh
python3 script/ops/seaweed_vacuum.py my-collection
# Example for reviewed volume 7, with a 10 GiB reserve
python3 script/ops/seaweed_vacuum.py my-collection --apply 7 --reserve-gib 10
```

1. Inspect the report first. Verify a restorable backup, the actual data mount and free
   space. Stop writers and other maintenance, wait for storage heartbeats and record
   expected object counts and representative read digests. Use a quiet window to limit
   compaction CPU and I/O.
2. Select one volume above the default 30 percent deleted threshold. The tool checks
   the collection, inventory, local file length and space for twice the existing volume
   plus reserve. It asks the master to vacuum an explicit ID under the shell lock.
   Run only one maintenance process. Check server logs for completion before continuing.
3. Recheck the listing after heartbeat convergence, actual disk usage, object counts
   and read digests. Stop on any inconsistency. A timeout can leave server work in
   progress. A master reporting `Vacuum is already running` may finish the selected
   volume later in its automatic cycle. Wait for a commit record, then inspect both
   inventory and data-file length before considering another invocation.
   Recovery from data loss requires a backup.

This procedure never enumerates keys for deletion. It cannot identify unreferenced
live files, safely purge historical references, or reclaim space retained by filesystem
snapshots. Multi-node, replicated, TTL, remote and erasure-coded deployments need their
own procedure. Compaction is irreversible. Reverting the application cannot undo it.

Run offline guard tests with `python3 -B -m unittest discover -s script/ops -p test_capacity.py`.
