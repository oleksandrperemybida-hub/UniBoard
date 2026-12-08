namespace UniBoard.Services;

// Task 20: Zdjęcia w ogłoszeniach - zapis, kontrola i usuwanie plików zdjęć w wwwroot/uploads/announcements
public interface IAnnouncementImageStorage
{
    /// <summary>Sprawdza plik. Zwraca komunikat błędu albo null, gdy plik jest poprawny.</summary>
    Task<string?> ValidateAsync(IFormFile file, CancellationToken cancellationToken = default);

    /// <summary>Zapisuje plik pod losową nazwą i zwraca ścieżkę dla przeglądarki, np. /uploads/announcements/abc.jpg.</summary>
    Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default);

    /// <summary>Usuwa plik zdjęcia (jeśli istnieje). Ścieżki spoza folderu zdjęć są ignorowane.</summary>
    void Delete(string? imagePath);
}

public class AnnouncementImageStorage : IAnnouncementImageStorage
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB
    public const string WebFolder = "/uploads/announcements/";

    // Dozwolone rozszerzenia -> typ MIME; zawartość pliku sprawdzamy dodatkowo po sygnaturze (pierwsze bajty)
    private static readonly Dictionary<string, string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp"
    };

    private readonly string _folder;
    private readonly ILogger<AnnouncementImageStorage> _logger;

    public AnnouncementImageStorage(IWebHostEnvironment environment, ILogger<AnnouncementImageStorage> logger)
    {
        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        _folder = Path.Combine(webRoot, "uploads", "announcements");
        _logger = logger;
    }

    public async Task<string?> ValidateAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        if (file.Length == 0)
        {
            return "Wybrany plik jest pusty.";
        }

        if (file.Length > MaxFileSizeBytes)
        {
            return "Zdjęcie może mieć maksymalnie 5 MB.";
        }

        var extension = Path.GetExtension(file.FileName);
        if (!AllowedTypes.TryGetValue(extension, out var expectedMime))
        {
            return "Dozwolone formaty zdjęć: JPG, PNG, WEBP.";
        }

        if (!string.Equals(file.ContentType, expectedMime, StringComparison.OrdinalIgnoreCase))
        {
            return "Typ pliku nie zgadza się z rozszerzeniem.";
        }

        // Sygnatura pliku - plik .exe ze zmienioną nazwą na .jpg nie przejdzie
        var header = new byte[12];
        await using (var stream = file.OpenReadStream())
        {
            var read = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
            if (read < header.Length && expectedMime != "image/jpeg")
            {
                return "Plik nie jest poprawnym zdjęciem.";
            }
        }

        var signatureOk = expectedMime switch
        {
            "image/jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            "image/png" => header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            "image/webp" => header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };

        return signatureOk ? null : "Plik nie jest poprawnym zdjęciem.";
    }

    public async Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension == ".jpeg")
        {
            extension = ".jpg";
        }

        // Nazwa pliku od użytkownika nie trafia na dysk - zawsze losowa nazwa (GUID)
        var fileName = $"{Guid.NewGuid():N}{extension}";
        Directory.CreateDirectory(_folder);

        await using var target = new FileStream(Path.Combine(_folder, fileName), FileMode.CreateNew);
        await file.CopyToAsync(target, cancellationToken);

        return WebFolder + fileName;
    }

    public void Delete(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !imagePath.StartsWith(WebFolder, StringComparison.Ordinal))
        {
            return;
        }

        // GetFileName odcina ewentualne "../" - usuwamy tylko pliki z folderu zdjęć
        var fullPath = Path.Combine(_folder, Path.GetFileName(imagePath));
        try
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Nie udało się usunąć zdjęcia {Path}", fullPath);
        }
    }
}
