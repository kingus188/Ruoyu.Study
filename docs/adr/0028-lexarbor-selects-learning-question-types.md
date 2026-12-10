# ADR-0028: Lexarbor selects learning question types and hides letters

- Status: Accepted (maintainer decisions of 2026-11-02 in [IKS4TY](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKS4TY); provider contract merged through [Lexarbor#374](https://github.com/philfanzhou/Lexarbor/pull/374) for [Lexarbor#366](https://github.com/philfanzhou/Lexarbor/issues/366))
- Date: 2026-11-03
- Amended 2026-11-05 (maintainer decision): a review uses `review` mode only when its card has graduated to the FSRS Review state. A card still in Learning or Relearning asks in `new` mode, so it gets English-to-Chinese, and only if Lexarbor answers that target with 404 `QUESTION_TARGET_NOT_FOUND` or 422 `QUESTION_SOURCE_UNAVAILABLE`/`QUESTION_UNAVAILABLE` does Student ask once more in `review` mode, so a word without distractors stays reviewable. This replaces "every review uses `review`" and "the mode follows the saved task kind" in rule 2; the task kind (Review) and every other rule are unchanged, and no Lexarbor change is needed. In the same change, a word with an open new or extra question is left out of that day's review groups, and an extra batch skips words in that day's review groups, so one word is never learned as new and reviewed on the same day.
- Amended 2026-11-11 ([ADR-0027](./0027-vocabulary-notebook-and-lexarbor-submissions.md#learning-waits-for-approval), learning waits for approval): pending notebook submissions get no questions, so Student no longer uses `POST /integration/meaning-submissions/{id}/learning-question` from rule 1. Approved submissions use the catalog route like any other meaning.
- Amended 2026-11-14: Lexarbor-issued API keys protect the catalog route on newer providers. See [ADR-0027](./0027-vocabulary-notebook-and-lexarbor-submissions.md#lexarbor-business-api-keys) for deployment and rollback.
- Amended 2026-11-14: [Lexarbor #408](https://github.com/philfanzhou/Lexarbor/pull/408) adds automatic part-of-speech choice in catalog review. See [Part-of-speech choice](#part-of-speech-choice) for the revised response contract and deployment order.
- Amended 2026-11-15: [Linked word-family review](#linked-word-family-review) supplies an optional relationship for catalog review, with the response shape from [Lexarbor #406](https://github.com/philfanzhou/Lexarbor/pull/406).
- Context: Vocabulary Learning / external Lexarbor
- Supersedes in [ADR-0019](./0019-vocabulary-learning-context.md): who generates questions in the "发题" row of the unified semantic model (Student no longer builds fill-in-letters from a Chinese-to-English question); the question-type draw in the "持续计划" section (reviews drawing uniformly among the three types, with ineligible meanings drawing between the two choice directions); the timing ("出现时机"), generation ("生成") and option rejection ("方案取舍", first item) paragraphs of the "填字母题型" section; and acceptance scenario 18, whose outcome Lexarbor now produces. Answer protection, judging, scoring, pronunciation, statistics, phone input and the rollout and rollback rules for direction 3 in that section stay in force. ADR-0019 rule 3 (Lexarbor holds no student data) and [ADR-0027](./0027-vocabulary-notebook-and-lexarbor-submissions.md) (submission routes use a service identity) are unchanged.

## Background

Student used to choose each review question's type itself. It drew uniformly among English-to-Chinese, Chinese-to-English and fill-in-letters, checked whether the word could be spelled, asked Lexarbor's existing question route for a Chinese-to-English question, and then hid letters locally. When the returned word could not be spelled, it drew again and sometimes asked Lexarbor a second time.

Two problems followed. Fill-in-letters depended on Lexarbor finding choice distractors, even though the question has no options: a learned word in a small book or a pending notebook submission with no distractors could not be reviewed at all. And the rules for which types a meaning supports were split between two products: Lexarbor knows the content and its candidates, while Student guessed eligibility from its saved card key.

## Decision

1. **Lexarbor owns question content and applicability.** Lexarbor's on-demand learning-question routes choose the type and generate one complete question for an exact target: `POST /api/vocabulary/learning-question` for catalog meanings (anonymous internal API, as before) and `POST /integration/meaning-submissions/{id}/learning-question` for pending notebook submissions (service identity, ADR-0027). The provider contract is Lexarbor's `docs/api/LearningQuestions.md`.
2. **Student sends only the target and a learning mode.** New words and extra words use `new`; every review (the daily review group, learning-group fill reviews and free review) uses `review`. The mode follows the saved task kind, not the screen mode: a fill review served while the student is in "learn" mode is a review. Reviews keep the latest saved target of the card, including older books and the submission sentinel. Student sends no type, direction, history or quota.
3. **Selection rules live in Lexarbor.** `new` only produces English-to-Chinese and never falls back to fill-in-letters. `review` draws uniformly among the types that can be generated for that target. Fill-in-letters reads the target text directly and needs no distractors. Letter hiding (Unicode letter scalars, first letter of each space or hyphen segment kept, 40% hidden) moved to Lexarbor unchanged. There is no type balancing, history exclusion or daily quota.
4. **Student owns everything about the learner.** Student keeps its own question and option IDs, the student and plan association, the task kind, issue and expiry times, the saved answer snapshot, judging, FSRS scheduling and statistics. It saves the type and content exactly as received: the correct option for choices, and the exact pattern and answer word for fill-in-letters. It does not regenerate or normalize a pattern.
5. **Student validates every new response before saving it.** The type must be one of the three current types, new mode accepts only English-to-Chinese, the prompt is not blank, and exactly one shape is present: four distinct non-blank options, each with an explicit true or false and exactly one correct, or a fill-in-letters pattern with at least one blank, one element per answer scalar, visible elements equal to the answer and blanks only on letters. This checks structure only; it does not repeat Lexarbor's eligibility rules. It never applies to questions saved earlier.
6. **Only explicit business answers skip a target.** 404 `QUESTION_TARGET_NOT_FOUND` and 422 `QUESTION_SOURCE_UNAVAILABLE` or `QUESTION_UNAVAILABLE` enter the existing unavailable-target path (one retry without the unit for a unit-scoped request, then skip). Every other answer, including a bare 404 from a Lexarbor version without the route, 400, 401/403, 429, 5xx, an unknown code, an invalid envelope or response, and a timeout, is a catalog failure: 503 `VOCAB_CATALOG_UNAVAILABLE` with no learning change and no pruning. Both routes share this decoding.
7. **Questions stay on demand.** Questions are generated one at a time when needed, and a pending question is reused unchanged. There is no whole-day pre-generation, background queue or new storage.

## Data ownership

| Data | Owner | Notes |
|---|---|---|
| Question content for one request (type, prompt, options with correctness, pattern, answer word) | Lexarbor | Generated per request; nothing about the student is stored |
| Issued question snapshot, attempts, memory cards, plan days | Student (Vocabulary Learning) | Unchanged storage: directions 1, 2 and 3 already exist; no migration |

## Consequences

- A learned word in a tiny book, or a pending submission, can be reviewed by fill-in-letters even with no distractors. The same source in new mode still fails, because a first question must be a choice question.
- Student no longer contains a type draw or letter hiding, and a question is never fetched twice because a word could not be spelled.
- Questions saved before this change, pending, answered or expired, are read, reused and judged exactly as before, including while Lexarbor is unavailable.
- Browser and Portal question and answer contracts do not change; a new fill-in-letters question looks the same as an old one.

## Rollout and rollback

- Deploy a Lexarbor version that contains the routes before the updated Student. The first such build is Lexarbor `08610dd4` (pre-release `v0.1.8-rc.1`); no final release contains it yet. Against an older Lexarbor, the updated Student fails safely with 503 for new questions; saved questions stay answerable.
- Older Student versions can use the retained question routes on pre-API-key Lexarbor. Deployments using newer Lexarbor follow the coordinated credential switch in [ADR-0027](./0027-vocabulary-notebook-and-lexarbor-submissions.md#lexarbor-business-api-keys).
- Rolling Student back is limited to versions that can read direction 3, as ADR-0019 already requires. No data conversion is involved in either direction.

## Alternatives considered

- **Keep the local type draw and letter hiding, and add a fill-only route in Lexarbor.** Rejected: applicability would still be guessed in Student, and two products would keep separate copies of the rules.
- **Generate a whole day of questions in advance.** Rejected by the maintainer (option B, on demand): it adds storage and a timing design without a need.
- **Keep the local generator as a fallback when the new route is missing.** Rejected: it would keep a second set of rules and hide a deployment mistake. Missing routes fail safely instead.
- **Balance types by history or daily quotas.** Not requested; review stays uniformly random per issued question.

## Part-of-speech choice

Lexarbor automatically includes `PartOfSpeechChoice` in its review draw when the target meaning and family can produce it. Student requests the same target and mode as before. This applies to every catalog review, including the existing fallback to review mode. Lexarbor returns a target definition, an English clue from the same word family, a standardized target part-of-speech code and four spelling options. Student validates this shape, persists the clue and code, and projects the question without correctness markers. The target's card receives the choice score and scheduling update. Target pronunciation unlocks after answering. Error-prone statistics report this type separately.

Student uses direction 7 for this snapshot. See [Student rollout](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#on-demand-learning-questions) before switching to a Lexarbor build that returns the type.

## Linked word-family review

For a catalog review request in `review` mode, Student looks up the Ready Notebook item for the card's word and meaning key. From the saved outgoing meaning pairs it selects one uniformly for each new question request, uses that source's exact target catalog reference and sends `relation: {sourceWordId,type,relationId,sourceMeaningId}`. If that target is unavailable and the card has a different saved reference, Student retries ordinary review at the card's location. This also applies to the fallback from `new` to `review` for Learning and Relearning cards. Lexarbor validates the current pair and can include `FormChoice` (4), `RelationChoice` (5) or `FormFill` (6) in its draw. Word-level provenance alone uses ordinary review. Each result updates the target meaning's card, and a pending question keeps its saved content even if the Notebook later changes. [Lexarbor learning question contract](https://github.com/philfanzhou/Lexarbor/blob/main/docs/api/LearningQuestions.md#catalog-relation-practice)

The new and extra tasks still request English-to-Chinese only. When the selected Notebook location matches a saved meaning pair, Student snapshots its source spelling, relationship and direction as a learning hint. [Student question contract](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/DailyLearning.md#linked-word-family-questions)
