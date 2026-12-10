using ChicksNDrip.Helpers;
using ChicksNDrip.Models;

namespace ChicksNDrip.Data;

public static class DbInitializer
{
    // Creates the schema and seeds ONLY the two login accounts. Menu, orders and expenses stay empty.
    public static void Initialize(AppDbContext db, IConfiguration config, ILogger logger)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                db.Database.EnsureCreated();
                break;
            }
            catch (Exception ex) when (attempt < 6)
            {
                logger.LogWarning(ex, "Database not ready (attempt {Attempt}/6). Retrying in 4 seconds.", attempt);
                Thread.Sleep(TimeSpan.FromSeconds(4));
            }
        }

        if (db.Users.Any()) return;

        var adminPw = FirstNonEmpty(config["Seed:AdminPassword"], Environment.GetEnvironmentVariable("ADMIN_PASSWORD"));
        var cashierPw = FirstNonEmpty(config["Seed:CashierPassword"], Environment.GetEnvironmentVariable("CASHIER_PASSWORD"));
        if (adminPw == null || cashierPw == null)
            logger.LogWarning("ADMIN_PASSWORD / CASHIER_PASSWORD not set. Using the default demo passwords. Change them before going live.");

        db.Users.Add(new User { Username = "admin", PasswordHash = PasswordHelper.Hash(adminPw ?? "admin123"), Role = Const.Admin });
        db.Users.Add(new User { Username = "cashier", PasswordHash = PasswordHelper.Hash(cashierPw ?? "cashier123"), Role = Const.Cashier });
        db.SaveChanges();
    }

    private static string FirstNonEmpty(params string[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
