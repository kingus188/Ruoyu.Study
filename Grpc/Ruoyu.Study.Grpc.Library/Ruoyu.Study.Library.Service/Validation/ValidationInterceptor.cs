using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using FluentValidation.Results;
using Grpc.Core;
using Grpc.Core.Interceptors;

namespace Ruoyu.Study.Library.Service.Validation;

public class ValidationInterceptor : Interceptor
{
    private readonly List<IValidator> _validators;

    public ValidationInterceptor(IEnumerable<IValidator> validators)
    {
        _validators = validators
            .Where(v => v.GetType().Name.EndsWith("Validator"))
            .ToList();
    }

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        var requestType = typeof(TRequest);

        // Find validator for this request type
        var validator = _validators
            .FirstOrDefault(v => IsValidatorFor(v, requestType));

        if (validator != null)
        {
            // Use reflection to call ValidateAsync
            var validateMethod = typeof(IValidator)
                .GetMethod("Validate", new[] { typeof(object) });

            if (validateMethod != null)
            {
                var validationResult = validateMethod.Invoke(validator, new[] { (object)request });
                if (validationResult is ValidationResult result && !result.IsValid)
                {
                    var errors = string.Join("; ", result.Errors.Select(e => e.ErrorMessage));
                    throw new RpcException(new Status(StatusCode.InvalidArgument, errors));
                }
            }
        }

        return await continuation(request, context);
    }

    private static bool IsValidatorFor(IValidator validator, Type requestType)
    {
        var validatorType = validator.GetType();
        while (validatorType != null)
        {
            if (validatorType.IsGenericType &&
                validatorType.GetGenericTypeDefinition() == typeof(AbstractValidator<>))
            {
                var args = validatorType.GetGenericArguments();
                if (args.Length == 1 && args[0] == requestType)
                {
                    return true;
                }
            }
            validatorType = validatorType.BaseType;
        }
        return false;
    }
}