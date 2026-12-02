using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace UniBoard.Tests.Helpers;

/// <summary>Pomocnicze metody do testowania PageModel-i bez serwera WWW.</summary>
public static class PageModelHelpers
{
    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    /// <summary>
    /// Podłącza do PageModel kontekst HTTP z zalogowanym użytkownikiem (userId) albo anonimowym (null)
    /// oraz atrapę TempData.
    /// </summary>
    public static T Attach<T>(this T model, string? userId = null) where T : PageModel
    {
        var httpContext = new DefaultHttpContext();
        if (userId is not null)
        {
            var identity = new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "TestAuth");
            httpContext.User = new ClaimsPrincipal(identity);
        }

        model.PageContext = new PageContext { HttpContext = httpContext };
        model.TempData = new TempDataDictionary(httpContext, new StubTempDataProvider());
        return model;
    }

    /// <summary>
    /// Symuluje walidację [BindProperty], którą ASP.NET Core wykonuje przed wywołaniem handlera
    /// (przy bezpośrednim wywołaniu OnPostAsync w teście nikt jej nie uruchamia).
    /// </summary>
    public static void ValidateInto(this PageModel model, object input, string prefix = "Input")
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true);
        foreach (var result in results)
        {
            foreach (var member in result.MemberNames.DefaultIfEmpty(string.Empty))
            {
                model.ModelState.AddModelError($"{prefix}.{member}", result.ErrorMessage ?? "error");
            }
        }
    }
}
