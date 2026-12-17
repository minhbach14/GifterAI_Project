using Gifter.Mvc.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gifter.Mvc.Areas.Admin.Controllers;

// Mọi controller quản trị kế thừa lớp này:
// thuộc Area "Admin" và chỉ tài khoản có vai trò Admin mới truy cập được[Area("Admin")]
[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public abstract class AdminBaseController : Controller
{
}
