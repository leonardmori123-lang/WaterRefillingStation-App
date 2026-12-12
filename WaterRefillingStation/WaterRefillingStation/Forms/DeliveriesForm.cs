using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Windows.Forms;
using WaterRefillingStation.Database;
using WaterRefillingStation.Security;

namespace WaterRefillingStation.Forms
{
    public partial class DeliveriesForm : Form
    {
        private sealed class DeliveryItemLine
        {
            public int SupplyId { get; set; }
            public string ItemName { get; set; }
            public int Quantity { get; set; }
            public string Unit { get; set; }
            public decimal UnitPrice { get; set; }
            public decimal Subtotal => Math.Round(Quantity * UnitPrice, 2);
        }

        // 0 = no delivery selected (adding a new one)
        private int selectedDeliveryId = 0;
        private bool isLoading = true;

        // Long lists are shown one page at a time.
        private readonly PagingState paging = new PagingState();

        private readonly List<DeliveryItemLine> currentItems = new List<DeliveryItemLine>();
        private readonly Dictionary<int, int> savedItemQuantities = new Dictionary<int, int>();

        public DeliveriesForm()
        {
            InitializeComponent();
            Theme.Apply(this);
        }

        private void DeliveriesForm_Load(object sender, EventArgs e)
        {
            LoadCustomers();
            LoadSupplyChoices();
            cboFilter.SelectedIndex = 0;
            cboPeriod.Items.AddRange(DatePeriod.Choices);
            cboPeriod.SelectedIndex = 0;
            isLoading = false;

            LoadDeliveries();
            ResetForm();

            if (cboCustomer.Items.Count == 0)
                MessageBox.Show("There are no customers yet. Please add a customer first.",
                    "Deliveries", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void LoadCustomers()
        {
            cboCustomer.DisplayMember = "FullName";
            cboCustomer.ValueMember = "CustomerID";
            cboCustomer.DataSource = Db.Query(
                "SELECT CustomerID, FullName FROM Customers WHERE IsActive = 1 ORDER BY FullName");
            cboCustomer.SelectedIndex = -1;
        }

        private void LoadSupplyChoices()
        {
            cboSupplyItem.DisplayMember = "DisplayText";
            cboSupplyItem.ValueMember = "SupplyID";
            cboSupplyItem.DataSource = Db.Query(
                "SELECT SupplyID, " +
                "ItemName || ' | ' || CurrentStock || " +
                "CASE WHEN IFNULL(Unit, '') <> '' THEN ' ' || Unit ELSE '' END || " +
                "' left | ' || printf('%.2f', Price) AS DisplayText " +
                "FROM Supplies WHERE IsActive = 1 ORDER BY ItemName");
            cboSupplyItem.SelectedIndex = -1;
        }

        // Shows one page of deliveries (newest first). The search box matches the customer's name or ID.
        // The status and period drop-downs narrow the list further.
        private void LoadDeliveries()
        {
            string like = "%" + txtSearch.Text.Trim() + "%";
            string status = Convert.ToString(cboFilter.SelectedItem);
            string from;
            string to;
            DatePeriod.GetRange(Convert.ToString(cboPeriod.SelectedItem), out from, out to);

            const string filter =
                "FROM vw_DeliveryBalance b " +
                "WHERE (b.CustomerName LIKE @s OR b.CustomerCode LIKE @s) AND (@status = 'All' OR b.Status = @status) " +
                "AND (@from = '' OR b.DeliveryDate >= @from) AND (@to = '' OR b.DeliveryDate <= @to) ";

            paging.TotalRows = Convert.ToInt32(Db.Scalar(
                "SELECT COUNT(*) " + filter,
                ("@s", like), ("@status", status), ("@from", from), ("@to", to)));
            paging.Clamp();

            dgvDeliveries.DataSource = Db.Query(
                "SELECT b.DeliveryID, b.CustomerID, b.CustomerName, b.DeliveryDate, b.GallonsRefilled, " +
                "b.GallonsDelivered, b.PricePerGallon, " +
                "(SELECT group_concat(s.ItemName || ' x' || di.Quantity, ', ') " +
                " FROM DeliveryItems di JOIN Supplies s ON s.SupplyID = di.SupplyID " +
                " WHERE di.DeliveryID = b.DeliveryID) AS Items, " +
                "b.TotalAmount, b.Status, b.PaymentStatus " +
                filter +
                "ORDER BY b.DeliveryDate DESC, b.DeliveryID DESC LIMIT @take OFFSET @skip",
                ("@s", like), ("@status", status), ("@from", from), ("@to", to),
                ("@take", PagingState.PageSize), ("@skip", paging.Skip));

            lblPage.Text = paging.Describe();
            btnPrev.Enabled = paging.HasPrevious;
            btnNext.Enabled = paging.HasNext;

            if (!dgvDeliveries.Columns.Contains("DeliveryID")) return;

            dgvDeliveries.Columns["DeliveryID"].Visible = false;
            dgvDeliveries.Columns["CustomerID"].Visible = false;
            dgvDeliveries.Columns["CustomerName"].HeaderText = "Customer";
            dgvDeliveries.Columns["DeliveryDate"].HeaderText = "Date";
            dgvDeliveries.Columns["GallonsRefilled"].HeaderText = "Refilled";
            dgvDeliveries.Columns["GallonsDelivered"].HeaderText = "Delivered";
            dgvDeliveries.Columns["PricePerGallon"].HeaderText = "Price";
            dgvDeliveries.Columns["PricePerGallon"].DefaultCellStyle.Format = "N2";
            dgvDeliveries.Columns["TotalAmount"].HeaderText = "Total";
            dgvDeliveries.Columns["TotalAmount"].DefaultCellStyle.Format = "N2";
            dgvDeliveries.Columns["PaymentStatus"].HeaderText = "Payment";
        }

        private void ResetForm()
        {
            selectedDeliveryId = 0;
            cboCustomer.SelectedIndex = -1;
            dtpDeliveryDate.Value = DateTime.Today;
            nudGallonsRefilled.Value = 0;
            nudGallonsDelivered.Value = 0;
            cboStatus.SelectedIndex = 0;

            currentItems.Clear();
            savedItemQuantities.Clear();
            cboSupplyItem.SelectedIndex = -1;
            nudSupplyQty.Value = 1;
            RefreshItemsGrid();

            dgvDeliveries.ClearSelection();
            SetEditMode(false, false);
            UpdateTotal();
        }

        private void RefreshItemsGrid()
        {
            dgvDeliveryItems.DataSource = null;
            dgvDeliveryItems.DataSource = new List<DeliveryItemLine>(currentItems);

            if (!dgvDeliveryItems.Columns.Contains("SupplyId")) return;

            dgvDeliveryItems.Columns["SupplyId"].Visible = false;
            dgvDeliveryItems.Columns["ItemName"].HeaderText = "Item";
            dgvDeliveryItems.Columns["Quantity"].HeaderText = "Qty";
            dgvDeliveryItems.Columns["Quantity"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            dgvDeliveryItems.Columns["Unit"].HeaderText = "Unit";
            dgvDeliveryItems.Columns["UnitPrice"].HeaderText = "Price";
            dgvDeliveryItems.Columns["UnitPrice"].DefaultCellStyle.Format = "N2";
            dgvDeliveryItems.Columns["UnitPrice"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            dgvDeliveryItems.Columns["Subtotal"].HeaderText = "Subtotal";
            dgvDeliveryItems.Columns["Subtotal"].DefaultCellStyle.Format = "N2";
            dgvDeliveryItems.Columns["Subtotal"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        // Save is for new deliveries. Update, Delete, and Mark as Delivered are for a selected one.
        private void SetEditMode(bool editing, bool isPending)
        {
            btnSave.Enabled = !editing;
            btnUpdate.Enabled = editing;
            btnDelete.Enabled = editing;
            btnMarkDelivered.Enabled = editing && isPending;
        }

        private void UpdateTotal()
        {
            decimal total = CalculateTotalDecimal();
            lblTotal.Text = "Total: \u20B1 " + total.ToString("N2");
        }

        private bool ValidateInput()
        {
            if (cboCustomer.SelectedIndex < 0)
            {
                Warn("Please select a customer.");
                cboCustomer.Focus();
                return false;
            }
            if (nudGallonsRefilled.Value <= 0)
            {
                Warn("Gallons refilled must be more than 0.");
                nudGallonsRefilled.Focus();
                return false;
            }
            if (nudGallonsDelivered.Value > nudGallonsRefilled.Value)
            {
                Warn("Gallons delivered cannot be more than gallons refilled.");
                nudGallonsDelivered.Focus();
                return false;
            }
            if (nudPrice.Value <= 0)
            {
                Warn("Price per gallon must be more than 0.");
                nudPrice.Focus();
                return false;
            }
            if (Convert.ToString(cboStatus.SelectedItem) == "Delivered" && nudGallonsDelivered.Value <= 0)
            {
                Warn("Enter the gallons delivered, or set the status to Pending.");
                nudGallonsDelivered.Focus();
                return false;
            }
            return true;
        }

        private static void Warn(string message)
        {
            MessageBox.Show(message, "Deliveries", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string ToDbDate(DateTime date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static object CurrentUserId()
        {
            return Session.IsLoggedIn ? (object)Session.UserID : null;
        }

        private decimal CalculateTotalDecimal()
        {
            decimal itemsTotal = 0m;
            foreach (DeliveryItemLine line in currentItems)
                itemsTotal += line.Subtotal;

            return Math.Round(nudGallonsRefilled.Value * nudPrice.Value + itemsTotal, 2);
        }

        private static bool SubtractLineStock(Db.DbTransaction tx, DeliveryItemLine line, out string error)
        {
            int changed = tx.Execute(
                "UPDATE Supplies SET CurrentStock = CurrentStock - @qty, UpdatedAt = datetime('now', 'localtime') " +
                "WHERE SupplyID = @id AND CurrentStock >= @qty",
                ("@qty", line.Quantity),
                ("@id", line.SupplyId));

            if (changed == 0)
            {
                error = "Not enough stock for " + line.ItemName + ".";
                return false;
            }

            error = null;
            return true;
        }

        private static void ReturnDeliveryStock(Db.DbTransaction tx, long deliveryId)
        {
            DataTable oldItems = tx.Query(
                "SELECT SupplyID, Quantity FROM DeliveryItems WHERE DeliveryID = @id",
                ("@id", deliveryId));

            foreach (DataRow row in oldItems.Rows)
            {
                tx.Execute(
                    "UPDATE Supplies SET CurrentStock = MIN(CurrentStock + @qty, 99999), " +
                    "UpdatedAt = datetime('now', 'localtime') WHERE SupplyID = @id",
                    ("@qty", Convert.ToInt32(row["Quantity"])),
                    ("@id", Convert.ToInt32(row["SupplyID"])));
            }
        }

        private void btnAddItem_Click(object sender, EventArgs e)
        {
            if (cboSupplyItem.SelectedIndex < 0 || cboSupplyItem.SelectedValue == null)
            {
                Warn("Please select a supply item.");
                cboSupplyItem.Focus();
                return;
            }

            int supplyId = Convert.ToInt32(cboSupplyItem.SelectedValue);
            int addQty = (int)nudSupplyQty.Value;

            DataTable table = Db.Query(
                "SELECT ItemName, Unit, Price, CurrentStock, IsActive FROM Supplies WHERE SupplyID = @id",
                ("@id", supplyId));
            if (table.Rows.Count == 0 || Convert.ToInt32(table.Rows[0]["IsActive"]) == 0)
            {
                Warn("This supply item is no longer available.");
                LoadSupplyChoices();
                return;
            }

            DataRow supply = table.Rows[0];
            string itemName = Convert.ToString(supply["ItemName"]);
            string unit = Convert.ToString(supply["Unit"]);
            decimal unitPrice = Math.Round(Convert.ToDecimal(supply["Price"]), 2);
            int currentStock = Convert.ToInt32(supply["CurrentStock"]);

            int savedQty = savedItemQuantities.TryGetValue(supplyId, out int held) ? held : 0;
            int available = currentStock + savedQty;

            DeliveryItemLine existing = currentItems.Find(x => x.SupplyId == supplyId);
            int newQty = (existing?.Quantity ?? 0) + addQty;

            if (newQty > available)
            {
                Warn("Only " + available + " " + itemName + " available.");
                nudSupplyQty.Focus();
                return;
            }

            if (existing != null)
            {
                existing.Quantity = newQty;
            }
            else
            {
                currentItems.Add(new DeliveryItemLine
                {
                    SupplyId = supplyId,
                    ItemName = itemName,
                    Quantity = addQty,
                    Unit = unit,
                    UnitPrice = unitPrice
                });
            }

            RefreshItemsGrid();
            UpdateTotal();
            nudSupplyQty.Value = 1;
        }

        private void btnRemoveItem_Click(object sender, EventArgs e)
        {
            if (dgvDeliveryItems.CurrentRow == null) return;

            int index = dgvDeliveryItems.CurrentRow.Index;
            if (index < 0 || index >= currentItems.Count) return;

            currentItems.RemoveAt(index);
            RefreshItemsGrid();
            UpdateTotal();
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            if (!ValidateInput()) return;

            decimal total = CalculateTotalDecimal();
            string error = null;

            bool saved = Db.RunInTransaction(tx =>
            {
                long deliveryId = tx.Insert(
                    "INSERT INTO Deliveries (CustomerID, DeliveryDate, GallonsRefilled, GallonsDelivered, " +
                    "PricePerGallon, TotalAmount, Status, CreatedBy) " +
                    "VALUES (@customer, @date, @refilled, @delivered, @price, @total, @status, @user)",
                    ("@customer", cboCustomer.SelectedValue),
                    ("@date", ToDbDate(dtpDeliveryDate.Value)),
                    ("@refilled", (int)nudGallonsRefilled.Value),
                    ("@delivered", (int)nudGallonsDelivered.Value),
                    ("@price", (double)nudPrice.Value),
                    ("@total", (double)total),
                    ("@status", Convert.ToString(cboStatus.SelectedItem)),
                    ("@user", CurrentUserId()));

                foreach (DeliveryItemLine line in currentItems)
                {
                    if (!SubtractLineStock(tx, line, out error))
                        return false;

                    tx.Execute(
                        "INSERT INTO DeliveryItems (DeliveryID, SupplyID, Quantity, UnitPrice) " +
                        "VALUES (@deliveryId, @supplyId, @qty, @price)",
                        ("@deliveryId", deliveryId),
                        ("@supplyId", line.SupplyId),
                        ("@qty", line.Quantity),
                        ("@price", (double)line.UnitPrice));
                }

                return true;
            });

            if (!saved)
            {
                Warn(error);
                LoadSupplyChoices();
                return;
            }

            paging.PageIndex = 0;   // a new delivery is the newest, so show the first page
            LoadDeliveries();
            LoadSupplyChoices();
            ResetForm();
            cboCustomer.Focus();
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedDeliveryId == 0 || !ValidateInput()) return;

            decimal total = CalculateTotalDecimal();
            string error = null;

            bool updated = Db.RunInTransaction(tx =>
            {
                decimal paid = Math.Round(Convert.ToDecimal(tx.Scalar(
                    "SELECT IFNULL(SUM(AmountPaid), 0) FROM Payments WHERE DeliveryID = @id",
                    ("@id", selectedDeliveryId))), 2);

                if (total < paid)
                {
                    error = "The new total (" + total.ToString("N2") +
                        ") cannot be lower than the amount already paid (" + paid.ToString("N2") + ").";
                    return false;
                }

                ReturnDeliveryStock(tx, selectedDeliveryId);

                tx.Execute("DELETE FROM DeliveryItems WHERE DeliveryID = @id", ("@id", selectedDeliveryId));

                tx.Execute(
                    "UPDATE Deliveries SET CustomerID = @customer, DeliveryDate = @date, " +
                    "GallonsRefilled = @refilled, GallonsDelivered = @delivered, PricePerGallon = @price, " +
                    "TotalAmount = @total, Status = @status WHERE DeliveryID = @id",
                    ("@customer", cboCustomer.SelectedValue),
                    ("@date", ToDbDate(dtpDeliveryDate.Value)),
                    ("@refilled", (int)nudGallonsRefilled.Value),
                    ("@delivered", (int)nudGallonsDelivered.Value),
                    ("@price", (double)nudPrice.Value),
                    ("@total", (double)total),
                    ("@status", Convert.ToString(cboStatus.SelectedItem)),
                    ("@id", selectedDeliveryId));

                foreach (DeliveryItemLine line in currentItems)
                {
                    if (!SubtractLineStock(tx, line, out error))
                        return false;

                    tx.Execute(
                        "INSERT INTO DeliveryItems (DeliveryID, SupplyID, Quantity, UnitPrice) " +
                        "VALUES (@deliveryId, @supplyId, @qty, @price)",
                        ("@deliveryId", selectedDeliveryId),
                        ("@supplyId", line.SupplyId),
                        ("@qty", line.Quantity),
                        ("@price", (double)line.UnitPrice));
                }

                return true;
            });

            if (!updated)
            {
                Warn(error);
                LoadSupplyChoices();
                return;
            }

            LoadDeliveries();
            LoadSupplyChoices();
            ResetForm();
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (selectedDeliveryId == 0) return;

            DialogResult confirm = MessageBox.Show(
                "Delete this delivery? Its payments will also be deleted and its items will go back to stock.",
                "Deliveries", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            Db.RunInTransaction(tx =>
            {
                ReturnDeliveryStock(tx, selectedDeliveryId);
                tx.Execute("DELETE FROM Deliveries WHERE DeliveryID = @id", ("@id", selectedDeliveryId));
            });

            LoadDeliveries();
            LoadSupplyChoices();
            ResetForm();
        }

        // Sets the delivery date to today. If no delivered count was entered, uses the refilled count.
        private void btnMarkDelivered_Click(object sender, EventArgs e)
        {
            if (selectedDeliveryId == 0) return;

            Db.Execute(
                "UPDATE Deliveries SET Status = 'Delivered', DeliveryDate = @today, " +
                "GallonsDelivered = CASE WHEN GallonsDelivered = 0 THEN GallonsRefilled ELSE GallonsDelivered END " +
                "WHERE DeliveryID = @id",
                ("@today", ToDbDate(DateTime.Today)),
                ("@id", selectedDeliveryId));

            LoadDeliveries();
            ResetForm();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ResetForm();
            cboCustomer.Focus();
        }

        private void nudTotal_ValueChanged(object sender, EventArgs e)
        {
            UpdateTotal();
        }

        // Search text, status, or period changed: go back to the first page of the new results.
        private void FilterChanged(object sender, EventArgs e)
        {
            if (isLoading) return;

            paging.PageIndex = 0;
            LoadDeliveries();
            ResetForm();
        }

        private void btnPrev_Click(object sender, EventArgs e)
        {
            if (!paging.HasPrevious) return;

            paging.PageIndex--;
            LoadDeliveries();
            ResetForm();
        }

        private void btnNext_Click(object sender, EventArgs e)
        {
            if (!paging.HasNext) return;

            paging.PageIndex++;
            LoadDeliveries();
            ResetForm();
        }

        private void dgvDeliveries_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            DataGridViewRow row = dgvDeliveries.Rows[e.RowIndex];
            selectedDeliveryId = Convert.ToInt32(row.Cells["DeliveryID"].Value);

            cboCustomer.SelectedValue = Convert.ToInt32(row.Cells["CustomerID"].Value);
            dtpDeliveryDate.Value = DateTime.ParseExact(
                Convert.ToString(row.Cells["DeliveryDate"].Value), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            nudGallonsRefilled.Value = Convert.ToDecimal(row.Cells["GallonsRefilled"].Value);
            nudGallonsDelivered.Value = Convert.ToDecimal(row.Cells["GallonsDelivered"].Value);
            nudPrice.Value = Convert.ToDecimal(row.Cells["PricePerGallon"].Value);

            string status = Convert.ToString(row.Cells["Status"].Value);
            cboStatus.SelectedItem = status;

            LoadSelectedDeliveryItems(selectedDeliveryId);
            SetEditMode(true, status == "Pending");
            UpdateTotal();

            if (cboCustomer.SelectedIndex < 0)
                Warn("This delivery belongs to a hidden customer. Pick a customer before updating it.");
        }

        private void LoadSelectedDeliveryItems(int deliveryId)
        {
            currentItems.Clear();
            savedItemQuantities.Clear();

            DataTable items = Db.Query(
                "SELECT di.SupplyID, s.ItemName, di.Quantity, s.Unit, di.UnitPrice " +
                "FROM DeliveryItems di " +
                "JOIN Supplies s ON s.SupplyID = di.SupplyID " +
                "WHERE di.DeliveryID = @id " +
                "ORDER BY s.ItemName",
                ("@id", deliveryId));

            foreach (DataRow row in items.Rows)
            {
                int supplyId = Convert.ToInt32(row["SupplyID"]);
                int quantity = Convert.ToInt32(row["Quantity"]);
                currentItems.Add(new DeliveryItemLine
                {
                    SupplyId = supplyId,
                    ItemName = Convert.ToString(row["ItemName"]),
                    Quantity = quantity,
                    Unit = Convert.ToString(row["Unit"]),
                    UnitPrice = Math.Round(Convert.ToDecimal(row["UnitPrice"]), 2)
                });
                savedItemQuantities[supplyId] = quantity;
            }

            cboSupplyItem.SelectedIndex = -1;
            nudSupplyQty.Value = 1;
            RefreshItemsGrid();
        }
    }
}