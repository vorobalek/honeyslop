using Honeyslop.Data.Enums;

namespace Honeyslop.Trap.Responses;

internal sealed record NoiseFile(NoiseTier Tier, string Path);
