using System.IO.Compression;
using ASVSSecurityAuditor.Core.DTOs;
using ASVSSecurityAuditor.Core.Interfaces;
using ASVSSecurityAuditor.Core.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASVSSecurityAuditor.Web.Controllers;

[Authorize]
public class CodeScanController : Controller
{
    private const int MaxUploadFiles = 50;
    private const long MaxUploadFileBytes = 5_000_000;
    private const long MaxZipFileBytes = 50_000_000;
    private const int MaxZipEntries = 500;
    private const long MaxZipEntryBytes = 1_000_000;
    private const long MaxZipTotalUncompressedBytes = 25_000_000;

    private static readonly string[] IgnoredRepositoryDirectories =
    {
        ".git", "bin", "obj", "node_modules", "packages", ".vs", ".idea", "dist", "build"
    };

    private readonly ICodeSecurityScannerService _scannerService;
    private readonly ICodeScanReportStore _reportStore;

    public CodeScanController(
        ICodeSecurityScannerService scannerService,
        ICodeScanReportStore reportStore)
    {
        _scannerService = scannerService;
        _reportStore = reportStore;
    }

    public IActionResult Index()
    {
        return View(CreateViewModel());
    }

    public async Task<IActionResult> Dashboard()
    {
        var latestReport = await _reportStore.GetLatestAsync();
        return View(latestReport);
    }

    public async Task<IActionResult> Details(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            TempData["Error"] = "Identifiant de rapport manquant.";
            return RedirectToAction(nameof(Dashboard));
        }

        var report = await _reportStore.GetByIdAsync(id);
        if (report == null)
        {
            TempData["Error"] = "Rapport de scan introuvable.";
            return RedirectToAction(nameof(Dashboard));
        }

        return View(report);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ScanUpload(List<IFormFile> files)
    {
        if (files.Count == 0)
        {
            TempData["Error"] = "Veuillez sélectionner au moins un fichier à analyser.";
            return RedirectToAction(nameof(Index));
        }

        if (files.Count > MaxUploadFiles)
        {
            TempData["Error"] = $"Veuillez limiter l'upload à {MaxUploadFiles} fichiers ou utiliser une archive .zip.";
            return RedirectToAction(nameof(Index));
        }

        var scanFiles = new List<CodeScanInputFile>();
        foreach (var file in files.Where(f => f.Length > 0))
        {
            var fileName = Path.GetFileName(file.FileName);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                continue;
            }

            var isZip = Path.GetExtension(fileName).Equals(".zip", StringComparison.OrdinalIgnoreCase);
            if (isZip)
            {
                if (file.Length > MaxZipFileBytes)
                {
                    TempData["Error"] = $"L'archive {fileName} dépasse la limite de 50 MB.";
                    return RedirectToAction(nameof(Index));
                }

                try
                {
                    await AddZipEntriesAsync(scanFiles, file);
                }
                catch (InvalidDataException ex)
                {
                    TempData["Error"] = ex.Message;
                    return RedirectToAction(nameof(Index));
                }

                continue;
            }

            if (file.Length > MaxUploadFileBytes)
            {
                TempData["Error"] = $"Le fichier {fileName} dépasse la limite de 5 MB.";
                return RedirectToAction(nameof(Index));
            }

            scanFiles.Add(new CodeScanInputFile
            {
                FilePath = fileName,
                Content = file.OpenReadStream()
            });
        }

        if (scanFiles.Count == 0)
        {
            TempData["Error"] = "Aucun fichier source pris en charge n'a été trouvé dans l'upload.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var report = await _scannerService.ScanFilesAsync(scanFiles, $"{scanFiles.Count} fichier(s) uploadé(s)");
            await _reportStore.SaveAsync(report);
            return View("Index", CreateViewModel(report: report));
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
        catch (HttpRequestException ex)
        {
            TempData["Error"] = $"L'analyse Gemini a échoué : {ex.Message}";
            return RedirectToAction(nameof(Index));
        }
    }

    private static CodeScanViewModel CreateViewModel(CodeScanReportDto? report = null)
    {
        return new CodeScanViewModel
        {
            Report = report
        };
    }

    private static async Task AddZipEntriesAsync(List<CodeScanInputFile> scanFiles, IFormFile zipFile)
    {
        if (!await HasZipSignature(zipFile))
        {
            throw new InvalidDataException("Le fichier ZIP est invalide ou corrompu.");
        }

        ZipArchive archive;
        try
        {
            archive = new ZipArchive(zipFile.OpenReadStream(), ZipArchiveMode.Read);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException("Le fichier ZIP est invalide ou corrompu.", ex);
        }

        using (archive)
        {
            var entryCount = 0;
            var totalUncompressedBytes = 0L;

            foreach (var entry in archive.Entries)
            {
                entryCount++;
                if (entryCount > MaxZipEntries)
                {
                    throw new InvalidDataException($"L'archive ZIP dépasse la limite de {MaxZipEntries} fichiers.");
                }

                if (string.IsNullOrWhiteSpace(entry.Name))
                {
                    continue;
                }

                if (!IsSafeZipEntryPath(entry.FullName))
                {
                    throw new InvalidDataException("L'archive ZIP contient un chemin non autorisé.");
                }

                if (IsIgnoredRepositoryEntry(entry))
                {
                    continue;
                }

                if (entry.Length > MaxZipEntryBytes)
                {
                    continue;
                }

                totalUncompressedBytes += entry.Length;
                if (totalUncompressedBytes > MaxZipTotalUncompressedBytes)
                {
                    throw new InvalidDataException("L'archive ZIP dépasse la limite de taille décompressée autorisée.");
                }

                var memory = new MemoryStream();
                await using (var entryStream = entry.Open())
                {
                    await entryStream.CopyToAsync(memory);
                }
                memory.Position = 0;

                scanFiles.Add(new CodeScanInputFile
                {
                    FilePath = entry.FullName.Replace('\\', '/').TrimStart('/'),
                    Content = memory
                });
            }
        }
    }

    private static async Task<bool> HasZipSignature(IFormFile zipFile)
    {
        var signature = new byte[4];
        await using var stream = zipFile.OpenReadStream();
        var bytesRead = await stream.ReadAsync(signature);

        if (bytesRead < signature.Length)
        {
            return false;
        }

        return signature[0] == 0x50
            && signature[1] == 0x4B
            && ((signature[2] == 0x03 && signature[3] == 0x04)
                || (signature[2] == 0x05 && signature[3] == 0x06)
                || (signature[2] == 0x07 && signature[3] == 0x08));
    }

    private static bool IsSafeZipEntryPath(string entryPath)
    {
        var normalized = entryPath.Replace('\\', '/');
        if (Path.IsPathRooted(normalized) || normalized.Contains(':'))
        {
            return false;
        }

        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 0 && segments.All(segment => segment != "." && segment != "..");
    }

    private static bool IsIgnoredRepositoryEntry(ZipArchiveEntry entry)
    {
        var segments = entry.FullName.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
        return segments.Any(segment => IgnoredRepositoryDirectories.Contains(segment, StringComparer.OrdinalIgnoreCase));
    }
}
