using System.ComponentModel.DataAnnotations;

namespace Gifter.Mvc.ViewModels;

// Form thêm Ai Package
public class AiPackageFormViewModel
{
    public int Id { get; set; }

    [Display(Name = "Tên gói")]
    [Required(ErrorMessage = "Vui lòng nhập tên gói.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Tên gói dài từ 3 đến 100 ký tự.")]
    public string Name { get; set; } = "";

    [Display(Name = "Mô tả")]
    [StringLength(500, ErrorMessage = "Mô tả tối đa 500 ký tự.")]
    public string? Description { get; set; }

    [Display(Name = "Giá bán (đồng)")]
    [Required(ErrorMessage = "Vui lòng nhập giá bán.")]
    [Range(0, 100000000, ErrorMessage = "Giá bán không hợp lệ.")]
    public int? Price { get; set; }

    [Display(Name = "Số lượt AI")]
    [Required(ErrorMessage = "Vui lòng nhập số lượt AI.")]
    [Range(1, 100000, ErrorMessage = "Số lượt AI không hợp lệ.")]
    public int? Credits { get; set; }

    [Display(Name = "Thời hạn gói (ngày, để trống nếu không giới hạn)")]
    [Range(1, 3650, ErrorMessage = "Thời hạn từ 1 đến 3650 ngày.")]
    public int? DurationDays { get; set; }

    [Display(Name = "Đang kinh doanh")]
    public bool IsActive { get; set; } = true;
}