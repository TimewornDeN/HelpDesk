using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HelpDesk.API.Common;

public sealed class StringEnumModelBinder<TEnum> : IModelBinder
    where TEnum : struct, Enum
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        string? value = bindingContext.ValueProvider
            .GetValue(bindingContext.ModelName)
            .FirstValue;

        if (string.IsNullOrEmpty(value))
        {
            bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }

        if (int.TryParse(value, out _) ||
            !Enum.TryParse<TEnum>(value, true, out var result) ||
            !Enum.IsDefined(result))
        {
            bindingContext.ModelState.TryAddModelError(
                bindingContext.ModelName,
                $"Invalid {typeof(TEnum).Name} value.");

            return Task.CompletedTask;
        }

        bindingContext.Result = ModelBindingResult.Success(result);
        return Task.CompletedTask;
    }
}
