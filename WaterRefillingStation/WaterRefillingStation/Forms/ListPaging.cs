using System;
using System.Globalization;

namespace WaterRefillingStation.Forms
{
    // Keeps track of which page of a long list is showing. The screens ask the database for one page
    // at a time (LIMIT/OFFSET), so a list with thousands of rows stays fast.
    internal sealed class PagingState
    {
        public const int PageSize = 50;

        public int PageIndex { get; set; }
        public int TotalRows { get; set; }

        public int PageCount
        {
            get { return Math.Max(1, (int)Math.Ceiling(TotalRows / (double)PageSize)); }
        }

        public int Skip
        {
            get { return PageIndex * PageSize; }
        }

        public bool HasPrevious
        {
            get { return PageIndex > 0; }
        }

        public bool HasNext
        {
            get { return PageIndex + 1 < PageCount; }
        }

        // Call after TotalRows is known, so a page that no longer exists (for example after deleting the
        // last row of the last page) falls back to the last page that does.
        public void Clamp()
        {
            if (PageIndex >= PageCount) PageIndex = PageCount - 1;
            if (PageIndex < 0) PageIndex = 0;
        }

        public string Describe()
        {
            if (TotalRows == 0) return "No records";

            int first = Skip + 1;
            int last = Math.Min(Skip + PageSize, TotalRows);
            return "Page " + (PageIndex + 1) + " of " + PageCount + "  |  " +
                   first.ToString("N0", CultureInfo.CurrentCulture) + "-" +
                   last.ToString("N0", CultureInfo.CurrentCulture) + " of " +
                   TotalRows.ToString("N0", CultureInfo.CurrentCulture);
        }
    }

    // The choices in the "Period" drop-down on the Deliveries and Payments screens.
    internal static class DatePeriod
    {
        public static readonly string[] Choices =
        {
            "All dates", "Today", "Last 7 days", "This month", "Last 3 months"
        };

        // from/to are 'yyyy-MM-dd' text (how dates are stored), or "" for no limit on that side.
        public static void GetRange(string choice, out string from, out string to)
        {
            DateTime today = DateTime.Today;
            from = "";
            to = "";

            switch (choice)
            {
                case "Today":
                    from = Format(today);
                    to = Format(today);
                    break;
                case "Last 7 days":
                    from = Format(today.AddDays(-6));
                    to = Format(today);
                    break;
                case "This month":
                    from = Format(new DateTime(today.Year, today.Month, 1));
                    to = Format(today);
                    break;
                case "Last 3 months":
                    from = Format(today.AddMonths(-3));
                    to = Format(today);
                    break;
            }
        }

        private static string Format(DateTime date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}
