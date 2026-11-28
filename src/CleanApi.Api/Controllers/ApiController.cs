using CleanApi.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CleanApi.Api.Controllers;

/// <summary>
/// Base class for all API controllers. Converts a failed <see cref="Result"/> into a problem details response.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public abstract class ApiController : ControllerBase
{
    protected ObjectResult Problem(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        if (error.Type == ErrorType.Validation)
        {
            return ValidationProblem(error);
        }

        var statusCode = error.Type switch
        {
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError,
        };

        var problemDetails = ProblemDetailsFactory.CreateProblemDetails(
            HttpContext, statusCode, detail: error.Description);
        problemDetails.Extensions["errorCode"] = error.Code;

        return new ObjectResult(problemDetails) { StatusCode = statusCode };
    }

    /// <summary>
    /// Every validation failure (request validators and domain invariants alike) gets the same
    /// <see cref="ValidationProblemDetails"/> shape, with the messages per field in <c>errors</c>.
    /// </summary>
    private ObjectResult ValidationProblem(Error error)
    {
        var errors = error is ValidationError validationError
            ? validationError.Errors
            : new Dictionary<string, string[]> { [error.Code] = [error.Description] };

        var modelState = new ModelStateDictionary();
        foreach (var (field, messages) in errors)
        {
            foreach (var message in messages)
            {
                modelState.AddModelError(field, message);
            }
        }

        var problemDetails = ProblemDetailsFactory.CreateValidationProblemDetails(
            HttpContext, modelState, StatusCodes.Status400BadRequest, detail: error.Description);
        problemDetails.Extensions["errorCode"] = error.Code;

        return new ObjectResult(problemDetails) { StatusCode = StatusCodes.Status400BadRequest };
    }
}
