# PR328 integration on the retired-assistant baseline

Base: `91a5892d0467fe349403aa68ef61be95f390cd01`. Integrated source: `d0f263aa9fd4cc4ac04ead303348e22b66a6ff7c`.

The standalone Assistant Portal stays deleted. Learners and teaching staff use the two active portals. Shared question revision assembles authoritative sibling questions, preserves question IDs, creates a UUID for a manually added question, binds the expected version, and leaves confirmation separate. Correct and unknown questions may have no crops; their source geometry is still validated. Incorrect questions still require matching crops.

Verification: both active frontend builds passed; both backend Release builds passed without warnings. Node workspace tests: 28 passed. Client tests: 245 passed, including 33/40-question no-crop compatibility and invalid geometry/missing mistake crop rejection. Shared review: 61 passed; shared auth: 440 passed; shared upload: 69 passed. Portal Emenda filters: learner 17 passed, teacher 1 passed.

The shared test host now registers its required HttpClient factory. The disconnect test accepts either an absent body-length header or explicit zero length while still rejecting chunked transfer, replay, and subsequent Student writes.

No browser execution, deployment, or live business writes were performed. Browser regression scripts retain desktop/mobile learner and teacher cases and have passed syntax checks. Full portal suites are tracked separately in the workspace status; the focused results above are not a claim that every repository test passed.
