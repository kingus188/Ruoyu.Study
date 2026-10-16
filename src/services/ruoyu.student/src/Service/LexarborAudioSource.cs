using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

public sealed class LexarborAudioSource(ILexarborClient client) : IVocabularyAudioSource
{
    public async Task<VocabAudio> GetAsync(string wordId, string bookId, string meaningId, string locale,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var item = await client.GetAudioAsync(wordId, bookId, meaningId, locale, cancellationToken).ConfigureAwait(false);
            return new VocabAudio(item.Locale, item.Status, item.Url, item.ExpiresAt);
        }
        catch (LexarborCatalogException)
        {
            throw new VocabAudioUnavailableException();
        }
    }
}
