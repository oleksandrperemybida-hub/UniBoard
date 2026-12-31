using System.ComponentModel.DataAnnotations;

namespace UniBoard.Models;

/// <summary>
/// Task 28: Waliduje, czy adres e-mail należy do dozwolonej domeny uczelnianej
/// (@student.po.edu.pl lub @po.edu.pl, bez rozróżniania wielkości liter).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class UniversityEmailAttribute : ValidationAttribute
{
    public const string DefaultErrorMessage =
        "Rejestracja jest możliwa tylko przy użyciu uczelnianego adresu e-mail (@student.po.edu.pl lub @po.edu.pl).";

    private static readonly string[] AllowedDomains =
    [
        "student.po.edu.pl",
        "po.edu.pl"
    ];

    public UniversityEmailAttribute() : base(DefaultErrorMessage)
    {
    }

    public static bool IsUniversityEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var trimmed = email.Trim();
        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 || atIndex != trimmed.LastIndexOf('@'))
        {
            return false;
        }

        var domain = trimmed[(atIndex + 1)..];
        return AllowedDomains.Any(allowed => string.Equals(domain, allowed, StringComparison.OrdinalIgnoreCase));
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
        {
            return ValidationResult.Success;
        }

        if (value is not string email || string.IsNullOrWhiteSpace(email))
        {
            return ValidationResult.Success;
        }

        if (IsUniversityEmail(email))
        {
            return ValidationResult.Success;
        }

        var memberNames = validationContext.MemberName is { Length: > 0 } memberName
            ? new[] { memberName }
            : null;

        return new ValidationResult(FormatErrorMessage(validationContext.DisplayName), memberNames);
    }
}
