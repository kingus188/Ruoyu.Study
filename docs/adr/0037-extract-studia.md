# ADR-0037 Extract the learner service to Studia

Status: Accepted, 2026-12-01.

[Studia](https://github.com/philfanzhou/Studia) owns the learner service source, provider tests, releases, deployment, object storage lifecycle and the existing PostgreSQL migration chain. It was extracted from platform revision `ee58b013057858e9e17b4073be5131fdecebc046`. Its standalone build includes the four shared libraries and two raster test fixtures used at that revision.

Study builds the Portals and their HTTP clients independently. Existing clients continue using `StudentService:Url`, internal port 5005, the same HTTP routes and service identities. Maintain the existing database, objects and learner IDs. Deploy the published Studia artifact against its existing configuration and verify both Portals before activating dependent workflows. Revert to the recorded prior image and configuration only after checking schema compatibility. A repository change alone does not authorize deployment or data migration.

The [first compatible release](https://github.com/philfanzhou/Studia/releases/tag/v0.1.0-rc.1) publishes Linux amd64 and arm64 at `ghcr.io/philfanzhou/studia@sha256:77207f5b3de780de9a721d6be77c255a43b5c8e2f9a5d0233e0c066a193c08a8`. The [historical handoff tools](https://github.com/philfanzhou/Studia/tree/fcc1a355512ccb7cad5cc51f6d04ea00fad6de50/script/ops/learning) accompany the provider upgrade guide.

The platform rebuild checks Studia health and leaves service lifecycle and database provisioning to its operator. The optional cross-service probes use provider test artifacts. See the [provider deployment guide](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md).
