using System;
using System.Globalization;
using System.Windows.Forms;
using WaterRefillingStation.Database;
using WaterRefillingStation.Security;

namespace WaterRefillingStation.Forms
{
    public partial class PaymentsForm : Form
    {
        // 0 = no payment selected (adding a new one)
        private int selectedPaymentId = 0;

        private long editingDeliveryId = 0;
        private decimal editingAmount = 0m;

        private bool suppressEvents = true;

        // Long lists are shown one page at a time.
        private readonly PagingState paging = new PagingState();

        private const string NewPaymentHint =
            "Pick a customer and delivery. Amount Due is what is still unpaid. " +
            "Type the amount paid now.";

        public PaymentsForm()
        {
            InitializeComponent();
            Theme.Apply(this);
        }

        private void PaymentsForm_Load(object sender, EventArgs e)
        {
            LoadCustomers();

            // suppressEvents is still true here, so choosing the first period does not reload the list yet.
            cboPeriod.Items.AddRange(DatePeriod.Choices);
            cboPeriod.SelectedIndex = 0;

            LoadPayments();
            ResetForm();

            if (cboCustomer.Items.Count == 0)
                MessageBox.Show("There are no customers yet. Please add a customer first.",
                    "Payments", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // Includes hidden customers who have deliveries, so their balances can still be paid.
        private void LoadCustomers()
        {
            cboCustomer.DisplayMember = "FullName";
            cboCustomer.ValueMember = "CustomerID";
            cboCustomer.DataSource = Db.Query(
                "SELECT CustomerID, FullName FROM Customers " +
                "WHERE IsActive = 1 OR CustomerID IN (SELECT CustomerID FROM Deliveries) " +
                "ORDER BY FullName");
            cboCustomer.SelectedIndex = -1;
        }

        // Shows one page of payments (newest first). The search box matches the customer's name or ID,
        // the delivery date, or the payment date. The period drop-down limits the payment date.
        private void LoadPayments()
        {
            string like = "%" + txtSearch.Text.Trim() + "%";
            string from;
            string to;
            DatePeriod.GetRange(Convert.ToString(cboPeriod.SelectedItem), out from, out to);

            const string filter =
                "FROM Payments p " +
                "JOIN vw_DeliveryBalance b ON b.DeliveryID = p.DeliveryID " +
                "LEFT JOIN Users u ON u.UserID = p.ReceivedBy " +
                "WHERE (b.CustomerName LIKE @s OR b.CustomerCode LIKE @s OR b.DeliveryDate LIKE @s OR p.PaymentDate LIKE @s) " +
                "AND (@from = '' OR p.PaymentDate >= @from) AND (@to = '' OR p.PaymentDate <= @to) ";

            paging.TotalRows = Convert.ToInt32(Db.Scalar(
                "SELECT COUNT(*) " + filter,
                ("@s", like), ("@from", from), ("@to", to)));
            paging.Clamp();

            dgvPayments.DataSource = Db.Query(
                "SELECT p.PaymentID, p.DeliveryID, b.CustomerID, " +
                "'PR-' || printf('%06d', p.PaymentID) AS ReceiptNo, " +
                "b.CustomerName, b.DeliveryDate, " +
                "b.TotalAmount, p.AmountPaid, p.PaymentDate, b.Balance, b.PaymentStatus, " +
                "u.FullName AS ReceivedBy " +
                filter +
                "ORDER BY p.PaymentDate DESC, p.PaymentID DESC LIMIT @take OFFSET @skip",
                ("@s", like), ("@from", from), ("@to", to),
                ("@take", PagingState.PageSize), ("@skip", paging.Skip));

            UpdatePager();

            if (!dgvPayments.Columns.Contains("PaymentID")) return;

            dgvPayments.Columns["PaymentID"].Visible = false;
            dgvPayments.Columns["DeliveryID"].Visible = false;
            dgvPayments.Columns["CustomerID"].Visible = false;
            dgvPayments.Columns["ReceiptNo"].HeaderText = "Receipt No.";
            dgvPayments.Columns["CustomerName"].HeaderText = "Customer";
            dgvPayments.Columns["DeliveryDate"].HeaderText = "Delivery Date";
            dgvPayments.Columns["TotalAmount"].HeaderText = "Delivery Total";
            dgvPayments.Columns["TotalAmount"].DefaultCellStyle.Format = "N2";
            dgvPayments.Columns["AmountPaid"].HeaderText = "Paid";
            dgvPayments.Columns["AmountPaid"].DefaultCellStyle.Format = "N2";
            dgvPayments.Columns["PaymentDate"].HeaderText = "Payment Date";
            dgvPayments.Columns["Balance"].DefaultCellStyle.Format = "N2";
            dgvPayments.Columns["PaymentStatus"].HeaderText = "Status";
            dgvPayments.Columns["ReceivedBy"].HeaderText = "Received By";
        }

        private void UpdatePager()
        {
            lblPage.Text = paging.Describe();
            btnPrev.Enabled = paging.HasPrevious;
            btnNext.Enabled = paging.HasNext;
        }

        // Lists the customer's unpaid deliveries, oldest first.
        // includeDeliveryId keeps an already-paid delivery in the list when editing its payment.
        private void LoadDeliveryChoices(long customerId, long includeDeliveryId)
        {
            suppressEvents = true;

            cboDelivery.DisplayMember = "DisplayText";
            cboDelivery.ValueMember = "DeliveryID";
            cboDelivery.DataSource = Db.Query(
                "SELECT DeliveryID, " +
                "DeliveryDate || '  |  ' || GallonsRefilled || ' gal  |  Balance ' || printf('%.2f', Balance) AS DisplayText " +
                "FROM vw_DeliveryBalance " +
                "WHERE CustomerID = @customer AND (Balance > 0 OR DeliveryID = @include) " +
                "ORDER BY DeliveryDate, DeliveryID",
                ("@customer", customerId), ("@include", includeDeliveryId));

            if (includeDeliveryId > 0)
                cboDelivery.SelectedValue = includeDeliveryId;
            else
                cboDelivery.SelectedIndex = cboDelivery.Items.Count > 0 ? 0 : -1;

            suppressEvents = false;
        }

        private void ResetForm()
        {
            suppressEvents = true;

            selectedPaymentId = 0;
            editingDeliveryId = 0;
            editingAmount = 0m;

            cboCustomer.SelectedIndex = -1;
            cboDelivery.DataSource = null;
            dtpPaymentDate.Value = DateTime.Today;
            SetAmount(0m, 0m);
            lblHint.Text = NewPaymentHint;
            dgvPayments.ClearSelection();

            suppressEvents = false;
            SetEditMode(false);
        }

        // Save is for new payments. Update and Delete are for a selected payment.
        // The customer and delivery cannot be changed once a payment exists.
        private void SetEditMode(bool editing)
        {
            btnSave.Enabled = !editing;
            btnUpdate.Enabled = editing;
            btnDelete.Enabled = editing;
            btnReceipt.Enabled = editing;
            cboCustomer.Enabled = !editing;
            cboDelivery.Enabled = !editing;
        }

        // payable = the most that can be paid on the selected delivery.
        // The box's Maximum is left alone on purpose: the box would silently cap a typed amount,
        // so ValidateInput checks it against payable and shows a message instead.
        private void SetAmount(decimal payable, decimal value)
        {
            txtAmountDue.Text = "\u20B1 " + payable.ToString("N2");
            nudAmountPaid.Value = value;
        }

        private decimal GetPayable(long deliveryId)
        {
            object balance = Db.Scalar(
                "SELECT Balance FROM vw_DeliveryBalance WHERE DeliveryID = @id",
                ("@id", deliveryId));

            decimal payable = balance == null ? 0m : Math.Round(Convert.ToDecimal(balance), 2);
            if (selectedPaymentId > 0 && deliveryId == editingDeliveryId)
                payable += editingAmount;

            return Math.Max(payable, 0m);
        }

        // What is still unpaid on a delivery, after every payment saved so far.
        private decimal GetBalance(long deliveryId)
        {
            object balance = Db.Scalar(
                "SELECT Balance FROM vw_DeliveryBalance WHERE DeliveryID = @id",
                ("@id", deliveryId));

            return balance == null ? 0m : Math.Max(Math.Round(Convert.ToDecimal(balance), 2), 0m);
        }

        // For a new payment, Amount Due shows what is still unpaid and Amount Paid starts at 0,
        // so the staff types only what the customer pays now.
        private void ShowNewPaymentAmount()
        {
            if (cboDelivery.SelectedIndex < 0 || cboDelivery.SelectedValue == null)
            {
                SetAmount(0m, 0m);
                return;
            }

            SetAmount(GetBalance(Convert.ToInt64(cboDelivery.SelectedValue)), 0m);
        }

        // After a payment is saved: stay on the same customer, take the payment off the balance, put
        // Amount Paid back to 0, and drop the delivery from the list if it is now fully paid.
        private void ShowStateAfterPayment(long customerId, long deliveryId)
        {
            suppressEvents = true;
            selectedPaymentId = 0;
            editingDeliveryId = 0;
            editingAmount = 0m;
            dtpPaymentDate.Value = DateTime.Today;
            dgvPayments.ClearSelection();
            suppressEvents = false;
            SetEditMode(false);

            LoadDeliveryChoices(customerId, 0);

            if (cboDelivery.Items.Count == 0)
            {
                SetAmount(0m, 0m);
                lblHint.Text = "This customer has no more unpaid deliveries.";
                return;
            }

            suppressEvents = true;
            cboDelivery.SelectedValue = deliveryId;
            if (cboDelivery.SelectedIndex < 0) cboDelivery.SelectedIndex = 0;
            suppressEvents = false;

            ShowNewPaymentAmount();
            lblHint.Text = NewPaymentHint;
        }

        private void AskForReceipt(long paymentId)
        {
            DialogResult answer = MessageBox.Show(
                "Payment saved.\n\nPrint the receipt now?", "Payments",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);

            if (answer == DialogResult.Yes)
                ReceiptPrinter.Show(this, paymentId);
        }

        private bool ValidateInput()
        {
            if (cboCustomer.SelectedIndex < 0)
            {
                Warn("Please select a customer.");
                cboCustomer.Focus();
                return false;
            }
            if (cboDelivery.SelectedIndex < 0 || cboDelivery.SelectedValue == null)
            {
                Warn("This customer has no unpaid deliveries.");
                cboCustomer.Focus();
                return false;
            }
            if (nudAmountPaid.Value <= 0)
            {
                Warn("The payment amount must be more than 0.");
                nudAmountPaid.Focus();
                return false;
            }

            decimal payable = GetPayable(Convert.ToInt64(cboDelivery.SelectedValue));
            if (nudAmountPaid.Value > payable)
            {
                Warn(selectedPaymentId > 0
                    ? "This payment cannot be more than " + payable.ToString("N2") +
                      " (the balance plus this payment)."
                    : "The payment cannot be more than the balance (" + payable.ToString("N2") + ").");
                nudAmountPaid.Focus();
                return false;
            }

            return true;
        }

        private static void Warn(string message)
        {
            MessageBox.Show(message, "Payments", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string ToDbDate(DateTime date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static object CurrentUserId()
        {
            return Session.IsLoggedIn ? (object)Session.UserID : null;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            if (!ValidateInput()) return;

            long customerId = Convert.ToInt64(cboCustomer.SelectedValue);
            long deliveryId = Convert.ToInt64(cboDelivery.SelectedValue);

            long paymentId = Db.Insert(
                "INSERT INTO Payments (DeliveryID, AmountPaid, PaymentDate, ReceivedBy) " +
                "VALUES (@delivery, @amount, @date, @user)",
                ("@delivery", deliveryId),
                ("@amount", (double)nudAmountPaid.Value),
                ("@date", ToDbDate(dtpPaymentDate.Value)),
                ("@user", CurrentUserId()));

            LoadPayments();
            ShowStateAfterPayment(customerId, deliveryId);
            AskForReceipt(paymentId);
        }

        private void btnReceipt_Click(object sender, EventArgs e)
        {
            if (selectedPaymentId == 0) return;
            ReceiptPrinter.Show(this, selectedPaymentId);
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            if (selectedPaymentId == 0 || !ValidateInput()) return;

            Db.Execute(
                "UPDATE Payments SET AmountPaid = @amount, PaymentDate = @date WHERE PaymentID = @id",
                ("@amount", (double)nudAmountPaid.Value),
                ("@date", ToDbDate(dtpPaymentDate.Value)),
                ("@id", selectedPaymentId));

            LoadPayments();
            ResetForm();
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            if (selectedPaymentId == 0) return;

            DialogResult confirm = MessageBox.Show(
                "Delete this payment? The delivery's balance will go back up.", "Payments",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            Db.Execute("DELETE FROM Payments WHERE PaymentID = @id", ("@id", selectedPaymentId));

            LoadPayments();
            ResetForm();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ResetForm();
            cboCustomer.Focus();
        }

        // Search text or period changed: go back to the first page of the new results.
        private void FilterChanged(object sender, EventArgs e)
        {
            if (suppressEvents) return;

            paging.PageIndex = 0;
            LoadPayments();
            ResetForm();
        }

        private void btnPrev_Click(object sender, EventArgs e)
        {
            if (!paging.HasPrevious) return;

            paging.PageIndex--;
            LoadPayments();
            ResetForm();
        }

        private void btnNext_Click(object sender, EventArgs e)
        {
            if (!paging.HasNext) return;

            paging.PageIndex++;
            LoadPayments();
            ResetForm();
        }

        private void cboCustomer_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (suppressEvents) return;

            if (cboCustomer.SelectedIndex < 0 || cboCustomer.SelectedValue == null)
            {
                cboDelivery.DataSource = null;
                SetAmount(0m, 0m);
                return;
            }

            LoadDeliveryChoices(Convert.ToInt64(cboCustomer.SelectedValue), 0);
            ShowNewPaymentAmount();
        }

        private void cboDelivery_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (suppressEvents) return;
            ShowNewPaymentAmount();
        }

        private void dgvPayments_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            DataGridViewRow row = dgvPayments.Rows[e.RowIndex];
            long customerId = Convert.ToInt64(row.Cells["CustomerID"].Value);

            selectedPaymentId = Convert.ToInt32(row.Cells["PaymentID"].Value);
            editingDeliveryId = Convert.ToInt64(row.Cells["DeliveryID"].Value);
            editingAmount = Math.Round(Convert.ToDecimal(row.Cells["AmountPaid"].Value), 2);

            suppressEvents = true;
            cboCustomer.SelectedValue = customerId;
            suppressEvents = false;

            LoadDeliveryChoices(customerId, editingDeliveryId);

            dtpPaymentDate.Value = DateTime.ParseExact(
                Convert.ToString(row.Cells["PaymentDate"].Value), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            // Amount Due shows what is unpaid now. This payment is already part of what was paid, so it can
            // be changed to anything up to (balance + this payment).
            SetAmount(GetBalance(editingDeliveryId), editingAmount);
            lblHint.Text = "Editing receipt " + Convert.ToString(row.Cells["ReceiptNo"].Value) + ". " +
                           "Change the amount (up to " + GetPayable(editingDeliveryId).ToString("N2") +
                           ") or the date, then click Update. Delete removes a wrong payment.";
            SetEditMode(true);
        }
    }
}