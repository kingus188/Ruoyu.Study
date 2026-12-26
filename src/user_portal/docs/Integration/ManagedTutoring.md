# Student tutoring through Studia and AI Tutor

The student page keeps its [existing API and SSE flow](../modules/AiTutor/Conversation.md). The User Portal verifies the signed-in account and student for every operation. It uses the existing StudentService:Url and AiTutorService:Url, including the existing AI_TUTOR_URL override and base path. There are no additional tutoring settings.

## Request flow

1. The Portal sends the current question or retry reference to Studia at `/api/students/{studentId}/tutoring` with the verified account ID in X-Ruoyu-Account-Id. Studia rechecks the mapping, stores the input and returns its execution ID, conversation ID and ordered messages. Failed admission prevents generation.
2. The Portal calls `POST api/v1/tutoring/chat` on AI Tutor with completed history, original images, current input, turnSize for multiple inputs, trusted student background, reasoning and any validated model selection. It requests SSE and omits user credentials, X-Agent-Owner, execution IDs, conversationId and callback permissions. AI Tutor uses its existing model routing and image preparation.
3. The Portal relays thinking for display and sends answer checkpoints to Studia. A provider `done` with a nonempty answer must be followed by a successful final write before the browser receives `done` with Studia's IDs. Disconnected viewers can reconnect. Stopping fences writes and cancels generation at the next checkpoint. A retry uses the saved question. The browser generates a fresh X-Client-Execution-Id for stop and recovery before the response starts. The resume URL identifies the previous attempt.
4. All student history, events, status and stop operations use Studia even when AI Tutor is unavailable. The [Studia contract](https://github.com/philfanzhou/Studia/blob/main/docs/modules/Tutoring.md) defines storage, manual import fields and read-only MCP and HTTP grants.

## First-turn title

Studia creates one conversation row with a provisional title from all first-turn captions, falling back to “图片提问”. The first successful answer checkpoint returns `X-Tutoring-Title-Requested: 1`. The Portal enqueues a title task independently of the browser. It sends the first-turn captions, image count, answer and optional selected model to `POST api/v1/tutoring/title` on the same AI Tutor listener. Student profiles, identifiers, audio, reasoning and image bytes stay out of this request.

The Portal's bounded in-memory queue has two consumers and 64 waiting slots. A worker submits the title or null to Studia under the original account assertion. A null result keeps the provisional title. A full queue, process restart or unavailable endpoint can leave the provisional title in place. Studia stops advertising a pending title after three minutes. A late result cannot overwrite a settled title. No automatic backfill runs.

The browser refreshes conversation summaries with increasing delays while any `titlePending` flag is true. This does not reload the transcript or block follow-ups. A title change leaves the conversation order and analysis revision unchanged.

## Original images

Studia registers each photo as a [shared original](../../../../docs/adr/0036-shared-student-originals.md) and holds it for the conversation. SeaweedFS stores the exact bytes. The tutoring tables store the image ID and input position. Studia restores verified data URLs for the existing Portal and AI Tutor contracts. The internal write uses the existing Studia object store without a Portal upload key or student enrollment.

## Release and rollback

Back up the Studia database and SeaweedFS originals together. Upgrade Studia before the User Portal API. Keep the learner API on the existing trusted Portal network. Only expose explicitly authorized agent routes to external readers. Preserve the existing AI Tutor source allowlist and the Portal's streaming gateway settings. Deploy AI Tutor with the stateless title route before enabling the updated Portal release. Older agents that only support stateless SSE still answer questions and leave the provisional title in place.

Drain active turns before cutover. The previous provider archive is left intact for manual import. There is no fallback, dual write or background migration. Before importing history, verify student mappings and preserve the order of each student's completed turns. Import original photos with their conversation holds and ordered image references. A rollback to the previous Portal reads its original provider archive. Keep the Studia tables intact. When rolling Studia itself back to the prior attempt-only schema, drain writes and downgrade the conversation migration before running an older writer.

Use a synthetic learner to verify a two-photo question, follow-up, stop, retry, reload from another linked account and denied access from another student. Verify the read-only transcript and image grants separately. The AI Tutor memory and question asset endpoints remain available for legacy data. Stateless generation does not use provider-owned memories, tools or question crops. Recognition, structured solve, homework grading and the separate 学习问答 entry keep their existing contracts.
