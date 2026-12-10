using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using WaterRefillingStation.Database;

namespace WaterRefillingStation.Forms
{
    public partial class SuppliesForm : Form
    {
        private const int DefaultMinimumStock = 10;

        // 0 = no supply selected (adding a new one)
        private int selectedSupplyId = 0;
        private bool selectedIsActive = true;

        public SuppliesForm()
        {
            InitializeComponent();
        }

        private void SuppliesForm_Load(object sender, EventArgs e)
        {
            LoadSupplies();
            ResetForm();
        }

        private void LoadSupplies()
        {
            string like = "%" + txtSearch.Text.Trim() + "%";

            dgvSupplies.DataSource = Db.Query(
                "SELECT SupplyID, ItemName, Unit, Price, CurrentStock, MinimumStock, IsActive, " +
                "CASE " +
                "    WHEN IsActive = 0 THEN 'Hidden' " +
                "    WHEN CurrentStock <= MinimumStock THEN 'Low' " +
                "    ELSE 'OK' " +
                "END AS Status " +
                "FROM Supplies " +
                "WHERE (ItemName LIKE @s OR IFNULL(Unit, '') LIKE @s) " +
                "AND (@showHidden = 1 OR IsActive = 1) " +
                "AND (@lowOnly = 0 OR (IsActive = 1 AND CurrentStock <= MinimumStock)) " +
                "ORDER BY ItemName",
                ("@s", like),
                ("@showHidden", chkShowHidden.Checked ? 1 : 0),
                ("@lowOnly", chkLowOnly.Checked ? 1 : 0));

            if (!dgvSupplies.Columns.Contains("SupplyID")) return;

            dgvSupplies.Columns["SupplyID"].Visible = false;
            dgvSupplies.Columns["IsActive"].Visible = false;
            dgvSupplies.Columns["ItemName"].HeaderText = "Item";
            dgvSupplies.Columns["Price"].DefaultCellStyle.Format = "N2";
            dgvSupplies.Columns["CurrentStock"].HeaderText = "In Stock";
            dgvSupplies.Columns["MinimumStock"].HeaderText = "Minimum";
        }

        private void ResetForm()
        {
            selectedSupplyId = 0;
            selectedIsActive = true;
            txtItemName.Clear();
            txtUnit.Clear();
            nudPrice.Value = 0;
            nudCurrentStock.Value = 0;
            nudMinimumStock.Value = DefaultMinimumStock;
            dgvSupplies.ClearSelection();
            SetEditMode(false, true);
        }

        // Save is for new supplies. Update, Delete, and Hide/Show are for a selected supply.
        private void SetEditMode(bool editing, bool isActive)
        {
            btnSave.Enabled = !editing;
            btnUpdate.Enabled = editing;
            btnDelete.Enabled = editing;
            btnToggleHide.Enabled = editing;
            btnToggleHide.Text = isActive ? "Hide" : "Show";
        }

        private bool ValidateInput()
        {
            if (txtItemName.Text.Trim().Length == 0)
            {
                Warn("Please enter the item name.");
                txtItemName.Focus();
                return false;
            }

            string unit = txtUnit.Text.Trim();
            if (unit.Length > 0 && IsOnlyNumbers(unit))
            {
                Warn("Unit should be a word, like pcs or box.");
                txtUnit.Focus();
                return false;
            }

            object existingActive = Db.Scalar(
                "SELECT IsActive FROM Supplies WHERE ItemName = @name COLLATE NOCASE AND SupplyID <> @id",
                ("@name", txtItemName.Text.Trim()), ("@id", selectedSupplyId));
            if (existingActive != null)
            {
                bool hidden = Convert.ToInt32(existingActive) == 0;
                Warn(hidden
                    ? "That item already exists. Tick 'Show hidden' to find it."
                    : "That item already exists.");
                txtItemName.Focus();
                return false;
            }

            return true;
        }

        private static bool IsOnlyNumbers(string value)
        {
            return value.All(c => char.IsDigit(c) || char.IsWhiteSpace(c)) ||
                decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _);
        }

