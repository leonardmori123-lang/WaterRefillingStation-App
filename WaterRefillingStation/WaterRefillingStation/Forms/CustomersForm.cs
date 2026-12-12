using System;
using System.Windows.Forms;
using WaterRefillingStation.Database;

namespace WaterRefillingStation.Forms
{
    public partial class CustomersForm : Form
    {
        // 0 = no customer selected (adding a new one)
        private int selectedCustomerId = 0;

        private const string DefaultHint =
            "Leave the name blank to keep the customer anonymous. Every customer gets an ID (like C-0007) " +
            "that is used on deliveries, payments and receipts.";

        public CustomersForm()
        {
            InitializeComponent();
            Theme.Apply(this);
        }

        private void CustomersForm_Load(object sender, EventArgs e)
        {
            LoadCustomers();
            ResetForm();
        }

        private void LoadCustomers()
        {
            string like = "%" + txtSearch.Text.Trim() + "%";

            // An anonymous customer is stored with FullName = Code, so the Name column is shown empty for them.
            dgvCustomers.DataSource = Db.Query(
                "SELECT c.CustomerID, c.Code, " +
                "CASE WHEN c.FullName = c.Code THEN '' ELSE c.FullName END AS FullName, " +
                "c.Address, c.Contact FROM Customers c " +
                "WHERE c.IsActive = 1 AND (c.Code LIKE @s OR c.FullName LIKE @s OR c.Address LIKE @s OR c.Contact LIKE @s) " +
                "ORDER BY CASE WHEN c.FullName = c.Code THEN 1 ELSE 0 END, c.FullName",
                ("@s", like));

            if (dgvCustomers.Columns.Contains("CustomerID"))
            {
                dgvCustomers.Columns["CustomerID"].Visible = false;
                dgvCustomers.Columns["Code"].HeaderText = "Customer ID";
                dgvCustomers.Columns["FullName"].HeaderText = "Name";
            }
        }

        private void ResetForm()
        {
            selectedCustomerId = 0;
            txtFullName.Clear();
            txtAddress.Clear();
            txtContact.Clear();
            lblHint.Text = DefaultHint;
            dgvCustomers.ClearSelection();
            SetEditMode(false);
        }

        // Save is for new customers. Update and Delete are for a selected customer.
        private void SetEditMode(bool editing)
        {
            btnSave.Enabled = !editing;
            btnUpdate.Enabled = editing;
            btnDelete.Enabled = editing;
        }

        private bool ValidateInput()
        {
            // The name is optional: a customer without a name is anonymous and is known by the customer ID.
            if (txtAddress.Text.Trim().Length == 0)
            {
                Warn("Please enter the customer's address.");
                txtAddress.Focus();
                return false;
            }

            // Same name and same contact number as another active customer is a duplicate.
            // Anonymous customers (no name) are never duplicates of each other.
            if (txtFullName.Text.Trim().Length == 0) return true;

            long duplicates = Convert.ToInt64(Db.Scalar(
                "SELECT COUNT(*) FROM Customers WHERE IsActive = 1 AND CustomerID <> @id " +
                "AND FullName = @name COLLATE NOCASE " +
                "AND REPLACE(REPLACE(REPLACE(REPLACE(IFNULL(Contact, ''), ' ', ''), '-', ''), '(', ''), ')', '') = @contact",
                ("@id", selectedCustomerId),
                ("@name", txtFullName.Text.Trim()),
                ("@contact", NormalizeContact(txtContact.Text))));
            if (duplicates > 0)
            {
                Warn("A customer with the same name and contact number already exists.");
                txtFullName.Focus();
                return false;
            }

            return true;
        }

        // Spaces, dashes, and brackets are ignored, so 0917 000 1111 and 09170001111 count as the same number.
        private static string NormalizeContact(string contact)
        {
            return contact.Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "");
        }

        private static void Warn(string message)
        {
            MessageBox.Show(message, "Customers", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string NullIfEmpty(string text)
        {
            text = text.Trim();
            return text.Length == 0 ? null : text;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            if (!ValidateInput()) return;

            // The database gives the new customer an ID (see trg_customers_code). An empty name means anonymous.
            long newId = Db.Insert(
                "INSERT INTO Customers (FullName, Address, Contact) VALUES (@name, @address, @contact)",
                ("@name", txtFullName.Text.Trim()),
                ("@address", txtAddress.Text.Trim()),
                ("@contact", NullIfEmpty(txtContact.Text)));

            string code = Convert.ToString(Db.Scalar(
                "SELECT Code FROM Customers WHERE CustomerID = @id", ("@id", newId)));

            LoadCustomers();
            ResetForm();

            MessageBox.Show("Customer saved.\n\nCustomer ID: " + code,
                "Customers", MessageBoxButtons.OK, MessageBoxIcon.Information);
            txtFullName.Focus();
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedCustomerId == 0 || !ValidateInput()) return;

            Db.Execute(
                "UPDATE Customers SET FullName = CASE WHEN @name = '' THEN Code ELSE @name END, " +
                "Address = @address, Contact = @contact " +
                "WHERE CustomerID = @id",
                ("@name", txtFullName.Text.Trim()),
                ("@address", txtAddress.Text.Trim()),
                ("@contact", NullIfEmpty(txtContact.Text)),
                ("@id", selectedCustomerId));

            LoadCustomers();
            ResetForm();
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (selectedCustomerId == 0) return;

            long pending = Convert.ToInt64(Db.Scalar(
                "SELECT COUNT(*) FROM Deliveries WHERE CustomerID = @id AND Status = 'Pending'",
                ("@id", selectedCustomerId)));
            if (pending > 0)
            {
                MessageBox.Show(
                    "This customer still has " + pending + " pending " +
                    (pending == 1 ? "delivery" : "deliveries") + ", so they cannot be deleted.\n\n" +
                    "Mark the deliveries as delivered, or delete them, first.",
                    "Customers", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult confirm = MessageBox.Show(
                "Delete this customer?", "Customers",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            long deliveries = Convert.ToInt64(Db.Scalar(
                "SELECT COUNT(*) FROM Deliveries WHERE CustomerID = @id",
                ("@id", selectedCustomerId)));

            if (deliveries == 0)
            {
                Db.Execute("DELETE FROM Customers WHERE CustomerID = @id", ("@id", selectedCustomerId));
            }
            else
            {
                // Customers with delivery records are hidden, not deleted, to keep the records.
                Db.Execute("UPDATE Customers SET IsActive = 0 WHERE CustomerID = @id", ("@id", selectedCustomerId));
                MessageBox.Show(
                    "This customer has delivery records, so they were hidden instead of deleted.",
                    "Customers", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            LoadCustomers();
            ResetForm();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ResetForm();
            txtFullName.Focus();
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            LoadCustomers();
            ResetForm();
        }

        private void dgvCustomers_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            DataGridViewRow row = dgvCustomers.Rows[e.RowIndex];
            selectedCustomerId = Convert.ToInt32(row.Cells["CustomerID"].Value);
            txtFullName.Text = Convert.ToString(row.Cells["FullName"].Value);
            txtAddress.Text = Convert.ToString(row.Cells["Address"].Value);
            txtContact.Text = Convert.ToString(row.Cells["Contact"].Value);
            lblHint.Text = "Customer ID: " + Convert.ToString(row.Cells["Code"].Value) +
                           ". Clear the name and click Update to make this customer anonymous.";
            SetEditMode(true);
        }
    }
}