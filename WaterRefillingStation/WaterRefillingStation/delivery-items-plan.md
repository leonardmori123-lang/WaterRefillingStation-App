# Plan: order Supplies items inside a delivery

## Goal

Staff add items on the Supplies screen, with a price. When they record a customer's delivery, they can pick one or more of those items. Stock goes down, the delivery total includes the items, and an item that a delivery uses cannot be deleted.

## Approaches considered

| Option | Trade-off |
|---|---|
| A. One item per delivery (two new columns on Deliveries) | Less work, but a second item needs a second delivery |
| **B. Several items per delivery (new DeliveryItems table), chosen** | More work, matches how people order, cleaner database design |

## Project rules

- C# Windows Forms, .NET Framework 4.8, SQLite through `Database/Db.cs`. No new packages.
- All SQL uses parameters. Never join user input into SQL text.
- Put new controls in the matching `*.Designer.cs` file so the Visual Studio designer still opens.
- The `.csproj` is the old style: list any new `.cs` file in it.
- Keep the current look: same fonts and colors, `MessageBox` for errors, money with two decimals.
- If the code does not match this plan, stop and ask.

## How it works today

- `Supplies` is linked to nothing. Only `SuppliesForm` changes it.
- `Deliveries.TotalAmount` = gallons refilled x price per gallon. Payments and Reports read it through `vw_DeliveryBalance`.
- `Db.Initialize()` runs `water_refilling_schema.sql` on every start. Installed PCs already have a database.

## Behavior

**Picking items**
- Items come from a drop-down list (`DropDownStyle = DropDownList`), so staff cannot type a new one.
- A delivery can have zero, one or many items. Adding the same item again raises the quantity on its line.
- Gallons refilled must still be more than 0. An order with items only is not allowed.

**Total**
- `TotalAmount = round(gallons refilled x price per gallon + sum(quantity x unit price), 2)`
- Each line stores the unit price at the time it was added. Changing an item's price later does not change old deliveries. Raising the quantity of a saved line keeps its old price.
- Update is blocked if the new total is lower than the amount already paid on that delivery.

**Stock**
- Stock changes only when Save, Update or Delete succeeds. Adding a line on screen changes nothing yet.
- Save: subtract each quantity. If any item has too little stock, save nothing and name the item.
- Update: return the old quantities, then subtract the new ones.
- Delete a delivery (Pending or Delivered): return its quantities.
- Mark as Delivered: no stock change.

**Deleting and hiding items**
- An item used by any delivery cannot be deleted. Show: "This item is used in N deliveries, so it cannot be deleted. You can hide it instead."
- A hidden item cannot be added to a delivery and does not appear in low-stock lists. Old deliveries still show it.

## Step 1: database (`Database/water_refilling_schema.sql`)

Add two columns inside `CREATE TABLE IF NOT EXISTS Supplies`:

```sql
    Price         REAL    NOT NULL DEFAULT 0 CHECK (Price >= 0),
    IsActive      INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1)),
```

Add the new table after Supplies:

<!-- new-table -->
```sql
CREATE TABLE IF NOT EXISTS DeliveryItems (
    DeliveryItemID INTEGER PRIMARY KEY AUTOINCREMENT,
    DeliveryID     INTEGER NOT NULL,
    SupplyID       INTEGER NOT NULL,
    Quantity       INTEGER NOT NULL CHECK (Quantity > 0),
    UnitPrice      REAL    NOT NULL CHECK (UnitPrice >= 0),
    UNIQUE (DeliveryID, SupplyID),
    FOREIGN KEY (DeliveryID) REFERENCES Deliveries (DeliveryID) ON DELETE CASCADE,
    FOREIGN KEY (SupplyID)   REFERENCES Supplies (SupplyID)     ON DELETE RESTRICT
);
CREATE INDEX IF NOT EXISTS idx_deliveryitems_supply ON DeliveryItems (SupplyID);
```

Replace the `vw_LowStock` view. The `DROP` is needed, or installed PCs keep the old view:

<!-- new-view -->
```sql
DROP VIEW IF EXISTS vw_LowStock;
CREATE VIEW vw_LowStock AS
SELECT SupplyID, ItemName, Unit, CurrentStock, MinimumStock
FROM Supplies
WHERE CurrentStock <= MinimumStock AND IsActive = 1;
```

## Step 2: upgrade and transactions (`Database/Db.cs`)

**Upgrade installed databases before running the schema script** (the new view needs the new columns):

