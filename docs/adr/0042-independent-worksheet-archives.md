# Independent worksheet and exam archives

Accepted on 2026-12-13. Extends [ADR-0041](0041-emenda-exam-archive.md).

Families choose the mistake book or the exam archive at upload time. They need to retrieve their photos even when recognition never runs, fails or its temporary job is removed. A job list cannot provide that guarantee.

Emenda stores the ordered worksheet page receipts under a stable upload ID and the authenticated caller and student. The User Portal verifies the mapping, signs each operation and shows the saved group immediately. Exams retain their own metadata and subject visibility rules. Saving either record ends the upload. The portal exposes existing results, confirmation and question corrections. Only trusted integrations may bind or start recognition. This decision introduces no automatic dispatch.

Deploy Emenda v24 first. Recover eligible historical worksheets from verified originals before switching the portal. Unrecoverable uploads require an operator report. Preserve prior jobs and confirmed items. Keep documents and their storage together during backup and restoration.
