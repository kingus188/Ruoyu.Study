# Deployment E2E cases

| Case | What it verifies |
|------|------------------|
| [User Portal account binding](../../tests/e2e/cases/04-admin-bind-student.py) | A SignaCore administrator binds a student in the console and the account sees the relationship at login. |
| [Textbook audio](../../tests/e2e/cases/05-textbook-audio.py) | An owned Doctheca recording plays through the Student service and User Portal relay. |

Choose a case and prepare its fixture using the [E2E guide](../../tests/e2e/README.md). Run service health checks as part of deployment verification. Mistake provider checks moved with the service to Emenda. See [ADR-0031](../adr/0031-retire-mistake-to-emenda.md).
