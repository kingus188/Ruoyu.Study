# ADR-0038: Prepare model images in AI Tutor

Accepted 2026-12-03.

Emenda and the tutoring page used different model-image preparation policies. The model, its context budget and its use of historical photos belong to AI Tutor. Preparing model inputs there lets the provider use the same original again for a different crop or a later question.

The student portal forwards normal photos unchanged and handles exceptionally large single files before upload. Emenda retains its verified originals and sends the requested pages in order. AI Tutor verifies the source dimensions, applies orientation and prepares separate worksheet and tutoring model inputs. Source identity, page order and normalized question coordinates follow the original image. Shared storage ownership remains as specified in [ADR-0036](0036-shared-student-originals.md).

The upload byte budget applies to the request on the wire. The provider budgets retained history and model input separately. See the [portal contract](../../src/user_portal/docs/Integration/AiTutorAgent.md) and [worksheet provider contract](https://github.com/philfanzhou/Emenda/blob/main/integrations/ai-tutor/README.md). Update the provider and shared-original storage before switching either caller.
