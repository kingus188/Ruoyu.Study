# ADR-0035 Extract Homework into Exercita

Status: Accepted, 2026-11-28.

The Homework service has its own PostgreSQL database and an internal HTTP contract used by both Portals. Moving the implementation into [Exercita](https://github.com/philfanzhou/Exercita) gives the provider its own build, tests and release cycle. The initial compatible release is [v0.1.0-rc.1](https://github.com/philfanzhou/Exercita/releases/tag/v0.1.0-rc.1).

Exercita owns assignment and submission data, schema initialization, provider documentation and the container image. Deploy the published image with the existing database and service configuration. Study continues to configure the Portals' internal HTTP endpoint through `HomeworkService:Url` and to enforce user authorization at the BFFs. Student still handles assignment-image promotion and cleanup through its own API.

The Study rebuild provisions the Portals. Student subsequently moved to [Studia](0037-extract-studia.md). Operators deploy and back up Exercita separately. See the [provider deployment guide](https://github.com/philfanzhou/Exercita/blob/main/docs/development/Deployment.md) and the [platform release policy](../release-and-deployment.md).
