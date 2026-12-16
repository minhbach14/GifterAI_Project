using System.ComponentModel.DataAnnotations;

namespace Gifter.Mvc.Models;

public class BlogCategory
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = "";

    public ICollection<BlogPost> Posts { get; set; }
        = new List<BlogPost>();
}