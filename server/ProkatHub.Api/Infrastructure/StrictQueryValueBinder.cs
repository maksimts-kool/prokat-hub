using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ProkatHub.Api.Infrastructure;

/// <summary>
/// Reads dates and amounts from the query string in one exact format, as JSON bodies already do. The default
/// binder is lenient: it reads <c>01.12.2027</c> as 12 January, <c>1,5</c> as 15 and <c>1e3</c> as 1000, so a
/// mistyped value would silently mean something else. Here those are 400 errors instead.
/// </summary>
/// <remarks>
/// Dates are <c>yyyy-MM-dd</c>. Amounts are digits with an optional leading minus and a decimal point
/// (<c>12.50</c>); range checks are left to the validators.
/// </remarks>
public sealed class StrictQueryValueBinder : IModelBinder
{
    public const string DateFormat = "yyyy-MM-dd";

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var result = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (result == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, result);
        var value = result.FirstValue;
        // An empty value means "not given", as with the default binder; the validators decide if it is required.
        if (string.IsNullOrWhiteSpace(value))
        {
            return Task.CompletedTask;
        }

        var type = Nullable.GetUnderlyingType(bindingContext.ModelType) ?? bindingContext.ModelType;
        if (type == typeof(DateOnly))
        {
            if (DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                bindingContext.Result = ModelBindingResult.Success(date);
            }
            else
            {
                bindingContext.ModelState.TryAddModelError(bindingContext.ModelName,
                    $"The value '{value}' is not a valid date. Use the format {DateFormat}, e.g. 2026-12-01.");
            }
        }
        else if (decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                     CultureInfo.InvariantCulture, out var amount))
        {
            bindingContext.Result = ModelBindingResult.Success(amount);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName,
                $"The value '{value}' is not a valid amount. Use digits with a point for decimals, e.g. 12.50.");
        }

        return Task.CompletedTask;
    }
}

/// <summary>Uses <see cref="StrictQueryValueBinder"/> for <see cref="DateOnly"/> and <see cref="decimal"/> values outside JSON bodies.</summary>
public sealed class StrictQueryValueBinderProvider : IModelBinderProvider
{
    private static readonly StrictQueryValueBinder Binder = new();

    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var type = Nullable.GetUnderlyingType(context.Metadata.ModelType) ?? context.Metadata.ModelType;
        return type == typeof(DateOnly) || type == typeof(decimal) ? Binder : null;
    }
}
