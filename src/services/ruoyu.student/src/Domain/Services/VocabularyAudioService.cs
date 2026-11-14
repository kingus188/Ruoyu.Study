using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>Authorize pronunciation using the saved question only, without changing learning state.</summary>
public sealed class VocabularyAudioService(IVocabIssuedQuestionRepository questions, IVocabularyAudioSource audio)
{
    public async Task<VocabAudio> GetAsync(Guid questionId, Guid studentId, string locale,
        CancellationToken cancellationToken = default)
    {
        var question = await questions.FindByIdAsync(questionId, cancellationToken).ConfigureAwait(false);
        if (question is null || question.StudentId != studentId)
            throw new VocabQuestionNotFoundException(questionId);
        if (question.Direction is VocabQuestionDirection.ChineseToEnglish or VocabQuestionDirection.FillLetters or VocabQuestionDirection.PartOfSpeechChoice
            && question.AnsweredAt is null)
            throw new VocabAudioLockedException();
        return await audio.GetAsync(question.WordId, question.BookId, question.MeaningId, locale, cancellationToken)
            .ConfigureAwait(false);
    }
}
