# Water Refilling Station Management System

A Windows desktop app that replaces the paper notebook of a small water refilling station. It records customers,
gallon refills and deliveries, payments, and supplies, and shows what is still pending and what is still owed.

**Features:** login (Admin and Staff), dashboard, customers (a customer can stay anonymous and is known by an automatic
ID such as C-0007), deliveries (a delivery can also include supply items, which reduce stock), payments (the balance goes
down after each payment, mistakes can be edited, and a receipt can be printed or saved as a PDF), supplies with low-stock
warnings, reports with CSV export, and user management. The Deliveries and Payments lists show 50 records per page and can
be narrowed by period and by customer name or ID, so they stay fast with a lot of data.

**Good to know:**

- A customer cannot be deleted while any of their deliveries is still pending. A customer who has delivery records is
  hidden, not erased, so their history is kept.
- A customer can be saved without a name. The system gives every customer an ID (C-0001, C-0002, and so on) and uses it in
  place of the name for anonymous customers on every screen and receipt.
- Data is stored on the computer where the app is installed, separately for each Windows user. An older database is
  upgraded automatically on the first start, and a backup copy (`station.db.before-customer-id.bak`) is made first.

## Download

1. Get the installer from the [latest release](https://github.com/leonardmori123-lang/WaterRefillingStation-App/releases/latest).
2. Run it. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**.
   The database is set up automatically.
3. Log in with `admin` / `admin123`, then change the password.

Requires Windows 10 or 11 with .NET Framework 4.8.

## Documentation

SRS, ERD, wireframes, and user manual: [WaterRefillingStation-Docs](https://github.com/leonardmori123-lang/WaterRefillingStation-Docs)

## Build from source

Open `WaterRefillingStation/WaterRefillingStation.slnx` in Visual Studio and build. Made with C# Windows Forms,
SQLite, and Inno Setup (`Installer/setup.iss`).

## Team

Leonard D. Mori, Louise Xavier Lauronillia, and Naz Villamor.
