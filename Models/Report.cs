using System.ComponentModel.DataAnnotations;

namespace UniBoard.Models;

// Task 23: Zgłaszanie ogłoszeń - zgłoszenie ogłoszenia przez użytkownika (spam, oszustwo itp.)
public enum ReportReason
{
    [Display(Name = "Spam lub reklama")]
    Spam = 0,

    [Display(Name = "Oszustwo / podejrzana oferta")]
    Fraud = 1,

    [Display(Name = "Treść obraźliwa lub niezgodna z regulaminem")]
    Inappropriate = 2,

    [Display(Name = "Ogłoszenie nieaktualne")]
    Outdated = 3,

    [Display(Name = "Inny powód")]
    Other = 4
}

public class Report
{
    public int Id { get; set; }

    public int AnnouncementId { get; set; }
    public Announcement? Announcement { get; set; }

    public string ReporterId { get; set; } = "";
    public ApplicationUser? Reporter { get; set; }

    [Display(Name = "Powód")]
    public ReportReason Reason { get; set; }

    [Display(Name = "Komentarz")]
    [StringLength(500, ErrorMessage = "Komentarz może mieć maksymalnie 500 znaków")]
    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // false = nowe zgłoszenie, true = rozpatrzone przez administratora (odrzucone)
    public bool IsResolved { get; set; }
}

public static class ReportReasonExtensions
{
    // Polska nazwa powodu z atrybutu [Display] (do tabeli w panelu administratora)
    public static string GetDisplayName(this ReportReason reason)
    {
        var member = typeof(ReportReason).GetMember(reason.ToString()).FirstOrDefault();
        var display = member?.GetCustomAttributes(typeof(DisplayAttribute), false)
            .Cast<DisplayAttribute>()
            .FirstOrDefault();
        return display?.GetName() ?? reason.ToString();
    }
}
