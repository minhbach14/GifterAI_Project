using Gifter.Mvc.Models;
namespace Gifter.Mvc.ViewModels;
public sealed record PaymentDay(DateTime Date, long Revenue);
public sealed record PaymentPackage(string Name, long Quantity, long Credits, long Revenue);
public sealed record PaymentDashboard(int Days, long Revenue, int PaidOrders, int CreatedOrders, int ConvertedOrders,
    int Customers, long Credits, Dictionary<TransactionStatus,int> Attempts, List<PaymentDay> Daily, List<PaymentPackage> Packages);
