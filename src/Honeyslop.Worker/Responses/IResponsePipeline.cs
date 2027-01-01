namespace Honeyslop.Worker.Responses;

public interface IResponsePipeline
{
    GeneratedResponse Process(GeneratedResponse response, ResponseContext context);
}
