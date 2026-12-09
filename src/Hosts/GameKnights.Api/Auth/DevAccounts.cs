using GameKnights.SharedKernel;

namespace GameKnights.Api.Auth;

/// <summary>The development accounts the dev sign-in page lists.</summary>
public sealed class DevAccounts
{
    public List<PersonId> All { get; } = [];
}
