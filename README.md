# Gifter AI

Gifter AI là website thương mại điện tử hỗ trợ gợi ý quà tặng bằng AI, tìm kiếm sản phẩm trên Tiki, Lazada và TikTok Shop, quản lý tài khoản, danh sách yêu thích, giỏ hàng, đơn hàng và mua lượt sử dụng AI. Hệ thống có trang quản trị và cổng thanh toán mô phỏng GifterPay sử dụng HMAC-SHA256.

## 1. Yêu cầu môi trường

- .NET 10 SDK: https://dotnet.microsoft.com/download/dotnet/10.0
- Git và công cụ lập trình (VS Code hoặc Visual Studio hỗ trợ .NET 10).
- Entity Framework Core CLI (`dotnet-ef` phiên bản 10.x).
- Internet để sử dụng Gemini, SearchAPI và các tài nguyên trực tuyến.

Database sử dụng SQLite, không cần cài SQL Server hay tạo database thủ công.

## 2. Clone và chuẩn bị dự án

```bash
git clone https://github.com/minhbach14/GifterAI_Project.git
cd GifterAI_Project
cd Gifter.Mvc
```

Mở Terminal tại thư mục chứa `Gifter.Mvc.csproj` (chạy `cd Gifter.Mvc` nếu dự án nằm trong thư mục con). Nếu repository ở chế độ private, cần được cấp quyền truy cập trước.

```bash
dotnet --version
dotnet restore
dotnet tool install --global dotnet-ef --version "10.0.15"
```

Nếu đã cài `dotnet-ef`, kiểm tra bằng `dotnet ef --version`; nếu cần, cập nhật bằng `dotnet tool update --global dotnet-ef --version "10.0.15"`.

## 3. Cấu hình API và thanh toán

Tạo file `appsettings.Development.json` cùng cấp với `appsettings.json` (nếu chưa có), với nội dung:

```json
{
  "Gemini": {
    "ApiKey": "YOUR_GEMINI_API_KEY"
  },
  "SearchApi": {
    "ApiKey": "YOUR_SEARCHAPI_KEY"
  },
  "Payment": {
    "Enabled": true
  },
  "AiUsage": {
    "EnforceQuota": true
  }
}
```

Thay các giá trị mẫu bằng API Key hợp lệ:

- Gemini API: https://aistudio.google.com/apikey
- SearchAPI: https://www.searchapi.io/

Nếu model Gemini mặc định không khả dụng với API Key, cấu hình thêm `Gemini:Model` bằng tên model được tài khoản hỗ trợ. Có thể kiểm thử các chức năng nội bộ không phụ thuộc API trước nếu chưa có khóa.

Tạo khóa bí mật GifterPay một lần trên mỗi máy (macOS/Linux, có OpenSSL):

```bash
dotnet user-secrets set "Payment:Secret" "$(openssl rand -hex 32)"
```

Trên Windows PowerShell:

```powershell
$secret = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
dotnet user-secrets set "Payment:Secret" "$secret"
```

Nếu dùng Windows PowerShell cũ không hỗ trợ các phương thức trên, chạy bằng PowerShell 7 hoặc tạo khóa ngẫu nhiên bằng công cụ mật mã tương đương. Dự án đã có `UserSecretsId`, không cần chạy `dotnet user-secrets init`.

Có thể lưu API Key bằng `dotnet user-secrets set "Gemini:ApiKey" "YOUR_GEMINI_API_KEY"` và `dotnet user-secrets set "SearchApi:ApiKey" "YOUR_SEARCHAPI_KEY"` thay cho việc ghi khóa vào JSON. Không commit API Key, Secret Key hoặc file cấu hình Development chứa thông tin bí mật.

## 4. Khởi tạo database SQLite

```bash
dotnet build
dotnet ef database update --context SqliteGifterContext -- --environment Development
```

Database được tạo tại `App_Data/gifter-ef.db`. Các Migration đã có trong source code, không cần tạo Migration mới. Mỗi máy có database riêng.

## 5. Khởi tạo tài khoản Admin

