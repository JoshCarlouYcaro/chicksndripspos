using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ChicksNDrip.Models
{
    public static class Const
    {
        public const string Admin = "Admin";
        public const string Cashier = "Cashier";
        public const string Completed = "Completed";
        public const string Voided = "Voided";
        public const string StockIn = "StockIn";
        public const string SaleDeduction = "SaleDeduction";
        public const string VoidReturn = "VoidReturn";
        public const decimal DiscountRate = 0.20m;

        public const string PayCash = "Cash";
        public const string PayGCash = "GCash";
        public const string PayBank = "Online Bank";
        public static readonly string[] PaymentMethods = { PayCash, PayGCash, PayBank };
        public static readonly string[] BankSuggestions =
        {
            "BDO", "BPI", "Metrobank", "UnionBank", "Landbank", "Security Bank", "PNB",
            "RCBC", "China Bank", "EastWest", "Maya", "GoTyme", "SeaBank"
        };
        public static readonly string[] ExpenseCategories =
        {
            "Ingredients Restock", "LPG", "Electricity", "Water",
            "Staff Daily Wage", "Packaging", "Miscellaneous"
        };
    }

    public class User
    {
        [Key]
        public int UserID { get; set; }

        [Required, StringLength(50)]
        public string Username { get; set; }

        [Required]
        public string PasswordHash { get; set; }

        [Required, StringLength(20)]
        public string Role { get; set; }
    }

    public class Category
    {
        public int CategoryID { get; set; }

        [Required(ErrorMessage = "Category name is required."), StringLength(80)]
        [Display(Name = "Category Name")]
        public string CategoryName { get; set; }

        [Display(Name = "Display Order")]
        public int DisplayOrder { get; set; }

        public bool IsActive { get; set; }

        // Test items are removed by "Clear test data" in the admin panel.
        public bool IsTest { get; set; }

        public virtual ICollection<Product> Products { get; set; }
    }

    public class Product
    {
        public int ProductID { get; set; }
        public int CategoryID { get; set; }

        [ForeignKey("CategoryID")]
        public virtual Category Category { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; }

        [StringLength(100)]
        public string Flavor { get; set; }

        public decimal SellingPrice { get; set; }
        public decimal CostPrice { get; set; }
        public int StockQuantity { get; set; }
        public int LowStockThreshold { get; set; }
        public bool IsActive { get; set; }
        public bool IsTest { get; set; }

        [StringLength(260)]
        public string ImagePath { get; set; }

        [NotMapped]
        public string Label
        {
            get { return string.IsNullOrWhiteSpace(Flavor) ? Name : Name + " - " + Flavor; }
        }

        [NotMapped]
        public string StockStatus
        {
            get
            {
                if (StockQuantity <= 0) return "out";
                if (StockQuantity <= LowStockThreshold) return "low";
                return "ok";
            }
        }

        [NotMapped]
        public string Initials
        {
            get
            {
                var s = (Name ?? "").Trim();
                if (s.Length == 0) return "?";
                var parts = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var r = parts.Length > 1 ? parts[0].Substring(0, 1) + parts[1].Substring(0, 1) : s.Substring(0, Math.Min(2, s.Length));
                return r.ToUpperInvariant();
            }
        }
    }

    public class Order
    {
        public int OrderID { get; set; }

        [Required, StringLength(30)]
        public string OrderNumber { get; set; }

        public DateTime OrderDate { get; set; }

        [Required, StringLength(20)]
        public string OrderType { get; set; }

        [StringLength(20)]
        public string DiscountType { get; set; }

        public decimal DiscountAmount { get; set; }

        // Optional delivery fee. It is part of TotalAmount (what the customer pays) but is reported separately.
        public decimal DeliveryFee { get; set; }

        [Required, StringLength(20)]
        public string PaymentMethod { get; set; }

        [StringLength(60)]
        public string BankName { get; set; }

        public bool IsTest { get; set; }

        // Amount collected from the customer = items - discount + delivery fee.
        public decimal TotalAmount { get; set; }
        public decimal TotalCost { get; set; }
        public decimal CashTendered { get; set; }
        public decimal ChangeAmount { get; set; }
        public int CashierID { get; set; }

        [ForeignKey("CashierID")]
        public virtual User Cashier { get; set; }

        [Required, StringLength(20)]
        public string Status { get; set; }

        public virtual ICollection<OrderItem> Items { get; set; }
    }

    public class OrderItem
    {
        public int OrderItemID { get; set; }
        public int OrderID { get; set; }

        [ForeignKey("OrderID")]
        public virtual Order Order { get; set; }

        public int ProductID { get; set; }

        [ForeignKey("ProductID")]
        public virtual Product Product { get; set; }

        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal UnitCost { get; set; }
        public decimal Subtotal { get; set; }
    }

    public class InventoryLog
    {
        [Key]
        public int LogID { get; set; }
        public int ProductID { get; set; }

        [ForeignKey("ProductID")]
        public virtual Product Product { get; set; }

        [Required, StringLength(20)]
        public string ActionType { get; set; }

        public int QuantityChanged { get; set; }
        public decimal UnitCost { get; set; }
        public DateTime DateLogged { get; set; }

        // The order that caused this movement (sale or void), when there is one.
        public int? OrderID { get; set; }
    }

    public class Expense
    {
        public int ExpenseID { get; set; }
        public DateTime ExpenseDate { get; set; }

        [Required, StringLength(60)]
        public string Category { get; set; }

        [StringLength(250)]
        public string Description { get; set; }

        public decimal Amount { get; set; }
        public bool IsTest { get; set; }
    }
}
