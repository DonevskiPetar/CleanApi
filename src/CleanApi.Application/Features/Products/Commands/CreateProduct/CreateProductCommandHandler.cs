using CleanApi.Application.Abstractions.Messaging;
using CleanApi.Application.Abstractions.Persistence;
using CleanApi.Domain.Common;
using CleanApi.Domain.Products;

namespace CleanApi.Application.Features.Products.Commands.CreateProduct;

internal sealed class CreateProductCommandHandler(IProductRepository productRepository, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateProductCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        if (await productRepository.NameExistsAsync(request.Name, cancellationToken: cancellationToken))
        {
            return ProductErrors.NameNotUnique(request.Name);
        }

        var created = Product.Create(request.Name, request.Description, request.Price);
        if (created.IsFailure)
        {
            return created.Error;
        }

        productRepository.Add(created.Value);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            // Another request created the same name between the check above and this save.
            return ProductErrors.NameNotUnique(request.Name);
        }

        return created.Value.Id;
    }
}
