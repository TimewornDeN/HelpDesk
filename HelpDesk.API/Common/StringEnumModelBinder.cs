using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HelpDesk.API.Common;

public sealed class StringEnumModelBinder<TEnum> : IModelBinder
    where TEnum : struct, Enum
{
    private static readonly string[] EnumNames = Enum.GetNames<TEnum>();

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        string? value = bindingContext.ValueProvider
            .GetValue(bindingContext.ModelName)
            .FirstValue;

        if (string.IsNullOrWhiteSpace(value))
            return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(
            bindingContext.ModelName,
            bindingContext.ValueProvider.GetValue(bindingContext.ModelName));

        bool isValid = EnumNames.Any(name =>
            string.Equals(name, value, StringComparison.OrdinalIgnoreCase));

        if (!isValid)
        {
            bindingContext.ModelState.TryAddModelError(
                bindingContext.ModelName,
                $"Invalid {typeof(TEnum).Name} value: {value}");

            return Task.CompletedTask;
        }

        Enum.TryParse(value, ignoreCase: true, out TEnum result);

        bindingContext.Result = ModelBindingResult.Success(result);

        return Task.CompletedTask;
    }
}
