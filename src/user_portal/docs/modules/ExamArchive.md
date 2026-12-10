# Student exam archive

The student destination 收录 opens 错题本. Its other section, 考试档案, lists a learner's exams by exam date and allows subject filtering. A worksheet reminder or guide opens the existing mistake book. A student can switch sections while composing a worksheet. The existing upload, manual analysis, review, failure, retry, and archive behavior belongs to the mistake workspace.

## Archive flow

Save a named exam with its subject, date and one to sixty ordered JPEG/PNG photos. Each file can be up to 15 MiB. Scores are optional as a pair, and can be edited later. The portal can read each original independently, including after a related worksheet task has been reviewed or removed. Saving an exam sends no extraction request.

Emenda stores exams, page IDs and private image bytes. The portal verifies the current account-to-student mapping and signs each call with its existing Emenda caller credentials. The detail view reads a medium preview; opening the viewer fetches the original. Saving a paper uses an idempotent exam ID and preserves subsequent score changes on replay.

Explicit analysis binds and starts an Emenda task using the same ordered pages. The archive returns the live status, or the saved counts after the job closes. Confirmed questions use the existing mistake review workflow.

## Deployment

Upgrade Emenda to extraction contract v19 and schema 36. Back up the Emenda database together with its mistakes bucket. Deploy the portal with its configured Emenda service URL, API key and student assertion signer. After switching clients, upgrade Studia to retire its empty worksheet registry. Each public upload is a single JPEG/PNG with a 15 MiB cap. Use the ordinary public API ingress.
