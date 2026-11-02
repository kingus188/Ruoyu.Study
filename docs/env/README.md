# env — Environment and Deployment Documentation

> Platform-level documentation about deployment, infrastructure and environment configuration for this project (Ruoyu.Study).

## Document Index

| Document | Content | Status |
|------|------|------|
| [consul.md](./consul.md) | Consul service discovery + configuration center integration plan (ADR + implementation spec + migration checklist) | Implemented |

## Related Directories

- `script/env-script/` — infrastructure container start scripts (Postgres / SeaweedFS / OpenSearch / Loki / Grafana / Consul)
- `script/build-script/` — microservice and application container build scripts
- `tests/e2e/` — E2E cases for the production-like test environment

## Infrastructure Container List

| No. | Script | Component | Container name | Port |
|------|------|------|--------|------|
| 01 | `script/env-script/01-postgres/start.sh` | PostgreSQL 15 | `ruoyu-postgres` | 5432 |
| 02 | `script/env-script/02-seaweedfs/start.sh` | SeaweedFS | `ruoyu-seaweedfs` | 8333 |
| 03 | `script/env-script/03-opensearch/start.sh` | OpenSearch 2.19 | `ruoyu-opensearch` | 9200 |
| 04 | `script/env-script/04-loki/start.sh` | Loki 3.7 | `ruoyu-loki` | 3100 |
| 05 | `script/env-script/05-grafana/start.sh` | Grafana 12 | `ruoyu-grafana` | 3000 |
| **06** | `script/env-script/06-consul/start.sh` | **Consul 2.0.0** | **`ruoyu-consul`** | **8500** |

## SeaweedFS Deployment Conventions

- `02-seaweedfs/start.sh` publishes the S3 port through `${SEAWEEDFS_S3_PORT:-8333}:8333`; the script does not bind a fixed host IP.
- S3 identities and permissions come from `s3.json` in the same directory, mounted read-only at `/etc/seaweedfs/s3.json`.
- Application backends read the actual connection address from Consul `Oss:InternalEndpoint`; a same-host Docker environment can use `ruoyu-seaweedfs:8333`, while a separate-server deployment uses the server IP and published port.
- Public `/oss/` access is not exposed directly to business services; the User Web Nginx reverse-proxies it centrally. See [ADR-0003](../adr/0003-separate-internal-oss-access-from-public-presigned-routing.md).

## Separate LAN Host Conventions

- Infrastructure such as PostgreSQL, SeaweedFS, OpenSearch, Loki and Consul can be deployed together on a separate LAN host; each start script publishes host ports and does not need to join the business containers' `ruoyu-net`.
- `01-postgres/start.sh` publishes `5432:5432`; database consumers get the address from Consul `PostgreSql:Host/Port`.
- Identity is provided by the separate SignaCore. Ruoyu.Study maintains the consumer Authority, separate Issuer, additional migration-period Issuers, Audience, metadata HTTPS and clock skew in Consul `IdentityService`; HTTPS is the default, and an explicit HTTP deployment must be enabled in both the SignaCore and Ruoyu trust snapshots. App credentials are still injected by each Portal's deployment secrets.
- `192.168.100.10` in the repository KV files is an example address that cannot be used directly in production; during deployment it must be replaced with the actual LAN address in the target server's seed files and in Consul live KV.
- `shared.json` holds the internal addresses of PostgreSQL, SeaweedFS, OpenSearch and Loki; `service-endpoints.json` holds the Identity consumer trust contract and the addresses of services such as Student, Mistake, Homework and StructaDoc (it formerly included DocLibrary, which moved out to the external repository Doctheca with ADR-0012; its `DocLibraryService` placeholder key is still kept for a planned Assistant Portal module). SignaCore's bootstrap files and database settings are not placed in Ruoyu KV.
- The Consul start script uses `cas=0` to create only KV entries that do not exist. After seed files change, restarting Consul does not overwrite existing live KV; existing environments must update live KV explicitly and restart the business services that read that configuration.

## Related Rules

- `AGENTS.md` — repository-level execution and verification contract
- `.agent/rules/documentation-policy.md` — authoritative documentation locations and synchronization conditions
- `.agent/rules/coding-policy.md` — backend, frontend and dependency constraints
