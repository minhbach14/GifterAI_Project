using Gifter.Mvc.Models;

namespace Gifter.Mvc.Services.ProductSearch;

public interface IProductSearchProvider
{
    string Platform { get; }

    Task<ProductOffer[]> FindAsync(
        string query,
        CancellationToken ct
    );
}
