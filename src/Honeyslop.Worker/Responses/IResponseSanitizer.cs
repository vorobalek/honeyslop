using Honeyslop.Data.Entities;
using Honeyslop.Worker.Llm;

namespace Honeyslop.Worker.Responses;

public interface IResponseSanitizer
{
    GeneratedResponse Sanitize(GeneratedResponse response, Entry entry, AnswerPolicy policy, Bait? bait = null);
}
