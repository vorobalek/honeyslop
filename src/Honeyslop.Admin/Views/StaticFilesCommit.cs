using Honeyslop.Common;
using Microsoft.Extensions.FileProviders;

namespace Honeyslop.Admin.Views;

// The commit the web app this replica serves was built from.
public sealed class StaticFilesCommit(IWebHostEnvironment environment)
{
    private const string FileName = "commit.txt";

    public string? Value { get; } = Read(environment.WebRootFileProvider);

    private static string? Read(IFileProvider files)
    {
        var file = files.GetFileInfo(FileName);
        if (!file.Exists)
            return null;
        using var reader = new StreamReader(file.CreateReadStream());
        return BuildInfo.Normalize(reader.ReadToEnd());
    }
}
