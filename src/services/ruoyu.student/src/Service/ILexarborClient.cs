namespace Ruoyu.Study.Student.Service;

public interface ILexarborClient
{
    Task<IReadOnlyList<LexarborBook>> GetBooksAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LexarborUnit>> GetUnitsAsync(string bookId, CancellationToken cancellationToken = default);
}
