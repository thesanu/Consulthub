namespace ConsultHub.Shared.Auth;

/// <summary>Platform roles shared by every service (used in JWT role claims from Round 2).</summary>
public static class Roles
{
    public const string Individual = "individual";
    public const string Student = "student";
    public const string Parent = "parent";
    public const string CollegeAdmin = "college_admin";
    public const string OrganizationAdmin = "organization_admin";
    public const string Expert = "expert";
    public const string SuperAdmin = "super_admin";

    public static readonly IReadOnlyList<string> All =
    [
        Individual, Student, Parent, CollegeAdmin, OrganizationAdmin, Expert, SuperAdmin
    ];

    /// <summary>Roles a person may pick for themselves at sign-up. Privileged roles are granted by admins/workflows.</summary>
    public static readonly IReadOnlyList<string> SelfServiceSignUp = [Individual, Student, Parent];
}