        private static void Warn(string message)
        {
            MessageBox.Show(message, "Supplies", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string NullIfEmpty(string text)
        {
            text = text.Trim();
            return text.Length == 0 ? null : text;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            if (!ValidateInput()) return;

            Db.Execute(
                "INSERT INTO Supplies (ItemName, Unit, Price, CurrentStock, MinimumStock) " +
                "VALUES (@name, @unit, @price, @stock, @minimum)",
                ("@name", txtItemName.Text.Trim()),
                ("@unit", NullIfEmpty(txtUnit.Text)),
                ("@price", (double)nudPrice.Value),
                ("@stock", (int)nudCurrentStock.Value),
                ("@minimum", (int)nudMinimumStock.Value));

            LoadSupplies();
            ResetForm();
            txtItemName.Focus();
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedSupplyId == 0 || !ValidateInput()) return;

            Db.Execute(
                "UPDATE Supplies SET ItemName = @name, Unit = @unit, Price = @price, CurrentStock = @stock, " +
                "MinimumStock = @minimum, UpdatedAt = datetime('now', 'localtime') WHERE SupplyID = @id",
                ("@name", txtItemName.Text.Trim()),
                ("@unit", NullIfEmpty(txtUnit.Text)),
                ("@price", (double)nudPrice.Value),
                ("@stock", (int)nudCurrentStock.Value),
                ("@minimum", (int)nudMinimumStock.Value),
                ("@id", selectedSupplyId));

            LoadSupplies();
            ResetForm();
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (selectedSupplyId == 0) return;

            long usedCount = Convert.ToInt64(Db.Scalar(
                "SELECT COUNT(*) FROM DeliveryItems WHERE SupplyID = @id",
                ("@id", selectedSupplyId)));
            if (usedCount > 0)
            {
                Warn("This item is used in " + usedCount + " " +
                    (usedCount == 1 ? "delivery" : "deliveries") +
                    ", so it cannot be deleted. You can hide it instead.");
                return;
            }

            DialogResult confirm = MessageBox.Show(
                "Delete this supply item?", "Supplies",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            Db.Execute("DELETE FROM Supplies WHERE SupplyID = @id", ("@id", selectedSupplyId));

            LoadSupplies();
            ResetForm();
        }

        private void btnToggleHide_Click(object sender, EventArgs e)
        {
            if (selectedSupplyId == 0) return;

            int nextActive = selectedIsActive ? 0 : 1;
            Db.Execute(
                "UPDATE Supplies SET IsActive = @active, UpdatedAt = datetime('now', 'localtime') WHERE SupplyID = @id",
                ("@active", nextActive),
                ("@id", selectedSupplyId));

            LoadSupplies();
            ResetForm();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ResetForm();
            txtItemName.Focus();
        }

        private void FilterChanged(object sender, EventArgs e)
        {
            LoadSupplies();
            ResetForm();
        }

        // Low-stock items are shown in red; hidden items are shown in grey.
        private void dgvSupplies_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !dgvSupplies.Columns.Contains("Status")) return;

            string status = Convert.ToString(dgvSupplies.Rows[e.RowIndex].Cells["Status"].Value);
            if (status == "Hidden")
            {
                e.CellStyle.ForeColor = SystemColors.GrayText;
                e.CellStyle.BackColor = Color.WhiteSmoke;
            }
            else if (status == "Low")
            {
                e.CellStyle.ForeColor = Color.DarkRed;
                e.CellStyle.BackColor = Color.MistyRose;
            }
        }

        private void dgvSupplies_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            DataGridViewRow row = dgvSupplies.Rows[e.RowIndex];
            selectedSupplyId = Convert.ToInt32(row.Cells["SupplyID"].Value);
            selectedIsActive = Convert.ToInt32(row.Cells["IsActive"].Value) == 1;
            txtItemName.Text = Convert.ToString(row.Cells["ItemName"].Value);
            txtUnit.Text = Convert.ToString(row.Cells["Unit"].Value);
            nudPrice.Value = Convert.ToDecimal(row.Cells["Price"].Value);
            nudCurrentStock.Value = Convert.ToDecimal(row.Cells["CurrentStock"].Value);
            nudMinimumStock.Value = Convert.ToDecimal(row.Cells["MinimumStock"].Value);
            SetEditMode(true, selectedIsActive);
        }
    }
}