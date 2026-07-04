using System.Collections.Generic;
namespace DTOs.Admin
{
    public class DashboardStatsDto
    {
        // الكروت العلوية
        public decimal TotalTradingVolume { get; set; }
        public double VolumeGrowthPercentage { get; set; } // نسبة النمو (+14.2%)
        public int PendingCompanies { get; set; }
        public int TotalUsers { get; set; }
        public int OpenDisputes { get; set; }

        // القوائم السفلية
        public List<CategoryStatDto> CategoryStats { get; set; } = new();
        public List<RecentEventDto> RecentEvents { get; set; } = new();
    }

    public class CategoryStatDto
    {
        public string CategoryName { get; set; } = null!;
        public double Percentage { get; set; } // عشان نرسم الـ Progress bar
    }

    public class RecentEventDto
    {
        public string AdminName { get; set; } = null!;
        public string ActionDescription { get; set; } = null!; // مثلاً: "تعديل قائمة بوابات الدفع"
        public string TargetEntity { get; set; } = null!; // مثلاً: "فوري كاش"
        public string Time { get; set; } = null!; // مثلاً: "10:24"
    }


}
