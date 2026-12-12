using System;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Windows.Forms;
using WaterRefillingStation.Database;

namespace WaterRefillingStation.Forms
{
    // Everything printed on one payment receipt.
    internal sealed class ReceiptData
    {
        public string ReceiptNo;
        public string PaymentDate;
        public string CustomerCode;
        public string CustomerName;
        public bool IsAnonymous;
        public string DeliveryDate;
        public int GallonsRefilled;
        public int GallonsDelivered;
        public string Items;
        public decimal DeliveryTotal;
        public decimal PaidBefore;
        public decimal ThisPayment;
        public decimal BalanceAfter;
        public string ReceivedBy;
    }

    // Builds and shows a payment receipt in the standard Windows print preview.
    // From there the user can print it, or choose "Microsoft Print to PDF" to save it as a file.
    internal static class ReceiptPrinter
    {
        private const string StationName = "WATER REFILLING STATION";
        private const float ReceiptWidth = 310f;   // hundredths of an inch (3.1 inches)
        private const string Peso = "\u20B1";

        public static void Show(IWin32Window owner, long paymentId)
        {
            ReceiptData data = Load(paymentId);
            if (data == null)
            {
                MessageBox.Show("That payment could not be found.", "Receipt",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                using (var doc = new PrintDocument())
                {
                    doc.DocumentName = "Receipt " + data.ReceiptNo;
                    doc.PrintPage += (sender, e) =>
                    {
                        // A printed page is measured in hundredths of an inch, and so is MarginBounds.
                        System.Drawing.Drawing2D.GraphicsState state = e.Graphics.Save();
                        e.Graphics.TranslateTransform(e.MarginBounds.Left, e.MarginBounds.Top);
                        Draw(e.Graphics, data, ReceiptWidth);
                        e.Graphics.Restore(state);
                        e.HasMorePages = false;
                    };

                    using (var preview = new PrintPreviewDialog())
                    {
                        preview.Document = doc;
                        preview.Text = "Receipt " + data.ReceiptNo;
                        preview.StartPosition = FormStartPosition.CenterParent;
                        preview.Size = new Size(560, 780);
                        preview.UseAntiAlias = true;
                        preview.ShowDialog(owner);
                    }
                }
            }
            catch (InvalidPrinterException)
            {
                MessageBox.Show(
                    "No printer was found on this computer.\n\n" +
                    "Install a printer, or add the \"Microsoft Print to PDF\" printer in Windows to save the receipt as a PDF file.",
                    "Receipt", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        // The balance is worked out up to and including this payment (oldest payments first), so a
        // receipt printed later still shows what it showed on the day.
        internal static ReceiptData Load(long paymentId)
        {
            DataTable table = Db.Query(
                "SELECT p.PaymentID, p.PaymentDate, p.AmountPaid, c.Code, c.FullName, " +
                "d.DeliveryDate, d.GallonsRefilled, d.GallonsDelivered, d.TotalAmount, " +
                "u.FullName AS ReceivedBy, " +
                "(SELECT IFNULL(SUM(p2.AmountPaid), 0) FROM Payments p2 " +
                " WHERE p2.DeliveryID = p.DeliveryID " +
                " AND (p2.PaymentDate < p.PaymentDate OR (p2.PaymentDate = p.PaymentDate AND p2.PaymentID < p.PaymentID))) AS PaidBefore, " +
                "(SELECT group_concat(s.ItemName || ' x' || di.Quantity, ', ') " +
                " FROM DeliveryItems di JOIN Supplies s ON s.SupplyID = di.SupplyID " +
                " WHERE di.DeliveryID = p.DeliveryID) AS Items " +
                "FROM Payments p " +
                "JOIN Deliveries d ON d.DeliveryID = p.DeliveryID " +
                "JOIN Customers c ON c.CustomerID = d.CustomerID " +
                "LEFT JOIN Users u ON u.UserID = p.ReceivedBy " +
                "WHERE p.PaymentID = @id",
                ("@id", paymentId));

            if (table.Rows.Count == 0) return null;

            DataRow row = table.Rows[0];
            string code = Convert.ToString(row["Code"]);
            string name = Convert.ToString(row["FullName"]);

            var data = new ReceiptData();
            data.ReceiptNo = "PR-" + Convert.ToInt64(row["PaymentID"]).ToString("D6", CultureInfo.InvariantCulture);
            data.PaymentDate = Convert.ToString(row["PaymentDate"]);
            data.CustomerCode = code;
            data.CustomerName = name;
            data.IsAnonymous = string.IsNullOrWhiteSpace(code) || string.Equals(name, code, StringComparison.OrdinalIgnoreCase);
            data.DeliveryDate = Convert.ToString(row["DeliveryDate"]);
            data.GallonsRefilled = Convert.ToInt32(row["GallonsRefilled"]);
            data.GallonsDelivered = Convert.ToInt32(row["GallonsDelivered"]);
            data.Items = row["Items"] == DBNull.Value ? "" : Convert.ToString(row["Items"]);
            data.DeliveryTotal = Math.Round(Convert.ToDecimal(row["TotalAmount"]), 2);
            data.PaidBefore = Math.Round(Convert.ToDecimal(row["PaidBefore"]), 2);
            data.ThisPayment = Math.Round(Convert.ToDecimal(row["AmountPaid"]), 2);
            data.BalanceAfter = Math.Max(0m, data.DeliveryTotal - data.PaidBefore - data.ThisPayment);
            data.ReceivedBy = row["ReceivedBy"] == DBNull.Value ? "" : Convert.ToString(row["ReceivedBy"]);
            return data;
        }

        private static string Money(decimal amount)
        {
            return Peso + " " + amount.ToString("N2", CultureInfo.InvariantCulture);
        }

        // Draws the receipt with its top-left corner at (0, 0). Sizes are in hundredths of an inch
        // (the unit of a printed page); fonts are in points as usual.
        internal static void Draw(Graphics g, ReceiptData d, float width)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            using (Font title = new Font("Segoe UI", 12f, FontStyle.Bold))
            using (Font sub = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (Font normal = new Font("Segoe UI", 8.5f))
            using (Font bold = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            using (Font big = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (Font small = new Font("Segoe UI", 7.5f))
            using (Pen line = new Pen(Color.Black, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
            using (StringFormat center = new StringFormat { Alignment = StringAlignment.Center })
            {
                float y = 0f;

                DrawCentered(g, StationName, title, width, center, ref y);
                DrawCentered(g, "PAYMENT RECEIPT", sub, width, center, ref y);
                y += 6f;
                DrawLine(g, line, width, ref y);

                DrawRow(g, "Receipt No.", d.ReceiptNo, normal, bold, width, ref y);
                DrawRow(g, "Payment date", d.PaymentDate, normal, normal, width, ref y);
                DrawRow(g, "Customer ID", d.CustomerCode, normal, bold, width, ref y);
                if (!d.IsAnonymous)
                    DrawRow(g, "Customer", d.CustomerName, normal, normal, width, ref y);
                DrawLine(g, line, width, ref y);

                DrawRow(g, "Delivery date", d.DeliveryDate, normal, normal, width, ref y);
                DrawRow(g, "Gallons", d.GallonsRefilled + " refilled / " + d.GallonsDelivered + " delivered", normal, normal, width, ref y);
                if (d.Items.Length > 0)
                    DrawRow(g, "Items", d.Items, normal, normal, width, ref y);
                DrawLine(g, line, width, ref y);

                DrawRow(g, "Delivery total", Money(d.DeliveryTotal), normal, normal, width, ref y);
                DrawRow(g, "Paid before", Money(d.PaidBefore), normal, normal, width, ref y);
                y += 4f;
                DrawRow(g, "THIS PAYMENT", Money(d.ThisPayment), bold, big, width, ref y);
                y += 4f;
                DrawRow(g, "Balance left", Money(d.BalanceAfter), bold, bold, width, ref y);
                DrawCentered(g, d.BalanceAfter <= 0m ? "PAID IN FULL" : "BALANCE REMAINING", sub, width, center, ref y);
                DrawLine(g, line, width, ref y);

                if (d.ReceivedBy.Length > 0)
                    DrawRow(g, "Received by", d.ReceivedBy, normal, normal, width, ref y);
                y += 8f;
                DrawCentered(g, "Thank you!", sub, width, center, ref y);
                DrawCentered(g, "Please keep this receipt.", small, width, center, ref y);
            }
        }

        private static void DrawCentered(Graphics g, string text, Font font, float width, StringFormat center, ref float y)
        {
            SizeF size = g.MeasureString(text, font, (int)width);
            g.DrawString(text, font, Brushes.Black, new RectangleF(0f, y, width, size.Height), center);
            y += size.Height + 2f;
        }

        private static void DrawLine(Graphics g, Pen pen, float width, ref float y)
        {
            y += 5f;
            g.DrawLine(pen, 0f, y, width, y);
            y += 8f;
        }

        // Label on the left (about 38% of the width), value on the right. Long values wrap.
        private static void DrawRow(Graphics g, string label, string value, Font labelFont, Font valueFont, float width, ref float y)
        {
            float labelWidth = width * 0.38f;
            float valueWidth = width - labelWidth;

            SizeF labelSize = g.MeasureString(label, labelFont, (int)labelWidth);
            SizeF valueSize = g.MeasureString(value, valueFont, (int)valueWidth);
            float height = Math.Max(labelSize.Height, valueSize.Height);

            using (StringFormat right = new StringFormat { Alignment = StringAlignment.Far })
            {
                g.DrawString(label, labelFont, Brushes.Black, new RectangleF(0f, y, labelWidth, height));
                g.DrawString(value, valueFont, Brushes.Black, new RectangleF(labelWidth, y, valueWidth, height), right);
            }
            y += height + 2f;
        }
    }
}
