namespace BilliardManager.Security;

public enum Role { Staff, Manager, Admin }

public enum Permission
{
    OperateTables,   // mở bàn, gọi món, thanh toán
    VoidInvoice,     // hủy hóa đơn
    ViewReports,
    ManageCatalog,   // bàn, sản phẩm
    ManageUsers
}

/// <summary>Bảng phân quyền duy nhất của hệ thống; mặc định là từ chối.</summary>
public static class Permissions
{
    public static bool Allows(Role role, Permission permission) => permission switch
    {
        Permission.OperateTables => role is Role.Staff or Role.Manager or Role.Admin,
        Permission.VoidInvoice or Permission.ViewReports or Permission.ManageCatalog
            => role is Role.Manager or Role.Admin,
        Permission.ManageUsers => role is Role.Admin,
        _ => false
    };
}
