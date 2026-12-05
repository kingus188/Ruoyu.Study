# 0039. Publish a question-bank worksheet as normal homework

Status: Accepted.

## Context

Teachers need to select reusable questions for one student, check the printed layout and assign the reviewed sheet through the existing homework workflow.

## Decision

Quaestura owns reusable questions. The Teacher Portal authorizes the teacher, student and subject before using the internal worksheet reader. A selection keeps the first occurrence of each question ID, in teacher-defined order, across catalog pages and grades. The portal resolves the selected IDs again before preview and sends only printable question fields to Exercita.

Exercita renders one A4 PDF and stores it in a private SeaweedFS bucket. PostgreSQL holds the ordered IDs, ownership, object reference and publication state. An unassigned preview expires after 24 hours. Publishing attaches those exact bytes to one normal homework assignment. A repeated identical publication returns the same homework ID. Later catalog edits do not alter an assigned sheet.

Students download the file from the assignment detail through the authorized User Portal. Ordinary homework submission, grading and other teacher attachments use the existing homework workflows.

## Operational consequence

Deploy the private catalog reader and worksheet storage and rendering support before enabling this flow in the portals. See the [release contract](../release-and-deployment.md).
