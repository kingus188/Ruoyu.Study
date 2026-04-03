using FluentValidation;
using Ruoyu.Study.Library.Infra.Database.Entity;

namespace Ruoyu.Study.Library.Service.Validation;

public class KnowledgeValidator : AbstractValidator<Knowledge>
{
    public KnowledgeValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("知识点名称不能为空")
            .MaximumLength(200).WithMessage("知识点名称不能超过200个字符");

        RuleFor(x => x.Description)
            .MaximumLength(1000).WithMessage("描述不能超过1000个字符");
    }
}
