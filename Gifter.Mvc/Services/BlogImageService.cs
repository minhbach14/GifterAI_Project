using Microsoft.AspNetCore.Http;

namespace Gifter.Mvc.Services;

public sealed class BlogImageService
{
    private readonly IWebHostEnvironment _env;
    public BlogImageService(IWebHostEnvironment env) => _env = env;

    public async Task<string?> SaveAsync(IFormFile? file)
    {
        if (file is null) return null;
        if (file.Length < 8 || file.Length > 2 * 1024 * 1024)
            throw new InvalidDataException("Ảnh phải hợp lệ và không quá 2 MB.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png"))
            throw new InvalidDataException("Chỉ hỗ trợ JPG và PNG.");

        // Kiểm tra dấu hiệu định dạng thật, không chỉ dựa vào tên hoặc ContentType.
        using (var input = file.OpenReadStream())
        {
            var header = new byte[8];
            try { await input.ReadExactlyAsync(header.AsMemory()); }
            catch (EndOfStreamException)
            { throw new InvalidDataException("Tệp ảnh không hợp lệ."); }
            bool png = header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            bool jpg = header[0] == 255 && header[1] == 216 && header[2] == 255;
            if (!(extension == ".png" ? png : jpg))
                throw new InvalidDataException("Nội dung tệp không khớp định dạng ảnh.");
        }
        var folder = Path.Combine(_env.WebRootPath, "uploads", "blog");
        Directory.CreateDirectory(folder);
        var name = Guid.NewGuid().ToString("N") + (extension == ".png" ? ".png" : ".jpg");
        var path = Path.Combine(folder, name);
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew);
            await file.CopyToAsync(output);
        }
        catch
        {
            if (File.Exists(path)) File.Delete(path);
            throw;
        }
        return "/uploads/blog/" + name;
    }
}
