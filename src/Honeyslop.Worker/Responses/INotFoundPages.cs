namespace Honeyslop.Worker.Responses;

public interface INotFoundPages
{
    // Null for a server whose page is not known.
    GeneratedResponse? For(string server, string host, string target);
}