1. Read `PRAGMA table_info(Supplies)`. No rows means a new database, so skip the upgrade.
2. If `Price` or `IsActive` is missing, first copy `station.db` to `station.db.before-items.bak` (do not overwrite an existing copy).
3. Add each missing column:

<!-- upgrade -->
```sql
ALTER TABLE Supplies ADD COLUMN Price REAL NOT NULL DEFAULT 0 CHECK (Price >= 0);
ALTER TABLE Supplies ADD COLUMN IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1));
```

Check the columns themselves. Do not rely on `PRAGMA user_version`, since the script sets it to 1 on every start.

**Add a transaction helper.** Save, Update and Delete each change several rows, and must all succeed or all roll back. Subtract stock like this, and roll back if 0 rows change:

```sql
UPDATE Supplies SET CurrentStock = CurrentStock - @qty, UpdatedAt = datetime('now', 'localtime')
WHERE SupplyID = @id AND CurrentStock >= @qty;
```

When returning stock, use `MIN(CurrentStock + @qty, 99999)`.

## Step 3: Supplies screen

- Add a **Price** box (0 to 99,999.99, two decimals). Save, Update and row click include it. Show it in the table.
- Add a **Hide** button for the selected item (it reads **Show** for a hidden item) and a **Show hidden** check box.
- Hidden rows are grey with status `Hidden`.
- Delete: count rows in `DeliveryItems` for the item first. If more than 0, show the message above and stop.
- Duplicate name message: "That item already exists. Tick 'Show hidden' to find it."
- Move controls and raise `MinimumSize` as needed so nothing is cut off.

## Step 4: Deliveries screen

The left column is full, so put an **Items for this delivery** panel under the deliveries table:

```
Item [ Bottle cap | 80 pcs left | 3.00  v ]  Qty [ 5 ]  [Add]  [Remove]

Item         Qty   Unit   Price    Subtotal
Bottle cap     5   pcs      3.00      15.00
Dispenser      1   pcs    250.00     250.00
```

- The drop-down lists items where `IsActive = 1`. Reload it after Save, Update and Delete.
- Keep the lines in memory until Save or Update. Clear them on Clear. Load them when a delivery row is clicked.
- On Add, block a quantity above what is available: current stock, plus what this saved delivery already holds.
- The total label includes the items and refreshes when a line changes.
- Delete confirmation: "Delete this delivery? Its payments will also be deleted and its items will go back to stock."
- Check that the screen is usable at its smallest size and on a 1366 x 768 display.

## Step 5: lists, reports, dashboard

- Add an **Items** column to the Deliveries table and to the Deliveries report:

```sql
(SELECT group_concat(s.ItemName || ' x' || di.Quantity, ', ')
 FROM DeliveryItems di JOIN Supplies s ON s.SupplyID = di.SupplyID
 WHERE di.DeliveryID = b.DeliveryID) AS Items
```
(`b` is the alias for `vw_DeliveryBalance`.)

- Supplies Stock report: add Price. Status is `Hidden` for hidden items, and they are not counted as low.
- Dashboard and Payments need no query changes.

## Step 6: documents and release

- `README.md`: say that deliveries can include supply items.
- `Installer/setup.iss`: change the version from 1.0.0 to 1.1.0.
- In the `WaterRefillingStation-Docs` repo, update the SRS (Deliveries, Supplies, total formula, data dictionary, relationships, and the limitation that stock is not reduced automatically), the ERD (new table and columns), and the user manual with new screenshots.

## Test before release

Start with Bottle cap (stock 100, price 3.00) and Dispenser (stock 5, price 250.00).

| Do this | Expect |
|---|---|
| Save a delivery: 3 gallons at 25.00, 5 caps, 1 dispenser | Total 340.00; caps 95; dispensers 4 |
| Update caps from 5 to 8 | Total 349.00; caps 92 |
| Change the Dispenser price to 300.00 | The saved delivery stays 349.00 |
| Delete Dispenser on the Supplies screen | Blocked |
| Order 6 dispensers | Blocked, stock unchanged |
| Pay 349.00, then remove the dispenser line and Update | Blocked |
| Delete the delivery | Caps 100; dispensers 5; Dispenser can now be deleted |
| Hide Bottle cap | Not in the drop-down or low-stock list |
| Install over version 1.0.0 that has data | Old records are still there, and the backup file exists |

## Not in this change

Selling items without a refill, automatic cap or seal use per gallon, restock history, and online ordering.
