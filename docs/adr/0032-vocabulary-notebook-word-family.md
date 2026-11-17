# ADR 0032 — Expand learned words through the Vocabulary Notebook

- Status: Accepted
- Date: 2026-11-15
- Context: Vocabulary Learning, User Portal, Teacher Portal and external Lexarbor

Students and English teachers can use a learned word to find related words and explicitly choose which meanings to add to the student's Vocabulary Notebook. The student can expand a word with any meaning at the Familiar stage or above. The English teacher can expand any word learned by a managed student. Word-level links come from Lexarbor and include confirmed generated relations. The student or teacher decides which meaning applies.

Both ends of derivations and inflections can be selected. The Notebook displays inflections under Word Forms. The recorded source can inform [linked word-family review](./0028-lexarbor-selects-learning-question-types.md#linked-word-family-review).

Student uses Lexarbor's catalog API key for family lookup. Lexarbor returns enabled-book meanings and confirmed meaning pairs for related words and owns their validity. Student records provenance when someone confirms a selection. When an eligible learned meaning matches one side of a pair and the selection matches the other, Student saves the relation ID and the exact references for both meanings. This pair can support a later linked review.

Existing notebook and card keys remain the basis for merging and learning. A ready catalog meaning chosen through family expansion can attach provenance to an existing item at the same key. A separate flag identifies items added solely through family expansion. Attaching provenance preserves the manual entry's priority and earliest addition time. A manual catalog addition of an existing family item gives it manual priority. The existing status and actor merge rules apply. A memory card marks only its exact meaning as learned. A learned meaning can acquire a missing relationship without resetting its card. Distinct meanings of the same spelling can be selected independently.

Amended 2026-11-17: a Notebook Item has multiple Family Sources. Selections are deduplicated by relationship and exact meaning references, rather than spelling. For example, `eased` can retain both the past-tense and past-participle relationships while sharing one Notebook Item and Memory Card when the selected meaning is the same. Different selected meanings retain separate items and cards. Learning quotas and vocabulary counts remain word-based. Each source retains its own exact target catalog reference; a confirmed source pair never inherits another relationship's target. Word-level sources are displayed, but only confirmed meaning pairs can support linked review.

The additive migration automatically copies each legacy source into the source table and removes the family-only spelling index. It preserves all existing item fields and learning records, is repeatable during startup convergence, and never infers missing relationships or rewrites catalog definitions. Family writes for one student are serialized, and relationship identities remain unique. Once sources exist, schema downgrade is refused to prevent losing provenance.

New daily rosters and extra batches schedule manual notebook words first, then family-only words, then the remaining Plan Scope. When the scope still has eligible new words, family-only words outside that scope take at most the greater of one and a third of the group size rounded down. Words in the scope continue to count toward the scope and its learning progress. A new-word slot whose assigned meanings cannot be issued is refilled from the eligible sources in the same order and within the same limits. Issued questions and completed work retain their snapshots. Student applies the [same rules to daily and extra learning](../../src/services/ruoyu.student/docs/modules/VocabularyLearning/DailyLearning.md#family-notebook-additions).

See [Student Notebook](../../src/services/ruoyu.student/docs/modules/VocabularyLearning/Notebook.md#word-family-expansion) for the API and [Student deployment](../../src/services/ruoyu.student/docs/development/Deployment.md#word-family-notebook) for rollout and rollback.
