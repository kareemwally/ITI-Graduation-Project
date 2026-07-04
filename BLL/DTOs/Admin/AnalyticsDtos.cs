using System.Collections.Generic;

namespace DTOs.Admin
{
    // --- 1. كلاسات شاشة مؤشرات الأداء (Charts & KPIs) ---
    public class PlatformAnalyticsDto
    {
        public KpiStatDto TotalRevenue { get; set; } = new();
        public KpiStatDto ActiveUsers { get; set; } = new();
        public KpiStatDto TotalTransactions { get; set; } = new();
        public KpiStatDto ActiveContracts { get; set; } = new();

        public List<MonthlyRevenueDto> MonthlyRevenueChart { get; set; } = new();
        public List<RevenueByCategoryDto> RevenueByCategoryChart { get; set; } = new();
    }

    public class KpiStatDto
    {
        public string ValueText { get; set; } = null!; // مثلا: 2,450,720 جم
        public string GrowthText { get; set; } = null!; // مثلا: +8% مقارنة بالشهر الماضي
        public bool IsPositive { get; set; } // عشان الفرونت يلونها أخضر أو أحمر
    }

    public class MonthlyRevenueDto
    {
        public string Month { get; set; } = null!; // يناير، فبراير، إلخ
        public decimal Revenue { get; set; }
    }

    public class RevenueByCategoryDto
    {
        public string CategoryName { get; set; } = null!;
        public double Percentage { get; set; }
    }

    // --- 2. كلاس شاشة تقارير المبيعات ---
    public class ReportItemDto
    {
        public string ReportName { get; set; } = null!;
        public string Period { get; set; } = null!;
        public string Formats { get; set; } = "PDF / EXCEL";
    }
}