Thay email và mật khẩu mẫu bằng thông tin tự chọn (mật khẩu từ 12 đến 100 ký tự):

```bash
dotnet user-secrets set "AdminSeed:Email" "admin@example.com"
dotnet user-secrets set "AdminSeed:Password" "YOUR_ADMIN_PASSWORD"
dotnet run -- --seed-admin=true
```

Khi Terminal thông báo đã khởi tạo Admin, ứng dụng kết thúc lệnh seed. Có thể xóa mật khẩu seed khỏi User Secrets sau khi tạo:

```bash
dotnet user-secrets remove "AdminSeed:Password"
```

Nếu Admin đã tồn tại, lệnh seed không tạo lại hoặc đổi mật khẩu tài khoản cũ.

## 6. Chạy website

```bash
dotnet run
```

Launch profile mặc định sử dụng môi trường Development và địa chỉ http://localhost:5000. Mở địa chỉ hiển thị trong Terminal (`Now listening on`).

Nếu cổng 5000 đang được sử dụng, chạy:

```bash
dotnet run --no-launch-profile -- --environment Development --urls http://127.0.0.1:5080
```

- Website: `/`
- Đăng nhập: `/Account/Login`
- Trang gói AI: `/Pricing`
- Admin: `/Admin/Home/Index`
- Quản lý gói AI: `/Admin/AiPackages/Index`
- Dashboard doanh thu: `/Admin/Payments/Dashboard`

## 7. Hướng dẫn kiểm thử

1. Đăng nhập bằng tài khoản Admin đã tạo. Nếu chưa có gói AI, vào **Gói dịch vụ AI** và tạo các gói đang kinh doanh, ví dụ:

   | Gói | Giá (VND) | Credits |
   | --- | ---: | ---: |
   | Basic | 19.000 | 30 |
   | Plus | 49.000 | 100 |
   | Premium | 99.000 | 250 |

   Đây là dữ liệu mẫu nhập thủ công; có thể để trống thời hạn nếu không muốn giới hạn theo ngày.

2. Đăng xuất Admin, đăng ký tài khoản Customer. Kiểm tra hồ sơ và lượt AI được cấp khi đăng ký.
3. Gửi yêu cầu gợi ý quà tặng, thử tìm kiếm sản phẩm và lưu danh sách yêu thích.
4. Chọn gói AI tại Pricing, thêm vào giỏ hàng và tiến hành Checkout.
5. Tại GifterPay, chọn kết quả thanh toán thành công, thất bại hoặc hủy. Kiểm tra lịch sử đơn hàng và số Credits: chỉ giao dịch thành công mới cấp Credits, không cấp trùng khi tải lại trang.
6. Đăng nhập lại Admin để kiểm tra đơn hàng, giao dịch Sandbox, biểu đồ doanh thu và quản lý Blog.

**GifterPay chỉ là cổng thanh toán mô phỏng trong Development, không phát sinh giao dịch tiền thật.** Không cần tài khoản VNPAY, ngrok hay Python Bridge.

## 8. Xử lý lỗi thường gặp

| Lỗi | Cách kiểm tra |
| --- | --- |
| Không tìm thấy `dotnet ef` | Cài EF Core CLI và kiểm tra PATH. |
| SQLite báo thiếu bảng | Chạy lại lệnh `dotnet ef database update`. |
| GifterPay chưa được bật | Kiểm tra môi trường Development, `Payment:Enabled = true` và khóa `Payment:Secret` đã được thiết lập. Giữ `MerchantId = GIFTER`, `Currency = VND`, `ExpiryMinutes = 15` trong cấu hình mặc định. |
| Gemini/SearchAPI không phản hồi | Kiểm tra API Key, model, quota và Internet. |
| Pricing chưa có gói AI | Đăng nhập Admin và tạo gói đang kinh doanh. |
| Cổng 5000 bị chiếm | Chạy bằng cổng 5080 như hướng dẫn trên. |

Không đưa `App_Data/`, `bin/`, `obj/`, User Secrets hoặc cấu hình Development chứa khóa bí mật lên GitHub.
