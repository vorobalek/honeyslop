using System.Text.RegularExpressions;

namespace Honeyslop.Worker.Profiling;

public static class FileNames
{
    private static readonly Regex Binary = Patterns.Path(
        @"/\.git/(index$|objects/|.*\.(pack|idx)$)|/\.ds_store$|\.(sqlite3?|db|mdb|bin|dat)$"
    );

    private static readonly Regex[] Exposed =
    [
        Patterns.Path(@"/\.(env|git/|git-credentials|aws/|ssh/|htpasswd|npmrc|docker/|kube/|bash_history)"),
        Patterns.Path(
            @"/(wp-config|config|configuration|settings|database|db|secrets?|credentials|appsettings[^/]*)(\.(php|json|ya?ml|ini|xml|txt|bak|old|orig|save|swp|dist))+~?$"
        ),
        Patterns.Path(@"/docker-compose\.ya?ml$|/web\.config$"),
    ];

    private static readonly Regex FileExtension = Patterns.Path(
        @"\.(env|ini|conf|cfg|config|ya?ml|toml|properties|sql|bak|old|orig|save|swp|log|pem|key|sh|txt)$"
    );

    public static bool IsBinary(string path)
    {
        return Binary.IsMatch(path);
    }

    public static bool IsExposed(string path)
    {
        return Exposed.Any(x => x.IsMatch(path));
    }

    public static bool IsFile(string path)
    {
        return FileExtension.IsMatch(path);
    }
}
