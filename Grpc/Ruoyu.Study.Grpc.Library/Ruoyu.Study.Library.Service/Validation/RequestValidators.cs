using FluentValidation;
using Ruoyu.Study.Library.Contract.Protos;

namespace Ruoyu.Study.Library.Service.Validation;

public class AddOrUpdateQuestionRequestValidator : AbstractValidator<AddOrUpdateQuestionRequest>
{
    public AddOrUpdateQuestionRequestValidator()
    {
        RuleFor(x => x.Subject)
            .GreaterThan(0).WithMessage("学科必须大于0");

        RuleFor(x => x.Grade)
            .GreaterThan(0).WithMessage("年级必须大于0");

        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("用户ID不能为空");

        RuleFor(x => x.Question)
            .NotNull().WithMessage("题目不能为空");
    }
}

public class GetQuestionRequestValidator : AbstractValidator<GetQuestionRequest>
{
    public GetQuestionRequestValidator()
    {
        RuleFor(x => x.QuestionId)
            .NotEmpty().WithMessage("题目ID不能为空");

        RuleFor(x => x.Subject)
            .GreaterThan(0).WithMessage("学科必须大于0");

        RuleFor(x => x.Grade)
            .GreaterThan(0).WithMessage("年级必须大于0");
    }
}

public class SearchQuestionsRequestValidator : AbstractValidator<SearchQuestionsRequest>
{
    public SearchQuestionsRequestValidator()
    {
        RuleFor(x => x.Subject)
            .GreaterThan(0).WithMessage("学科必须大于0");

        RuleFor(x => x.Grade)
            .GreaterThan(0).WithMessage("年级必须大于0");

        RuleFor(x => x.Page)
            .GreaterThan(0).WithMessage("页码必须大于0");

        RuleFor(x => x.Size)
            .GreaterThan(0).WithMessage("每页数量必须大于0")
            .LessThanOrEqualTo(100).WithMessage("每页数量不能超过100");
    }
}

public class AddOrUpdateKnowledgeRequestValidator : AbstractValidator<AddOrUpdateKnowledgeRequest>
{
    public AddOrUpdateKnowledgeRequestValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("用户ID不能为空");

        RuleFor(x => x.Knowledge)
            .NotNull().WithMessage("知识点不能为空");
    }
}

public class IdRequestValidator : AbstractValidator<IdRequest>
{
    public IdRequestValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("ID不能为空");
    }
}

public class BatchTagKnowledgeRequestValidator : AbstractValidator<BatchTagKnowledgeRequest>
{
    public BatchTagKnowledgeRequestValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("用户ID不能为空");

        RuleFor(x => x.KnowledgeId)
            .NotEmpty().WithMessage("知识点ID不能为空");

        RuleFor(x => x.Subject)
            .GreaterThan(0).WithMessage("学科必须大于0");

        RuleFor(x => x.Grade)
            .GreaterThan(0).WithMessage("年级必须大于0");

        RuleFor(x => x.QuestionIds)
            .NotEmpty().WithMessage("题目ID列表不能为空");
    }
}

public class GetKnowledgesByGradeAndSubjectRequestValidator : AbstractValidator<GetKnowledgesByGradeAndSubjectRequest>
{
    public GetKnowledgesByGradeAndSubjectRequestValidator()
    {
        RuleFor(x => x.Subject)
            .GreaterThan(0).WithMessage("学科必须大于0");

        RuleFor(x => x.Grade)
            .GreaterThan(0).WithMessage("年级必须大于0");

        RuleFor(x => x.Page)
            .GreaterThan(0).WithMessage("页码必须大于0");

        RuleFor(x => x.Size)
            .GreaterThan(0).WithMessage("每页数量必须大于0")
            .LessThanOrEqualTo(100).WithMessage("每页数量不能超过100");
    }
}