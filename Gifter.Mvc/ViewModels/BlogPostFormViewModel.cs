using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Gifter.Mvc.ViewModels;

public class BlogPostFormViewModel
{
    public int Id { get; set; }

    [Display(Name = "Tiêu đề")]
    [Required(ErrorMessage = "Vui lòng nhập tiêu đề.")]
    [StringLength(200, MinimumLength = 5)]
    public string Title { get; set; } = "";

    [Display(Name = "Đường dẫn (slug)")]
    [StringLength(200)]
    [RegularExpression("^[a-z0-9]+(-[a-z0-9]+)*$",
        ErrorMessage = "Chỉ dùng chữ thường, số và dấu gạch ngang.")]
    public string? Slug { get; set; }

    [Display(Name = "Tóm tắt")]
    [StringLength(300)]
    public string? Summary { get; set; }

    [Display(Name = "Nội dung bài viết")]
    [Required(ErrorMessage = "Vui lòng nhập nội dung.")]
    [StringLength(20000, MinimumLength = 10)]
    public string Content { get; set; } = "";

    [Display(Name = "Chủ đề")]
    [Range(1, int.MaxValue,
        ErrorMessage = "Vui lòng chọn chủ đề.")]
    public int CategoryId { get; set; }

    [Display(Name = "Công khai bài viết")]
    public bool IsPublished { get; set; }

    [BindNever]
    public string? CoverImageUrl { get; set; }

    [Display(Name = "Ảnh bìa")]
    public IFormFile? ImageFile { get; set; }
}