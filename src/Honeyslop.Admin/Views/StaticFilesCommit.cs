using Honeyslop.Common;
using Microsoft.Extensions.FileProviders;

namespace Honeyslop.Admin.Views;

internal static class StaticFilesCommit
{
    private const string FileName = "commit.txt";

    public static string? Read(IFileProvider files)
    {
        var file = files.GetFileInfo(FileName);
        if (!file.Exists)
            return null;
        using var reader = new StreamReader(file.CreateReadStream());
        return BuildInfo.Normalize(reader.ReadToEnd());
    }
}