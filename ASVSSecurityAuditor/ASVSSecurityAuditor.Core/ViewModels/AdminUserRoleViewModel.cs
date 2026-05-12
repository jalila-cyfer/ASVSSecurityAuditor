namespace ASVSSecurityAuditor.Core.ViewModels;

public class AdminUserRoleViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
    public bool IsCurrentUser { get; set; }
}
