# Water Refilling Station Management System

A Windows desktop app that replaces the paper notebook of a small water refilling station. It records customers,
gallon refills and deliveries, payments, and supplies, and shows what is still pending and what is still owed.

**Features:** login (Admin and Staff), dashboard, customers, deliveries (a delivery can also include supply items,
which reduce stock), payments, supplies with low-stock warnings, reports with CSV export, and user management.

**Good to know:**

- A customer cannot be deleted while any of their deliveries is still pending or has an unpaid balance. After every
  delivery is delivered and fully paid, the customer can be deleted. A customer with delivery records is hidden, not
  erased, so their history is kept. Adding the same name and contact number again brings them back.
- Reports count only delivered orders as sales. Pending orders are listed but not added to the totals.
- Data is stored on the computer where the app is installed, separately for each Windows user.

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

Leonard D. Mori, Louise Xavier Lauronillia, and Nas Villamor.
