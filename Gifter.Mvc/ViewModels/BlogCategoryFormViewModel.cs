using System.ComponentModel.DataAnnotations;

namespace Gifter.Mvc.ViewModels;

public class BlogCategoryFormViewModel
{
    public int Id { get; set; }

    [Display(Name = "Tên chủ đề")]
    [Required(ErrorMessage = "Vui lòng nhập tên chủ đề.")]
    [StringLength(100, MinimumLength = 2,
        ErrorMessage = "Tên chủ đề dài từ 2 đến 100 ký tự.")]
    public string Name { get; set; } = "";
}