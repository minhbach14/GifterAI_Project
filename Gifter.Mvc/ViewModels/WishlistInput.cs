using System.ComponentModel.DataAnnotations;

namespace Gifter.Mvc.ViewModels;

public sealed class WishlistInput
{
    [Required, StringLength(500)]
    public string Name { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int? Price { get; set; }

    [Required, StringLength(4000)]
    public string Url { get; set; } = "";

    [StringLength(4000)]
    public string? ImageUrl { get; set; }

    [Required, StringLength(40)]
    public string Platform { get; set; } = "";
}
