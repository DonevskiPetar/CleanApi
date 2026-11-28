using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Domain.Common;
using CleanApi.Domain.Products;

namespace CleanApi.Application.Features.Products.Commands.UpdateProduct;

internal sealed class UpdateProductCommandHandler(IProductRepository productRepository, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateProductCommand>
{
    public async Task<Result> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(request.Id, cancellationToken);
        if (product is null)
        {
            return ProductErrors.NotFound(request.Id);
        }

        if (request.ExpectedVersion is { } expectedVersion && expectedVersion != product.Version)
        {
            return ProductErrors.ConcurrencyConflict(request.Id);
        }

        if (await productRepository.NameExistsAsync(request.Name, request.Id, cancellationToken))
        {
            return ProductErrors.NameNotUnique(request.Name);
        }

        var updated = product.Update(request.Name, request.Description, request.Price);
        if (updated.IsFailure)
        {
            return updated;
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return ProductErrors.NameNotUnique(request.Name);
        }
        catch (ConcurrencyConflictException)
        {
            // Someone else saved this product after it was loaded above.
            return ProductErrors.ConcurrencyConflict(request.Id);
        }

        return Result.Success();
    }
}
