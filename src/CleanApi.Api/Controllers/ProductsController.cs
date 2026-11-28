using CleanApi.Api.Contracts;
using CleanApi.Api.Contracts.Products;
using CleanApi.Api.Http;
using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Application.Common.Models;
using CleanApi.Application.Features.Products;
using CleanApi.Application.Features.Products.Commands.CreateProduct;
using CleanApi.Application.Features.Products.Commands.DeleteProduct;
using CleanApi.Application.Features.Products.Commands.UpdateProduct;
using CleanApi.Application.Features.Products.Queries.GetProductById;
using CleanApi.Application.Features.Products.Queries.GetProducts;
using Microsoft.AspNetCore.Mvc;

namespace CleanApi.Api.Controllers;

/// <summary>
/// Controllers stay thin: translate HTTP to a request, hand it to its handler, translate the result back to HTTP.
/// Each action injects only the handler it needs; the handler already runs through the pipeline behaviors.
/// GETs are queries and return read models. POST/PUT/DELETE are commands and return no read model: a create returns
/// the new id and a Location header, updates and deletes return 204. Clients read the new state with a GET.
/// </summary>
public sealed class ProductsController : ApiController
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<ProductResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<ProductResponse>>> GetProducts(
        [FromServices] IQueryHandler<GetProductsQuery, PagedResult<ProductDto>> handler,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.Handle(new GetProductsQuery(page, pageSize, search), cancellationToken);

        return result.IsSuccess ? Ok(result.Value.ToResponse(p => p.ToResponse())) : Problem(result.Error);
    }

    [HttpGet("{id:guid}", Name = nameof(GetProductById))]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> GetProductById(
        Guid id,
        [FromServices] IQueryHandler<GetProductByIdQuery, ProductDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetProductByIdQuery(id), cancellationToken);
        if (result.IsFailure)
        {
            return Problem(result.Error);
        }

        Response.Headers.ETag = EntityTag.Format(result.Value.Version);
        return Ok(result.Value.ToResponse());
    }

    [HttpPost]
    [ProducesResponseType<ProductCreatedResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductCreatedResponse>> CreateProduct(
        CreateProductRequest request,
        [FromServices] ICommandHandler<CreateProductCommand, Guid> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(request.ToCommand(), cancellationToken);

        return result.IsSuccess
            ? CreatedAtRoute(nameof(GetProductById), new { id = result.Value }, new ProductCreatedResponse(result.Value))
            : Problem(result.Error);
    }

    /// <remarks>
    /// Send <c>If-Match</c> with the <c>ETag</c> from a GET to update only the version you have seen;
    /// a newer version returns 409. Without it, the last write wins.
    /// </remarks>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateProduct(
        Guid id,
        UpdateProductRequest request,
        [FromServices] ICommandHandler<UpdateProductCommand> handler,
        [FromIfMatch] int? expectedVersion,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(request.ToCommand(id, expectedVersion), cancellationToken);

        return result.IsSuccess ? NoContent() : Problem(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteProduct(
        Guid id,
        [FromServices] ICommandHandler<DeleteProductCommand> handler,
        [FromIfMatch] int? expectedVersion,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new DeleteProductCommand(id, expectedVersion), cancellationToken);

        return result.IsSuccess ? NoContent() : Problem(result.Error);
    }
}
