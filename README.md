# Chicks N' Drip - POS, Inventory and Expenses (ASP.NET Core 8)

Admin panel and cashier POS for a flavored-chicken and unli-rice restaurant.
Runs on Linux, deploys with Docker on Render.

## Run locally

```bash
dotnet restore
dotnet build -c Release
dotnet run
```

Open http://localhost:5080. A SQLite file is created in `App_Data/` on first run.

| Role    | Username  | Password     |
|---------|-----------|--------------|
| Admin   | `admin`   | `admin123`   |
| Cashier | `cashier` | `cashier123` |

These demo passwords are only used when `ADMIN_PASSWORD` / `CASHIER_PASSWORD` are not set.
Set them before the first run on any public server. They are read once, when the accounts are first created.

## Configuration (environment variables)

| Variable            | Purpose |
|---------------------|---------|
| `DATABASE_URL`      | PostgreSQL URL (`postgres://user:pass@host:port/db`). When set, the app uses PostgreSQL. Otherwise SQLite. |
| `ADMIN_PASSWORD`    | Password for the `admin` account (first run only). |
| `CASHIER_PASSWORD`  | Password for the `cashier` account (first run only). |
| `APP_TIMEZONE`      | Business time zone. Default `Asia/Manila`. |
| `UPLOAD_PATH`       | Folder for product images. Point it at a Render persistent disk (for example `/var/data/uploads`). |

## Docker

```bash
docker build -t chicksndrip .
docker run --rm -p 10000:10000 -v chicksndrip-data:/app/App_Data chicksndrip
```

## Test data

Admin > **Test data** loads sample products so you can practice, and **Clear test data** removes only test items and
test orders. **Wipe all data** (type RESET) empties the menu, orders and expenses, and keeps the two logins.

## Render notes

- Free web services sleep after 15 minutes and have an ephemeral disk: SQLite files and uploaded images are lost on
  restart or redeploy. That is why production uses PostgreSQL (`DATABASE_URL`).
- Product images need a paid service with a persistent disk (set `UPLOAD_PATH` to the disk mount path), or they
  disappear on redeploy. Products work fine without images.
- Free Render PostgreSQL databases expire after a limited period. Check render.com/docs/free and upgrade or export before then.
