# Task 7+8 Backend Fixes Report

## What was implemented

1. **Split MinerU types out of `MinerUPrecisionClient.cs`**
   - Created `src/Service/MinerU/MinerUOptions.cs`.
   - Created `src/Service/MinerU/MinerUParseResult.cs`.
   - Moved `src/Service/ImageMetadata.cs` to `src/Service/MinerU/ImageMetadata.cs` and removed the old file.
   - `MinerUPrecisionClient.cs` now contains only the client class.
   - All public namespaces remain `Ruoyu.Study.DocLibrary.Service`, so existing callers/tests are unaffected.

2. **Split `DocumentAnalysisService` helpers**
   - Created `src/Service/Analysis/DocumentAnalysisPromptBuilder.cs` (`internal static` with `BuildMetadataAnalysisPrompt`).
   - Created `src/Service/Analysis/DocumentAnalysisResponseParser.cs` (`internal static` with `ParseMetadataAnalysis`, `ExtractJson`, and response records).
   - Refactored `DocumentAnalysisService.cs` to delegate prompt/response parsing to the new helpers.
   - Removed mutation of the injected `DocumentAnalysisOptions` POCO: computed `ContextLengthTokens`, `MaxTokensValue`, and `ChunkSize` are now stored in private fields (`_contextLengthTokens`, `_maxTokensValue`, `_chunkSize`).

3. **Removed duplicate HttpClient configuration in `RemoteFileConversionService`**
   - Constructor no longer sets `BaseAddress` or `Timeout` on the injected `HttpClient`.
   - Configuration is owned by the named HttpClient registered in `Program.cs`.
   - Updated `FileConversionServiceTests.cs` so the test helper pre-configures the `HttpClient` like `Program.cs` does, and replaced the old `Constructor_SetsUrlAndTimeout` test with `Constructor_DoesNotMutatePreconfiguredClient`.

4. **Made `OpenSearchIndexService` implement `IDisposable`**
   - Added `: ISearchIndexService, IDisposable`.
   - Added `public void Dispose() => (_client as IDisposable)?.Dispose();`.
   - Note: the referenced `OpenSearch.Net` 1.8.0 `OpenSearchLowLevelClient` does not expose a public `Dispose()` method, so the defensive cast is used; if a future version implements `IDisposable`, disposal will take effect automatically.

5. **Verified/fixed stream disposal in `MinerUFileParseWorker`**
   - Changed the source-stream download to `using var sourceStream = ...`.
   - Tracked whether `pdfStream` is the source stream or a converted stream, and only dispose the converted stream in `finally`; the source stream is disposed by the `using` declaration.
   - Chunk streams continue to be disposed in the `finally` block of `ProcessSplitFileAsync`.

## Test results

Command run:

```bash
cd src/services/ruoyu.doclibrary/src
dotnet test Ruoyu.Study.DocLibrary.sln --configuration Release
```

Output:

```
已通过! - 失败:     0，通过:   180，已跳过:     0，总计:   180，持续时间: 2 s - Ruoyu.Study.DocLibrary.Tests.dll (net8.0)
```

All 180 backend tests pass.

## Files changed

### New files
- `src/services/ruoyu.doclibrary/src/Service/MinerU/MinerUOptions.cs`
- `src/services/ruoyu.doclibrary/src/Service/MinerU/MinerUParseResult.cs`
- `src/services/ruoyu.doclibrary/src/Service/MinerU/ImageMetadata.cs`
- `src/services/ruoyu.doclibrary/src/Service/Analysis/DocumentAnalysisPromptBuilder.cs`
- `src/services/ruoyu.doclibrary/src/Service/Analysis/DocumentAnalysisResponseParser.cs`

### Modified files
- `src/services/ruoyu.doclibrary/src/Service/MinerUPrecisionClient.cs`
- `src/services/ruoyu.doclibrary/src/Service/DocumentAnalysisService.cs`
- `src/services/ruoyu.doclibrary/src/Service/RemoteFileConversionService.cs`
- `src/services/ruoyu.doclibrary/src/Service/OpenSearchIndexService.cs`
- `src/services/ruoyu.doclibrary/src/Service/MinerUFileParseWorker.cs`
- `src/services/ruoyu.doclibrary/src/Tests/Ruoyu.Study.DocLibrary.Tests/FileConversionServiceTests.cs`

### Deleted files
- `src/services/ruoyu.doclibrary/src/Service/ImageMetadata.cs`

### Documentation updated (before code changes)
- `src/services/ruoyu.doclibrary/docs/modules/DocumentParse/03-DESIGN.md`
- `src/services/ruoyu.doclibrary/docs/modules/DocumentParse/05-TESTS.md`
- `src/services/ruoyu.doclibrary/docs/modules/DocumentMetadataAnalysis/02-SPEC.md`
- `src/services/ruoyu.doclibrary/docs/modules/DocumentMetadataAnalysis/03-DESIGN.md`
- `src/services/ruoyu.doclibrary/docs/modules/DocumentSearch/03-DESIGN.md`
- `src/services/ruoyu.doclibrary/docs/overview/Design.md`

## Self-review findings

- All new files use file-scoped namespaces and have a single clear responsibility.
- No public API surfaces were changed; existing consumers of `MinerUParseResult`, `MinerUOptions`, `ImageMetadata`, `IDocumentAnalysisService`, `ISearchIndexService`, and `IFileConversionService` are unaffected.
- The LLM prompt content was preserved exactly.
- The file conversion timeout remains 180 seconds, now configured only in `Program.cs`.
- Unused `using` directives were not newly introduced; build warnings are pre-existing in `DocumentParseBlockServiceTests.cs`.

## Issues or concerns

- `OpenSearchLowLevelClient` (OpenSearch.Net 1.8.0) does not expose a public `Dispose()` method, so the `IDisposable` implementation on `OpenSearchIndexService` currently performs a defensive cast. This satisfies the requirement to make the service disposable, but it does not actively release resources unless the underlying client type later implements `IDisposable`. No better disposal hook is available on the current API surface.
- After removing the duplicate `BaseAddress`/`Timeout` setup from `RemoteFileConversionService`, the unit tests had to be updated to pre-configure the `HttpClient`. This is consistent with the production DI setup.
