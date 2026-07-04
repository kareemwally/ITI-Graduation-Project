namespace BLL.DTOs.Admin
{
    public class UserManagementDto
    {
        public int UserId { get; set; }
        public string UserIdentifier { get; set; } = null!; // عشان يظهر زي السكرينة USR-201
        public string UserName { get; set; } = null!;
        public string FactoryName { get; set; } = null!; // المنشأة
        public string Email { get; set; } = null!;
       
        public bool IsSuspended { get; set; } // الحالة

        // --- الحقلين الجداد عشان نطابق السكرينة 100% ---
        public string StatusText { get; set; } = null!; // "نشط" أو "موقوف مؤقتاً"
        public string RegistrationDate { get; set; } = null!; // "تاريخ التسجيل"


    }
}
