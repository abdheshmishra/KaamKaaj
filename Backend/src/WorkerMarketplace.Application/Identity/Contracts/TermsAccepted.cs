using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

public sealed record TermsAccepted(DateTime AcceptedAtUtc, bool ProfileComplete, UserStatus Status);
