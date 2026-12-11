using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using FileServer.Data;
using FileServer.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace FileServer.Services;

/// <summary>
/// 이미지에 동봉된 영정 기본 장식 PNG(투명 배경)를 스토리지와 filemetadatas 에 멱등 반영한다.
/// 관리자가 삭제한(is_deleted = true) 항목은 되살리지 않는다.
/// </summary>
public static class DecorationAssetSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private sealed record SeedItem(
        Guid FileId,
        string File,
        long Size);

    /// <summary>이미지에 동봉된 기본 장식 파일 경로를 반환한다. 경로 조작을 막기 위해 파일명만 허용한다.</summary>
    public static string? TryResolveBundledPath(string? originalName)
    {
        if (string.IsNullOrWhiteSpace(originalName))
        {
            return null;
        }

        var safeName = Path.GetFileName(originalName);
        if (!string.Equals(safeName, originalName, StringComparison.Ordinal))
        {
            return null;
        }

        var candidate = Path.Combine(AppContext.BaseDirectory, "SeedAssets", "decorations", safeName);
        return File.Exists(candidate) ? candidate : null;
    }

    public static async Task SeedAsync(IServiceProvider services)
    {
        var seedDir = Path.Combine(AppContext.BaseDirectory, "SeedAssets", "decorations");
        var manifestPath = Path.Combine(seedDir, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            return;
        }

        List<SeedItem>? items;
        try
        {
            var json = await File.ReadAllTextAsync(manifestPath);
            items = JsonSerializer.Deserialize<List<SeedItem>>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DecorationAssetSeeder] manifest.json 파싱 실패: {Path}", manifestPath);
            return;
        }

        if (items is null || items.Count == 0)
        {
            return;
        }

        var configuration = services.GetRequiredService<IConfiguration>();
        var dbContext = services.GetRequiredService<FileDbContext>();
        var localPathRoot = configuration["Storage:LocalPath"] ?? Path.Combine(AppContext.BaseDirectory, "Uploads");
        var targetDir = Path.Combine(localPathRoot, "funeralv2", "decoration", "Original");

        try
        {
            Directory.CreateDirectory(targetDir);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[DecorationAssetSeeder] 스토리지 폴더 생성 실패: {Dir}", targetDir);
            return;
        }

        var copiedCount = 0;
        var insertedCount = 0;

        foreach (var item in items)
        {
            if (item.FileId == Guid.Empty || string.IsNullOrWhiteSpace(item.File))
            {
                continue;
            }

            var sourcePath = Path.Combine(seedDir, item.File);
            if (!File.Exists(sourcePath))
            {
                Log.Warning("[DecorationAssetSeeder] 동봉 장식 파일 없음: {Path}", sourcePath);
                continue;
            }

            var existing = await dbContext.FileMetadatas
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == item.FileId);

            if (existing is { IsDeleted: true })
            {
                continue;
            }

            var storedName = $"{item.FileId}.png";
            var destPath = Path.Combine(targetDir, storedName);
            if (!File.Exists(destPath))
            {
                try
                {
                    File.Copy(sourcePath, destPath, overwrite: false);
                    copiedCount++;
                }
                catch (IOException) when (File.Exists(destPath))
                {
                    // 동시 기동으로 이미 복사된 경우는 무시한다.
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "[DecorationAssetSeeder] 장식 파일 복사 실패: {Dest}", destPath);
                    continue;
                }
            }

            if (existing is null)
            {
                var fileSize = new FileInfo(sourcePath).Length;
                dbContext.FileMetadatas.Add(new FileMetadata
                {
                    Id = item.FileId,
                    OriginalName = item.File,
                    StoredName = storedName,
                    Path = $"funeralv2/decoration/Original/{storedName}",
                    Size = fileSize,
                    ContentType = "image/png",
                    IsImage = true,
                    IsPublic = true,
                    IsDeleted = false,
                    IsRepresentative = false,
                    SortOrder = 0,
                    CreatedBy = "System",
                    CreatedAt = DateTime.UtcNow
                });
                insertedCount++;
            }
        }

        if (insertedCount > 0)
        {
            await dbContext.SaveChangesAsync();
        }

        if (copiedCount > 0 || insertedCount > 0)
        {
            Log.Information(
                "[DecorationAssetSeeder] 영정 기본 장식 반영 완료 (파일 복사 {Copied}건, 메타데이터 등록 {Inserted}건)",
                copiedCount, insertedCount);
        }
    }
}
