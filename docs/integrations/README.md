# Cross-Service Integration Contracts

No cross-service contract documents live here at the moment. StorageReferences v1, the reference observation contract between Student, Mistake, Homework and the retired Ruoyu.Admin Storage Audit, was removed by [ADR-0030](../adr/0030-portal-hosted-administration.md) step 4; git history keeps it.

Mistake itself moved out to the external repository Emenda ([ADR-0031](../adr/0031-retire-mistake-to-emenda.md)): its wire contracts are owned by Emenda, with consumer-snapshot copies of the `mistake-http-v1/v2/v3` machine contract vendored in `src/ruoyu.common`, and the Portals' mistake BFF libraries calling it via `MistakeService:Url` + `MistakeService:ApiKey`.
