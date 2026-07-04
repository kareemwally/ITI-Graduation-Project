namespace DTOs.Admin
{
    public class SystemLogDto
    {
        public int LogId { get; set; }
        public string AdminName { get; set; } = null!;
        public string Action { get; set; } = null!;
        public string TargetEntity { get; set; } = null!;
        public string IpAddress { get; set; } = null!;
        public string Time { get; set; } = null!; // عشان يظهر زي السكرينة [01:01:34]
    }
}