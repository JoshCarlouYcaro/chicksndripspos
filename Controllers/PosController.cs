using System.Security.Claims;
using ChicksNDrip.Data;
using ChicksNDrip.Helpers;
using ChicksNDrip.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChicksNDrip.Controllers;

[Authorize(Roles = "Cashier,Admin")]
public class PosController : Controller
{
    private const decimal MaxDeliveryFee = 100000m;

    private readonly AppDbContext _db;

    public PosController(AppDbContext db)
    {
        _db = db;
    }

    public IActionResult Index()
    {
        return View();
    }

    // Polled by the POS screen so Admin changes (menu, prices, stock) appear without a reload.
    [HttpGet]
    public IActionResult Menu()
    {
        Response.Headers["Cache-Control"] = "no-store";

        var categories = _db.Categories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.DisplayOrder).ThenBy(c => c.CategoryName)
            .Select(c => new { id = c.CategoryID, name = c.CategoryName })
            .ToList();

        var products = _db.Products.AsNoTracking()
            .Where(p => p.IsActive && p.Category.IsActive)
            .OrderBy(p => p.Category.DisplayOrder).ThenBy(p => p.Name).ThenBy(p => p.Flavor)
            .ToList()
            .Select(p => new
            {
                id = p.ProductID,
                categoryId = p.CategoryID,
                name = p.Name,
                flavor = p.Flavor,
                price = p.SellingPrice,
                stock = p.StockQuantity,
                lowStock = p.LowStockThreshold,
                isTest = p.IsTest,
                image = string.IsNullOrEmpty(p.ImagePath) ? null : Url.Content("~" + p.ImagePath),
                initials = p.Initials
            })
            .ToList();

        return Json(new { categories, products });
    }

    // The anti-forgery token arrives in the X-CSRF-Token header (global AutoValidateAntiforgeryToken filter).
    [HttpPost]
    public IActionResult Checkout([FromBody] CheckoutRequest req)
    {
        if (req == null || req.Items == null || req.Items.Count == 0) return Fail("The order is empty.");

        var lines = req.Items
            .Where(i => i.Quantity > 0)
            .GroupBy(i => i.ProductId)
            .Select(g => new CartItemDto { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();
        if (lines.Count == 0) return Fail("The order is empty.");

        var orderType = req.OrderType == "Take-Out" ? "Take-Out" : "Dine-In";
        var discountType = req.DiscountType == "PWD" || req.DiscountType == "Senior" ? req.DiscountType : "None";

        var paymentMethod = Const.PaymentMethods.FirstOrDefault(m => m == req.PaymentMethod);
        if (paymentMethod == null) return Fail("Choose a payment method.");

        string bankName = null;
        if (paymentMethod == Const.PayBank)
        {
            bankName = (req.BankName ?? "").Trim();
            if (bankName.Length == 0) return Fail("Enter the bank name for the online bank payment.");
            if (bankName.Length > 60) bankName = bankName.Substring(0, 60);
        }

        decimal deliveryFee = Math.Round(req.DeliveryFee, 2, MidpointRounding.AwayFromZero);
        if (deliveryFee < 0 || deliveryFee > MaxDeliveryFee) return Fail("Enter a valid delivery fee.");

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var cashierId))
            return Fail("Your session has expired. Sign in again.");
        var cashier = _db.Users.AsNoTracking().FirstOrDefault(u => u.UserID == cashierId);
        if (cashier == null) return Fail("Your session has expired. Sign in again.");

        // Any early return below leaves the transaction uncommitted, which rolls everything back.
        using var tx = _db.Database.BeginTransaction();

        var ids = lines.Select(l => l.ProductId).ToList();
        var products = _db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.ProductID) && p.IsActive && p.Category.IsActive)
            .ToDictionary(p => p.ProductID);

        var now = AppClock.Now;
        var order = new Order
        {
            OrderNumber = "PENDING",
            OrderDate = now,
            OrderType = orderType,
            DiscountType = discountType,
            PaymentMethod = paymentMethod,
            BankName = bankName,
            DeliveryFee = deliveryFee,
            CashierID = cashier.UserID,
            Status = Const.Completed,
            Items = new List<OrderItem>()
        };

        decimal subtotal = 0m, cost = 0m;
        var receiptItems = new List<object>();
        var pendingLogs = new List<InventoryLog>();

        foreach (var line in lines)
        {
            if (!products.TryGetValue(line.ProductId, out var p))
                return Fail("An item in the cart is no longer on the menu. The menu has been refreshed.");

            // Atomic stock deduction: only succeeds while enough stock remains, so two cashiers cannot oversell.
            int qty = line.Quantity;
            int productId = line.ProductId;
            int rows = _db.Products
                .Where(x => x.ProductID == productId && x.StockQuantity >= qty)
                .ExecuteUpdate(s => s.SetProperty(x => x.StockQuantity, x => x.StockQuantity - qty));
            if (rows == 0) return Fail("Not enough stock for " + p.Label + ".");

            var lineTotal = p.SellingPrice * qty;
            subtotal += lineTotal;
            cost += p.CostPrice * qty;
            if (p.IsTest) order.IsTest = true;

            order.Items.Add(new OrderItem
            {
                ProductID = p.ProductID,
                Quantity = qty,
                UnitPrice = p.SellingPrice,
                UnitCost = p.CostPrice,
                Subtotal = lineTotal
            });
            pendingLogs.Add(new InventoryLog
            {
                ProductID = p.ProductID,
                ActionType = Const.SaleDeduction,
                QuantityChanged = -qty,
                UnitCost = p.CostPrice,
                DateLogged = now
            });
            receiptItems.Add(new { name = p.Label, qty, price = p.SellingPrice, total = lineTotal });
        }

        // The discount applies to the food only; the delivery fee is added afterwards.
        decimal discount = discountType == "None"
            ? 0m
            : Math.Round(subtotal * Const.DiscountRate, 2, MidpointRounding.AwayFromZero);
        decimal total = subtotal - discount + deliveryFee;

        decimal tendered;
        if (paymentMethod == Const.PayCash)
        {
            if (req.CashTendered < total) return Fail("Cash received is less than the total.");
            tendered = req.CashTendered;
        }
        else
        {
            tendered = total; // GCash and online banks are paid in the exact amount
        }

        order.DiscountAmount = discount;
        order.TotalAmount = total;
        order.TotalCost = cost;
        order.CashTendered = tendered;
        order.ChangeAmount = tendered - total;

        _db.Orders.Add(order);
        _db.SaveChanges();

        order.OrderNumber = "CND-" + order.OrderID.ToString("000000");
        foreach (var log in pendingLogs)
        {
            log.OrderID = order.OrderID;
            _db.InventoryLogs.Add(log);
        }
        _db.SaveChanges();
        tx.Commit();

        return Json(new
        {
            success = true,
            receipt = new
            {
                orderNumber = order.OrderNumber,
                date = order.OrderDate.ToString("MMM dd, yyyy hh:mm tt"),
                cashier = cashier.Username,
                orderType,
                items = receiptItems,
                subtotal,
                discountType,
                discount,
                deliveryFee,
                total,
                paymentMethod,
                bankName,
                cash = order.CashTendered,
                change = order.ChangeAmount,
                isTest = order.IsTest
            }
        });
    }

    private IActionResult Fail(string message)
    {
        return Json(new { success = false, message });
    }
}
