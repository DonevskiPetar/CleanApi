using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Net.Http.Headers;

namespace CleanApi.Api.Http;

/// <summary>
/// Binds the <c>If-Match</c> header to the version it carries (<c>"3"</c> → 3; no header or <c>*</c> → null).
/// A malformed header becomes a model state error, so <c>[ApiController]</c> answers 400 before the action runs.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class FromIfMatchAttribute : ModelBinderAttribute
{
    public FromIfMatchAttribute()
        : base(typeof(IfMatchVersionModelBinder))
    {
        BindingSource = BindingSource.Header;
        Name = HeaderNames.IfMatch;
    }
}

internal sealed class IfMatchVersionModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var header = bindingContext.HttpContext.Request.Headers.IfMatch.ToString();

        if (EntityTag.TryParseIfMatch(header, out var version))
        {
            bindingContext.Result = ModelBindingResult.Success(version);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(
                bindingContext.ModelName, "Must be a single entity tag returned by this API, e.g. \"3\".");
            bindingContext.Result = ModelBindingResult.Failed();
        }

        return Task.CompletedTask;
    }
}
