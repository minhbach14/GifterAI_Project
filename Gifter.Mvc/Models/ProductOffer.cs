namespace Gifter.Mvc.Models;

public sealed record ProductOffer(
    string Name,
    int Price,
    string Url,
    string? ImageUrl,
    // Đường dẫn từ platform nào 
    string Platform,
    double? Rating = null,
    long? SoldCount = null,
    string? ShopName = null,
    string? ExternalId = null,
    string Currency = "VND"
);