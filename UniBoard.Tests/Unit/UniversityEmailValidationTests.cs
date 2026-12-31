using System.ComponentModel.DataAnnotations;
using UniBoard.Areas.Identity.Pages.Account;
using UniBoard.Models;

namespace UniBoard.Tests.Unit;

/// <summary>Task 28: Rejestracja tylko mailem uczelnianym (@student.po.edu.pl lub @po.edu.pl).</summary>
public class UniversityEmailValidationTests
{
    private static List<ValidationResult> Validate(object instance)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(instance, new ValidationContext(instance), results, validateAllProperties: true);
        return results;
    }

    [Theory]
    [InlineData("jan.kowalski@student.po.edu.pl", true)]
    [InlineData("JAN.KOWALSKI@STUDENT.PO.EDU.PL", true)]
    [InlineData("anna.nowak@po.edu.pl", true)]
    [InlineData("ANNA.NOWAK@PO.EDU.PL", true)]
    [InlineData("  jan@Student.Po.Edu.Pl  ", true)]
    [InlineData("jan@gmail.com", false)]
    [InlineData("admin@uniboard.local", false)]
    [InlineData("jan@fakepo.edu.pl", false)]
    [InlineData("jan@sub.student.po.edu.pl", false)]
    [InlineData("jan@student.po.edu.pl.evil.com", false)]
    [InlineData("@student.po.edu.pl", false)]
    [InlineData("jan@@po.edu.pl", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void IsUniversityEmail_ValidatesAllowedDomainsCaseInsensitively(string? email, bool expected)
    {
        Assert.Equal(expected, UniversityEmailAttribute.IsUniversityEmail(email));
    }

    [Theory]
    [InlineData("jan.kowalski@student.po.edu.pl")]
    [InlineData("JAN@PO.EDU.PL")]
    public void RegisterInputModel_AllowedUniversityEmail_PassesValidation(string email)
    {
        var input = new RegisterModel.InputModel
        {
            Email = email,
            Password = "Password1!",
            ConfirmPassword = "Password1!"
        };

        var errors = Validate(input);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("jan@gmail.com")]
    [InlineData("admin@uniboard.local")]
    [InlineData("jan@other.po.edu.pl")]
    public void RegisterInputModel_NonUniversityEmail_FailsWithPolishErrorMessage(string email)
    {
        var input = new RegisterModel.InputModel
        {
            Email = email,
            Password = "Password1!",
            ConfirmPassword = "Password1!"
        };

        var errors = Validate(input);

        var emailError = Assert.Single(errors, e => e.MemberNames.Contains(nameof(RegisterModel.InputModel.Email)));
        Assert.Equal(UniversityEmailAttribute.DefaultErrorMessage, emailError.ErrorMessage);
    }
}
