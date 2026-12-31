using Honeyslop.Data.Contracts;
using Honeyslop.Data.Requests;

namespace Honeyslop.Trap.Requests;

public interface IRequestClassifier
{
    Classification Classify(string method, string target, HoneyslopSettings settings);
}
