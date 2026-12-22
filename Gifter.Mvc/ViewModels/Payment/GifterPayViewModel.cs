using Gifter.Mvc.Models;
namespace Gifter.Mvc.ViewModels.Payment;

public sealed record GifterPayViewModel(PaymentRequest Request, Order Order);
public sealed record PaymentStartResult(PaymentRequest? Request, string? Error = null);
public sealed record PaymentProcessResult(bool Accepted, string Message);
