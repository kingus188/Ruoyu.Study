# Student exam archive

The student destination 收录 opens 错题本. Its other section, 考试档案, lists a learner's exams by exam date and allows subject filtering. A worksheet reminder or guide opens the existing mistake book. A student can switch sections while composing a worksheet. The existing upload, manual analysis, review, failure, retry, and archive behavior belongs to the mistake workspace.

## Archive flow

Save a named exam with its subject, date and one to sixty ordered JPEG/PNG photos. Each file can be up to 15 MiB. Scores are optional as a pair, and can be edited later. The portal can read each original independently, including after a related worksheet task has been reviewed or removed. Saving an exam sends no extraction request.

Studia owns the exam and the page references. The User Portal BFF verifies the signed-in account's current student mapping for every archive, original and analysis request. It uses the dedicated service-authenticated Student transport. The browser receives neither storage keys nor upstream credentials.

On explicit analysis, the BFF submits the ordered Studia page IDs to Emenda, records the job binding in Studia, then starts the job. A retry uses the stored job. Emenda can reuse an existing task for an identical ordered paper. The job is reviewed through the regular upload detail; confirmed items are available in the existing mistake book. The archive reads the live analysis summary and saves the observed counts with their revision. When the source job becomes unavailable, the archive displays the last observed counts if available. Visits made only after task archival can still read the originals and score.

## Service and rollout impact

1. Upgrade Studia first. Back up its PostgreSQL database and the uploads bucket together. The additive migration creates the exam and ordered-page tables. Preexisting student uploads and exams without a related analysis job need no conversion.
2. Configure the existing service credential `SharedOriginals:PortalKey` in both Studia and the student BFF and a TLS `StudentService:Url` (loopback HTTP is supported locally). Archive access uses the portal credential independently of the chat-image rollout list. Keep internal Student endpoints off public ingress.
3. Deploy the Studia worksheet-page migration and Emenda reference admission before the portal clients. Configure Emenda's signed Studia transport (StudentBaseUrl, EmendaKeyId, EmendaKeyPath and the corresponding Studia integration public key). Each upload uses one bounded binary PUT, followed by a small ordered JSON manifest. The student and teacher vocabulary clients already submit one image per asynchronous import. After old multipart clients retire, remove the dedicated exam, extraction and vocabulary photo proxy rules at each applicable gateway. The public ingress can use its ordinary 50 MiB limit.
4. Verify login defaults to 错题本, membership revocation denies archive reads, a saved exam survives sign-out, file order and fractional scores round-trip, and the original remains readable after worksheet review.
